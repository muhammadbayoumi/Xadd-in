using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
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
    }

    public sealed class NetworkMonitor : INetworkMonitor
    {
        private readonly ILoggerService _logger;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly IHttpClientService _http;

        private volatile NetworkSnapshot _current = NetworkSnapshot.Unknown;
        private Timer _timer;
        private readonly SemaphoreSlim _probeLock = new SemaphoreSlim(1, 1);
        private readonly NetworkAvailabilityChangedEventHandler _networkHandler;

        private int _tickCounter = 0;
        private int _failureCount = 0;
        private long _lastNetworkEventTick = 0;

        // N1-A: cross-thread flags — the timer callback (thread-pool) and the network-availability
        // event run concurrently with Start/Stop/Dispose, so these must be volatile (Conventions
        // Rule 10) to guarantee the background work observes Stop/Dispose promptly.
        private volatile bool _isRunning;
        private volatile bool _isDisposed;

        public event Action<NetworkSnapshot> Changed;
        public event Action<NetworkSnapshot> Reconnected;

        public NetworkSnapshot Current => _current;

        public NetworkMonitor(ILoggerService logger, IAddinState state, IStatusBarService statusBar, IHttpClientService http)
        {
            _logger = logger;
            _state = state;
            _statusBar = statusBar;
            _http = http;

            _networkHandler = new NetworkAvailabilityChangedEventHandler((s, e) =>
            {
                long now = DateTime.UtcNow.Ticks;
                long last = Interlocked.Read(ref _lastNetworkEventTick);

                if (now - last < TimeSpan.FromSeconds(3).Ticks) return;

                Interlocked.Exchange(ref _lastNetworkEventTick, now);
                _ = RequestProbeAsync();
            });
        }

        public void Start()
        {
            if (_isDisposed || _isRunning) return;
            _isRunning = true;

            NetworkChange.NetworkAvailabilityChanged += _networkHandler;
            _timer = new Timer(TimerTick, null, 1000, Timeout.Infinite);
            _logger?.LogDebug("Network monitor engine started.");
        }

        private void TimerTick(object state)
        {
            if (_current.IsOnline)
            {
                _timer?.Change(Timeout.Infinite, Timeout.Infinite);
                return;
            }

            _ = RequestProbeAsync().ContinueWith(t =>
            {
                if (!_isRunning || _isDisposed) return;
                try
                {
                    if (_current.IsOnline)
                    {
                        Interlocked.Exchange(ref _failureCount, 0);
                        _timer?.Change(Timeout.Infinite, Timeout.Infinite);
                        _logger?.LogDebug("Network: Online — Timer paused. Waiting for adapter event or service call.");
                        return;
                    }

                    int currentFailures = Interlocked.Increment(ref _failureCount);

                    if (currentFailures < 3)
                    {
                        _logger?.LogDebug($"Network probe failed ({currentFailures}/3). Retrying soon...");
                        _timer?.Change(5000, Timeout.Infinite);
                        return;
                    }

                    int nextDelay = (int)Math.Min(600000, 30000 * Math.Pow(2, Math.Min(currentFailures - 3, 5)));
                    _logger?.LogDebug($"Circuit Breaker: Network offline after 3 attempts. Next probe in {nextDelay / 1000}s");
                    _timer?.Change(nextDelay, Timeout.Infinite);
                }
                catch (ObjectDisposedException) { /* intentional: the timer can be disposed mid-probe during shutdown */ }
            }, TaskScheduler.Default);
        }

        public async Task RequestProbeAsync(bool userInvoked = false)
        {
            if (!_isRunning || _isDisposed) return;

            Interlocked.Exchange(ref _lastNetworkEventTick, DateTime.UtcNow.Ticks);

            if (userInvoked) await _probeLock.WaitAsync().ConfigureAwait(false);
            else if (!await _probeLock.WaitAsync(0).ConfigureAwait(false)) return;

            IStatusScope scope = null;
            try
            {
                if (userInvoked || (_state.Snapshot != null && _state.Snapshot.Origin == AddinOrigin.UserAction))
                    scope = _statusBar.BeginScope("Connectivity");

                var prev = _current;
                _tickCounter++;

                bool forceHttp = userInvoked
                    || _tickCounter % 4 == 0
                    || !prev.IsOnline
                    || prev.Level == ConnectivityLevel.Unknown;

                if (scope != null) scope.Update("Network", "Validating infrastructure...");

                var next = await PerformProbeInternalAsync(forceHttp, scope).ConfigureAwait(false);

                _current = next;
                SyncState(next);

                // Safe event dispatch — shields the monitor from a crashing Ribbon or other subscriber.
                if (prev.Level != next.Level) SafeInvoke(Changed, next, "Changed");
                if (!prev.IsOnline && next.IsOnline) SafeInvoke(Reconnected, next, "Reconnected");

                if (next.IsOnline && scope != null) scope.Update("Network", "Connection established.");
            }
            finally
            {
                if (scope != null) scope.Dispose();
                _probeLock.Release();
            }
        }

        private async Task<NetworkSnapshot> PerformProbeInternalAsync(bool checkHttp, IStatusScope scope)
        {
            scope?.Update("Network", "Detecting active adapters...");
            if (!NetworkInterface.GetIsNetworkAvailable())
                return new NetworkSnapshot(ConnectivityLevel.Offline, DateTime.UtcNow, "No active adapter.");

            scope?.Update("Network", "Resolving secure endpoints...");
            // N4-A: check the DNS result directly instead of throwing to reach a catch, and log
            // the real failure cause for diagnostics.
            try
            {
                string host = Endpoints.LicenseApiUri.Host;
                var addresses = await Dns.GetHostAddressesAsync(host).ConfigureAwait(false);
                if (addresses == null || addresses.Length == 0)
                    return new NetworkSnapshot(ConnectivityLevel.AdapterOk, DateTime.UtcNow, "DNS returned no addresses.");
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"DNS resolution failed: {ex.Message}");
                return new NetworkSnapshot(ConnectivityLevel.AdapterOk, DateTime.UtcNow, "DNS resolution failed.");
            }

            if (!checkHttp) return new NetworkSnapshot(ConnectivityLevel.DnsOk, DateTime.UtcNow, "DNS OK.");

            scope?.Update("Network", "Establishing gateway handshake...");
            try
            {
                // Use the unified IHttpClientService instead of a private HttpClient.
                // Benefits: TLS 1.2, proxy config, compression, retry.
                // NOTE: the timeout is now 60s (HttpClientService) instead of 10s — acceptable
                // because version.json is tiny and the response is usually < 2 seconds.
                var resp = await _http.GetAsync(
                    Endpoints.VersionCheckUri.ToString(),
                    scope: null,
                    bypassCache: true).ConfigureAwait(false);

                if (resp.Success)
                    return new NetworkSnapshot(ConnectivityLevel.HttpOk, DateTime.UtcNow, "Online");

                return new NetworkSnapshot(ConnectivityLevel.DnsOk, DateTime.UtcNow,
                    $"Server unavailable: {resp.StatusCode}");
            }
            catch (TaskCanceledException)
            {
                return new NetworkSnapshot(ConnectivityLevel.DnsOk, DateTime.UtcNow, "Server timeout.");
            }
            catch (Exception ex)
            {
                return new NetworkSnapshot(ConnectivityLevel.DnsOk, DateTime.UtcNow, $"Unreachable: {ex.Message}");
            }
        }

        private void SyncState(NetworkSnapshot snap)
        {
            if (_state == null) return;

            ConnectivityStatus status;
            if (snap.Level >= ConnectivityLevel.HttpOk)
                status = ConnectivityStatus.Online;
            else if (snap.Level <= ConnectivityLevel.AdapterOk)
                status = ConnectivityStatus.Offline;
            else
                return;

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

        public void Stop()
        {
            _isRunning = false;
            _timer?.Change(Timeout.Infinite, Timeout.Infinite);
            NetworkChange.NetworkAvailabilityChanged -= _networkHandler;
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            Stop();
            _timer?.Dispose();
            _probeLock?.Dispose();
        }
    }
}