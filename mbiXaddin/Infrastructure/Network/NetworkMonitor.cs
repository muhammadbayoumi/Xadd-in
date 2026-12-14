using System;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Logging;   // LogMode / RuntimeMode (developer-mode gate)
using mbiXaddin.Infrastructure.UI;

namespace mbiXaddin.Infrastructure.Network
{
    public enum ConnectivityLevel { Unknown = 0, Offline = 1, AdapterOk = 2, DnsOk = 3, HttpOk = 4 }

    public sealed class NetworkSnapshot
    {
        public ConnectivityLevel Level { get; }
        public DateTime CheckedAtUtc { get; }
        public string Details { get; }
        public bool IsOnline => Level >= ConnectivityLevel.HttpOk;

        public NetworkSnapshot(ConnectivityLevel level, DateTime checkedAt, string details)
        {
            Level = level;
            CheckedAtUtc = checkedAt;
            Details = details ?? "";
        }
        public static NetworkSnapshot Unknown => new NetworkSnapshot(ConnectivityLevel.Unknown, DateTime.MinValue, "Initializing...");
    }

    public interface INetworkMonitor : IDisposable
    {
        NetworkSnapshot Current { get; }
        event Action<NetworkSnapshot> Changed;
        event Action<NetworkSnapshot> Reconnected;
        void Start();
        void Stop();
        Task RequestProbeAsync(bool userInvoked = false);

        /// <summary>
        /// One check for a failed first-run setup (#194 item 2): the probe, quiet - no status-bar line, and its failures
        /// logged as warnings, so a long outage sends no error reports and starts no deep diagnostic. Joins a probe
        /// already running. True when a request reached a Google host while the check ran.
        /// </summary>
        Task<bool> RecheckAsync();
    }

    /// <summary>
    /// Outcome-Driven Connectivity (ODC). Connectivity state is no longer produced by a synthetic
    /// polling probe with a brittle DNS pre-check; instead it is DERIVED from the outcome of the
    /// real HTTP requests the add-in already makes, via <see cref="ConnectivityLedger"/>. This
    /// monitor only:
    ///   • translates ledger state changes into the existing snapshot / AddinState / event contract,
    ///   • listens to OS network-change events (availability AND address) to drop stale pooled
    ///     connections and revalidate immediately — the fix for "works only after a restart",
    ///   • exposes <see cref="RequestProbeAsync"/> for startup and manual/user-triggered validation.
    /// There is NO background timer: zero work while idle; recovery is event- and request-driven. The one caller that
    /// asks on a schedule is a failed first-run setup, through <see cref="RecheckAsync"/> and only while it has failed
    /// (FirstRunSetupCoordinator, #194 item 2).
    /// </summary>
    public sealed class NetworkMonitor : INetworkMonitor
    {
        private readonly ILoggerService _logger;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly IHttpClientService _http;
        private readonly ConnectivityLedger _ledger;

        private volatile NetworkSnapshot _current = NetworkSnapshot.Unknown;

        // The probe in flight, if any. A user-invoked probe JOINS it rather than queueing behind it: the
        // old code took a SemaphoreSlim with an UNBOUNDED WaitAsync(), so clicking a second button while
        // the first was probing ran two full probes back to back - up to ~24s of a button that looks
        // dead - and no CancellationToken could break either one on teardown.
        private readonly object _probeGate = new object();
        private Task _inFlightProbe;

        // The ledger's ReachableReports when the probe in flight started, under _probeGate: a setup check that joins
        // that probe counts answers from its start, not from the moment it joined (#194 item 2).
        private long _reportsAtProbeStart;

