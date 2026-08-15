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
        private static int Main(string[] args)
        {
            var arguments = WorkerArguments.Parse(args);
            if (!arguments.IsValid())
            {
                WriteStatus(arguments.StatusPath, WorkerStatus.Failed("Invalid arguments. Expected --databasePath, --statusPath, and --settings."));
                return 1;
            }

            // Global catchers: ensure a status file is written even for unhandled exceptions.
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                WriteStatus(arguments.StatusPath, WorkerStatus.Failed($"Unhandled worker exception: {ex?.Message ?? "unknown"}"));
                Environment.Exit(1);
            };

            TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                WriteStatus(arguments.StatusPath, WorkerStatus.Failed($"Unobserved task exception: {e.Exception?.Message}"));
                e.SetObserved();
            };

            try
            {
                return RunAsync(arguments).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                WriteStatus(arguments.StatusPath, WorkerStatus.Failed($"Worker crashed: {ex.Message}"));
                return 1;
            }
        }

        private static async Task<int> RunAsync(WorkerArguments arguments)
        {
            IEmailIntegrationLogger logger = null;
            try
            {
                var settings = DeserializeSettings(arguments.SettingsJson);
                var pathResolver = new FixedPathResolver(arguments.DatabasePath);
                var deviceInfo = new EmailIntegrationDeviceInfoService();
                logger = new EmailIntegrationLogger(pathResolver, settings, NullEmailIntegrationTelemetryService.Instance);

                logger.LogInfo("Worker started.", Source);

                using (var storage = new SqliteEmailStorage(logger, deviceInfo, pathResolver, settings))
                {
                    var environmentInfo = new EnvironmentInfo();
                    var service = new EmailIntegrationService(logger, deviceInfo, storage, settings, environmentInfo);
                    service.Start();

                    using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(arguments.TimeoutSeconds)))
                    {
                        var records = await service.HarvestAllEmailsAsync(cts.Token).ConfigureAwait(false);
                        WriteStatus(arguments.StatusPath, WorkerStatus.Succeeded(records.Count));
                        logger.LogInfo($"Worker completed with {records.Count} record(s).", Source);
                        return 0;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                WriteStatus(arguments.StatusPath, WorkerStatus.TimedOut());
                logger?.LogWarning("Worker timed out.", Source);
                return 2;
            }
            catch (Exception ex)
            {
                WriteStatus(arguments.StatusPath, WorkerStatus.Failed(ex.Message));
                logger?.LogError("Worker failed.", ex, Source);
                return 1;
            }
        }

        private static EmailIntegrationSettings DeserializeSettings(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return new EmailIntegrationSettings();
            try { return JsonConvert.DeserializeObject<EmailIntegrationSettings>(json); }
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
