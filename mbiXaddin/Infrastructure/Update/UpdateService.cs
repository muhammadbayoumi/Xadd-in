/*
 * ══════════════════════════════════════════════════════════════════
 * UpdateService.cs — Centralized Update Management for VSTO Add-in
 * ══════════════════════════════════════════════════════════════════
 * Responsibilities:
 *   1. Check for updates via remote JSON manifest
 *   2. Download, verify, extract, and install via VSTOInstaller
 *
 * Update routing is handled by Bootstrapper + UpdateCommand:
 *   - Normal:   Ribbon button changes → user clicks → ExecuteFullInstall
 *   - Background: stage signed ClickOnce files for the next launch
 *   - Required: Ribbon locked → user forced to click Install
 * ══════════════════════════════════════════════════════════════════
 */

using mbiXaddin.Core;
using mbiXaddin.Core.Updates;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.UI.TaskPane;
using Microsoft.Win32;
using Newtonsoft.Json;
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.Infrastructure.Update
{
    // ═══════════════════════════════════════════════════════════
    // Models
    // ═══════════════════════════════════════════════════════════

    public class UpdateCheckResult
    {
        public bool IsUpdateAvailable { get; set; }
        public string NewVersion { get; set; }
        public string DownloadUrl { get; set; }
        public string ReleaseNotes { get; set; }
        public string Sha256 { get; set; }
        public bool IsRequired { get; set; }
        public bool BackgroundStarted { get; set; }
        // Set from the two verified manifests only, never from the server JSON.
        internal BackgroundStageResult ManualStage { get; set; }
        internal string ManualPublisher => ManualStage?.ManualPublisher;
        public string ErrorMessage { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // Interface
    // ═══════════════════════════════════════════════════════════

    public interface IUpdateService
    {
        Task<UpdateCheckResult> CheckForUpdatesAsync();
        Task StopBackgroundAsync();
        Task ExecuteFullInstallAsync(UpdateCheckResult updateInfo, IStatusScope scope);
    }

    // ═══════════════════════════════════════════════════════════
    // Service
    // ═══════════════════════════════════════════════════════════

    public sealed class UpdateService : IUpdateService
    {
        private const string Source = "UpdateService";

        private readonly object _stageLock = new object();
        private readonly CancellationTokenSource _shutdown = new CancellationTokenSource();
        private Task<UpdateCheckResult> _checking;
        private Task _staging = Task.CompletedTask;
        private UpdateAvailability _manualPackage;
        private BackgroundStageResult _manualStage;
        private UpdateAvailability _stagedPackage;
        private UpdateAvailability _rejectedPackage;
        private readonly IHttpClientService _http;
        private readonly ILoggerService _logger;
        private readonly IAddinState _state;

        // The version-check is non-critical: cap it so a stalled GitHub fetch can't hang for the full
        // 60s client timeout (it must not stall the startup update check).
        private static readonly TimeSpan VersionCheckTimeout = TimeSpan.FromSeconds(10);

        public UpdateService(IHttpClientService http, ILoggerService logger, IAddinState state)
        {
            _http = http;
            _logger = logger;
            _state = state;
        }

        // ─────────────────────────────────────────────────────
        // 1. Check
        // ─────────────────────────────────────────────────────

        public Task<UpdateCheckResult> CheckForUpdatesAsync()
        {
            // Startup and reconnect can overlap. Share a pending check and its
            // background transfer so a second response cannot overwrite its state.
            lock (_stageLock)
            {
                if (_checking != null && (!_checking.IsCompleted || !_staging.IsCompleted))
                    return _checking;

                return _checking = CheckCoreAsync();
            }
        }

        private async Task<UpdateCheckResult> CheckCoreAsync()
        {
            try
            {
                _logger.LogInfo("Initiating update check...", Source);

                var response = await _http.GetAsync(Endpoints.VersionCheckUri.ToString(), timeout: VersionCheckTimeout);
                if (!response.Success)
                {
                    _logger.LogWarning($"Update server unreachable: {response.ErrorMessage}", Source);
                    _state.SetUpdateStatus(UpdateStatus.Idle);
                    return FailResult(response.ErrorMessage);
                }

                var info = JsonConvert.DeserializeObject<ServerManifest>(response.Data);
                if (info == null)
                    throw new Exception("Server returned invalid version metadata.");

                // 2A: pure decision core (version compare + required classification + the 6A
                // malformed-version guard). UpdateService keeps ownership of logging + state.
                var decision = UpdatePolicy.Decide(Identity.Version, info.Version, info.IsRequired);

                // 6A: local unresolved OR a malformed server version. Previously a malformed remote
                // version parsed to null and silently reported "Up to Date"; now it is surfaced as an
                // inconclusive check so the button never falsely claims the latest version.
                if (decision.Kind == UpdateDecisionKind.Invalid)
                {
                    _logger.LogWarning($"Update check inconclusive: {decision.Reason}", Source);
                    _state.SetUpdateStatus(UpdateStatus.Idle);
                    return FailResult(decision.Reason);
                }

                bool backgroundStarted = false;
                BackgroundStageResult manualStage = null;
                if (decision.Kind == UpdateDecisionKind.UpdateAvailable)
                {
                    var available = new UpdateAvailability(info.Version, info.Url, info.Notes, info.Sha256, decision.IsRequired);
                    bool wantsBackground = info.IsBackground is true && !decision.IsRequired;
                    if (wantsBackground && !BackgroundUpdatePolicy.ShouldStage(info.IsBackground,
                        decision.IsRequired, info.Version, info.Url, info.Sha256))
                        return FailResult("The background update has invalid release metadata.");

                    lock (_stageLock)
                    {
                        // A reconnect during installation or shutdown cannot start a
                        // new transfer or turn a pending check into a manual offer.
                        if (_shutdown.IsCancellationRequested || _state.Snapshot.UpdateState == UpdateStatus.Installing)
                            return new UpdateCheckResult { ErrorMessage = "Update service is busy or shutting down." };
                        if (available.SamePackage(_rejectedPackage) && !wantsBackground)
                            return FailResult("This package failed verification. Check for a corrected release.");
                        if (available.SamePackage(_manualPackage))
                            manualStage = _manualStage;
                        else if (wantsBackground)
                        {
                            StartBackground(available);
                            backgroundStarted = true;
                        }
                    }

                    if (!backgroundStarted) _state.SetUpdateResult(available);
                    _logger.LogInfo($"Update: v{Identity.Version} → v{info.Version} (Required={decision.IsRequired})", Source);
                }
                else
                {
                    // Genuine verified result: the server was reached and reported no newer version.
                    // UpToDate (not Idle) is what lets the button honestly show "Up to Date".
                    _state.SetUpdateStatus(UpdateStatus.UpToDate);
                    _logger.LogInfo($"Up to date (v{Identity.Version}).", Source);
                }

                return new UpdateCheckResult
                {
                    IsUpdateAvailable = decision.Kind == UpdateDecisionKind.UpdateAvailable,
                    NewVersion = info.Version,
                    DownloadUrl = info.Url,
                    ReleaseNotes = info.Notes,
                    Sha256 = info.Sha256,
                    IsRequired = decision.IsRequired,
                    BackgroundStarted = backgroundStarted,
                    ManualStage = manualStage
                };
            }
            catch (Exception ex)
            {
                _logger.LogError("Update check failed", ex, Source);
                _state.SetUpdateStatus(UpdateStatus.Idle);
                _state.SetUpdateError(ex.Message);
                return FailResult(ex.Message);
            }
        }

        // Boot, reconnect and the ribbon all reach the same version check. Do not
        // hold startup open for the package, or schedule duplicate downloads.
        // Called under _stageLock.
        private void StartBackground(UpdateAvailability update)
        {
            if (update.SamePackage(_stagedPackage))
            {
                _state.SetUpdateStatus(UpdateStatus.BackgroundReady);
                return;
            }

            _state.SetUpdateStatus(UpdateStatus.Installing);
            _staging = Task.Run(() => StageBackgroundAsync(update, _shutdown.Token));
        }

        private async Task StageBackgroundAsync(UpdateAvailability update, CancellationToken token)
        {
            try
            {
                var result = await new BackgroundUpdateService().StageAsync(Paths.LocalRoot, ReadRegisteredManifest,
                    Identity.Version, update.Version, update.Sha256, async path =>
                    {
                        var response = await _http.DownloadToFileAsync(update.DownloadUrl, path,
                            bypassCache: true, ct: token).ConfigureAwait(false);
                        if (!response.Success) throw new HttpRequestException(response.ErrorMessage);
                    }, token).ConfigureAwait(false);

                lock (_stageLock)
                {
                    if (update.SamePackage(_rejectedPackage)) _rejectedPackage = null;
                    if (result.RequiresManualInstall)
                    {
                        _manualPackage = update;
                        _manualStage = result;
                    }
                    else _stagedPackage = update;
                }
                if (result.RequiresManualInstall)
                {
                    _logger.LogInfo(result.SignerChanged
                        ? "Signing certificate changed. Waiting for interactive installation."
                        : "Local subscription unavailable. Waiting for interactive installation.", Source);
                    if (!token.IsCancellationRequested) _state.SetUpdateResult(update);
                    return;
                }
                _logger.LogInfo($"Background update {update.Version} prepared for the next Excel start.", Source);
                if (!token.IsCancellationRequested && _state.Snapshot.UpdateState == UpdateStatus.Installing)
                    _state.SetUpdateStatus(UpdateStatus.BackgroundReady);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex)
            {
                // A rejected ZIP is never a certificate transition. A new check can
                // retry staging, but an error must not expose the unchecked installer.
                if (ex is CryptographicException || ex is InvalidDataException || ex is System.Xml.XmlException)
                    lock (_stageLock) _rejectedPackage = update;
                _logger.LogWarning($"Background update stopped. {ex.Message}", Source);
                if (!token.IsCancellationRequested)
                    _state.SetUpdateError("Could not prepare the update. Check again to retry.");
            }
        }

        public Task StopBackgroundAsync()
        {
            lock (_stageLock)
            {
                _shutdown.Cancel();
                return _staging;
            }
        }

        // ─────────────────────────────────────────────────────
        // 2. Install (Full pipeline via VSTOInstaller)
        // ─────────────────────────────────────────────────────

        public async Task ExecuteFullInstallAsync(UpdateCheckResult updateInfo, IStatusScope scope)
        {
            string session = Guid.NewGuid().ToString("N").Substring(0, 8);
            string updatesRoot = Path.Combine(Paths.LocalRoot, "Updates");
            string tempDir = Path.Combine(updatesRoot, session);
            string zipPath = Path.Combine(tempDir, "package.zip");
            bool purged = false;

            try
            {
                _logger.LogInfo($">>> Install Pipeline | v{updateInfo.NewVersion} | Session: {session} <<<", Source);

                if (updateInfo.ManualPublisher == null && !ConfirmExcelState())
                {
                    _state.SetUpdateStatus(UpdateStatus.UpdateAvailable);
                    return;
                }

                // Every install used to leave its entire session folder behind — the package zip plus the
                // extracted payload, tens of MB, under a fresh GUID each time. The line that stood here was
                // `if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true)`, which targeted the GUID
                // generated one statement earlier: it never matched anything, so nothing was ever reclaimed.
                // Sweeping the SIBLINGS instead bounds the folder to a single session.
                //
                // The current session is deliberately NOT swept on the way out. LaunchInstaller hands
                // VSTOInstaller a .vsto path inside tempDir and returns immediately, so the folder has to
                // outlive this method — the next install is what collects it.
                // A manual fallback requires another verified download. Keep the
                // registered source and its backup intact if that transfer is interrupted.
                if (updateInfo.ManualPublisher == null) PruneStaleSessions(updatesRoot, keep: session);

                Directory.CreateDirectory(tempDir);

                _logger.LogInfo("Step 1/5: Downloading...", Source);
                await DownloadAsync(updateInfo.DownloadUrl, zipPath, scope);
                _logger.LogInfo($"Step 1/5: Done ({new FileInfo(zipPath).Length / 1048576.0:F2} MB)", Source);

                string vstoFile;
                if (updateInfo.ManualPublisher != null)
                {
                    // Revalidate the exact package and certificate the user was shown
                    // before the regular interactive install is allowed to remove anything.
                    vstoFile = await Task.Run(() => BackgroundUpdateService.PrepareManualInstall(
                        zipPath, Path.Combine(tempDir, updateInfo.NewVersion), updateInfo.NewVersion,
                        updateInfo.Sha256, updateInfo.ManualPublisher));
                    if (!ConfirmExcelState())
                    {
                        _state.SetUpdateStatus(UpdateStatus.UpdateAvailable);
                        return;
                    }
                }
                else
                {
                    _logger.LogInfo("Step 2/5: Verifying...", Source);
                    await Task.Run(() => VerifyHash(zipPath, updateInfo.Sha256));
                    _logger.LogInfo("Step 3/5: Extracting...", Source);
                    await ExtractSafeAsync(zipPath, tempDir);
                    vstoFile = Directory.GetFiles(tempDir, "*.vsto", SearchOption.AllDirectories).FirstOrDefault();
                    if (vstoFile == null) throw new FileNotFoundException("No .vsto file found in package.");
                }

                // 14A: PurgeSystem scans every HKCU/HKLM uninstall key and waits on two external
                // processes (up to ~13s). On the UI thread (7A) that would hang Excel, so run it off-thread.
                _logger.LogInfo("Step 4/5: System purge...", Source);
                scope.Update("System", "Preparing clean installation...");
                await Task.Run(() => PurgeSystem());
                purged = true;

                _logger.LogInfo($"Step 5/5: Launching installer: {vstoFile}", Source);
                scope.Complete("Update ready to install.");
                LaunchInstaller(vstoFile);

                _state.SetUpdateStatus(UpdateStatus.RestartRequired);
            }
            catch (Exception ex)
            {
                _logger.LogError("Install pipeline failed", ex, Source);

                if (!purged)
                {
                    _state.SetUpdateStatus(UpdateStatus.UpdateAvailable);
                    _state.SetUpdateError("Download failed. Current version intact.");
                }
                else
                {
                    _state.SetUpdateError("System cleaned but installer failed. Please retry.");
                }

                await ReportErrorAsync(ex, updateInfo.NewVersion);
                throw;
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Download & Verify
        // ═══════════════════════════════════════════════════════════

        private async Task DownloadAsync(string url, string dest, IStatusScope scope)
        {
            scope?.Update("Update", "Downloading update package...");

            // 10-A: stream the package straight to disk — never buffer the (potentially
            // large) installer in memory, which risks OutOfMemoryException on 32-bit Office.
            // VerifyHash reads the resulting file, so SHA-256 integrity checking is unaffected.
            var response = await _http.DownloadToFileAsync(url, dest, scope, bypassCache: true).ConfigureAwait(false);
            if (!response.Success)
                throw new HttpRequestException($"Download failed: {response.ErrorMessage} (HTTP {response.StatusCode})");

            var info = new FileInfo(dest);
            if (!info.Exists || info.Length == 0)
                throw new InvalidOperationException("Downloaded update package is empty.");

            scope?.Update("Update", $"Downloaded {info.Length / 1048576.0:F2} MB");
            _logger.LogInfo($"Update package downloaded: {info.Length} bytes", Source);
        }

        private void VerifyHash(string file, string expected)
        {
            // 12A: skip policy + match comparison are pure (HashVerification); this method keeps the
            // file streaming + logging. Skipping when the checksum is absent/SKIP/NONE stays per 3C.
            if (HashVerification.IsSkipped(expected))
            {
                _logger.LogWarning("Checksum verification skipped.", Source);
                return;
            }

            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                string actual = HashUtility.Sha256Hex(fs);
                if (!HashVerification.Matches(expected, actual))
                    throw new CryptographicException(
                        $"Checksum mismatch. Expected={expected.Trim().ToLowerInvariant()}, Actual={actual}");
            }
            _logger.LogInfo("Integrity verified.", Source);
        }

        // ═══════════════════════════════════════════════════════════
        // Extract
        // ═══════════════════════════════════════════════════════════

        private async Task ExtractSafeAsync(string zipPath, string targetDir)
        {
            await Task.Run(() =>
            {
                using (var archive = ZipFile.OpenRead(zipPath))
                {
                    foreach (var entry in archive.Entries)
                    {
                        // 12A: ZipSlip confinement check is pure (SafeZipPath) and unit-tested.
                        if (!SafeZipPath.IsWithinTarget(targetDir, entry.FullName, out string full))
                            throw new InvalidDataException("ZipSlip attack detected.");

                        string dir = Path.GetDirectoryName(full);
                        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                            Directory.CreateDirectory(dir);

                        if (!string.IsNullOrEmpty(entry.Name))
                            entry.ExtractToFile(full, true);
                    }
                }
            });
        }

        // ═══════════════════════════════════════════════════════════
        // System Purge (Deep Clean before fresh install)
        // ═══════════════════════════════════════════════════════════

        private void PurgeSystem()
        {
            // The uninstall goes first and the registration last: UninstallExisting finds the installed
            // manifest through GetCurrentManifestUri, which reads the Excel Addins key that
            // RemoveAddinRegistration deletes. Held by UpdatePurgeWiringGuardTests (U-1, #134).
            _logger.LogInfo("Starting system purge...", Source);
            UninstallExisting();
            ClearClickOnceCache();
            PurgeUninstallRegistry();
            PurgeVstaSolutions();
            RemoveAddinRegistration();
            _logger.LogInfo("System purge complete.", Source);
        }

        private void UninstallExisting()
        {
            try
            {
                string installer = GetVstoInstallerPath();

                if (!File.Exists(installer)) return;
                string uri = GetCurrentManifestUri();
                if (string.IsNullOrEmpty(uri)) return;

                // Verify: does the .vsto file actually exist on disk?
                // If it does not exist, VSTOInstaller will fail — skip
                try
                {
                    string localPath = new Uri(uri).LocalPath;
                    if (!File.Exists(localPath))
                    {
                        _logger.LogWarning($"Skipping uninstall — .vsto not on disk: {localPath}", Source);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    // Q3: don't swallow silently — a malformed manifest URI aborts the old-version
                    // purge, so record WHY (the logger is already in scope on the lines around this).
                    _logger.LogWarning($"Skipping uninstall — could not parse .vsto URI '{uri}': {ex.Message}", Source);
                    return;
                }

                _logger.LogInfo($"Silent uninstall: {uri}", Source);
                using (var proc = Process.Start(new ProcessStartInfo(installer, $"/Silent /Uninstall \"{uri}\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                }))
                {
                    if (proc != null)
                    {
                        // Honor the timeout: if VSTOInstaller is still running after 8s, reading ExitCode
                        // would throw InvalidOperationException and the outer catch would silently abort the
                        // purge; continue instead. RedirectStandardError was removed — its stream was never
                        // read, so a chatty installer could block the pipe and guarantee this timeout.
                        if (!proc.WaitForExit(8000))
                            _logger.LogWarning("VSTOInstaller uninstall still running after 8s — continuing.", Source);
                        else if (proc.ExitCode != 0)
                            _logger.LogWarning($"VSTOInstaller uninstall returned {proc.ExitCode}. Continuing anyway.", Source);
                    }
                }
            }
            catch (Exception ex) { _logger.LogDebug($"Uninstall skipped: {ex.Message}"); }
        }
        private void ClearClickOnceCache()
        {
            try
            {
                var proc = Process.Start(new ProcessStartInfo("rundll32.exe", "dfshim.dll,CleanOnlineAppCache")
                { CreateNoWindow = true, UseShellExecute = false });
                proc?.WaitForExit(5000);
            }
            catch (Exception ex)
            {
                // [CLEANUP] rundll32 may fail due to permissions or missing dfshim.dll — non-fatal.
                _logger.LogDebug($"ClickOnce cache cleanup skipped: {ex.Message}", Source);
            }
        }
        private void RemoveAddinRegistration()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Office\Excel\Addins", true))
                {
                    if (key?.GetSubKeyNames().Any(n => n.Contains(Identity.StorageKey)) == true)
                    {
                        _logger.LogInfo("Removing add-in registration.", Source);
                        key.DeleteSubKeyTree(Identity.StorageKey, false);
                    }
                }
            }
            catch (Exception ex) { _logger.LogDebug($"Registration cleanup skipped: {ex.Message}"); }
        }

        private void PurgeUninstallRegistry()
        {
            string[] paths =
            {
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall",
                @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            };
            foreach (var path in paths)
            {
                try { PurgeMatchingKeys(Registry.CurrentUser, path); }
                catch (Exception ex)
                {
                    // [CLEANUP] HKCU uninstall key purge is best-effort.
                    _logger.LogDebug($"HKCU purge skipped for '{path}': {ex.Message}", Source);
                }
                try { PurgeMatchingKeys(Registry.LocalMachine, path); }
                catch (Exception ex)
                {
                    // [CLEANUP] HKLM requires admin rights — failure is expected in standard user mode.
                    _logger.LogDebug($"HKLM purge skipped for '{path}': {ex.Message}", Source);
                }
            }
        }

        private void PurgeMatchingKeys(RegistryKey root, string path)
        {
            using (var baseKey = root.OpenSubKey(path, true))
            {
                if (baseKey == null) return;
                foreach (var name in baseKey.GetSubKeyNames())
                {
                    try
                    {
                        using (var sub = baseKey.OpenSubKey(name))
                        {
                            if (sub == null) continue;
                            // U-1 (#134): which entries are the add-in's is PurgeRules' decision, under test.
                            string display = sub.GetValue(PurgeRules.DisplayNameValue)?.ToString();
                            if (PurgeRules.IsOwnUninstallEntry(name, display)) baseKey.DeleteSubKeyTree(name, false);
                        }
                    }
                    catch (Exception ex)
                    {
                        // [CLEANUP] Individual subkey delete may fail if protected or locked — continue loop.
                        _logger.LogDebug($"Purge of subkey '{name}' skipped: {ex.Message}", Source);
                    }
                }
            }
        }

        private void PurgeVstaSolutions()
        {
            try
            {
                using (var root = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\VSTA\Solutions", true))
                {
                    if (root == null) return;
                    foreach (var guid in root.GetSubKeyNames())
                    {
                        using (var sub = root.OpenSubKey(guid))
                        {
                            // U-1 (#134): which solutions are the add-in's is PurgeRules' decision, under test.
                            if (PurgeRules.IsOwnVstaSolution(sub?.GetValue(PurgeRules.UrlValue)?.ToString()))
                                root.DeleteSubKeyTree(guid, false);
                        }
                    }
                }
            }
            catch (Exception ex) { _logger.LogWarning($"VSTA cleanup skipped: {ex.Message}"); }
        }

        // ═══════════════════════════════════════════════════════════
        // Helpers
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Best-effort removal of leftover install-session folders under the Updates root, keeping the one
        /// named by <paramref name="keep"/> — the session currently being installed, whose .vsto
        /// VSTOInstaller reads after this method has returned.
        /// <para>
        /// Never throws. A folder still held by a running installer is skipped and the rest are still
        /// reclaimed, so one stuck session cannot block an update.
        /// </para>
        /// </summary>
        private void PruneStaleSessions(string updatesRoot, string keep)
        {
            try
            {
                if (!Directory.Exists(updatesRoot)) return;

                int removed = 0;
                foreach (string dir in Directory.GetDirectories(updatesRoot))
                {
                    if (string.Equals(Path.GetFileName(dir), keep, StringComparison.OrdinalIgnoreCase))
                        continue;

                    try
                    {
                        Directory.Delete(dir, true);
                        removed++;
                    }
                    catch (Exception ex)
                    {
                        // Leave this one for the next install to retry; keep reclaiming the others.
                        _logger.LogDebug(
                            $"Stale update session '{Path.GetFileName(dir)}' could not be removed: {ex.Message}", Source);
                    }
                }

                if (removed > 0)
                    _logger.LogInfo($"Reclaimed {removed} stale update session folder(s).", Source);
            }
            catch (Exception ex)
            {
                // Housekeeping must never fail an install.
                _logger.LogDebug($"Update-session sweep skipped: {ex.Message}", Source);
            }
        }

        // 5A: absolute path to VSTOInstaller.exe under Common Files — was built in two places
        // (UninstallExisting + LaunchInstaller).
        private static string GetVstoInstallerPath()
            => Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),
                @"Microsoft Shared\VSTO\10.0\VSTOInstaller.exe");

        private void LaunchInstaller(string vstoPath)
        {
            string installer = GetVstoInstallerPath();

            if (File.Exists(installer))
                Process.Start(installer, $"/Install \"{vstoPath}\"");
            else
                Process.Start(new ProcessStartInfo(vstoPath) { UseShellExecute = true });
        }

        private bool ConfirmExcelState()
        {
            int pid = Process.GetCurrentProcess().Id;
            var others = Process.GetProcessesByName("EXCEL").Where(p => p.Id != pid).ToList();
            if (!others.Any()) return true;

            _logger.LogWarning($"{others.Count} other Excel instances detected.", Source);
            var choice = DialogHelper.ShowConfirm(
                "Excel is running. Close all instances for a clean update.\n\n" +
                "• [Yes] Force close (unsaved work may be lost)\n" +
                "• [No] Proceed anyway (may fail)\n" +
                "• [Cancel] Abort",
                "Excel is Running", MessageBoxButtons.YesNoCancel);

            if (choice == DialogResult.Yes)
            {
                foreach (var p in others)
                {
                    try { p.Kill(); p.WaitForExit(3000); }
                    catch (Exception ex)
                    {
                        // [CLEANUP] Process may already have exited, or access denied — not critical for the update flow.
                        _logger.LogDebug($"Failed to kill Excel PID {p.Id}: {ex.Message}", Source);
                    }
                }
                return true;
            }
            return choice == DialogResult.No;
        }

        private string GetCurrentManifestUri() => ReadRegisteredManifest()?.Replace("|vstolocal", "");

        // Background staging must see the unmodified suffix so it can reject local
        // developer installs. The legacy uninstaller still strips it as before.
        private string ReadRegisteredManifest()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(
                    $@"Software\Microsoft\Office\Excel\Addins\{Identity.StorageKey}"))
                    return key?.GetValue("Manifest")?.ToString();
            }
            catch { /* [EXPECTED] Add-in not yet registered → null → caller falls back to default manifest. */ return null; }
        }

        private UpdateCheckResult FailResult(string error)
        {
            _state.SetUpdateError(error);
            return new UpdateCheckResult { ErrorMessage = error };
        }

        private Task ReportErrorAsync(Exception ex, string targetVersion)
        {
            // Placeholder for future telemetry
            return Task.CompletedTask;
        }

        // ═══════════════════════════════════════════════════════════
        // Server JSON Model
        // ═══════════════════════════════════════════════════════════

        private class ServerManifest
        {
            [JsonProperty("version")] public string Version { get; set; }
            [JsonProperty("url")] public string Url { get; set; }
            [JsonProperty("notes")] public string Notes { get; set; }
            [JsonProperty("sha256")] public string Sha256 { get; set; }
            [JsonProperty("isRequired")] public bool IsRequired { get; set; }
            // Newtonsoft coerces strings and numbers to bool. Only a JSON true may opt in.
            [JsonProperty("isBackground")] public object IsBackground { get; set; }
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
            if (snap == null || snap.UpdateState != UpdateStatus.UpdateAvailable) return;

            if (snap.IsUpdateRequired)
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
                () => new mbiXaddin.UI.TaskPane.Views.SimpleUpdateView(updateInfo, _logger, onInstall),
                width: 350);
        }
    }
}
