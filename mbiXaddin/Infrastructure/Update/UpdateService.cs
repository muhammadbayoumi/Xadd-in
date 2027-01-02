using mbiXaddin.Core;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.UI.TaskPane;
using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.Infrastructure.Update
{
    public interface IUpdateService
    {
        Task<UpdateCheckResult> CheckForUpdatesAsync();
        Task StopBackgroundAsync();
        Task ExecuteFullInstallAsync(UpdateCheckResult updateInfo, IStatusScope scope, Func<string, bool> confirmPublisher);
    }

    // Windows and network adapters. The installer owns its trust prompt. The add-in
    // never removes a registration, runs repair or closes an Excel process.
    public sealed class UpdateService : IUpdateService
    {
        private readonly IHttpClientService _http;
        private readonly UpdateSession _session;
        private readonly IAddinState _state;
        private readonly IDisposable _hostLease;

        public UpdateService(IHttpClientService http, ILoggerService logger, IAddinState state)
        {
            _http = http;
            _state = state;
            var deployment = new BackgroundUpdateService
            {
                InstallerRunning = InstallerRunning,
                InstallSilently = manifest => StartInstaller(manifest, silent: true)
            };
            _hostLease = deployment.TrackHost(Paths.LocalRoot, message => logger.LogWarning(message, nameof(UpdateService)));
            using (var host = Process.GetCurrentProcess())
                deployment.HostStartedUtc = host.StartTime.ToUniversalTime();
            _session = new UpdateSession(state, deployment, Paths.LocalRoot,
                Identity.Version, ReadRegisteredManifest, FetchManifestAsync,
                (url, path, token) => DownloadAsync(url, path, null, token), InstallAsync,
                message => logger.LogWarning(message, nameof(UpdateService)));
        }

        public Task<UpdateCheckResult> CheckForUpdatesAsync() =>
            _state.Snapshot.IsOnline ? _session.CheckAsync() : _session.CheckOfflineAsync();
        public async Task StopBackgroundAsync()
        {
            try { await _session.StopAsync().ConfigureAwait(false); }
            finally { _hostLease?.Dispose(); }
        }

        public async Task ExecuteFullInstallAsync(UpdateCheckResult updateInfo, IStatusScope scope, Func<string, bool> confirmPublisher)
        {
            scope?.Update("Update", "Downloading and verifying the update...");
            await _session.InstallAsync(updateInfo, (url, path, token) => DownloadAsync(url, path, scope, token),
                confirmPublisher);
            if (_state.Snapshot.UpdateState != UpdateStatus.RestartRequired) return;
            scope?.Complete("Save your work, close Excel and reopen it to finish updating.");
        }

        private async Task<string> FetchManifestAsync()
        {
            var response = await _http.GetAsync(Endpoints.VersionCheckUri.ToString(),
                timeout: TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            if (!response.Success) throw new HttpRequestException(response.ErrorMessage);
            return response.Data;
        }

        private async Task DownloadAsync(string url, string path, IStatusScope scope, CancellationToken token)
        {
            var response = await _http.DownloadToFileAsync(url, path, scope,
                bypassCache: true, ct: token).ConfigureAwait(false);
            if (!response.Success) throw new HttpRequestException(response.ErrorMessage);
            scope?.Update("Update", "Verifying the package and preparing the update...");
        }

        private static string ReadRegisteredManifest()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(
                $@"Software\Microsoft\Office\Excel\Addins\{Identity.StorageKey}"))
                return key?.GetValue("Manifest")?.ToString();
        }

        private static bool InstallerRunning()
        {
            string file = Path.Combine(Paths.LocalRoot, "Updates", ".installer.pid");
            if (!File.Exists(file)) return false;
            if (!int.TryParse(File.ReadAllText(file), out int pid) || pid <= 0) return true;
            try
            {
                using (var process = Process.GetProcessById(pid))
                    return !process.HasExited && string.Equals(process.ProcessName, "VSTOInstaller", StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; } // PID no longer exists.
            catch (InvalidOperationException) { return false; } // Exited while inspecting it.
        }

        private static Task<int> InstallAsync(string manifest) => StartInstaller(manifest, silent: false);

        private static Task<int> StartInstaller(string manifest, bool silent)
        {
            // VSTO refuses a silent install if a trust decision is needed. Never retry
            // interactively here. Only a user-initiated installation may show that prompt.
            string installer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),
                @"Microsoft Shared\VSTO\10.0\VSTOInstaller.exe");
            Process process;
            try
            {
                if (!File.Exists(installer))
                    throw new FileNotFoundException("The Office add-in installer is missing. Repair the VSTO runtime.");
                string arguments = $"/Install \"{manifest}\"" + (silent ? " /Silent" : "");
                process = Process.Start(new ProcessStartInfo(installer, arguments)
                    { UseShellExecute = false });
                if (process == null) throw new InvalidOperationException("Could not start the Office add-in installer.");
            }
            catch (Exception error)
            {
                throw new BackgroundUpdateService.InstallerNotStartedException(error);
            }
            // Only track our own child. The pending sentinel covers a host lost between
            // launch and recording its PID. Keep waiting even if the PID write fails.
            try { BackgroundUpdateService.RecordInstaller(Paths.LocalRoot, process.Id); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            // Return after launch so a competing Excel can persist a new policy while
            // the trust dialog is open. The deployment lock remains held through exit.
            return Task.Run(() =>
            {
                using (process)
                {
                    process.WaitForExit();
                    return process.ExitCode;
                }
            });
        }
    }

    // ══════════════════════════════════════════════════════════════════════════════════════════════
    // UpdatePromptService — update classification + the required-update TaskPane prompt. Merged into
    // this file for cohesion (same feature + namespace as UpdateService). Created by Bootstrapper (not
    // DI); runs AFTER the boot pipeline. ShowUpdatePromptIfNeeded must run on the UI thread.
    // ══════════════════════════════════════════════════════════════════════════════════════════════

    /// <summary>Handles update classification and the user-facing required-update prompt.</summary>
    public sealed class UpdatePromptService
    {
        private const string SourceName = "UpdatePrompt";

        private readonly IAddinState _state;
        private readonly ILoggerService _logger;

        public UpdatePromptService(IAddinState state, ILoggerService logger)
        {
            _state = state;
            _logger = logger;
        }

        /// <summary>
        /// Classifies the update result (required / normal) after the check. Sets no UI — that happens
        /// in ShowUpdatePromptIfNeeded. Called from the background pipeline.
        /// </summary>
        public void RouteUpdateResult(UpdateCheckResult result)
        {
            if (result == null || !result.IsUpdateAvailable || result.BackgroundStarted) return;

            if (result.IsRequired)
                _logger?.LogInfo("Required update detected. Ribbon will be locked.", SourceName);
            else
                _logger?.LogInfo("Normal update available. Ribbon button updated.", SourceName);
        }

        /// <summary>
        /// Shows the required-update TaskPane view when appropriate. Called from FinalizeStartup on the
        /// UI thread (it builds a TaskPane view).
        /// </summary>
        public void ShowUpdatePromptIfNeeded(ITaskPaneManager taskPaneManager, Func<Task> onInstall = null)
        {
            var snap = _state?.Snapshot;
            if (snap == null || !snap.IsBlockedByRequiredUpdate) return;
            ShowRequiredUpdateView(snap, taskPaneManager, onInstall);
        }

        private void ShowRequiredUpdateView(AddinSnapshot snap, ITaskPaneManager taskPaneManager, Func<Task> onInstall)
        {
            _logger?.LogInfo("Required update detected. Opening informational View in TaskPane.", SourceName);

            if (taskPaneManager == null) return;

            var updateInfo = new UpdateCheckResult
            {
                NewVersion = snap.NewVersion,
                DownloadUrl = snap.DownloadUrl,
                Sha256 = snap.UpdateSha256,
                ReleaseNotes = snap.UpdateNotes
            };

            taskPaneManager.Show("update_required_view",
                () => new mbiXaddin.UI.TaskPane.Views.SimpleUpdateView(updateInfo, _logger, _state, onInstall),
                width: 350);
        }
    }
}
