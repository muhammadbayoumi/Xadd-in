/* ========================================================================================================
 * CLASS: LicenseService (Infrastructure.Security)
 * --------------------------------------------------------------------------------------------------------
 * RESPONSIBILITY:
 *   - Central authority for license validation.
 *   - Orchestrates Handshake between Client (Identity) and Server (API).
 *   - Harmonizes AddinState, SecurityContext, and UI Feedback (StatusBar).
 * ======================================================================================================== */

using System;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Security;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using Newtonsoft.Json;

namespace mbiXaddin.Infrastructure.Security
{
    public interface ILicenseService
    {
        UserProfile GetCurrentUser();
        Task<UserProfile> CheckLicenseAsync(bool forceRefresh = false);
    }

    public sealed class LicenseService : ILicenseService
    {
        private const string SourceName = "LicenseService";

        private readonly IHttpClientService _http;
        private readonly IDeviceFingerprintService _device;
        private readonly ILoggerService _logger;
        private readonly IStatusBarService _statusBar;

        private readonly SemaphoreSlim _checkGate = new SemaphoreSlim(1, 1);
        private bool _hasCheckedOnce;
        private UserProfile _currentUser;

        public LicenseService(
            IHttpClientService http,
            IDeviceFingerprintService device,
            ILoggerService logger,
            IStatusBarService statusBar = null)
        {
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _device = device ?? throw new ArgumentNullException(nameof(device));
            _logger = logger;
            _statusBar = statusBar;

            // الحالة الافتراضية: مستخدم غير مسجل
            _currentUser = new UserProfile();
        }

        public UserProfile GetCurrentUser() => _currentUser;

        public async Task<UserProfile> CheckLicenseAsync(bool forceRefresh = false)
        {
            // المسار السريع: تجنب الشبكة إذا كانت البيانات جاهزة
            if (!forceRefresh && _hasCheckedOnce) return _currentUser;

            // حماية البوابة: ضمان تنفيذ طلب واحد فقط في نفس اللحظة
            await _checkGate.WaitAsync().ConfigureAwait(false);
            try
            {
                // فحص ثنائي بعد عبور البوابة
                if (!forceRefresh && _hasCheckedOnce) return _currentUser;

                using (var scope = BeginScopeSafe("Identity Sync"))
                {
                    // تحديث الحالة إلى "جاري الفحص"
                    UpdateConnectivity(ConnectivityStatus.Checking);

                    try
                    {
                        scope?.Update("Capturing device signature...");
                        var hwid = _device.GetDeviceID();

                        scope?.Update("Transmitting to secure server...");
                        var request = BuildRequest(hwid);
                        var response = await _http.PostAsync(Endpoints.LicenseApiUri.AbsoluteUri, JsonConvert.SerializeObject(request), scope)
                                                  .ConfigureAwait(false);

                        if (!response.Success)
                        {
                            HandleFailure(response.ErrorMessage, response.StatusCode);
                            return _currentUser;
                        }

                        scope?.Update("Analyzing subscription tier...");
                        var dto = JsonConvert.DeserializeObject<LicenseResponseDto>(response.Data);
                        var newProfile = MapDtoToProfile(dto, hwid);

                        // التحديث المركزي الذري
                        FinalizeSuccess(newProfile, response.StatusCode);

                        _currentUser = newProfile;
                        _hasCheckedOnce = true;

                        if (forceRefresh) scope?.Complete("License Verified.");
                        return _currentUser;
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogError("License verification pipeline failed.", ex, SourceName);
                        HandleFailure(ex.Message);
                        return _currentUser;
                    }
                }
            }
            finally
            {
                _checkGate.Release();
            }
        }

        // ================================================================================================
        // PRIVATE LOGIC
        // ================================================================================================

        private object BuildRequest(string hwid)
        {
            return new
            {
                action = "verify_license",
                hwid = hwid,
                machine = Environment.MachineName,
                username = Environment.UserName,
                addin_name = Identity.ToolNameSafe,
                addin_version = Identity.Version,
                origin = AddinState.Origin.ToString().ToLower(),
                client_time_utc = DateTime.UtcNow
            };
        }

        private UserProfile MapDtoToProfile(LicenseResponseDto dto, string hwid)
        {
            var profile = new UserProfile
            {
                HardwareID = hwid,
                RegisteredName = dto.User ?? "Guest User",
                RegionCode = dto.Region ?? "GLOBAL",
                Tier = dto.Plan,
                ExpiryDate = dto.Expiry
            };

            var statusStr = dto.Status?.ToLowerInvariant();
            profile.Status = (statusStr == "active" || statusStr == "success") ? LicenseStatus.Active :
                             (statusStr == "expired") ? LicenseStatus.Expired :
                             (statusStr == "suspended") ? LicenseStatus.Suspended : LicenseStatus.None;

            return profile;
        }

        private void FinalizeSuccess(UserProfile profile, int code)
        {
            // 1. تحديث المحرك الأمني (الصلاحيات)
            SecurityContext.SetUserContext(profile);

            // 2. تحديث حالة الاتصال في AddinState
            UpdateConnectivity(ConnectivityStatus.Online);

            // 3. تحديث حالة الرخصة المركزية باستخدام الدستور الجديد
            AddinState.SetLicense(profile, LicenseCheckState.Ok(code));

            _logger?.LogInfo($"License Sync OK. Tier: {profile.Tier}, Status: {profile.Status}", SourceName);
        }

        private void HandleFailure(string error, int code = 0)
        {
            UpdateConnectivity(ConnectivityStatus.Offline, error);

            // استخدام الدستور الجديد لتحديث الفشل (نحافظ على المستخدم الحالي ونغير حالة الفحص فقط)
            AddinState.SetLicense(_currentUser, LicenseCheckState.Fail(error, code));

            _logger?.LogWarning($"License Validation Failed: {error}", SourceName);
        }

        private void UpdateConnectivity(ConnectivityStatus status, string error = null)
        {
            AddinState.SetConnectivity(status, error);
        }

        private IStatusScope BeginScopeSafe(string name)
        {
            // نستخدم AddinState.ShouldShowStatusBar للتأكد من عدم إزعاج المستخدم في الخلفية
            if (_statusBar == null || !AddinState.ShouldShowStatusBar) return null;
            return _statusBar.BeginScope(name);
        }

        private sealed class LicenseResponseDto
        {
            [JsonProperty("user")] public string User { get; set; }
            [JsonProperty("plan")] public LicenseTier Plan { get; set; }
            [JsonProperty("status")] public string Status { get; set; }
            [JsonProperty("region")] public string Region { get; set; }
            [JsonProperty("expiry")] public DateTime? Expiry { get; set; }
        }
    }
}