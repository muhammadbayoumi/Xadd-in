/* ========================================================================================================
 * CLASS: NetworkMonitor (Infrastructure.Network)
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة التصميمية:
 * 1. Fail-Fast Probing: التدرج في الفحص (Adapter -> DNS -> HTTP) لتوفير موارد المعالج.
 * 2. Smart Scheduling: تكثيف الفحص عند الانقطاع، وتقليله عند الاستقرار (Online Every 6 Ticks).
 * 3. Reactive State: تحديث AddinState فوراً لضمان استجابة الريبون والـ StatusBar لحظياً.
 * 4. Error Transparency: تخزين تفاصيل الخطأ الدقيقة في حقل Extra للتشخيص الفني.
 * ======================================================================================================== */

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
    // مستويات فحص الشبكة الداخلية للخدمة
    public enum ConnectivityLevel { Unknown = 0, Offline = 1, AdapterOk = 2, DnsOk = 3, HttpOk = 4 }

    public sealed class NetworkSnapshot
    {
        public ConnectivityLevel Level { get; }
        public DateTime CheckedAtUtc { get; }
        public string Details { get; }
        public bool IsOnline => Level >= ConnectivityLevel.HttpOk;

        public NetworkSnapshot(ConnectivityLevel level, DateTime checkedAtUtc, string details)
        {
            Level = level;
            CheckedAtUtc = checkedAtUtc;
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
        void RequestProbe(ConnectivityLevel targetLevel = ConnectivityLevel.HttpOk);
    }

    public sealed class NetworkMonitor : INetworkMonitor
    {
        private const string SourceName = "NetworkMonitor";
        private readonly ILoggerService _logger;
        private readonly HttpClient _client;

        private readonly object _gate = new object();
        private NetworkSnapshot _current = NetworkSnapshot.Unknown;
        private Timer _timer;

        private volatile int _requestedLevel = (int)ConnectivityLevel.AdapterOk;
        private int _probeInFlight = 0;
        private int _isRunning = 0;
        private int _isDisposed = 0;

        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan DnsTimeout = TimeSpan.FromSeconds(2);
        private const int OnlineHttpEveryTicks = 6;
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

            var handler = new HttpClientHandler
            {
                UseProxy = true,
                UseDefaultCredentials = true,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };

            _client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(4) };
        }

        public void Start()
        {
            if (Volatile.Read(ref _isDisposed) == 1) return;
            if (Interlocked.Exchange(ref _isRunning, 1) == 1) return;

            NetworkChange.NetworkAvailabilityChanged += OnNetworkChanged;
            NetworkChange.NetworkAddressChanged += OnNetworkChanged;

            _timer = new Timer(_ => TriggerProbe(), null, TimeSpan.FromMilliseconds(500), Interval);
            _logger?.LogDebug("Network monitoring engine started.", SourceName);
        }

        public void Stop()
        {
            if (Interlocked.Exchange(ref _isRunning, 0) == 0) return;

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
                if (Interlocked.CompareExchange(ref _requestedLevel, lvl, old) == old) break;
            }
            TriggerProbe();
        }

        private void OnNetworkChanged(object sender, EventArgs e)
        {
            _logger?.LogDebug("OS Signal: Network adapter changed. Probing...", SourceName);
            RequestProbe(ConnectivityLevel.HttpOk);
        }

        private void TriggerProbe()
        {
            if (Volatile.Read(ref _isRunning) != 1 || Interlocked.CompareExchange(ref _probeInFlight, 1, 0) != 0)
                return;

            Task.Run(async () => await ProbeBackgroundAsync().ConfigureAwait(false));
        }

        private async Task ProbeBackgroundAsync()
        {
            try
            {
                var prev = Current;
                int requested = Interlocked.Exchange(ref _requestedLevel, (int)ConnectivityLevel.AdapterOk);
                _tickCounter++;

                ConnectivityLevel target = !prev.IsOnline ? ConnectivityLevel.HttpOk :
                    (_tickCounter % OnlineHttpEveryTicks == 0 ? ConnectivityLevel.HttpOk : ConnectivityLevel.DnsOk);

                if (requested > (int)target) target = (ConnectivityLevel)requested;

                var next = await PerformProbeAsync(target).ConfigureAwait(false);
                ProcessResult(prev, next);
            }
            catch (Exception ex)
            {
                _logger?.LogError("Background network probe failed.", ex, SourceName);
            }
            finally
            {
                Interlocked.Exchange(ref _probeInFlight, 0);
            }
        }

        private async Task<NetworkSnapshot> PerformProbeAsync(ConnectivityLevel target)
        {
            // 1. فحص توفر كارت الشبكة
            if (!NetworkInterface.GetIsNetworkAvailable())
                return new NetworkSnapshot(ConnectivityLevel.Offline, DateTime.UtcNow, "No network adapters active.");

            if (target <= ConnectivityLevel.AdapterOk)
                return new NetworkSnapshot(ConnectivityLevel.AdapterOk, DateTime.UtcNow, "Physical adapter is ready.");

            // 2. فحص ترجمة الـ DNS
            var host = Endpoints.LicenseApiUri.Host;
            bool dnsOk = await CheckDnsAsync(host).ConfigureAwait(false);
            if (!dnsOk)
                return new NetworkSnapshot(ConnectivityLevel.AdapterOk, DateTime.UtcNow, $"DNS failed for {host}");

            if (target <= ConnectivityLevel.DnsOk)
                return new NetworkSnapshot(ConnectivityLevel.DnsOk, DateTime.UtcNow, "DNS resolution successful.");

            // 3. فحص الوصول الفعلي للسيرفر (HTTP HEAD)
            try
            {
                using (var req = new HttpRequestMessage(HttpMethod.Head, Endpoints.LicenseApiUri))
                using (var resp = await _client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    return new NetworkSnapshot(ConnectivityLevel.HttpOk, DateTime.UtcNow, $"Server online (HTTP {(int)resp.StatusCode}).");
                }
            }
            catch (Exception ex)
            {
                return new NetworkSnapshot(ConnectivityLevel.DnsOk, DateTime.UtcNow, $"Server unreachable: {ex.Message}");
            }
        }

        private async Task<bool> CheckDnsAsync(string host)
        {
            try
            {
                var task = Dns.GetHostAddressesAsync(host);
                if (await Task.WhenAny(task, Task.Delay(DnsTimeout)).ConfigureAwait(false) == task)
                {
                    var addrs = await task.ConfigureAwait(false);
                    return addrs != null && addrs.Length > 0;
                }
            }
            catch { }
            return false;
        }

        private void ProcessResult(NetworkSnapshot prev, NetworkSnapshot next)
        {
            Current = next;

            // تحديث محرك الحالة المركزي (حل أخطاء CS0120 السابقة)
            SyncWithAddinState(next);

            if (prev.Level != next.Level)
                Changed?.Invoke(next);

            if (!prev.IsOnline && next.IsOnline)
            {
                _logger?.LogInfo("Internet connection established.", SourceName);
                Reconnected?.Invoke(next);
            }
        }

        private void SyncWithAddinState(NetworkSnapshot snap)
        {
            // تحويل حالة الـ Monitor إلى حالة الـ AddinState العامة
            var status = snap.IsOnline ? ConnectivityStatus.Online : ConnectivityStatus.Offline;
            var error = snap.IsOnline ? null : snap.Details;

            // مناداة الدوال الاستاتيكية في AddinState لضمان التزامن
            AddinState.UpdateConnectivity(status, error);

            // حفظ تفاصيل فنية للتشخيص دون إظهارها للمستخدم
            AddinState.SetExtra("Net.Level", snap.Level.ToString());
            AddinState.SetExtra("Net.ProbeDetails", snap.Details);
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isDisposed, 1) == 1) return;
            Stop();
            _client?.Dispose();
        }
    }
}