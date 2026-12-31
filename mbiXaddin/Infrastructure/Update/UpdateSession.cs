using mbiXaddin.Core;
using mbiXaddin.Core.Updates;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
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
        internal BackgroundStageResult ManualStage { get; set; }
        internal string ManualPublisher => ManualStage?.ManualPublisher;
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
        private UpdateAvailability _unverifiedPublication;
        private UpdateAvailability _manualOnly;
        private BackgroundStageResult _manualStage;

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

        internal Task<UpdateCheckResult> CheckAsync() => StartCheck(offlineOnly: false);
        internal Task<UpdateCheckResult> CheckOfflineAsync() => StartCheck(offlineOnly: true);

        private Task<UpdateCheckResult> StartCheck(bool offlineOnly)
        {
            lock (_gate)
            {
                if (_checking != null && !_checking.IsCompleted) return _checking;
                if (!_transfer.IsCompleted)
                    return Task.FromResult(new UpdateCheckResult { BackgroundStarted = true });
                return _checking = CheckCoreAsync(offlineOnly);
            }
        }

        internal Task Transfer { get { lock (_gate) return _transfer; } }

        internal Task StopAsync()
        {
            _shutdown.Cancel();
            return Transfer;
        }

        private async Task<UpdateCheckResult> CheckCoreAsync(bool offlineOnly)
        {
            UpdateAvailability mandatory = null;
            try
            {
                ServerManifest info = null;
                string failure = null;
                try
                {
                    if (!offlineOnly)
                        info = JsonConvert.DeserializeObject<ServerManifest>(await _fetch().ConfigureAwait(false));
                }
                catch (Exception ex) { failure = ex.Message; }

                // Classify the feed before acquiring the deployment lock. A second process
                // may be holding it through a download or a Windows trust prompt.
                var decision = UpdatePolicy.Decide(_runningVersion, info?.Version, info?.IsRequired == true);
                var publication = decision.Kind == UpdateDecisionKind.Invalid ? null
                    : new UpdateAvailability(info.Version, info.Url, info.Notes, info.Sha256, info.IsRequired);
                var published = decision.Kind == UpdateDecisionKind.UpdateAvailable ? publication : null;
                if (decision.IsRequired) mandatory = published;

                // If the last check could not acquire the lock or persist a conflict,
                // the older receipt cannot establish readiness on a later offline retry.
                if (_unverifiedPublication != null && decision.Kind == UpdateDecisionKind.Invalid)
                    return Fail(failure ?? "Reconnect to verify the prepared update.",
                        _unverifiedPublication.IsRequired ? _unverifiedPublication : null);
                if (published != null) _unverifiedPublication = published;
                var token = _shutdown.Token;
                bool manualPolicy = !(info?.IsBackground is true);
                UpdateAvailability offline = null;
                bool withdrawn = false;
                string recoveryError = null;
                var pending = await Task.Run(() =>
                {
                    if (decision.Kind == UpdateDecisionKind.Invalid)
                    {
                        offline = BackgroundUpdateService.OfflinePolicy(_localRoot, out manualPolicy);
                        if (offline != null)
                        {
                            var cached = UpdatePolicy.Decide(_runningVersion, offline.Version, offline.IsRequired);
                            withdrawn = cached.Kind == UpdateDecisionKind.UpToDate;
                            if (withdrawn)
                            {
                                recoveryError = _deployment.Reconcile(_localRoot, _registration, _runningVersion, offline, token, _warn);
                                return null;
                            }
                            if (cached.IsRequired) mandatory = offline;
                        }
                    }
                    else
                    {
                        BackgroundUpdateService.RecordPublication(_localRoot, publication, manualPolicy);
                        _unverifiedPublication = null;
                        // A rollback to the running release withdraws the offer. A pending
                        // receipt or busy installer cannot reinstate it, even on a later boot.
                        if (decision.Kind == UpdateDecisionKind.UpToDate)
                        {
                            recoveryError = _deployment.Reconcile(_localRoot, _registration, _runningVersion, publication, token, _warn);
                            return null;
                        }
                    }
                    return _deployment.ReadPending(_localRoot, _registration, _runningVersion, published, token);
                }, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                _unverifiedPublication = null;
                if (recoveryError != null)
                {
                    _state.SetUpdateStatus(UpdateStatus.RequirementWithdrawn);
                    return Fail(recoveryError);
                }
                if (withdrawn || (pending == null && offline?.IsRequired == false && HashVerification.IsValid(offline.Sha256)))
                {
                    // A peer completed the check. A failed live request alone never
                    // clears the ribbon latch or supplies a package for installation.
                    _state.SetUpdateStatus(UpdateStatus.RequirementWithdrawn);
                    return new UpdateCheckResult
                    {
                        ErrorMessage = offlineOnly ? null : failure ?? "Reconnect to check for updates."
                    };
                }
                if (pending != null)
                {
                    bool same = published?.Version == pending.Version;
                    bool required = pending.Required || mandatory != null;
                    var prepared = new UpdateAvailability(pending.Version, same ? info.Url : null,
                        same ? info.Notes : null, pending.Sha256, required);
                    // Never clear a conflict on the strength of cached metadata. In particular
                    // the source may have disappeared while the server changed the digest.
                    if (offline?.Version == pending.Version && !HashVerification.Matches(offline.Sha256, pending.Sha256))
                        return Fail("Reconnect to verify the prepared update.", required ? prepared : null);
                    if (!pending.Conflict)
                    {
                        bool manual = pending.Manual || required || (manualPolicy && (same || offline?.Version == pending.Version));
                        _state.SetUpdateResult(prepared, manual ? UpdateStatus.RestartRequired : UpdateStatus.BackgroundReady);
                        return new UpdateCheckResult { PendingRestart = true, NewVersion = pending.Version, IsRequired = required };
                    }
                    if (published == null || !pending.CanRecoverWith(published.Version))
                        return Fail("The published package differs from the prepared update.",
                            mandatory ?? (pending.Required ? prepared : null));
                }

                if (offlineOnly)
                    return mandatory == null ? new UpdateCheckResult() : Fail("Reconnect to check the required update.", mandatory);
                if (info == null) return Fail(failure ?? "Invalid version information.", mandatory);
                if (decision.Kind == UpdateDecisionKind.Invalid) return Fail(decision.Reason, mandatory);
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
                    return Fail("The update could not be verified. Check again for a corrected release.", mandatory);

                if (update.Availability.SamePackage(_manualOnly))
                    update.ManualStage = _manualStage;
                else if (BackgroundUpdatePolicy.ShouldStage(info.IsBackground, decision.IsRequired,
                    info.Version, info.Url, info.Sha256))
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
            catch (Exception ex) { return Fail(ex.Message, mandatory); }
        }

        private static string PackageKey(UpdateCheckResult update)
            => update.NewVersion + "/" + update.Sha256?.ToLowerInvariant();

        private bool CanInstall(UpdateCheckResult update) =>
            BackgroundUpdatePolicy.IsValidPackage(update.NewVersion, update.DownloadUrl, update.Sha256)
            && !_rejected.Contains(PackageKey(update))
            && !BackgroundUpdateService.IsRejected(_localRoot, update.NewVersion, update.Sha256);

        private UpdateCheckResult Fail(string message, UpdateAvailability mandatory = null)
        {
            _warn(message);
            if (mandatory != null) _state.SetUpdateResult(mandatory, UpdateStatus.Error);
            _state.SetUpdateError(message);
            return new UpdateCheckResult { ErrorMessage = message, IsRequired = mandatory != null };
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
                    operation = Task.Run(() => TransferAsync(update, true, download, publisher, confirmPublisher != null));
                    _transfer = operation;
                }
                publisher = await operation;
                if (publisher == null) return;
            }
        }

        private async Task<string> TransferAsync(UpdateCheckResult update, bool manual,
            Func<string, string, CancellationToken, Task> download, string approvedPublisher = null, bool canConfirm = true)
        {
            var token = _shutdown.Token;
            try
            {
                var result = await _deployment.StageAsync(_localRoot, _registration, _runningVersion, update.NewVersion,
                    update.Sha256, path => download(update.DownloadUrl, path, token), token,
                    manual ? _install : null, approvedPublisher, required: update.IsRequired, canConfirm: canConfirm,
                    rejectPackage: () => _rejected.Add(PackageKey(update))).ConfigureAwait(false);
                if (token.IsCancellationRequested && !result.RequiresManualInstall) return null;
                token.ThrowIfCancellationRequested();
                if (result.RequiresManualInstall)
                {
                    _manualOnly = update.Availability;
                    _manualStage = update.ManualStage = result;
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
                if (ex is BackgroundUpdateService.PublicationChangedException changed)
                {
                    var current = UpdatePolicy.Decide(_runningVersion, changed.Current.Version, changed.Current.IsRequired);
                    if (current.Kind == UpdateDecisionKind.UpToDate)
                    {
                        _state.SetUpdateStatus(UpdateStatus.UpToDate);
                        return null;
                    }
                    if (current.Kind == UpdateDecisionKind.UpdateAvailable)
                        _state.SetUpdateResult(changed.Current, UpdateStatus.Error);
                }
                // A busy deployment or changed registration is not permission to install.
                if (!manual && ex is HttpRequestException)
                {
                    _manualOnly = update.Availability;
                    _manualStage = null;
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