        // The OS-event debounce, as a TRAILING edge. NetworkAddressChanged fires several times for one
        // real change, and the old code handled the FIRST and discarded the rest for 3 seconds. The first
        // fire is the unsettled one - adapter up, DHCP has not assigned an address yet - so the probe ran
        // with no usable route, failed, and the ledger went Offline; the later event that would have
        // corrected it was dropped. That is the "works only after a restart" symptom the header of this
        // file says it fixed. Re-arming a timer on each event acts on the LAST one instead.
        //
        // It also retires the wall-clock arithmetic this debounce used to do: DateTime.UtcNow.Ticks is
        // immune to DST but not to an NTP step or a hand-set clock, and a backwards step made the gap
        // negative so EVERY network event was discarded until wall-clock time caught up. There is no
        // interval to measure now - the timer is the interval.
        private static readonly TimeSpan NetworkSettleDelay = TimeSpan.FromSeconds(3);

        // A burst that never stops would re-arm the timer forever and revalidation would never run, so
        // the settle has a DEADLINE as well as a quiet period: whichever comes first.
        private static readonly TimeSpan NetworkSettleDeadline = TimeSpan.FromSeconds(15);

        // Its OWN lock, not _probeGate. The definitive "no adapter" path calls CancelSettle and is
        // documented as instant; sharing the probe's gate would have made it wait behind a probe.
        private readonly object _settleGate = new object();
        private System.Threading.Timer _settleTimer;
        private DateTime _burstStartedUtc = DateTime.MinValue;

        // A connectivity probe must fail FAST — it must never inherit the shared 60s HttpClient timeout,
        // or a single cold-start stall keeps the whole add-in "Offline" for a full minute. The primary
        // (published Google Sheet) legitimately needs a little over 8s under load, so 12s trims false
        // "offline" boots; the fast PARALLEL secondary below is what actually stops a slow primary from
        // gating the whole add-in.
        private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(12);

        // Fast secondary reachability check (GitHub raw), run IN PARALLEL with the primary in
        // RequestProbeAsync. Kept short so it answers well within the boot's NetworkProbeTimeoutMs (10s).
        private static readonly TimeSpan SecondaryProbeTimeout = TimeSpan.FromSeconds(5);

        private readonly NetworkAvailabilityChangedEventHandler _availabilityHandler;
        private readonly NetworkAddressChangedEventHandler _addressHandler;

        // N1-A: cross-thread flags — OS events and probes run concurrently with Start/Stop/Dispose,
        // so these must be volatile to guarantee prompt observation of teardown.
        private volatile bool _isRunning;
        private volatile bool _isDisposed;
        private volatile bool _lastOnline;

        public event Action<NetworkSnapshot> Changed;
        public event Action<NetworkSnapshot> Reconnected;

        public NetworkSnapshot Current => _current;

        public NetworkMonitor(ILoggerService logger, IAddinState state, IStatusBarService statusBar,
            IHttpClientService http, ConnectivityLedger ledger)
        {
            _logger = logger;
            _state = state;
            _statusBar = statusBar;
            _http = http;
            _ledger = ledger;

            _availabilityHandler = (s, e) => OnOsNetworkChanged("AvailabilityChanged");
            _addressHandler = (s, e) => OnOsNetworkChanged("AddressChanged");

            _ledger.StateChanged += OnLedgerStateChanged;
        }

        public void Start()
        {
            if (_isDisposed || _isRunning) return;
            _isRunning = true;

            // Both events: availability covers adapter up/down; address covers IP/DHCP/VPN changes
            // (the case that silently breaks a long-lived HttpClient and previously needed a restart).
            NetworkChange.NetworkAvailabilityChanged += _availabilityHandler;
            NetworkChange.NetworkAddressChanged += _addressHandler;

            _logger?.LogDebug("Network monitor started (outcome-driven, no polling).");

            // One-shot startup self-test (diagnostic builds only): pinpoints WHERE IPv6 breaks (TCP vs
            // TLS, per host) so we can decide on evidence whether forcing IPv4 is still needed. No polling,
            // no behavior change; fire-and-forget so it never delays startup.
            if (LogMode.Current == RuntimeMode.Developer)
                _ = _http.RunStartupConnectivitySelfTestAsync();
        }

