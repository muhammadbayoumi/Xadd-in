/* ========================================================================================================
 * FILE: AssetService.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Assets
 * --------------------------------------------------------------------------------------------------------
 * The one IAssetService implementation: fetch the manifest, compare its version against the local copy,
 * download what changed, and answer "where is asset X on this machine?".
 *
 * DELIBERATELY SEPARATE FROM IconService. Same capability, own manifest, own folder, own version line —
 * so a data fix never forces an icon re-check and vice versa. What the two genuinely share (HTTP,
 * storage, the path guard) is shared through the services they both call, not by giving one ownership of
 * the other. IconService is ~1500 lines because it also renders and caches bitmaps; none of that applies
 * to a JSON dataset, and inheriting it would drag all of it along.
 *
 * OFFLINE IS A NORMAL OUTCOME, NOT AN ERROR. Every failure path leaves the previously downloaded copy in
 * place and reports it. The manifest is written to disk only AFTER its files are down, so a half-finished
 * download can never make the next start believe it is up to date.
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Assets;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Icon;      // IconPathGuard — the shared traversal check
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Storage;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.Infrastructure.Assets
{
    public sealed class AssetService : IAssetService
    {
        private const string SourceName = "Assets";

        /// <summary>The local copy of the manifest. Its presence is what makes an install "provisioned".</summary>
        private const string ManifestFileName = "assets_map.json";

        private readonly IHttpClientService _http;
        private readonly IStorageService _storage;
        private readonly IAddinState _state;
        private readonly ILoggerService _log;

        private AssetManifest _manifest;
        private readonly object _lock = new object();

        /// <summary>
        /// Single-flight. Lane D calls this service DIRECTLY (Bootstrapper), not through the button, so
        /// a startup check and a click can genuinely overlap. Two overlapping runs used to be a harmless
        /// duplicate download; now that each publishes state, they would interleave and the loser's
        /// terminal write would land after the winner's.
        /// </summary>
        private int _inFlight;

        public AssetService(
            IHttpClientService http, IStorageService storage, IAddinState state = null, ILoggerService log = null)
        {
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _state = state;
            _log = log;
        }

        public string LocalVersion { get { lock (_lock) return _manifest?.Version; } }

        // ════════════════════════════════════════════════════════════
        // Startup — local only
        // ════════════════════════════════════════════════════════════

        public async Task InitializeAsync(CancellationToken ct = default)
        {
            try
            {
                string path = Path.Combine(Paths.AssetsDir, ManifestFileName);
                if (!File.Exists(path))
                {
                    _log?.LogInfo("No local asset manifest — nothing provisioned yet.", SourceName);
                    return;
                }

                string json = await _storage.ReadTextAsync(path, ct).ConfigureAwait(false);
                var parsed = JsonConvert.DeserializeObject<AssetManifest>(json);
                if (parsed == null)
                {
                    _log?.LogWarning("Local asset manifest could not be parsed — treating as unprovisioned.", SourceName);
                    return;
                }

                // Install ONLY if nothing is loaded yet. This runs fire-and-forget from the bootstrapper,
                // so on a slow disk it can land after the network sync has already installed a newer
                // manifest — and the unconditional assignment this replaces would then silently put the
                // older one back, leaving the user with a previous version's file list and no error
                // anywhere. See AssetManifestPolicy for why this is not a version comparison.
                bool installed;
                lock (_lock)
                {
                    installed = AssetManifestPolicy.ShouldPrimeFromDisk(_manifest, parsed);
                    if (installed) _manifest = parsed;
                }

                if (!installed)
                {
                    _log?.LogInfo(
                        $"Local asset manifest v{parsed.Version} ignored — a manifest is already loaded " +
                        "(the sync got there first).", SourceName);
                    return;
                }

                _log?.LogInfo($"Assets ready: v{parsed.Version} with {parsed.Assets?.Count ?? 0} entries.", SourceName);

                // Publish the version WITHOUT touching the status. This runs fire-and-forget from the
                // bootstrapper, so it can land after a check has already started; writing Idle here
                // would reset a live "Checking" and repaint the button as ready mid-check.
                PublishVersionOnly(parsed.Version);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                // A bad local manifest must never block startup — the next check re-downloads it.
                _log?.LogWarning($"Loading the local asset manifest failed: {ex.Message}", SourceName);
            }
        }

        // ════════════════════════════════════════════════════════════
        // Check + download
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Publishes Checking, runs the pass, publishes the outcome. The publish is in a wrapper rather
        /// than at each `return result` inside the core: there are four such returns today, the compiler
        /// cannot tell when a fifth forgets to publish, and forgetting means the button stays disabled
        /// on "Checking Assets..." for the rest of the session.
        ///
        /// Cancellation is deliberately exempt — it rethrows without publishing, because the canceller
        /// is the boot timeout and Bootstrapper.ResetStuckStates owns clearing state for a lane it
        /// cancelled. Publishing a terminal state here would race that.
        /// </summary>
        public async Task<AssetSyncResult> CheckAndDownloadAsync(bool force = false, CancellationToken ct = default)
        {
            if (Interlocked.Exchange(ref _inFlight, 1) == 1)
            {
                // Flagged, not disguised as a completed check. This branch returns BEFORE Checking is
                // published, so the button does not change — from the user's side the click did nothing
                // at all. The caller has to be able to tell that apart from "checked, nothing to do",
                // and LogWarning because Debug is stripped from the shipped log.
                _log?.LogWarning(
                    "Asset check refused — a check is already in flight. The request did not run.", SourceName);

                return new AssetSyncResult
                {
                    Success = true,
                    AlreadyRunning = true,
                    LocalVersion = LocalVersion
                };
            }

            try
            {
                _state?.SetAssetSync(AssetSyncStatus.Checking);

                var result = await CheckAndDownloadCoreAsync(force, ct).ConfigureAwait(false);
                Publish(result);
                return result;
            }
            finally
            {
                Interlocked.Exchange(ref _inFlight, 0);
            }
        }

        /// <summary>Mirrors the result into central state, so every consumer reads one source.</summary>
        private void Publish(AssetSyncResult r)
        {
            if (_state == null || r == null) return;

            _state.SetAssetSync(
                r.Status,
                // RemoteVersion is what the user now HAS on a successful download; LocalVersion is only
                // advanced when nothing failed. Fall back through both, then to sticky (null).
                r.Status == AssetSyncStatus.Succeeded ? (r.LocalVersion ?? r.RemoteVersion) : r.LocalVersion,
                r.Downloaded, r.Failed, r.FailReason);
        }

        /// <summary>Records a version learned from disk without disturbing an in-flight status.</summary>
        private void PublishVersionOnly(string version)
        {
            if (_state == null || string.IsNullOrEmpty(version)) return;

            var current = _state.Snapshot?.AssetSync;
            if (current != null && current.Status == AssetSyncStatus.Checking) return;

            _state.SetAssetSync(current?.Status ?? AssetSyncStatus.Idle, version);
        }

        private async Task<AssetSyncResult> CheckAndDownloadCoreAsync(bool force, CancellationToken ct)
        {
            var result = new AssetSyncResult { LocalVersion = LocalVersion };

            try
            {
                var response = await _http.GetAsync(Endpoints.AssetsMapUri.ToString(), ct: ct).ConfigureAwait(false);
                if (!response.Success || string.IsNullOrWhiteSpace(response.Data))
                {
                    // "No answer" and "an answer that says no" are different, and the button says so.
                    // A transport failure — no DNS, no route, timeout — arrives with StatusCode 0; the
                    // server replying 404/403/500 arrives with that code. Reporting a 404 as Offline
                    // told a perfectly connected user to check their connection, on every retry,
                    // forever, while the real cause was an unpublished or renamed manifest.
                    bool serverAnswered = response.StatusCode > 0;
                    result.Success = !serverAnswered;
                    result.Offline = !serverAnswered;

                    if (serverAnswered)
                    {
                        result.FailReason = $"The asset manifest is unavailable (HTTP {response.StatusCode}).";
                        _log?.LogWarning(result.FailReason + " Using local copies.", SourceName);
                    }
                    else
                    {
                        _log?.LogInfo("Asset check skipped — no response. Using local copies.", SourceName);
                    }

                    return result;
                }

                var remote = JsonConvert.DeserializeObject<AssetManifest>(response.Data);

                // An EMPTY Assets list is rejected as firmly as a null one. Deserializing "{}" yields a
                // non-null manifest with an empty list, which would otherwise sail through: no asset is
                // downloaded, Failed stays 0, and the manifest is persisted — so every client silently
                // becomes unprovisioned and TryGetAssetPath answers false for everything, while the
                // files sit untouched on disk. One truncated publish would do that to every install.
                if (remote?.Assets == null || remote.Assets.Count == 0)
                {
                    result.Success = false;
                    result.FailReason = remote == null
                        ? "The remote asset manifest is malformed."
                        : "The remote asset manifest names no assets.";
                    _log?.LogWarning(result.FailReason, SourceName);
                    return result;
                }

                result.RemoteVersion = remote.Version;
                bool versionMismatch = !string.Equals(remote.Version, result.LocalVersion, StringComparison.Ordinal);

                _log?.LogInfo(
                    $"Asset version check: Local[{result.LocalVersion ?? "none"}] -> Remote[{remote.Version}]", SourceName);

                foreach (var asset in remote.Assets)
                {
                    ct.ThrowIfCancellationRequested();
                    if (asset == null || string.IsNullOrWhiteSpace(asset.FileName)) continue;

                    // Manifest-supplied relative path — never trust it to stay inside the folder.
                    if (!IconPathGuard.TryResolveWithin(Paths.AssetsDir, asset.FileName, out string localPath))
                    {
                        // Skipped WITHOUT counting as a failure — the same rule IconService.cs:438-445
                        // writes down for the identical guard. This is a permanent manifest defect, not
                        // a transient one, and Failed gates PersistManifestAsync below: counting it
                        // would mean the manifest is never persisted, LocalVersion never advances, and
                        // every start re-downloads every asset forever over one bad path.
                        _log?.LogWarning(
                            $"Rejected unsafe asset path (escapes the assets directory): {asset.FileName}", SourceName);
                        continue;
                    }

                    bool exists = File.Exists(localPath);
                    if (!force && !versionMismatch && !asset.ForceRefresh && exists)
                    {
                        result.UpToDate++;
                        // Recorded alongside the count, on the same line that decides it, so the list
                        // and the totals cannot disagree — the UI shows both and a mismatch would be
                        // visible to the user before it was visible to us.
                        result.Files.Add(new AssetFileOutcome
                        {
                            FileName = asset.FileName,
                            State = AssetFileState.AlreadyCurrent
                        });
                        continue;
                    }

                    string reason = force ? "Forced"
                                  : asset.ForceRefresh ? "ItemForce"
                                  : versionMismatch ? "NewVersion"
                                  : "MissingFile";

                    if (await DownloadOneAsync(asset, localPath, reason, ct).ConfigureAwait(false))
                    {
                        result.Downloaded++;
                        result.Files.Add(new AssetFileOutcome
                        {
                            FileName = asset.FileName,
                            State = AssetFileState.Downloaded
                        });
                    }
                    else
                    {
                        result.Failed++;
                        result.Files.Add(new AssetFileOutcome
                        {
                            FileName = asset.FileName,
                            State = AssetFileState.Failed
                        });
                    }
                }

                // The manifest is written LAST and only when every file made it. Writing it earlier would
                // let a partial download claim this version, and the next start would skip the retry.
                if (result.Failed == 0)
                {
                    await PersistManifestAsync(remote, response.Data, ct).ConfigureAwait(false);
                    result.LocalVersion = remote.Version;
                }
                else
                {
                    _log?.LogWarning(
                        $"{result.Failed} asset(s) failed — keeping the local manifest at " +
                        $"v{result.LocalVersion ?? "none"} so the next check retries them.", SourceName);
                }

                // Per-file dates. Recorded from the outcome list rather than inside the loop so there is
                // ONE place that decides what "seen" and "confirmed" mean, and it is the pure, tested
                // AssetHistory — not five call sites that could drift.
                await StampHistoryAsync(result, ct).ConfigureAwait(false);

                result.Success = true;
                _log?.LogInfo(result.ToString(), SourceName);
                return result;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                result.Success = false;
                result.FailReason = ex.Message;
                _log?.LogError("Asset check failed.", ex, SourceName);
                return result;
            }
        }

        private async Task<bool> DownloadOneAsync(AssetItem asset, string localPath, string reason, CancellationToken ct)
        {
            _log?.LogDebug($"Downloading asset '{asset.Key}': {asset.FileName} (Reason: {reason})", SourceName);

            try
            {
                var file = await _http.GetBytesAsync(
                    Endpoints.AssetsBaseUrl + asset.FileName, bypassCache: false, ct: ct).ConfigureAwait(false);

                if (!file.Success || file.Data == null || file.Data.Length == 0)
                {
                    _log?.LogWarning($"Asset '{asset.Key}' returned no data — keeping any existing copy.", SourceName);
                    return false;
                }

                string dir = Path.GetDirectoryName(localPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

                // CHECKED. Reporting a download that never reached disk is worse than reporting a
                // failure: the caller marks the asset current and stops retrying it.
                if (!await _storage.WriteBytesAsync(localPath, file.Data, ct).ConfigureAwait(false))
                {
                    _log?.LogWarning(
                        $"Asset '{asset.Key}' downloaded but could not be written to disk — " +
                        "left pending so the next sync retries it.", SourceName);
                    return false;
                }

                _log?.LogInfo($"Asset '{asset.Key}' updated ({file.Data.Length / 1024} KB).", SourceName);
                return true;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                _log?.LogWarning($"Asset '{asset.Key}' failed to download: {ex.Message}", SourceName);
                return false;
            }
        }

        /// <summary>Stores the manifest verbatim, so what is on disk is exactly what the server served.</summary>
        /// <summary>Side-car name. Not the manifest: that file is a byte copy of the server's response.</summary>
        private const string HistoryFileName = "assets-history.json";

        /// <summary>
        /// Reads the per-file history, records this pass against it, writes it back, and stamps the two
        /// dates onto the result so the UI never has to touch storage.
        ///
        /// Non-fatal throughout. These dates are a nicety on a dialog; a corrupt or unreadable side-car
        /// must never turn a successful asset check into a failed one. On a read failure the pass starts
        /// from an empty history, which costs the FirstSeen dates and nothing else.
        /// </summary>
        private async Task StampHistoryAsync(AssetSyncResult result, CancellationToken ct)
        {
            if (result?.Files == null || result.Files.Count == 0) return;

            string path = Path.Combine(Paths.AssetsDir, HistoryFileName);
            AssetHistory history = null;

            try
            {
                string json = await _storage.ReadTextAsync(path, ct).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(json))
                    history = JsonConvert.DeserializeObject<AssetHistory>(json);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                _log?.LogWarning($"Asset history could not be read ({ex.Message}) — starting fresh.", SourceName);
            }

            history = history ?? new AssetHistory();

            var now = DateTime.UtcNow;
            var live = new List<string>(result.Files.Count);

            foreach (var f in result.Files)
            {
                // A FAILED file was not confirmed and did not arrive — recording it would claim a
                // check succeeded on a file the user can see listed as failed.
                if (f.State != AssetFileState.Failed)
                    history.Record(f.FileName, f.State == AssetFileState.Downloaded, now);

                live.Add(f.FileName);
            }

            history.Prune(live);

            foreach (var f in result.Files)
            {
                var entry = history.For(f.FileName);
                f.FirstSeenUtc = entry.FirstSeenUtc;
                f.LastConfirmedUtc = entry.LastConfirmedUtc;
            }

            try
            {
                await _storage.WriteTextAsync(
                    path, JsonConvert.SerializeObject(history, Formatting.Indented), ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                _log?.LogWarning($"Asset history could not be saved: {ex.Message}", SourceName);
            }
        }

        private async Task PersistManifestAsync(AssetManifest manifest, string rawJson, CancellationToken ct)
        {
            // The root directory is created by Paths.Initialize, which classifies and reports a failure
            // through PathsInitResult. Creating it here instead would be the silent directory-creation
            // failure that class was written to stop. Per-file subfolders are still made on demand in
            // DownloadOneAsync, matching IconService.
            await _storage.WriteTextAsync(Path.Combine(Paths.AssetsDir, ManifestFileName), rawJson, ct)
                          .ConfigureAwait(false);

            lock (_lock) _manifest = manifest;
        }

        // ════════════════════════════════════════════════════════════
        // Lookup
        // ════════════════════════════════════════════════════════════

        public bool TryGetAssetPath(string key, out string fullPath)
        {
            fullPath = null;
            if (string.IsNullOrWhiteSpace(key)) return false;

            AssetItem match;
            lock (_lock)
            {
                match = _manifest?.Assets?.FirstOrDefault(
                    a => a != null && string.Equals(a.Key, key, StringComparison.OrdinalIgnoreCase));
            }

            if (match == null || string.IsNullOrWhiteSpace(match.FileName)) return false;
            if (!IconPathGuard.TryResolveWithin(Paths.AssetsDir, match.FileName, out string resolved)) return false;
            if (!File.Exists(resolved)) return false;   // named but not downloaded yet — a real first-run state

            fullPath = resolved;
            return true;
        }
    }
}
