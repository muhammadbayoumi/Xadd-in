using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Diagnostics;
using Newtonsoft.Json;

namespace mbiXaddin.EmailIntegration.Worker
{
    /// <summary>
    /// Launches the out-of-process EmailIntegration worker, waits asynchronously for completion,
    /// and returns a final status. Keeps all Email logic out of the Excel/UI thread.
    /// </summary>
    public interface IEmailIntegrationWorkerLauncher : IDisposable
    {
        Task<WorkerResult> LaunchAsync(CancellationToken cancellationToken = default);
        void EnsureWorkerTerminated();
    }

    public sealed class EmailIntegrationWorkerLauncher : IEmailIntegrationWorkerLauncher
    {
        private const string Source = "EmailIntegrationWorkerLauncher";

        // Zero means "auto": derive the budget from the enabled routes in settings.
        private const int AutoTimeoutSeconds = 0;

        private readonly IEmailIntegrationLogger _logger;
        private readonly IPathResolver _pathResolver;
        private readonly EmailIntegrationSettings _settings;
        private readonly string _workerExePath;
        private readonly int _timeoutSeconds;
        private Process _currentProcess;

        public EmailIntegrationWorkerLauncher(
            IEmailIntegrationLogger logger,
            IPathResolver pathResolver,
            EmailIntegrationSettings settings,
            string workerExePath = null,
            int timeoutSeconds = AutoTimeoutSeconds)
        {
            _logger = logger;
            _pathResolver = pathResolver;
            _settings = settings ?? new EmailIntegrationSettings();
            _workerExePath = workerExePath ?? ResolveWorkerExePath();
            _timeoutSeconds = timeoutSeconds;
        }

        /// <summary>
        /// The timeout the worker is actually given. An explicit constructor value always wins;
        /// otherwise the budget is derived from the enabled route timeouts plus a margin so a
        /// full sequential cycle fits inside it.
        /// </summary>
        internal int EffectiveTimeoutSeconds
            => _timeoutSeconds > 0 ? _timeoutSeconds : _settings.GetWorkerTimeoutSeconds();

        public async Task<WorkerResult> LaunchAsync(CancellationToken cancellationToken = default)
        {
            EnsureWorkerTerminated();

            if (!File.Exists(_workerExePath))
            {
                _logger?.LogError($"Worker executable not found: '{_workerExePath}'", null, Source);
                return FailedResult($"Worker executable not found: '{_workerExePath}'");
            }

            int timeoutSeconds = EffectiveTimeoutSeconds;
            string statusPath = Path.Combine(Path.GetTempPath(), $"mbi_email_worker_{Guid.NewGuid():N}.status");
            string settingsJson = JsonConvert.SerializeObject(_settings);
            string databasePath = _pathResolver?.ResolveDatabasePath(_settings.DatabaseName)
                ?? Path.Combine(Path.GetTempPath(), _settings.DatabaseName);

            var psi = new ProcessStartInfo
            {
                FileName = _workerExePath,
                // Settings are NOT passed on the command line: process command lines are visible
                // to every process on the machine (Win32_Process, Process Explorer), and naive
                // quoting breaks on embedded quotes. The worker reads them from stdin instead.
                Arguments = $"--databasePath \"{databasePath}\" --statusPath \"{statusPath}\" --timeoutSeconds {timeoutSeconds}",
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardInput = true,
                RedirectStandardOutput = false,
                RedirectStandardError = false
            };

            _logger?.LogInfo($"Launching EmailIntegration worker: {_workerExePath} (timeout {timeoutSeconds}s)", Source);

            var tcs = new TaskCompletionSource<object>();
            _currentProcess = new Process { StartInfo = psi, EnableRaisingEvents = true };
            _currentProcess.Exited += (s, e) => tcs.TrySetResult(null);

            try
            {
                _currentProcess.Start();
            }
            catch (Exception ex)
            {
                _logger?.LogError("Failed to start EmailIntegration worker.", ex, Source);
                return FailedResult($"Failed to start worker: {ex.Message}");
            }

            // Hand the settings JSON to the worker over stdin. Bounded wait: a worker that
            // crashed on startup leaves no reader, and an unbounded write would hang us.
            try
            {
                var writeTask = Task.Run(() =>
                {
                    _currentProcess.StandardInput.Write(settingsJson);
                    _currentProcess.StandardInput.Close();
                });
                if (!writeTask.Wait(TimeSpan.FromSeconds(5)))
                    _logger?.LogDebug($"[{Source}] Timed out writing settings to worker stdin; worker will run with defaults.", Source);
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"[{Source}] Failed to write settings to worker stdin: {ex.Message}", Source);
            }

            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                var timeoutTask = Task.Delay(TimeSpan.FromSeconds(timeoutSeconds), cts.Token);
                var exitedTask = tcs.Task;