        public void Stop()
        {
            _isRunning = false;
            NetworkChange.NetworkAvailabilityChanged -= _availabilityHandler;
            NetworkChange.NetworkAddressChanged -= _addressHandler;
        }

        // ─────────────────────────────────────────────────────────────
        // OS network change → drop stale connections + revalidate
        // ─────────────────────────────────────────────────────────────
        private void OnOsNetworkChanged(string reason)
        {
            if (!_isRunning || _isDisposed) return;

            // No active adapter (cable unplugged / Wi-Fi off) is a DEFINITIVE offline signal from the
            // OS — reflect it INSTANTLY instead of waiting for HTTP requests to fail. This restores
            // the near-instant disconnect detection the synthetic probe used to provide, and it is
            // free (a local OS state read, only on an event that already fires — no polling).
            // NOT debounced, deliberately: there is nothing to settle. "No adapter" is already the final
            // answer, and delaying it would only leave the add-in claiming to be online while it is not.
            if (!NetworkInterface.GetIsNetworkAvailable())
            {
                _logger?.LogDebug($"Network change ({reason}) — no active adapter; going offline.");
                CancelSettle();
                _ledger.ReportNetworkDown();
                return;
            }

            // Adapter is up, but a burst of these events is one real change in progress — and the EARLY
            // ones are the unsettled ones. Wait for the burst to stop, then act once. See the note on
            // NetworkSettleDelay for what handling the first event instead used to cost.
            _logger?.LogDebug($"Network change ({reason}) — adapter up; waiting for the network to settle.");
            ArmSettle();
        }

        /// <summary>Re-arms the settle timer, so a burst of OS events produces exactly one revalidation.</summary>
        private void ArmSettle()
        {
            if (_isDisposed) return;

            lock (_settleGate)
            {
                if (_isDisposed) return;

                // First event of a burst starts the deadline clock.
                if (_burstStartedUtc == DateTime.MinValue) _burstStartedUtc = DateTime.UtcNow;

                // Re-arming extends the quiet period, but never past the deadline: a machine producing a
                // continuous stream of address changes (a flapping VPN, a docking station) would
                // otherwise starve revalidation completely. A wall clock is fine HERE because this is a
                // ceiling on a wait, not a measurement a decision turns on: a clock step makes the
                // revalidation early or late by that step, never skipped.
                TimeSpan remaining = NetworkSettleDeadline - (DateTime.UtcNow - _burstStartedUtc);
                TimeSpan due = remaining < NetworkSettleDelay ? remaining : NetworkSettleDelay;
                if (due < TimeSpan.Zero) due = TimeSpan.Zero;

                if (_settleTimer == null)
                    _settleTimer = new System.Threading.Timer(
                        _ => OnNetworkSettled(), null, due, Timeout.InfiniteTimeSpan);
                else
                    try { _settleTimer.Change(due, Timeout.InfiniteTimeSpan); }
                    catch (ObjectDisposedException) { /* tearing down */ }
            }
        }

        /// <summary>Stops a pending revalidation — the OS gave a definitive answer that supersedes it.</summary>
        private void CancelSettle()
        {
            lock (_settleGate)
            {
                _burstStartedUtc = DateTime.MinValue;
                try { _settleTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan); }
                catch (ObjectDisposedException) { /* tearing down */ }
            }
        }

        /// <summary>The burst has stopped: drop now-dead pooled connections and revalidate, once.</summary>
        private void OnNetworkSettled()
        {
            if (!_isRunning || _isDisposed) return;

            lock (_settleGate) { _burstStartedUtc = DateTime.MinValue; }   // this burst is answered

            // The adapter may have gone away again while we waited.
            if (!NetworkInterface.GetIsNetworkAvailable())
            {
                _logger?.LogDebug("Network settled with no adapter; going offline.");
                _ledger.ReportNetworkDown();
                return;
            }

            _logger?.LogDebug("Network settled — dropping stale connections and revalidating.");

            // Force fresh DNS + TCP on the next request instead of reusing a now-dead pooled connection.
            try { _http.DropPooledConnections(); }
            catch (Exception ex) { _logger?.LogWarning($"DropPooledConnections failed: {ex.Message}"); }

            _ = RequestProbeAsync();
        }

