using System;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Infrastructure.Network
{
    // =========================================================================================
    // 1) Models
    // =========================================================================================

    public enum ConnectivityLevel
    {
        Unknown = 0,
        Offline = 1,
        AdapterOk = 2,
        DnsOk = 3,
        HttpOk = 4
    }

    public sealed class NetworkSnapshot
    {
        public ConnectivityLevel Level { get; }
        public DateTime CheckedAtUtc { get; }
        public string Details { get; }

        // Online == HTTP reachable (كما اتفقنا: رجوع الانترنت "فعلاً")
        public bool IsOnline => Level >= ConnectivityLevel.HttpOk;

        public NetworkSnapshot(ConnectivityLevel level, DateTime checkedAtUtc, string details)
        {
            Level = level;
            CheckedAtUtc = checkedAtUtc;
            Details = details ?? "";
        }

        public bool IsFresh(TimeSpan ttl) => (DateTime.UtcNow - CheckedAtUtc) <= ttl;

        public static NetworkSnapshot Unknown =>
            new NetworkSnapshot(ConnectivityLevel.Unknown, DateTime.MinValue, "Not checked yet");
    }

    // =========================================================================================
    // 2) Interface
    // =========================================================================================

    public interface INetworkMonitor : IDisposable
    {
        NetworkSnapshot Current { get; }

        /// <summary>Fired when connectivity level changes.</summary>
        event Action<NetworkSnapshot> Changed;

        /// <summary>Fired only when transitioning from not-online to online (HttpOk).</summary>
        event Action<NetworkSnapshot> Reconnected;

        void Start();
        void Stop();

        /// <summary>Request a higher-level probe (fire-and-forget). Services should not wait.</summary>
        void RequestProbe(ConnectivityLevel targetLevel = ConnectivityLevel.HttpOk);
    }

    // =========================================================================================
    // 3) Implementation
    // =========================================================================================

    public sealed class NetworkMonitor : INetworkMonitor
    {
        private readonly ILoggerService _logger;
        private readonly HttpClient _client;

        private readonly object _gate = new object();
        private NetworkSnapshot _current = NetworkSnapshot.Unknown;

        private Timer _timer;
        private volatile int _requestedLevel = (int)ConnectivityLevel.AdapterOk;

        // prevent overlapping probes
        private int _probeInFlight = 0;

        // Probe tuning
        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan DnsTimeout = TimeSpan.FromSeconds(2);

        // When online, do HTTP less frequently (every N ticks) to reduce load.
        private const int OnlineHttpEveryTicks = 6; // ~60s if Interval=10s
        private int _tickCounter = 0;

        public event Action<NetworkSnapshot> Changed;
        public event Action<NetworkSnapshot> Reconnected;

        public NetworkSnapshot Current
        {
            get { lock (_gate) return _current; }
            private set { lock (_gate) _current = value; }
        }

        public NetworkMonitor(ILoggerService logger)
        {
            _logger = logger;

            _client = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(3)
            };
        }

        public void Start()
        {
            if (_timer != null) return;

            NetworkChange.NetworkAvailabilityChanged += OnNetworkChanged;
            NetworkChange.NetworkAddressChanged += OnNetworkChanged;

            _timer = new Timer(_ => TriggerProbe(), null, TimeSpan.Zero, Interval);
        }

        public void Stop()
        {
            NetworkChange.NetworkAvailabilityChanged -= OnNetworkChanged;
            NetworkChange.NetworkAddressChanged -= OnNetworkChanged;

            _timer?.Dispose();
            _timer = null;
        }

        public void RequestProbe(ConnectivityLevel targetLevel = ConnectivityLevel.HttpOk)
        {
            int lvl = (int)targetLevel;
            while (true)
            {
                int old = _requestedLevel;
                if (old >= lvl) return;
                if (Interlocked.CompareExchange(ref _requestedLevel, lvl, old) == old) return;
            }
        }

        private void OnNetworkChanged(object sender, EventArgs e)
        {
            // immediate strong probe when OS reports changes (fast reconnection detection)
            RequestProbe(ConnectivityLevel.HttpOk);
            TriggerProbe();
        }

        private void TriggerProbe()
        {
            // avoid concurrent probes
            if (Interlocked.CompareExchange(ref _probeInFlight, 1, 0) != 0)
                return;

            _ = ProbeBackgroundAsync();
        }

        private async Task ProbeBackgroundAsync()
        {
            try
            {
                var prev = Current;

                int requested = Interlocked.Exchange(ref _requestedLevel, (int)ConnectivityLevel.AdapterOk);
                var requestedLevel = (ConnectivityLevel)requested;

                _tickCounter++;

                // Strategy:
                // - If not online => probe HTTP aggressively to detect reconnection quickly
                // - If online => probe HTTP less frequently; DNS most ticks
                ConnectivityLevel target;
                if (!prev.IsOnline)
                {
                    target = ConnectivityLevel.HttpOk;
                }
                else
                {
                    bool doHttpThisTick = (_tickCounter % OnlineHttpEveryTicks) == 0;
                    target = doHttpThisTick ? ConnectivityLevel.HttpOk : ConnectivityLevel.DnsOk;
                }

                if (requestedLevel > target) target = requestedLevel;

                var next = await ProbeAsync(target).ConfigureAwait(false);
                PublishIfChanged(prev, next);
            }
            catch
            {
                // never crash background loop
            }
            finally
            {
                Interlocked.Exchange(ref _probeInFlight, 0);
            }
        }

        private void PublishIfChanged(NetworkSnapshot prev, NetworkSnapshot next)
        {
            Current = next;

            if (prev.Level != next.Level)
                Changed?.Invoke(next);

            // retry trigger: not-online -> online
            if (!prev.IsOnline && next.IsOnline)
                Reconnected?.Invoke(next);
        }

        private async Task<NetworkSnapshot> ProbeAsync(ConnectivityLevel targetLevel)
        {
            // Level 1: Adapter
            if (!NetworkInterface.GetIsNetworkAvailable())
            {
                return new NetworkSnapshot(
                    ConnectivityLevel.Offline,
                    DateTime.UtcNow,
                    "No network adapters available");
            }

            if (targetLevel <= ConnectivityLevel.AdapterOk)
            {
                return new NetworkSnapshot(
                    ConnectivityLevel.AdapterOk,
                    DateTime.UtcNow,
                    "Adapter available");
            }

            // Level 2: DNS
            var host = Endpoints.LicenseApiUri.Host;
            bool dnsOk = await DnsCheckAsync(host).ConfigureAwait(false);

            if (!dnsOk)
            {
                return new NetworkSnapshot(
                    ConnectivityLevel.AdapterOk,
                    DateTime.UtcNow,
                    $"Adapter ok but DNS failed: {host}");
            }

            if (targetLevel <= ConnectivityLevel.DnsOk)
            {
                return new NetworkSnapshot(
                    ConnectivityLevel.DnsOk,
                    DateTime.UtcNow,
                    $"DNS ok: {host}");
            }

            // Level 3: HTTP reachability (HEAD)
            try
            {
                var req = new HttpRequestMessage(HttpMethod.Head, Endpoints.LicenseApiUri);
                using (var resp = await _client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    return new NetworkSnapshot(
                        ConnectivityLevel.HttpOk,
                        DateTime.UtcNow,
                        $"HTTP reachable: {(int)resp.StatusCode} {resp.ReasonPhrase}");
                }
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"HTTP probe failed: {ex.Message}", "Network");
                return new NetworkSnapshot(
                    ConnectivityLevel.DnsOk,
                    DateTime.UtcNow,
                    "DNS ok but HTTP unreachable");
            }
        }

        private static async Task<bool> DnsCheckAsync(string host)
        {
            try
            {
                var dnsTask = Dns.GetHostAddressesAsync(host);
                var done = await Task.WhenAny(dnsTask, Task.Delay(DnsTimeout)).ConfigureAwait(false);

                if (done != dnsTask) return false;

                var addrs = dnsTask.Result;
                return addrs != null && addrs.Length > 0;
            }
            catch
            {
                return false;
            }
        }

        public void Dispose()
        {
            Stop();
            _client.Dispose();
        }
    }

    
}