                var completed = await Task.WhenAny(exitedTask, timeoutTask).ConfigureAwait(false);

                if (completed == timeoutTask)
                {
                    _logger?.LogWarning("EmailIntegration worker timed out; terminating process.", Source);
                    EnsureWorkerTerminated();
                    File.WriteAllText(statusPath, WorkerStatus.TimedOut().ToJson());
                    return new WorkerResult { Status = "TimedOut", TimedOut = true };
                }

                try { await exitedTask; }
                catch (Exception ex)
                {
                    // process exit already captured; log only unexpected await faults
                    _logger?.LogDebug($"[{Source}] Unexpected fault while awaiting worker exit: {ex.Message}", Source);
                }
            }

            return ReadResult(statusPath, _currentProcess.ExitCode);
        }

        public void EnsureWorkerTerminated()
        {
            TerminateWorker(dispose: false);
        }

        public void Dispose()
        {
            TerminateWorker(dispose: true);
        }

        private void TerminateWorker(bool dispose)
        {
            var process = Interlocked.Exchange(ref _currentProcess, null);
            if (process == null)
            {
                return;
            }

            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                    process.WaitForExit(5000);
                }
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"[{Source}] Failed to terminate worker process: {ex.Message}", Source);
            }
            finally
            {
                if (dispose)
                {
                    try { process.Dispose(); }
                    catch (Exception ex)
                    {
                        _logger?.LogDebug($"[{Source}] Failed to dispose worker process: {ex.Message}", Source);
                    }
                }
            }
        }

        private WorkerResult ReadResult(string statusPath, int exitCode)
        {
            try
            {
                if (File.Exists(statusPath))
                {
                    var status = WorkerStatus.FromJson(File.ReadAllText(statusPath));
                    if (status != null)
                    {
                        return new WorkerResult
                        {
                            Status = status.Status,
                            Records = status.Records,
                            Error = status.Error,
                            TimedOut = status.Status == "TimedOut"
                        };
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"[{Source}] Failed to read worker status file '{statusPath}': {ex.Message}", Source);
            }

            // If the status file is missing or unreadable, infer from the exit code.
            if (exitCode == 0) return new WorkerResult { Status = "Succeeded", Records = 0 };
            return FailedResult($"Worker exited with code {exitCode} and no status file.");
        }

        private WorkerResult FailedResult(string error)
        {
            return new WorkerResult { Status = "Failed", Error = error, Records = 0 };
        }

        private static string ResolveWorkerExePath()
        {
            const string ExeName = "mbiXaddin.EmailIntegration.Worker.exe";

            // VSTO/Office shadow-copies the add-in assembly into AppData\Local\assembly\dl3\...
            // Assembly.Location then points to the shadow-copy folder, where the worker exe is not copied.
            // We prefer the original application base, then CodeBase (original URL), then Location as fallback.
            var candidates = new List<string>();

            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                if (!string.IsNullOrWhiteSpace(baseDir))
                    candidates.Add(Path.Combine(baseDir, ExeName));
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"[{Source}] Failed to resolve BaseDirectory for worker exe: {ex}");
            }

            try
            {
                string codeBase = Assembly.GetExecutingAssembly().CodeBase;
                if (!string.IsNullOrWhiteSpace(codeBase) && Uri.TryCreate(codeBase, UriKind.Absolute, out Uri uri))
                {
                    string dir = Path.GetDirectoryName(uri.LocalPath);
                    if (!string.IsNullOrWhiteSpace(dir))
                        candidates.Add(Path.Combine(dir, ExeName));
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"[{Source}] Failed to resolve CodeBase for worker exe: {ex}");
            }

            try
            {
                string location = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrWhiteSpace(location))
                {
                    string dir = Path.GetDirectoryName(location);
                    if (!string.IsNullOrWhiteSpace(dir))
                        candidates.Add(Path.Combine(dir, ExeName));
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"[{Source}] Failed to resolve Location for worker exe: {ex}");
            }

            foreach (string candidate in candidates)
            {
                if (File.Exists(candidate))
                    return candidate;
            }

            // Return the first candidate so the eventual error message points to the expected deployment path.
            return candidates.Count > 0 ? candidates[0] : ExeName;
        }
    }
}