        // ─────────────────────────────────────────────────────────────
        // Ledger state → snapshot + AddinState + events
        // ─────────────────────────────────────────────────────────────
        private void OnLedgerStateChanged(Reachability reachability)
        {
            NetworkSnapshot next;
            switch (reachability)
            {
                case Reachability.Online:
                    next = new NetworkSnapshot(ConnectivityLevel.HttpOk, DateTime.UtcNow, "Online");
                    break;
                case Reachability.Offline:
                    next = new NetworkSnapshot(ConnectivityLevel.Offline, DateTime.UtcNow, "No connectivity to server.");
                    break;
                default:
                    return; // Unknown is the optimistic initial state — nothing to broadcast.
            }

            var prev = _current;
            _current = next;

            // DEBUG trail: pinpoints exactly WHEN connectivity flips and recovers, to correlate an
            // Offline blip with the HttpClientService transport-failure that triggered it. The extra
            // context answers "how long was it stuck / when did it last work" straight from the line:
            //   • Offline → the last confirmed reach and how long ago (or "never since start");
            //   • Online  → if recovering from Offline, how long the outage lasted.
            string context;
            if (next.Level == ConnectivityLevel.Offline)
            {
                DateTime lastReach = _ledger.LastReachableUtc;
                context = lastReach == DateTime.MinValue
                    ? "last reachable: never since start"
                    : $"last reachable {lastReach.ToLocalTime():HH:mm:ss} ({(DateTime.UtcNow - lastReach).TotalSeconds:F0}s ago)";
            }
            else if (prev.Level == ConnectivityLevel.Offline && prev.CheckedAtUtc != DateTime.MinValue)
            {
                context = $"recovered after {(DateTime.UtcNow - prev.CheckedAtUtc).TotalSeconds:F0}s offline";
            }
            else
            {
                context = "initial online";
            }
            _logger?.LogDebug($"Connectivity state changed: {prev.Level} → {next.Level} ({next.Details}). {context}");

            SyncState(next);

            // Safe event dispatch — shields the monitor from a crashing subscriber (e.g. the Ribbon).
            if (prev.Level != next.Level) SafeInvoke(Changed, next, "Changed");

            bool online = next.IsOnline;
            if (online && !_lastOnline) SafeInvoke(Reconnected, next, "Reconnected");
            _lastOnline = online;
        }

        // ─────────────────────────────────────────────────────────────
        // Validation probe — a real request whose OUTCOME drives the ledger
        // ─────────────────────────────────────────────────────────────
        public Task RequestProbeAsync(bool userInvoked = false) => StartProbe(userInvoked, recheck: false, out _);

        public async Task<bool> RecheckAsync()
        {
            // Counted, not timed: any request that reaches Google during the probe this check waits for is the answer -
            // the probe's own requests or another caller's - counted from that probe's start, also when the check joins it.
            Task probe = StartProbe(userInvoked: false, recheck: true, out long before);
            await probe.ConfigureAwait(false);
            return _ledger.ReachableReports > before;
        }

