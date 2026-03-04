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
        private int _failureCount = 0;
        private long _lastNetworkEventTick = 0;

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
                long now = DateTime.UtcNow.Ticks;
                long last = Interlocked.Read(ref _lastNetworkEventTick);

                // تجاهل الحدث إذا مر أقل من 3 ثوانٍ من آخر probe
                // يمنع عاصفة الـ Probes عند تذبذب الـ Adapter
                if (now - last < TimeSpan.FromSeconds(3).Ticks) return;

                Interlocked.Exchange(ref _lastNetworkEventTick, now);
                _ = RequestProbeAsync();
            });

            // timeout مرتفع قليلاً لاستيعاب الشبكات البطيئة
            _httpClient = new HttpClient(new HttpClientHandler
            {
                UseProxy = true,
                UseDefaultCredentials = true
            })
            { Timeout = TimeSpan.FromSeconds(10) };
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
            // إذا كنا فعلاً Online، أوقف الـ Timer فوراً بدون probe إضافي
            // يمنع الـ Timer من تلويث حالة صحيحة (HttpOk) بنتيجة أقل (DnsOk)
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
                        // متصل — أوقف الـ Timer
                        // الفحص القادم سيأتي من:
                        // 1. NetworkAvailabilityChanged عند تذبذب الـ Adapter
                        // 2. أي خدمة تستدعي RequestProbeAsync قبل إرسال طلب
                        Interlocked.Exchange(ref _failureCount, 0);
                        _timer?.Change(Timeout.Infinite, Timeout.Infinite);
                        _logger?.LogDebug("Network: Online — Timer paused. Waiting for adapter event or service call.");
                        return;
                    }

                    int currentFailures = Interlocked.Increment(ref _failureCount);

                    // لا نُعلن Offline إلا بعد 3 محاولات فاشلة متتالية
                    // يمنع إعلان Offline الكاذب عند تذبذب مؤقت في الشبكة
                    if (currentFailures < 3)
                    {
                        _logger?.LogDebug($"Network probe failed ({currentFailures}/3). Retrying soon...");
                        _timer?.Change(5000, Timeout.Infinite); // إعادة المحاولة بعد 5 ثوانٍ
                        return;
                    }

                    // النتائج: 60s, 120s, 240s, 480s, 600s...
                    int nextDelay = (int)Math.Min(600000, 30000 * Math.Pow(2, Math.Min(currentFailures - 3, 5)));
                    _logger?.LogDebug($"Circuit Breaker: Network offline after 3 attempts. Next probe in {nextDelay / 1000}s");
                    _timer?.Change(nextDelay, Timeout.Infinite);
                }
                catch (ObjectDisposedException)
                {
                    // طبيعي يحدث لو جاء الإغلاق في نفس لحظة تنفيذ هذا السطر
                }
            }, TaskScheduler.Default);
        }
        public async Task RequestProbeAsync(bool userInvoked = false)
        {
            if (!_isRunning || _isDisposed) return;

            // تحديث الـ Tick عند كل probe بغض النظر عن مصدره
            // يمنع _networkHandler من تشغيل probe ثانٍ مباشرة بعد Timer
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

                // إجبار HTTP في الحالات التالية:
                // 1. طلب يدوي من المستخدم
                // 2. كل 4 فحوصات دورية
                // 3. الحالة السابقة غير متصلة أو غير معروفة
                bool forceHttp = userInvoked
                    || _tickCounter % 4 == 0
                    || !prev.IsOnline
                    || prev.Level == ConnectivityLevel.Unknown;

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

                    return new NetworkSnapshot(ConnectivityLevel.DnsOk, DateTime.UtcNow, $"Server unavailable: {(int)resp.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                return new NetworkSnapshot(ConnectivityLevel.DnsOk, DateTime.UtcNow, $"Unreachable: {ex.Message}");
            }
        }

        private void SyncState(NetworkSnapshot snap)
        {
            if (_state == null) return;

            // DnsOk = الشبكة موجودة لكن HTTP لم يُتحقق بعد → لا نُغير الحالة إذا كنا Online
            // فقط HttpOk يُثبت الاتصال، وفقط Offline/AdapterOk يُثبت الانقطاع
            ConnectivityStatus status;
            if (snap.Level >= ConnectivityLevel.HttpOk)
                status = ConnectivityStatus.Online;
            else if (snap.Level <= ConnectivityLevel.AdapterOk)
                status = ConnectivityStatus.Offline;
            else
                return; // DnsOk → لا تغيير في الحالة الحالية، انتظر HttpOk أو فشل كامل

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