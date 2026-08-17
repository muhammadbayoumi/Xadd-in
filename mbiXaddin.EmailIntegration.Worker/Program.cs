using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.EmailIntegration.Infrastructure;
using mbiXaddin.EmailIntegration.Services;
using mbiXaddin.EmailIntegration.Storage;
using mbiXaddin.EmailIntegration.Worker;
using Newtonsoft.Json;

namespace mbiXaddin.EmailIntegration.Worker
{
    internal static class Program
    {
        private const string Source = "EmailIntegrationWorker";

        [STAThread]
        [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions]
        [System.Security.SecurityCritical]
        private static int Main(string[] args)
        {
            var diagnostics = new WorkerDiagnostics();
            diagnostics.Log("Main started.");
            diagnostics.Log($"Arguments: {string.Join(" ", args)}");

            var arguments = WorkerArguments.Parse(args);
            diagnostics.Log($"Parsed: DatabasePath={arguments.DatabasePath}, StatusPath={arguments.StatusPath}, Timeout={arguments.TimeoutSeconds}");

            if (!arguments.IsValid())
            {
                diagnostics.Log("Arguments invalid.");
                WriteStatus(arguments.StatusPath, WorkerStatus.Failed("Invalid arguments. Expected --databasePath, --statusPath, and --settings."));
                return 1;
            }

            // Capture every exception at first chance — including ones thrown on the GC
            // finalizer thread from native interop — so hard crashes are diagnosable.
            AppDomain.CurrentDomain.FirstChanceException += (s, e) =>
            {
                diagnostics.Log($"FirstChance: {e.Exception}");
            };

            // Settings arrive on stdin (the launcher stopped passing them on the command line,
            // which is visible to every process on the machine). --settings still works for
            // backward compatibility and tests.
            if (string.IsNullOrWhiteSpace(arguments.SettingsJson) && Console.IsInputRedirected)
            {
                try
                {
                    var readTask = Console.In.ReadToEndAsync();
                    if (readTask.Wait(TimeSpan.FromSeconds(10)))
                    {
                        arguments.SettingsJson = readTask.Result;
                        diagnostics.Log($"Read {arguments.SettingsJson?.Length ?? 0} settings chars from stdin.");
                    }
                    else
                    {
                        diagnostics.Log("Stdin settings read timed out; using defaults.");
                    }
                }
                catch (Exception ex)
                {
                    diagnostics.Log($"Failed to read settings from stdin: {ex.Message}; using defaults.");
                }
            }

            diagnostics.Log("Arguments valid; wiring global exception handlers.");

            // Global catchers: ensure a status file is written even for unhandled exceptions.
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                diagnostics.Log($"Unhandled exception (terminating={e.IsTerminating}): {ex}");
                WriteStatus(arguments.StatusPath, WorkerStatus.Failed($"Unhandled worker exception: {ex?.Message ?? "unknown"}"));
                Environment.Exit(1);
            };

            TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                diagnostics.Log($"Unobserved task exception: {e.Exception?.Message}");
                WriteStatus(arguments.StatusPath, WorkerStatus.Failed($"Unobserved task exception: {e.Exception?.Message}"));
                e.SetObserved();
            };

            try
            {
                diagnostics.Log("Entering RunAsync.");
                int result = RunAsync(arguments, diagnostics).GetAwaiter().GetResult();
                diagnostics.Log($"RunAsync returned {result}.");
                return result;
            }
            catch (Exception ex)
            {
                diagnostics.Log($"RunAsync threw: {ex}");
                WriteStatus(arguments.StatusPath, WorkerStatus.Failed($"Worker crashed: {ex.Message}"));
                return 1;
            }
        }

        private static async Task<int> RunAsync(WorkerArguments arguments, WorkerDiagnostics diagnostics)
        {
            IEmailIntegrationLogger logger = null;
            try
            {
                diagnostics.Log("Deserializing settings.");
                var settings = DeserializeSettings(arguments.SettingsJson);

                diagnostics.Log("Creating path resolver.");
                var pathResolver = new FixedPathResolver(arguments.DatabasePath);

                diagnostics.Log("Creating device info service.");
                var deviceInfo = new EmailIntegrationDeviceInfoService();

                diagnostics.Log("Creating logger.");
                logger = new EmailIntegrationLogger(pathResolver, settings, NullEmailIntegrationTelemetryService.Instance);

                logger.LogInfo("Worker started.", Source);
                diagnostics.Log("Worker started (diagnostics).");

                diagnostics.Log("Creating SQLite storage.");
                using (var storage = new SqliteEmailStorage(logger, deviceInfo, pathResolver, settings))
                {
                    diagnostics.Log("Storage created; building environment info.");
                    var environmentInfo = new EnvironmentInfo();

                    diagnostics.Log("Creating EmailIntegration service.");
                    var service = new EmailIntegrationService(
                        logger,
                        deviceInfo,
                        storage,
                        settings,
                        environmentInfo,
                        diagnostics: diagnostics.Log,
                        routeFilter: arguments.RouteKey);

                    diagnostics.Log("Starting service.");
                    service.Start();

                    diagnostics.Log($"Beginning harvest with timeout {arguments.TimeoutSeconds}s.");
                    using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(arguments.TimeoutSeconds)))
                    {
                        int recordCount = await service.HarvestEmailCountAsync(cts.Token).ConfigureAwait(false);
                        diagnostics.Log($"Harvest completed: {recordCount} record(s).");

                        // Persist any remaining buffered log entries before the worker exits.
                        logger.Flush();

                        WriteStatus(arguments.StatusPath, WorkerStatus.Succeeded(recordCount));
                        logger.LogInfo($"Worker completed with {recordCount} record(s).", Source);
                        logger.Flush();
                        return 0;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                diagnostics.Log("Operation canceled; writing timed-out status.");
                WriteStatus(arguments.StatusPath, WorkerStatus.TimedOut());
                logger?.LogWarning("Worker timed out.", Source);
                logger?.Flush();
                return 2;
            }
            catch (Exception ex)
            {
                diagnostics.Log($"RunAsync exception: {ex}");
                WriteStatus(arguments.StatusPath, WorkerStatus.Failed(ex.Message));
                logger?.LogError("Worker failed.", ex, Source);
                logger?.Flush();
                return 1;
            }
        }

        private static EmailIntegrationSettings DeserializeSettings(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return new EmailIntegrationSettings();
            try
            {
                var serializerSettings = new JsonSerializerSettings
                {
                    ObjectCreationHandling = ObjectCreationHandling.Replace
                };
                var settings = JsonConvert.DeserializeObject<EmailIntegrationSettings>(json, serializerSettings);
                Trace.WriteLine($"[EmailIntegrationWorker] Deserialized settings: {settings?.Routes?.Count ?? 0} route(s).");
                return settings ?? new EmailIntegrationSettings();
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"[EmailIntegrationWorker] Failed to deserialize settings JSON; using defaults: {ex.Message}");
                return new EmailIntegrationSettings();
            }
        }

        private static void WriteStatus(string statusPath, WorkerStatus status)
        {
            if (string.IsNullOrWhiteSpace(statusPath)) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(statusPath));
                string temp = statusPath + ".tmp";
                File.WriteAllText(temp, status.ToJson());
                if (File.Exists(statusPath)) File.Delete(statusPath);
                File.Move(temp, statusPath);
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"[EmailIntegrationWorker] Failed to write status file '{statusPath}': {ex}");
            }
        }
    }
}
