using System;
using System.Net;
using System.Net.Http;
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
        private readonly HttpClient _httpClient;

        private NetworkSnapshot _current = NetworkSnapshot.Unknown;
        private Timer _timer;
        private readonly SemaphoreSlim _probeLock = new SemaphoreSlim(1, 1);
        private readonly NetworkAvailabilityChangedEventHandler _networkHandler;

        private int _tickCounter = 0;

        // 1. إضافة متغير لتتبع عدد مرات الفشل المتتالية
        private int _failureCount = 0;

        private bool _isRunning;
        private bool _isDisposed;

        public event Action<NetworkSnapshot> Changed;
        public event Action<NetworkSnapshot> Reconnected;

        public NetworkSnapshot Current => _current;

        public NetworkMonitor(ILoggerService logger, IAddinState state, IStatusBarService statusBar)
        {
            _logger = logger;
            _state = state;
            _statusBar = statusBar;

            _networkHandler = new NetworkAvailabilityChangedEventHandler((s, e) =>
            {
                _ = RequestProbeAsync();
            });

            _httpClient = new HttpClient(new HttpClientHandler
            {
                UseProxy = true,
                UseDefaultCredentials = true
            })
            { Timeout = TimeSpan.FromSeconds(5) };
        }

        public void Start()
        {
            if (_isDisposed || _isRunning) return;
            _isRunning = true;

            NetworkChange.NetworkAvailabilityChanged += _networkHandler;
            _timer = new Timer(TimerTick, null, 1000, Timeout.Infinite);
            _logger?.LogDebug("Network monitor engine started.");
        }

        // 2. تعديل منطق المؤقت لتطبيق Exponential Backoff
        private void TimerTick(object state)
        {
            _ = RequestProbeAsync().ContinueWith(t => {
                if (_isRunning && !_isDisposed)
                {
                    int nextDelay;

                    if (_current.IsOnline)
                    {
                        // إذا كان متصلاً، نعيد عداد الفشل للصفر ونفحص كل 30 ثانية
                        _failureCount = 0;
                        nextDelay = 30000;
                    }
                    else
                    {
                        // إذا كان غير متصل، نزيد عداد الفشل ونضاعف وقت الانتظار
                        _failureCount++;

                        // المعادلة: 30 * 2^failures (بحد أقصى 10 دقائق = 600000 مللي ثانية)
                        // النتائج ستكون: 30s, 60s, 120s, 240s...
                        nextDelay = (int)Math.Min(600000, 30000 * Math.Pow(2, Math.Min(_failureCount, 5)));

                        _logger?.LogDebug($"Circuit Breaker: Network offline. Next probe in {nextDelay / 1000}s");
                    }

                    _timer?.Change(nextDelay, Timeout.Infinite);
                }
            });
        }

        public async Task RequestProbeAsync(bool userInvoked = false)
        {
            if (!_isRunning || _isDisposed) return;

            if (userInvoked) await _probeLock.WaitAsync().ConfigureAwait(false);
            else if (!await _probeLock.WaitAsync(0).ConfigureAwait(false)) return;

            IStatusScope scope = null;
            try
            {
                if (userInvoked || (_state.Snapshot != null && _state.Snapshot.Origin == AddinOrigin.UserAction))
                    scope = _statusBar.BeginScope("Connectivity");

                var prev = _current;
                _tickCounter++;

                bool forceHttp = userInvoked || _tickCounter % 4 == 0 || !prev.IsOnline;

                if (scope != null) scope.Update("Network", "Validating infrastructure...");

                var next = await PerformProbeInternalAsync(forceHttp, scope).ConfigureAwait(false);

                _current = next;
                SyncState(next);

                if (prev.Level != next.Level) Changed?.Invoke(next);
                if (!prev.IsOnline && next.IsOnline) Reconnected?.Invoke(next);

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
            // 1. Adapter Check
            scope?.Update("Network", "Detecting active adapters...");
            if (!NetworkInterface.GetIsNetworkAvailable())
                return new NetworkSnapshot(ConnectivityLevel.Offline, DateTime.UtcNow, "No active adapter.");

            // 2. DNS Check
            scope?.Update("Network", "Resolving secure endpoints...");
            try
            {
                string host = Endpoints.LicenseApiUri.Host;
                var addresses = await Dns.GetHostAddressesAsync(host).ConfigureAwait(false);
                if (addresses == null || addresses.Length == 0) throw new Exception();
            }
            catch
            {
                return new NetworkSnapshot(ConnectivityLevel.AdapterOk, DateTime.UtcNow, "DNS resolution failed.");
            }

            if (!checkHttp) return new NetworkSnapshot(ConnectivityLevel.DnsOk, DateTime.UtcNow, "DNS OK.");

            // 3. HTTP Check (Gateway Handshake)
            scope?.Update("Network", "Establishing gateway handshake...");
            try
            {
                using (var resp = await _httpClient.GetAsync(Endpoints.VersionCheckUri, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    if (resp.IsSuccessStatusCode)
                        return new NetworkSnapshot(ConnectivityLevel.HttpOk, DateTime.UtcNow, "Online");

                    return new NetworkSnapshot(ConnectivityLevel.DnsOk, DateTime.UtcNow, "Server returned: " + (int)resp.StatusCode);
                }
            }
            catch (Exception ex)
            {
                return new NetworkSnapshot(ConnectivityLevel.DnsOk, DateTime.UtcNow, "Unreachable: " + ex.Message);
            }
        }

        private void SyncState(NetworkSnapshot snap)
        {
            if (_state == null) return;

            ConnectivityStatus status;
            if (snap.Level >= ConnectivityLevel.HttpOk)
            {
                status = ConnectivityStatus.Online;
            }
            else if (snap.Level == ConnectivityLevel.DnsOk && _state.Snapshot.IsOnline)
            {
                status = ConnectivityStatus.Online;
            }
            else
            {
                status = ConnectivityStatus.Offline;
            }

            _state.SetConnectivity(status, status == ConnectivityStatus.Online ? null : snap.Details);
            _state.SetExtra("Net.Level", snap.Level.ToString());
            _state.SetExtra("Net.LastCheck", snap.CheckedAtUtc.ToLocalTime().ToString("HH:mm:ss"));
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
            _httpClient?.Dispose();
            _probeLock?.Dispose();
        }
    }
}