        private Task StartProbe(bool userInvoked, bool recheck, out long reportsAtStart)
        {
            reportsAtStart = _ledger.ReachableReports;
            if (!_isRunning || _isDisposed) return Task.FromResult(0);

            TaskCompletionSource<bool> reservation;

            lock (_probeGate)
            {
                bool busy = _inFlightProbe != null && !_inFlightProbe.IsCompleted;

                // A user-invoked probe JOINS the one already running. It used to take the semaphore with
                // an unbounded wait, so a second click queued a SECOND full probe behind the first.
                // A setup check joins too: it needs that probe's answer (#194 item 2).
                // A background request still simply steps aside, as before.
                if (busy)
                {
                    reportsAtStart = _reportsAtProbeStart;
                    return userInvoked || recheck ? _inFlightProbe : Task.FromResult(0);
                }

                // RESERVE the slot with a placeholder, and start the work OUTSIDE this lock.
                //
                // A first draft assigned RunProbeAsync(...) right here. An async method runs its body
                // SYNCHRONOUSLY up to its first real await, so that prefix executed under _probeGate:
                // _statusBar.BeginScope (which takes StatusBarService's own lock), GetIsNetworkAvailable,
                // and both GetAsync prefixes — which include a synchronous system-proxy resolution that
                // HttpClientService's own comment describes as able to hang on WPAD. A ribbon click
                // arrives on the UI thread, so the UI thread could sit in Monitor.Enter behind a
                // thread-pool thread doing all of that, with no message pump: Excel "Not responding".
                // IconCommand and UpdateCommand both carry comments asserting nothing blocks the UI
                // thread here, and that reasoning has to stay true.
                //
                // The gate now only ever guards field reads and writes.
                reservation = new TaskCompletionSource<bool>();
                _inFlightProbe = reservation.Task;
                _reportsAtProbeStart = reportsAtStart;
            }

            // Off the caller's thread entirely, so no caller runs the probe's synchronous prefix.
            Task.Run(async () =>
            {
                try
                {
                    await RunProbeAsync(userInvoked, quiet: recheck).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    // RunProbeAsync has its own catch; this is the backstop for anything thrown outside
                    // it, which would otherwise be an unobserved fault on a task nobody inspects.
                    _logger?.LogWarning($"Connectivity probe faulted: {ex.Message}");
                }
                finally
                {
                    reservation.TrySetResult(true);
                }
            });

            return reservation.Task;
        }

