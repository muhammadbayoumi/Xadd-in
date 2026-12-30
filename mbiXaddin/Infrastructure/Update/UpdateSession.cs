using mbiXaddin.Core;
using mbiXaddin.Core.Updates;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.Infrastructure.Update
{
    public sealed class UpdateCheckResult
    {
        public bool IsUpdateAvailable { get; set; }
        public string NewVersion { get; set; }
        public string DownloadUrl { get; set; }
        public string ReleaseNotes { get; set; }
        public string Sha256 { get; set; }
        public bool IsRequired { get; set; }
        public bool BackgroundStarted { get; set; }
        // Only set after both manifests and their payload have passed verification.
        internal string ManualPublisher { get; set; }
        public bool PendingRestart { get; set; }
        public string ErrorMessage { get; set; }

        internal UpdateAvailability Availability => new UpdateAvailability(
            NewVersion, DownloadUrl, ReleaseNotes, Sha256, IsRequired);
    }

    // One session per Excel process. The file lock in BackgroundUpdateService also protects
    // the deployment from other Excel processes. Neither path ever takes ownership of Excel.
    internal sealed class UpdateSession
    {
        private readonly object _gate = new object();
        private readonly CancellationTokenSource _shutdown = new CancellationTokenSource();
        private readonly IUpdateState _state;
        private readonly BackgroundUpdateService _deployment;
        private readonly string _localRoot, _runningVersion;
        private readonly Func<string> _registration;
        private readonly Func<Task<string>> _fetch;
        private readonly Func<string, string, CancellationToken, Task> _download;
        private readonly Func<string, Task<int>> _install;
        private readonly Action<string> _warn;
        private Task<UpdateCheckResult> _checking;
        private Task _transfer = Task.CompletedTask;
        private readonly HashSet<string> _rejected = new HashSet<string>(StringComparer.Ordinal);
        private UpdateAvailability _manualOnly;
        private string _manualPublisher;
        private bool _required, _manualPending;

        internal UpdateSession(IUpdateState state, BackgroundUpdateService deployment,
            string localRoot, string runningVersion, Func<string> registration, Func<Task<string>> fetch,
            Func<string, string, CancellationToken, Task> download, Func<string, Task<int>> install, Action<string> warn)
        {
            _state = state;
            _deployment = deployment;
            _localRoot = localRoot;
            _runningVersion = runningVersion;
            _registration = registration;
            _fetch = fetch;
            _download = download;
            _install = install;
            _warn = warn;
        }

        internal Task<UpdateCheckResult> CheckAsync()
        {
            lock (_gate)
            {
                if (_checking != null && !_checking.IsCompleted) return _checking;
                if (!_transfer.IsCompleted)
                    return Task.FromResult(new UpdateCheckResult { BackgroundStarted = true });
                return _checking = CheckCoreAsync();
            }
        }

        internal Task Transfer { get { lock (_gate) return _transfer; } }

        internal Task StopAsync()
        {
            _shutdown.Cancel();
            return Transfer;
        }

        private async Task<UpdateCheckResult> CheckCoreAsync()
        {
            try
            {
                ServerManifest info = null;
                string failure = null;
                try
                {
                    info = JsonConvert.DeserializeObject<ServerManifest>(await _fetch().ConfigureAwait(false));
                }
                catch (Exception ex) { failure = ex.Message; }

                // Even a failed network check must not offer to install over a prepared release.
                var token = _shutdown.Token;
                var pending = await Task.Run(() => _deployment.ReadPending(
                    _localRoot, _registration, _runningVersion, token), token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (pending != null)
                {
                    bool same = info?.Version == pending.Version;
                    if (same && (!BackgroundUpdatePolicy.IsValidPackage(info.Version, info.Url, info.Sha256) ||
                        !HashVerification.Matches(info.Sha256, pending.Sha256)))
                        return Fail("The published package differs from the prepared update.");
                    if (same)
                    {
                        _required = info.IsRequired;
                        _manualPending = !(info.IsBackground is true);
                    }
                    else if (info != null && UpdatePolicy.Decide(_runningVersion, info.Version, info.IsRequired).IsRequired)
                        _required = true;
                    bool manual = pending.Manual || _required || _manualPending;
                    _state.SetUpdateResult(new UpdateAvailability(pending.Version, same ? info.Url : null,
                        same ? info.Notes : null, pending.Sha256, _required),
                        manual ? UpdateStatus.RestartRequired : UpdateStatus.BackgroundReady);
                    return new UpdateCheckResult { PendingRestart = true, NewVersion = pending.Version };
                }

                if (info == null) return Fail(failure ?? "Invalid version information.");
                var decision = UpdatePolicy.Decide(_runningVersion, info.Version, info.IsRequired);
                if (decision.Kind == UpdateDecisionKind.Invalid) return Fail(decision.Reason);
                _required = decision.IsRequired;
                _manualPending = false;
                if (decision.Kind == UpdateDecisionKind.UpToDate)
                {
                    _state.SetUpdateStatus(UpdateStatus.UpToDate);
                    return new UpdateCheckResult();
                }

                var update = new UpdateCheckResult
                {
                    IsUpdateAvailable = true, NewVersion = info.Version, DownloadUrl = info.Url,
                    ReleaseNotes = info.Notes, Sha256 = info.Sha256, IsRequired = decision.IsRequired
                };
                if (!CanInstall(update))
                {
                    if (update.IsRequired) _state.SetUpdateResult(update.Availability, UpdateStatus.Error);
                    return Fail("The update could not be verified. Check again for a corrected release.");
                }

                if (update.Availability.SamePackage(_manualOnly))
                    update.ManualPublisher = _manualPublisher;
                else if (BackgroundUpdatePolicy.ShouldStage(info.IsBackground, decision.IsRequired,
                    info.Version, info.Url, info.Sha256) &&
                    BackgroundUpdateService.ResolveManifest(_localRoot, _registration()) != null)
                {
                    lock (_gate)
                    {
                        token.ThrowIfCancellationRequested();
                        update.BackgroundStarted = true;
                        _state.SetUpdateResult(update.Availability, UpdateStatus.Installing);
                        _transfer = Task.Run(() => TransferAsync(update, false, _download));
                    }
                }
                if (!update.BackgroundStarted) _state.SetUpdateResult(update.Availability);
                return update;
            }
            catch (OperationCanceledException) when (_shutdown.IsCancellationRequested)
            {
                return new UpdateCheckResult { ErrorMessage = "Excel is closing." };
            }
            catch (Exception ex) { return Fail(ex.Message); }
        }

        private static string PackageKey(UpdateCheckResult update)
            => update.NewVersion + "/" + update.Sha256?.ToLowerInvariant();

        private bool CanInstall(UpdateCheckResult update) =>
            BackgroundUpdatePolicy.IsValidPackage(update.NewVersion, update.DownloadUrl, update.Sha256)
            && !_rejected.Contains(PackageKey(update));

        private UpdateCheckResult Fail(string message)
        {
            _warn(message);
            _state.SetUpdateError(message);
            return new UpdateCheckResult { ErrorMessage = message };
        }

        internal async Task InstallAsync(UpdateCheckResult update, Func<string, string, CancellationToken, Task> download,
            Func<string, bool> confirmPublisher = null)
        {
            // Stay on the ribbon thread for the trust decision. A manual-only release can
            // reveal a new signer on the first download. A background check already knows it.
            string publisher = update.ManualPublisher;
            while (true)
            {
                if (publisher != null && confirmPublisher?.Invoke(publisher) != true) return;

                Task<string> operation;
                lock (_gate)
                {
                    if (!_transfer.IsCompleted || (_checking != null && !_checking.IsCompleted))
                        throw new InvalidOperationException("An update is already in progress.");
                    if (!update.IsUpdateAvailable || !CanInstall(update))
                        throw new InvalidDataException("The requested update could not be verified.");
                    _state.SetUpdateResult(update.Availability, UpdateStatus.Installing);
                    operation = Task.Run(() => TransferAsync(update, true, download, publisher));
                    _transfer = operation;
                }
                publisher = await operation;
                if (publisher == null) return;
            }
        }

        private async Task<string> TransferAsync(UpdateCheckResult update, bool manual,
            Func<string, string, CancellationToken, Task> download, string approvedPublisher = null)
        {
            var token = _shutdown.Token;
            try
            {
                var result = await _deployment.StageAsync(_localRoot, _registration, _runningVersion, update.NewVersion,
                    update.Sha256, path => download(update.DownloadUrl, path, token), token,
                    manual ? _install : null, approvedPublisher).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (result.RequiresManualInstall)
                {
                    _manualOnly = update.Availability;
                    _manualPublisher = result.ManualPublisher;
                    _state.SetUpdateResult(update.Availability);
                    return result.ManualPublisher;
                }
                _state.SetUpdateResult(update.Availability,
                    manual ? UpdateStatus.RestartRequired : UpdateStatus.BackgroundReady);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested && !manual) { }
            catch (Exception ex)
            {
                _warn(ex.Message);
                // A network failure can be retried interactively. A rejected archive must
                // never be re-offered through the installer, even after a policy change.
                if (ex is CryptographicException || ex is InvalidDataException)
                    _rejected.Add(PackageKey(update));
                else if (!manual && (ex is HttpRequestException || ex is IOException))
                {
                    _manualOnly = update.Availability;
                    _manualPublisher = null;
                    _state.SetUpdateResult(update.Availability);
                    return null;
                }
                _state.SetUpdateError(ex.Message);
                if (manual) throw;
            }
            return null;
        }

        private class ServerManifest
        {
            [JsonProperty("version")] public string Version { get; set; }
            [JsonProperty("url")] public string Url { get; set; }
            [JsonProperty("notes")] public string Notes { get; set; }
            [JsonProperty("sha256")] public string Sha256 { get; set; }
            [JsonProperty("isRequired")] public bool IsRequired { get; set; }
            [JsonProperty("isBackground")] public object IsBackground { get; set; }
        }
    }
}
