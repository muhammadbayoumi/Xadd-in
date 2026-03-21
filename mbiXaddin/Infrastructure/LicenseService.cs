/* ========================================================================================================
 * CLASS: LicenseService (Infrastructure.Security)
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة التصميمية المحدثة:
 * 1. Zero Trust: لا يتم الوثوق بالاستجابة إلا بعد التأكد من التوقيع الرقمي (Signature).
 * 2. Full Traceability: إرسال الـ MAC Address والـ HWID لضمان مراقبة دقيقة للانتشار.
 * 3. Atomic Updates: تحديث حالة الـ SecurityContext والـ AddinState بشكل متزامن.
 * 4. Error Resilience: معالجة ذكية لحالات انقطاع السيرفر أو البيانات المشوهة.
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Security;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using Newtonsoft.Json;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.Infrastructure.Security
{
    public interface ILicenseService
    {
        UserProfile GetCurrentUser();
        Task<UserProfile> CheckLicenseAsync(bool forceRefresh = false, CancellationToken ct = default);
    }

    public sealed class LicenseService : ILicenseService
    {
        private const string SourceName = "LicenseService";
        private const string ApiToken = "MBI_SECURE_TOKEN_2025"; // يجب أن يطابق السيرفر

        private readonly IHttpClientService _http;
        private readonly IDeviceFingerprintService _device;
        private readonly ILoggerService _logger;
        private readonly IStatusBarService _statusBar;
        private readonly IAddinState _state;
        private readonly ISecurityContext _security;

        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private bool _isInitialized;
        private UserProfile _currentUser = new UserProfile();

        public LicenseService(
            IHttpClientService http,
            IDeviceFingerprintService device,
            ILoggerService logger,
            IAddinState state,
            ISecurityContext security,
            IStatusBarService statusBar)
        {
            _http = http;
            _device = device;
            _logger = logger;
            _state = state;
            _security = security;
            _statusBar = statusBar;
        }

        public UserProfile GetCurrentUser() => _currentUser;

        public async Task<UserProfile> CheckLicenseAsync(bool forceRefresh = false, CancellationToken ct = default)
        {
            if (!forceRefresh && _isInitialized) return _currentUser;

            await _gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                // Double-check pattern
                if (!forceRefresh && _isInitialized) return _currentUser;

                if (_state.Snapshot.Connectivity == ConnectivityStatus.Offline)
                {
                    _logger?.LogWarning($"{(forceRefresh ? "Manual" : "Auto")} license check skipped: Network is offline.");





                    return _currentUser;
                }
                using (var scope = BeginScopeSafe("Subscription"))
                {
                    try
                    {
                        // المرحلة 1: الهوية الرقمية
                        scope?.Update("Authentication", "Securing digital workstation identity...");
                        var hwid = _device.GetDeviceID();
                        var mac = _device.GetMacAddress();

                        // المرحلة 2: الاتصال بالسيرفر (إرسال البيانات الشاملة)
                        scope?.Update("Authentication", "Establishing secure server handshake...");
                        var request = new
                        {
                            action = "verify_license",
                            token = ApiToken,
                            hwid = hwid,
                            mac = mac, // مضاف للسجلات
                            machine = Environment.MachineName,
                            user = Environment.UserName,
                            version = Identity.Version,
                            timestamp = DateTime.UtcNow
                        };

                        var response = await _http.PostAsync(Endpoints.LicenseApiUri.AbsoluteUri,
                            JsonConvert.SerializeObject(request), scope).ConfigureAwait(false);
                        ct.ThrowIfCancellationRequested();

                        if (!response.Success)
                        {
                            HandleApiFailure(response.ErrorMessage, response.StatusCode);
                            return _currentUser;
                        }

                        // المرحلة 3: جلب البيانات والتحقق من التوقيع الرقمي
                        scope?.Update("Authentication", "Validating digital signature...");
                        var dto = JsonConvert.DeserializeObject<LicenseResponseDto>(response.Data);

                        if (!ValidateResponseSignature(dto, hwid))
                        {
                            _logger?.LogError("SECURITY ALERT: Response signature mismatch! Possible MITM attack.", null, SourceName);
                            HandleApiFailure("Security validation failed (Integrity Error)");
                            return _currentUser;
                        }

                        // المرحلة 4: تحديث الملف الشخصي
                        scope?.Update("Authentication", "Synchronizing entitlement profile...");
                        var newProfile = MapDto(dto, hwid);

                        ApplyNewProfile(newProfile, response.StatusCode);
                        _isInitialized = true;

                        if (forceRefresh) scope?.Complete("Account Synchronized");
                        return _currentUser;
                    }
                    catch (OperationCanceledException)
                    {
                        _logger?.LogInfo("License check was cancelled.", SourceName);
                        return _currentUser;  // ← خروج نظيف بدون HandleApiFailure
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogError("License pipeline crashed", ex, SourceName);
                        HandleApiFailure("Verification system error");
                        return _currentUser;
                    }
                }
            }
            finally { _gate.Release(); }
        }

        /// <summary>
        /// التحقق من أن الاستجابة قادمة فعلاً من السيرفر ولم يتم تعديلها.
        /// المعادلة: SHA256(hwid + status + plan + secret)
        /// </summary>
        private bool ValidateResponseSignature(LicenseResponseDto dto, string hwid)
        {
            if (dto == null || string.IsNullOrEmpty(dto.Signature)) return false;

            // الحماية من الـ null فقط، دون تغيير حالة الأحرف لكي يتطابق الـ Hash مع السيرفر
            string safeStatus = dto.Status ?? "";
            string safePlan = dto.Plan ?? "";

            // بناء السلسلة بنفس حالة الأحرف الأصلية تماماً
            string rawPayload = hwid + safeStatus + safePlan + ApiToken;
            string expectedSignature = _device.ComputeHash(rawPayload);

            return string.Equals(dto.Signature, expectedSignature, StringComparison.OrdinalIgnoreCase);
        }
        private void ApplyNewProfile(UserProfile profile, int code)
        {
            _currentUser = profile;
            _security.SetUserContext(profile); // تحديث نواة الأمان فوراً
            _state.SetLicense(LicenseSyncStatus.Succeeded, profile);
            _logger?.LogInfo($"License Synchronized: {profile.Tier} (Status: {profile.Status})", SourceName);
        }

        private void HandleApiFailure(string error, int code = 0)
        {
            _state.SetLicense(LicenseSyncStatus.Failed, _currentUser, error);
            _logger?.LogWarning($"License verification failed: {error}", SourceName);

            // إظهار رسالة للمستخدم إذا كان الفحص ناتج عن ضغطة زر (UserAction)
            if (_state.Snapshot.Origin == AddinOrigin.UserAction)
            {
                // 🔥 الحل: استدعاء الـ UI بأمان عبر الـ SyncContext لتفادي Cross-thread Exception
                ShowSafeMessage($"Unable to verify license: {error}\nPlease check your internet connection.", "License Security", MessageBoxIcon.Error);
            }
        }

        // دالة مساعدة لتوجيه رسائل الـ UI إلى الخيط الرئيسي (Main Thread) لإكسل
        // دالة مساعدة لتوجيه رسائل الـ UI بأمان تام دون لمس كائنات إكسل (COM Objects)
        private void ShowSafeMessage(string message, string title, MessageBoxIcon icon)
        {
            Task.Run(() =>
            {
                // نستخدم DefaultDesktopOnly لضمان ظهور الرسالة فوق كل النوافذ
                // ولتجنب خطأ 0x800AC472 الذي يحدث عند محاولة جلب مقبض إكسل وهو مشغول
                MessageBox.Show(
                    message,
                    title,
                    MessageBoxButtons.OK,
                    icon,
                    MessageBoxDefaultButton.Button1,
                    MessageBoxOptions.DefaultDesktopOnly);
            });
        }
        private UserProfile MapDto(LicenseResponseDto dto, string hwid)
        {
            var p = new UserProfile
            {
                HardwareID = hwid,
                RegisteredName = dto.User ?? "Guest",
                RegionCode = dto.Region ?? "Global",
                ExpiryDate = dto.Expiry
            };

            // تحويل الـ Plan (Tier) بأمان
            if (Enum.TryParse<LicenseTier>(dto.Plan, true, out var tier))
                p.Tier = tier;
            else
                p.Tier = LicenseTier.Free;

            // تحويل الحالة
            if (string.IsNullOrEmpty(dto.Status))
            {
                p.Status = LicenseStatus.None;
                return p;
            }

            switch (dto.Status.ToLower())
            {
                case "active":
                case "success":
                    // Double-check: if server says Active but expiry already passed
                    // treat as Expired immediately — don't trust server status alone.
                    if (p.ExpiryDate.HasValue && p.ExpiryDate.Value.Date < DateTime.UtcNow.Date)
                    {
                        p.Status = LicenseStatus.Expired;
                        _logger?.LogWarning(
                            $"[LicenseService] Server returned Status='active' but ExpiryDate={p.ExpiryDate:yyyy-MM-dd} " +
                            $"is in the past. Overriding to Expired to enforce local security policy.",
                            SourceName);
                    }
                    else
                    {
                        p.Status = LicenseStatus.Active;
                    }
                    break;
                case "expired":
                    p.Status = LicenseStatus.Expired;
                    break;
                case "suspended":
                    p.Status = LicenseStatus.Suspended;
                    break;
                default:
                    p.Status = LicenseStatus.None;
                    break;
            }

            return p;
        }

        private IStatusScope BeginScopeSafe(string name)
        {
            // لا نفتح شريط الحالة إذا كان الفحص يتم في الخلفية (Background)
            if (_state.Snapshot.Origin != AddinOrigin.UserAction) return null;
            return _statusBar?.BeginScope(name);
        }

        // كائن استلام البيانات من السيرفر
        private sealed class LicenseResponseDto
        {
            [JsonProperty("user")] public string User { get; set; }
            [JsonProperty("plan")] public string Plan { get; set; } // نستلمها كنص للتحقق ثم نحولها لـ Enum
            [JsonProperty("status")] public string Status { get; set; }
            [JsonProperty("region")] public string Region { get; set; }

            private DateTime? _expiry;
            [JsonProperty("expiry")]
            public DateTime? Expiry
            {
                get => _expiry;
                set => _expiry = value ?? DateTime.Today;
            }
            [JsonProperty("signature")] public string Signature { get; set; } // التوقيع الرقمي
        }
    }
}