        private async Task RunProbeAsync(bool userInvoked, bool quiet)
        {
            IStatusScope scope = null;
            try
            {
                if (!quiet && (userInvoked || (_state.Snapshot != null && _state.Snapshot.Origin == AddinOrigin.UserAction)))
                    scope = _statusBar.BeginScope("Connectivity");

                // Fast path: if the OS says there is no adapter, go offline instantly and skip a
                // doomed HTTP attempt (also speeds up an offline startup — no wasted request).
                if (!NetworkInterface.GetIsNetworkAvailable())
                {
                    scope?.Update("Network", "No connection.");
                    _ledger.ReportNetworkDown();
                    return;
                }

                scope?.Update("Network", "Validating connection...");

                // Probe the primary data backend (docs.google.com definitions sheet) AND a fast, reliable
                // secondary (GitHub raw version manifest) IN PARALLEL — "online if EITHER answers".
                // Rationale (from the logs): docs.google.com (the published sheet) is the slowest/flakiest
                // endpoint, yet it ALONE gated the whole add-in's online/offline decision — so one slow
                // Google response flipped everything offline and needlessly blocked the healthy
                // license/update/icon lanes. Both requests feed the ConnectivityLedger (the single source
                // of truth); the FIRST success flips it Online, so GitHub's ~200ms answer keeps us online
                // well within the boot's NetworkProbeTimeoutMs even while the primary is still stalling —
                // the data lane then falls back to cache on its own.
                // PARALLEL, not sequential: a sequential secondary would only start AFTER the primary's
                // timeout (past the boot window), so it could never rescue the boot decision.
                var primaryTask = _http.GetAsync(
                    Endpoints.SysDefinitionsUri.ToString(), scope: null, bypassCache: true, timeout: ProbeTimeout, quiet: quiet);
                var secondaryTask = _http.GetAsync(
                    Endpoints.VersionCheckUri.ToString(), scope: null, bypassCache: true, timeout: SecondaryProbeTimeout, quiet: quiet);
                // BOTH, and deliberately — do not "return on the first success" here.
                //
                // A first draft of this file did, reasoning from the comment above that GitHub's ~200ms
                // answer could keep the add-in online while the primary stalled. That is false, and the
                // reason is one layer down: HttpClientService.ReportsConnectivity gates EVERY ledger
                // write behind `Host.EndsWith("google.com")`, because a GitHub version-check "routinely
                // fails independently of the backend" and must not be allowed to flip the verdict. So
                // the secondary writes NOTHING to the ledger — not reachable, not failed.
                //
                // The ledger is the only writer of _state.Connectivity, and Connectivity starts Unknown
                // with IsOnline == (Connectivity == Online). Returning on the secondary would therefore
                // hand every caller `online: true` while IsOnline was still FALSE, and all seven of them
                // read IsOnline on the very next line. Boot Stage 2 would skip stages 3-4 entirely —
                // no licence, no data, no updates, no icons, no assets — and a ribbon click would
                // print "Connection established." and then show the offline dialog.
                //
                // Awaiting both is what guarantees the decisive probe has reported before we answer.
                // Whether a fast non-critical endpoint SHOULD be able to declare the add-in online is a
                // policy question about ReportsConnectivity, not something to decide here.
                //
                // WhenAll rethrows if either probe faults, so the faults are observed first and the
                // verdict is computed from the tasks' own results rather than from WhenAll completing.
                await WhenAllObservedAsync(primaryTask, secondaryTask).ConfigureAwait(false);

                bool online = Succeeded(primaryTask) || Succeeded(secondaryTask);

                if (scope != null)
                    scope.Update("Network", online ? "Connection established." : "No connection.");
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"Connectivity probe error: {ex.Message}");
            }
            finally
            {
                scope?.Dispose();
            }
        }

        /// <summary>
        /// Awaits every probe and swallows nothing: each fault is observed, so none can resurface from a
        /// finalizer as an UnobservedTaskException, and the caller still gets to read each task's own
        /// outcome afterwards. Replaces a bare Task.WhenAll, which rethrows the FIRST fault and so skipped
        /// the verdict and the status-bar line below it when either probe threw.
        /// </summary>
        private static async Task WhenAllObservedAsync(params Task<ApiResponse>[] probes)
        {
            foreach (Task<ApiResponse> probe in probes)
            {
                try { await probe.ConfigureAwait(false); }
                catch { /* observed here; the verdict is read from the task below */ }
            }
        }

        /// <summary>True only for a probe that ran to completion with a successful response.</summary>
        private static bool Succeeded(Task<ApiResponse> probe)
            => probe.Status == TaskStatus.RanToCompletion
               && probe.Result != null
               && probe.Result.Success;

        private void SyncState(NetworkSnapshot snap)
        {
            if (_state == null) return;

            // ODC produces only HttpOk (online) or Offline; the legacy DnsOk middle tier is gone.
            ConnectivityStatus status = snap.Level >= ConnectivityLevel.HttpOk
                ? ConnectivityStatus.Online
                : ConnectivityStatus.Offline;

            _state.SetConnectivity(status, status == ConnectivityStatus.Online ? null : snap.Details);
            _state.SetExtra("Net.Level", snap.Level.ToString());
            _state.SetExtra("Net.LastCheck", snap.CheckedAtUtc.ToLocalTime().ToString("HH:mm:ss"));
        }

        // Helper that shields background tasks from exceptions thrown by event subscribers.
        private void SafeInvoke(Action<NetworkSnapshot> action, NetworkSnapshot snap, string eventName)
        {
            if (action == null) return;
            foreach (var handler in action.GetInvocationList())
            {
                try
                {
                    ((Action<NetworkSnapshot>)handler)(snap);
                }
                catch (Exception ex)
                {
                    _logger?.LogError($"Error in {eventName} event subscriber: {handler.Method.Name}", ex);
                }
            }
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;

            try { _ledger.StateChanged -= OnLedgerStateChanged; }
            catch { /* intentional: unsubscribing during teardown is best-effort */ }

            Stop();

            System.Threading.Timer settle;
            lock (_settleGate)
            {
                settle = _settleTimer;
                _settleTimer = null;
            }
            try { settle?.Dispose(); } catch { /* teardown — unreachable either way */ }
        }
    }
}
