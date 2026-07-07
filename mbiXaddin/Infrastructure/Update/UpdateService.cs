/*
 * ══════════════════════════════════════════════════════════════════
 * UpdateService.cs — Centralized Update Management for VSTO Add-in
 * ══════════════════════════════════════════════════════════════════
 * Responsibilities:
 *   1. Check for updates via remote JSON manifest
 *   2. Download, verify, extract, and install via VSTOInstaller
 *   3. Provide a no-op PrepareSilentUpdateAsync for interface compat
 *
 * Update routing is handled by Bootstrapper + UpdateCommand:
 *   - Normal:   Ribbon button changes → user clicks → ExecuteFullInstall
 *   - Silent:   Same flow with gentle prompt via SilentUpdateTracker
 *   - Required: Ribbon locked → user forced to click Install
 * ══════════════════════════════════════════════════════════════════
 */

using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using Microsoft.Win32;
using Newtonsoft.Json;
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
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
        public bool IsSilentPatch { get; set; }
        public string ErrorMessage { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // Interface
    // ═══════════════════════════════════════════════════════════

    public interface IUpdateService
    {
        Task<UpdateCheckResult> CheckForUpdatesAsync();
        Task ExecuteFullInstallAsync(UpdateCheckResult updateInfo, IStatusScope scope);
        Task PrepareSilentUpdateAsync(UpdateCheckResult updateInfo);
    }

    // ═══════════════════════════════════════════════════════════
    // Service
    // ═══════════════════════════════════════════════════════════

    public sealed class UpdateService : IUpdateService
    {
        private const string Source = "UpdateService";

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

        public async Task<UpdateCheckResult> CheckForUpdatesAsync()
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
                if (info == null || string.IsNullOrEmpty(info.Version))
                    throw new Exception("Server returned invalid version metadata.");

                if (info.IsRequired && info.IsSilentPatch)
                {
                    _logger.LogWarning("Server config: isRequired AND isSilentPatch both true. Treating as Required.", Source);
                    info.IsSilentPatch = false;
                }

                Version.TryParse(Identity.Version, out var local);
                Version.TryParse(info.Version, out var remote);

                // A zeroed local version is the Identity.UnknownVersion sentinel (resolution failed).
                // Treat it as "unknown" instead of "very old", which would force a spurious update.
                if (local == new Version(0, 0, 0, 0))
                {
                    _logger.LogWarning("Local version unresolved; skipping update comparison.", Source);
                    _state.SetUpdateStatus(UpdateStatus.Idle);
                    return FailResult("Local version unresolved.");
                }

                bool available = remote > local;

                if (available)
                {
                    _state.SetUpdateResult(info.Version, info.Url, info.Notes, info.IsRequired, info.Sha256);
                    _logger.LogInfo($"Update: v{local} → v{remote} (Silent={info.IsSilentPatch}, Required={info.IsRequired})", Source);
                }
                else
                {
                    // Genuine verified result: the server was reached and reported no newer version.
                    // UpToDate (not Idle) is what lets the button honestly show "Up to Date".
                    _state.SetUpdateStatus(UpdateStatus.UpToDate);
                    _logger.LogInfo($"Up to date (v{local}).", Source);
                }

                return new UpdateCheckResult
                {
                    IsUpdateAvailable = available,
                    NewVersion = info.Version,
                    DownloadUrl = info.Url,
                    ReleaseNotes = info.Notes,
                    Sha256 = info.Sha256,
                    IsRequired = info.IsRequired,
                    IsSilentPatch = info.IsSilentPatch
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

        // ─────────────────────────────────────────────────────
        // 2. Prepare (interface compat — routing in Bootstrapper)
        // ─────────────────────────────────────────────────────

        public Task PrepareSilentUpdateAsync(UpdateCheckResult updateInfo)
        {
            _logger.LogInfo($"[SilentPatch] v{updateInfo.NewVersion} flagged. User will be prompted via Ribbon.", Source);
            return Task.CompletedTask;
        }

        // ─────────────────────────────────────────────────────
        // 3. Install (Full pipeline via VSTOInstaller)
        // ─────────────────────────────────────────────────────

        public async Task ExecuteFullInstallAsync(UpdateCheckResult updateInfo, IStatusScope scope)
        {
            string session = Guid.NewGuid().ToString("N").Substring(0, 8);
            string tempDir = Path.Combine(Paths.LocalRoot, "Updates", session);
            string zipPath = Path.Combine(tempDir, "package.zip");
            bool purged = false;

            try
            {
                _logger.LogInfo($">>> Install Pipeline | v{updateInfo.NewVersion} | Session: {session} <<<", Source);

                if (!ConfirmExcelState()) { _state.SetUpdateStatus(UpdateStatus.UpdateAvailable); return; }

                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
                Directory.CreateDirectory(tempDir);

                _logger.LogInfo("Step 1/5: Downloading...", Source);
                await DownloadAsync(updateInfo.DownloadUrl, zipPath, scope);
                _logger.LogInfo($"Step 1/5: Done ({new FileInfo(zipPath).Length / 1048576.0:F2} MB)", Source);

                _logger.LogInfo("Step 2/5: Verifying...", Source);
                VerifyHash(zipPath, updateInfo.Sha256);

                _logger.LogInfo("Step 3/5: Extracting...", Source);
                await ExtractSafeAsync(zipPath, tempDir);

                var vstoFile = Directory.GetFiles(tempDir, "*.vsto", SearchOption.AllDirectories).FirstOrDefault();
                if (vstoFile == null) throw new FileNotFoundException("No .vsto file found in package.");

                _logger.LogInfo("Step 4/5: System purge...", Source);
                scope.Update("System", "Preparing clean installation...");
                PurgeSystem();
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
            if (string.IsNullOrWhiteSpace(expected) ||
                expected.Equals("SKIP", StringComparison.OrdinalIgnoreCase) ||
                expected.Equals("NONE", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Checksum verification skipped.", Source);
                return;
            }

            expected = expected.Trim().ToLowerInvariant();
            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                string actual = HashUtility.Sha256Hex(fs);
                if (actual != expected)
                    throw new CryptographicException($"Checksum mismatch. Expected={expected}, Actual={actual}");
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
                    string safePath = Path.GetFullPath(targetDir);
                    if (!safePath.EndsWith(Path.DirectorySeparatorChar.ToString()))
                        safePath += Path.DirectorySeparatorChar;

                    foreach (var entry in archive.Entries)
                    {
                        string full = Path.GetFullPath(Path.Combine(targetDir, entry.FullName));
                        if (!full.StartsWith(safePath, StringComparison.OrdinalIgnoreCase))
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
                string installer = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),
                    @"Microsoft Shared\VSTO\10.0\VSTOInstaller.exe");

                if (!File.Exists(installer)) return;
                string uri = GetCurrentManifestUri();
                if (string.IsNullOrEmpty(uri)) return;

                // تحقق: هل ملف .vsto موجود فعلاً على القرص؟
                // إذا لم يكن موجوداً، VSTOInstaller سيفشل — نتخطى
                try
                {
                    string localPath = new Uri(uri).LocalPath;
                    if (!File.Exists(localPath))
                    {
                        _logger.LogWarning($"Skipping uninstall — .vsto not on disk: {localPath}", Source);
                        return;
                    }
                }
                catch { /* URI parsing failed — skip safely */ return; }

                _logger.LogInfo($"Silent uninstall: {uri}", Source);
                var proc = Process.Start(new ProcessStartInfo(installer, $"/Silent /Uninstall \"{uri}\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardError = true
                });

                if (proc != null)
                {
                    proc.WaitForExit(8000);
                    if (proc.ExitCode != 0)
                    {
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
                            string display = sub.GetValue("DisplayName")?.ToString() ?? "";
                            bool match = name.IndexOf(Identity.StorageKey, StringComparison.OrdinalIgnoreCase) >= 0
                                      || display.IndexOf(Identity.StorageKey, StringComparison.OrdinalIgnoreCase) >= 0
                                      || display.IndexOf(Identity.Product, StringComparison.OrdinalIgnoreCase) >= 0;
                            if (match) baseKey.DeleteSubKeyTree(name, false);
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
                            if (sub?.GetValue("Url")?.ToString()?.Contains(Identity.StorageKey) == true)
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

        private void LaunchInstaller(string vstoPath)
        {
            string installer = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),
                @"Microsoft Shared\VSTO\10.0\VSTOInstaller.exe");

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

        private string GetCurrentManifestUri()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(
                    $@"Software\Microsoft\Office\Excel\Addins\{Identity.StorageKey}"))
                    return key?.GetValue("Manifest")?.ToString().Replace("|vstolocal", "");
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
            [JsonProperty("isSilentPatch")] public bool IsSilentPatch { get; set; }
        }
    }
}