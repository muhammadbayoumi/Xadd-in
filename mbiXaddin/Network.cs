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
        private const string SourceName = "NetMonitor";
        private readonly ILoggerService _logger;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly HttpClient _httpClient;

        private NetworkSnapshot _current = NetworkSnapshot.Unknown;
        private Timer _timer;
        private readonly SemaphoreSlim _probeLock = new SemaphoreSlim(1, 1);

        private int _tickCounter = 0;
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

            NetworkChange.NetworkAvailabilityChanged += (s, e) => _ = RequestProbeAsync();

            _timer = new Timer(_ => _ = RequestProbeAsync(), null, 1000, 30000); // 30s interval
            _logger?.LogDebug("Network monitor engine started.");
        }

        public async Task RequestProbeAsync(bool userInvoked = false)
        {
            if (!_isRunning || _isDisposed) return;

            // If already probing, just return unless it's a user request
            if (userInvoked) await _probeLock.WaitAsync();
            else if (!await _probeLock.WaitAsync(0)) return;

            IStatusScope scope = null;
            try
            {
                if (userInvoked || _state.Snapshot.Origin == AddinOrigin.UserAction)
                    scope = _statusBar.BeginScope("Checking Connection");

                var prev = _current;
                _tickCounter++;

                // Force HTTP check every 4 ticks or if user invoked
                bool forceHttp = userInvoked || _tickCounter % 4 == 0 || !prev.IsOnline;

                scope?.Update("Probing network layers...");
                var next = await PerformProbeInternalAsync(forceHttp).ConfigureAwait(false);

                _current = next;
                SyncState(next);

                if (prev.Level != next.Level) Changed?.Invoke(next);
                if (!prev.IsOnline && next.IsOnline) Reconnected?.Invoke(next);
            }
            finally
            {
                scope?.Dispose();
                _probeLock.Release();
            }
        }

        private async Task<NetworkSnapshot> PerformProbeInternalAsync(bool checkHttp)
        {
            // 1. Adapter Check
            if (!NetworkInterface.GetIsNetworkAvailable())
                return new NetworkSnapshot(ConnectivityLevel.Offline, DateTime.UtcNow, "No active adapter.");

            // 2. DNS Check
            string host = Endpoints.LicenseApiUri.Host;
            try
            {
                var addresses = await Dns.GetHostAddressesAsync(host).ConfigureAwait(false);
                if (addresses == null || addresses.Length == 0) throw new Exception();
            }
            catch
            {
                return new NetworkSnapshot(ConnectivityLevel.AdapterOk, DateTime.UtcNow, "DNS resolution failed.");
            }

            if (!checkHttp) return new NetworkSnapshot(ConnectivityLevel.DnsOk, DateTime.UtcNow, "DNS OK.");

            // 3. HTTP Check (Use GET for better compatibility with Google/Proxies)
            try
            {
                // We use a short timeout and small request to verify actual connectivity
                using (var resp = await _httpClient.GetAsync(Endpoints.VersionCheckUri).ConfigureAwait(false))
                {
                    return new NetworkSnapshot(ConnectivityLevel.HttpOk, DateTime.UtcNow, "Online");
                }
            }
            catch (Exception ex)
            {
                return new NetworkSnapshot(ConnectivityLevel.DnsOk, DateTime.UtcNow, $"Server unreachable: {ex.Message}");
            }
        }

        private void SyncState(NetworkSnapshot snap)
        {
            ConnectivityStatus status;

            // المنطق الجديد:
            // 1. إذا نجح فحص الـ HTTP -> الحالة Online قطعيًا.
            if (snap.Level >= ConnectivityLevel.HttpOk)
            {
                status = ConnectivityStatus.Online;
            }
            // 2. إذا نجح فحص الـ DNS وكان النظام أصلاً Online -> نُبقي الحالة Online (Keep-Alive).
            else if (snap.Level == ConnectivityLevel.DnsOk && _state.Snapshot.IsOnline)
            {
                status = ConnectivityStatus.Online;
            }
            // 3. في أي حالة أخرى (مثل فشل الـ DNS أو الأداة في وضع Unknown) -> الحالة Offline.
            else
            {
                status = ConnectivityStatus.Offline;
            }

            // تحديث الحالة المركزية
            _state.SetConnectivity(status, status == ConnectivityStatus.Online ? null : snap.Details);

            // حفظ التفاصيل الفنية للـ SuperTip
            _state.SetExtra("Net.Level", snap.Level.ToString());
            _state.SetExtra("Net.LastCheck", snap.CheckedAtUtc.ToLocalTime().ToString("HH:mm:ss"));
        }

        public void Stop()
        {
            _isRunning = false;
            _timer?.Change(Timeout.Infinite, Timeout.Infinite);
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