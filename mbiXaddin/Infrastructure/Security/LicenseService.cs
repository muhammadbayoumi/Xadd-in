/* ========================================================================================================
 * CLASS: LicenseService (Infrastructure.Security) — v2 RSA EDITION
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة التصميمية المحدثة (v2):
 *   1. Zero Trust + Asymmetric Crypto:
 *      - الاستجابة تُوقَّع على السيرفر بـ Private Key (RSA-2048)
 *      - الـ Client يتحقق عبر Public Key مُضمَّن — لا secret مشترك
 *      - حتى لو فُكِّك الـ DLL، لا يمكن تزوير توقيع استجابة
 *
 *   2. Replay Attack Protection:
 *      - كل استجابة تحتوي timestamp
 *      - الـ Client يرفض الاستجابات الأقدم من 5 دقائق
 *
 *   3. Full Traceability: إرسال MAC Address و HWID لمراقبة الانتشار
 *
 *   4. Atomic Updates: تحديث SecurityContext و AddinState بشكل متزامن
 *
 *   5. Error Resilience: معالجة ذكية لحالات انقطاع السيرفر أو البيانات المشوهة
 *
 * التدفق:
 *   CheckLicenseAsync() → POST request → server signs with RSA → Client verifies signature
 *   → Client checks timestamp skew → Client trusts & applies profile
 *
 * ما تغيّر عن الإصدار v1 (HMAC):
 *   ❌ أُزيل:  _device.ComputeHash(hwid + status + plan + ApiToken)
 *   ✅ أُضيف: RSA.VerifyData(dataBytes, signatureBytes, SHA256, Pkcs1)
 *   ✅ أُضيف: Timestamp في DTO + فحص ±5 دقائق
 *   ✅ أُضيف: Expiry + Region في النص المُوقَّع (كانا غير محميَّين)
 *
 * ملاحظة أمنية:
 *   ApiToken (MBI_SECURE_TOKEN_2025) يبقى كطبقة حماية أولى ضد الطلبات العشوائية.
 *   لكنه لم يعد هو الحاجز الأخير — RSA signature هي الحاجز الحقيقي.
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Security;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.Infrastructure.UI;
using Newtonsoft.Json;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.OpenSsl;
using Org.BouncyCastle.Security;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.Infrastructure.Security
{
    public interface ILicenseService
    {
        UserProfile GetCurrentUser();
        Task<UserProfile> CheckLicenseAsync(bool forceRefresh = false);

        /// <summary>
        /// Stage-0 boot seed: restores the entitlement from the RSA-signed offline proof (if any)
        /// BEFORE any consumer reads a tier. Must never throw; no network I/O.
        /// </summary>
        Task InitializeFromCacheAsync();
    }

    public sealed class LicenseService : ILicenseService, IDisposable
    {
        private const string SourceName = "LicenseService";

        // ── طبقة الحماية الأولى: Token لمنع الطلبات العشوائية (ليس توقيعاً) ──
        private const string ApiToken = "MBI_SECURE_TOKEN_2025";

        // ── الحد الأقصى للفارق الزمني بين السيرفر والـ Client (منع replay attacks) ──
        private const int MaxTimestampSkewMinutes = 5;

        // ═══════════════════════════════════════════════════════════════════════════════
        // RSA PUBLIC KEY — الحاجز الأمني الأخير
        // ───────────────────────────────────────────────────────────────────────────────
        // ⚠️ تحذير للمطوّر:
        //    - هذا هو Public Key — مُضمَّنه في الـ DLL آمن (ليس سرياً)
        //    - Private Key المطابق محفوظ فقط في Google Apps Script (Script Properties)
        //    - لا يمكن تزوير توقيع بهذا الـ Public Key وحده
        //
        // 🔄 للتبديل:
        //    1. ولّد زوج مفاتيح جديد: openssl genrsa -out private.pem 2048
        //    2. استخرج public key: openssl rsa -in private.pem -pubout -out public.pem
        //    3. الصق محتوى public.pem هنا (حافظ على BEGIN/END markers)
        //    4. الصق محتوى private.pem في Apps Script → Script Properties → RSA_PRIVATE_KEY
        //    5. ادفع تحديث إجباري للمستخدمين
        //
        // 📋 التنسيق المتوقَّع (PEM format):
        //    -----BEGIN PUBLIC KEY-----
        //    MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8A...
        //    ...
        //    -----END PUBLIC KEY-----
        // ═══════════════════════════════════════════════════════════════════════════════
        private const string PublicKeyPem = @"-----BEGIN PUBLIC KEY-----
MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEAphFhInPMBdnGYO+S9pT6
hcvoOdzUNv0KryzML6HqhU3PSPJWVOaGhbCRoZrunXnmmI7zk6UF9CgfBZPwj/rb
xTkRAeV0ZVocu2ji5mEjVqfQ/MeRb1LDNLw/6JMtchGWL+hKVFsNJW5F9Z0DXeJ6
sN6kZq0bUYvF99WZ/4FcWsx6cjXczkkLmfA+/IkWmhefySl/ZWv/4z2U16vuB2Ur
tBkq2Xr79CxMDTg6irHGXFJjpykgBLrTzOl7TW6iEOUphgV5SS7S9QrJYJq6IwC/
KNmxgLBnbvHDzHxGKb651E6q0KEACHaSVIgxr/zerOT6gtM/5vG46CwxStzmLgqo
yQIDAQAB
-----END PUBLIC KEY-----";

        // ── Offline entitlement proof (Signed Entitlement Kernel) ──
        // The server's ORIGINAL signed response is persisted verbatim: restore re-verifies the exact
        // bytes the server signed (rebuilt with THIS device's HWID), so tampering and cross-machine
        // copies fail RSA. The grace policy itself lives in OfflineEntitlementPolicy (pure, tested).
        private const string ProofFileName = "license.cache";
        private const string ProofWatermarkKey = "_LICENSE_PROOF";   // "_"-prefixed → protected from orphan cleanup

        private readonly IHttpClientService _http;
        private readonly IDeviceFingerprintService _device;
        private readonly ILoggerService _logger;
        private readonly IStatusBarService _statusBar;
        private readonly IAddinState _state;
        private readonly ISecurityContext _security;
        private readonly LocalDbManager _db;

        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private bool _isInitialized;
        private UserProfile _currentUser = new UserProfile();

        public LicenseService(
            IHttpClientService http,
            IDeviceFingerprintService device,
            ILoggerService logger,
            IAddinState state,
            ISecurityContext security,
            IStatusBarService statusBar,
            LocalDbManager db)
        {
            _http = http;
            _device = device;
            _logger = logger;
            _state = state;
            _security = security;
            _statusBar = statusBar;
            _db = db;
        }

        // Releases the SemaphoreSlim that guards CheckLicenseAsync. Invoked by the DI ServiceProvider
        // when it is disposed at shutdown (this singleton lives for the whole add-in session).
        // SemaphoreSlim.Dispose() is itself idempotent, so a defensive extra call is harmless.
        public void Dispose() => _gate.Dispose();

        public UserProfile GetCurrentUser() => _currentUser;

        public async Task<UserProfile> CheckLicenseAsync(bool forceRefresh = false)
        {
            if (!forceRefresh && _isInitialized) return _currentUser;

            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                // Double-check pattern
                if (!forceRefresh && _isInitialized) return _currentUser;

                // Pre-seed from the signed offline proof (idempotent — acts only while Unverified).
                // This runs BEFORE the offline early-return AND before the network call, so neither
                // the fully-offline path nor the boot 30s-timeout race (Bootstrapper proceeds to the
                // data sync while this HTTP call is still in flight) can run a sync at the Free
                // safe-default when a valid signed entitlement exists on disk.
                TryRestoreFromProof();

                if (_state.Snapshot.Connectivity == ConnectivityStatus.Offline)
                {
                    _logger?.LogWarning(
                        $"{(forceRefresh ? "Manual" : "Auto")} license check skipped: Network is offline.");
                    return _currentUser;
                }

                using (var scope = BeginScopeSafe("Subscription"))
                {
                    try
                    {
                        // ── المرحلة 1: جمع الهوية الرقمية ──
                        scope?.Update("Authentication", "Securing digital workstation identity...");
                        var hwid = _device.GetDeviceID();
                        var mac = _device.GetMacAddress();

                        // ── المرحلة 2: بناء الطلب ──
                        scope?.Update("Authentication", "Establishing secure server handshake...");
                        var request = new
                        {
                            action = "verify_license",
                            token = ApiToken,
                            hwid = hwid,
                            mac = mac,
                            machine = Environment.MachineName,
                            user = Environment.UserName,
                            version = Identity.Version,
                            timestamp = DateTime.UtcNow,
                            bypass_cache = forceRefresh  // تجاوز كاش السيرفر عند الفحص اليدوي
                        };

                        // ── المرحلة 3: إرسال الطلب ──
                        var response = await _http.PostAsync(
                            Endpoints.LicenseApiUri.AbsoluteUri,
                            JsonConvert.SerializeObject(request),
                            scope).ConfigureAwait(false);

                        if (!response.Success)
                        {
                            HandleApiFailure(response.ErrorMessage, response.StatusCode);
                            return _currentUser;
                        }

                        // ── المرحلة 4: فك تشفير الاستجابة ──
                        scope?.Update("Authentication", "Validating digital signature...");
                        var dto = JsonConvert.DeserializeObject<LicenseResponseDto>(response.Data);

                        // ── المرحلة 5: التحقق من التوقيع الرقمي RSA ──
                        var validationResult = ValidateResponseSignature(dto, hwid);
                        if (!validationResult.IsValid)
                        {
                            _logger?.LogError(
                                $"SECURITY ALERT: {validationResult.FailureReason}. Possible MITM attack or server compromise.",
                                null, SourceName);
                            HandleApiFailure($"Security validation failed: {validationResult.FailureReason}");
                            return _currentUser;
                        }

                        // ── المرحلة 6: تطبيق الملف الشخصي ──
                        scope?.Update("Authentication", "Synchronizing entitlement profile...");
                        var newProfile = MapDto(dto, hwid);

                        ApplyNewProfile(newProfile, response.StatusCode, response.Data, dto.Timestamp);
                        _isInitialized = true;

                        if (forceRefresh) scope?.Complete("Account Synchronized");
                        return _currentUser;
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

        // ═══════════════════════════════════════════════════════════════════════════════
        // RSA SIGNATURE VERIFICATION
        // ───────────────────────────────────────────────────────────────────────────────
        // الخطوات:
        //   1. تحقق من وجود كل الحقول المطلوبة (signature, timestamp, hwid, إلخ)
        //   2. تحقق من أن الـ timestamp ضمن ±5 دقائق (منع replay attacks)
        //   3. ابنِ نفس النص الذي وقَّعه السيرفر: hwid|status|plan|expiry|region|timestamp
        //   4. تحقق من التوقيع باستخدام Public Key (RSA-SHA256, PKCS#1 v1.5 padding)
        //
        // الأخطاء الشائعة:
        //   - Timestamp skew: ساعة المستخدم غير منضبطة مع NTP
        //   - Public/Private key mismatch: المفاتيح لا تطابق بعضها
        //   - Format mismatch: النص المُوقَّع في السيرفر يختلف عن الـ Client
        // ═══════════════════════════════════════════════════════════════════════════════
        private SignatureValidationResult ValidateResponseSignature(LicenseResponseDto dto, string hwid)
        {
            // ── 1. التحقق الأساسي ──
            if (dto == null)
                return SignatureValidationResult.Fail("DTO is null");

            if (string.IsNullOrEmpty(dto.Signature))
                return SignatureValidationResult.Fail("Response missing signature");

            if (string.IsNullOrEmpty(dto.Timestamp))
                return SignatureValidationResult.Fail("Response missing timestamp (replay protection)");

            // ── 2. التحقق من الـ timestamp (منع replay attacks) ──
            if (!DateTime.TryParse(dto.Timestamp, null,
                    System.Globalization.DateTimeStyles.RoundtripKind, out var responseTime))
            {
                return SignatureValidationResult.Fail(
                    $"Invalid timestamp format: '{dto.Timestamp}'");
            }

            var skew = DateTime.UtcNow - responseTime.ToUniversalTime();
            if (Math.Abs(skew.TotalMinutes) > MaxTimestampSkewMinutes)
            {
                return SignatureValidationResult.Fail(
                    $"Timestamp skew too large: {skew.TotalMinutes:F1} min " +
                    $"(limit: ±{MaxTimestampSkewMinutes} min). Check system clock.");
            }

            // ── 3+4. التحقق الفعلي من التوقيع (النواة المشتركة مع مسار الاستعادة offline) ──
            return VerifyRsaSignature(dto, hwid);
        }

        /// <summary>
        /// RSA verification CORE — payload rebuild + BouncyCastle verify, with NO replay-window
        /// check. Shared by the live path (which adds the ±5-min skew check above) and the offline
        /// proof restore (where the skew check is replaced by OfflineEntitlementPolicy's grace
        /// window). The payload is rebuilt with the CALLER's hwid, so a proof copied from another
        /// machine fails here without any extra HWID comparison.
        /// </summary>
        private SignatureValidationResult VerifyRsaSignature(LicenseResponseDto dto, string hwid)
        {
            // بناء نفس النص الذي وقَّعه السيرفر — يجب أن يطابق _buildSigningPayload في Apps Script حرفياً
            string rawToVerify = BuildSigningPayload(
                hwid,
                dto.Status,
                dto.Plan,
                dto.ExpiryString,   // يجب استخدام النص الخام، ليس الـ DateTime
                dto.Region,
                dto.Timestamp);

            try
            {
                byte[] signatureBytes = Convert.FromBase64String(dto.Signature);
                byte[] dataBytes = Encoding.UTF8.GetBytes(rawToVerify);

                // BouncyCastle يعمل على كل إصدارات .NET Framework (بعكس ImportSubjectPublicKeyInfo
                // التي تحتاج .NET Core 3.0+ أو .NET 5+)
                var publicKeyParams = ParsePemPublicKey(PublicKeyPem);

                var verifier = SignerUtilities.GetSigner("SHA-256withRSA");
                verifier.Init(forSigning: false, parameters: publicKeyParams);
                verifier.BlockUpdate(dataBytes, 0, dataBytes.Length);

                bool isValid = verifier.VerifySignature(signatureBytes);

                return isValid
                    ? SignatureValidationResult.Ok()
                    : SignatureValidationResult.Fail("RSA signature verification failed");
            }
            catch (FormatException)
            {
                return SignatureValidationResult.Fail("Signature is not valid Base64");
            }
            catch (CryptographicException ex)
            {
                return SignatureValidationResult.Fail($"Cryptographic error: {ex.Message}");
            }
            catch (InvalidCipherTextException ex)
            {
                return SignatureValidationResult.Fail($"Invalid signature format: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger?.LogError("Unexpected error during signature verification", ex, SourceName);
                return SignatureValidationResult.Fail($"Verification error: {ex.Message}");
            }
        }

        /// <summary>
        /// بناء نص التوقيع بصيغة متطابقة 1:1 مع Apps Script ResponseFactory._buildSigningPayload().
        /// أي تغيير هنا يجب أن يُزامَن مع السيرفر وإلا ستفشل كل عمليات التحقق.
        /// </summary>
        private static string BuildSigningPayload(
            string hwid, string status, string plan,
            string expiry, string region, string timestamp)
        {
            return string.Join("|",
                hwid ?? "",
                status ?? "",
                plan ?? "",
                expiry ?? "",
                region ?? "",
                timestamp ?? "");
        }

        /// <summary>
        /// تحليل Public Key بصيغة PEM باستخدام BouncyCastle.
        /// يعمل على كل إصدارات .NET Framework (بعكس ImportSubjectPublicKeyInfo).
        ///
        /// الصيغ المدعومة:
        ///   -----BEGIN PUBLIC KEY-----      (SubjectPublicKeyInfo / X.509 — الأكثر شيوعاً)
        ///   -----BEGIN RSA PUBLIC KEY-----  (PKCS#1 — قديم)
        ///
        /// OpenSSL ينتج بشكل افتراضي SubjectPublicKeyInfo، وهو ما نستخدمه.
        /// </summary>
        private static AsymmetricKeyParameter ParsePemPublicKey(string pem)
        {
            using (var reader = new StringReader(pem))
            {
                var pemReader = new PemReader(reader);
                var keyObject = pemReader.ReadObject();

                if (keyObject == null)
                    throw new CryptographicException(
                        "Failed to parse PEM: content is empty or malformed. " +
                        "Expected format: -----BEGIN PUBLIC KEY----- ... -----END PUBLIC KEY-----");

                // BouncyCastle قد يُرجع الـ key بأحد شكلين حسب صيغة PEM:
                if (keyObject is AsymmetricKeyParameter keyParam)
                    return keyParam;

                if (keyObject is RsaKeyParameters rsaParams)
                    return rsaParams;

                throw new CryptographicException(
                    $"Unexpected PEM object type: {keyObject.GetType().Name}. " +
                    "Expected RSA public key.");
            }
        }

        private void ApplyNewProfile(UserProfile profile, int code, string rawResponseJson, string signedTimestamp)
        {
            _currentUser = profile;
            _security.SetUserContext(profile);
            _state.SetLicense(LicenseSyncStatus.Succeeded, profile);

            // Persist the signed response verbatim as the offline proof — INCLUDING a verified
            // "expired/suspended" answer (D5): it overwrites any older premium proof, so going
            // offline can never revive an entitlement the server already revoked. The watermark
            // advance (D4) additionally kills restore-from-backup replays of the old file.
            PersistProof(rawResponseJson, signedTimestamp);

            _logger?.LogInfo(
                $"License Synchronized: {profile.Tier} (Status: {profile.Status})",
                SourceName);
        }

        private void HandleApiFailure(string error, int code = 0)
        {
            // A grace entitlement restored from the signed proof stays authoritative for this
            // session: report the honest CachedGrace state (amber, non-modal) instead of a Failed
            // state the UI would render as broken while everything actually works.
            if (_security.Verification == TierVerification.CachedGrace)
            {
                _state.SetLicense(LicenseSyncStatus.CachedGrace, _currentUser,
                    $"Offline entitlement in effect — live verification unavailable ({error})");
                _logger?.LogWarning(
                    $"License verification failed ({error}) — signed offline entitlement remains in effect.",
                    SourceName);
                return;
            }

            _state.SetLicense(LicenseSyncStatus.Failed, _currentUser, error);
            _logger?.LogWarning($"License verification failed: {error}", SourceName);

            if (_state.Snapshot.Origin == AddinOrigin.UserAction)
            {
                ShowSafeMessage(
                    $"Unable to verify license: {error}\nPlease check your internet connection.",
                    "License Security");
            }
        }

        private void ShowSafeMessage(string message, string title)
        {
            // Off the license pipeline's thread; DialogHelper owns presentation (never raw MessageBox).
            Task.Run(() => DialogHelper.ShowError(message, title));
        }

        // ═══════════════════════════════════════════════════════════════════════════════
        // OFFLINE ENTITLEMENT PROOF (Signed Entitlement Kernel — D1/D2/D4/D5)
        // ───────────────────────────────────────────────────────────────────────────────
        // The proof is the server's ORIGINAL signed JSON, persisted verbatim after every live
        // verification. Restore re-verifies RSA over the payload rebuilt with THIS device's HWID,
        // then asks the pure OfflineEntitlementPolicy whether the grace window still grants READ
        // access. A granted restore seeds SecurityContext as CachedGrace — which by construction
        // can never satisfy ReconciliationGate (no purge, no watermark advance).
        // ═══════════════════════════════════════════════════════════════════════════════

        private static string ProofFilePath => Path.Combine(Paths.CacheDir, ProofFileName);

        public Task InitializeFromCacheAsync()
        {
            // Stage-0 boot seed: MUST run unconditionally (the offline boot never calls
            // CheckLicenseAsync at all), MUST never throw, and does no network I/O.
            return Task.Run(() =>
            {
                try { TryRestoreFromProof(); }
                catch (Exception ex)
                {
                    _logger?.LogWarning($"Offline entitlement seed failed: {ex.Message}", SourceName);
                }
            });
        }

        /// <summary>
        /// Idempotent: acts only while the kernel is still Unverified. Returns true when a grace
        /// entitlement was granted and applied.
        /// </summary>
        private bool TryRestoreFromProof()
        {
            if (_security.Verification != TierVerification.Unverified) return false;

            try
            {
                string path = ProofFilePath;
                if (!File.Exists(path)) return false;

                var dto = JsonConvert.DeserializeObject<LicenseResponseDto>(
                    File.ReadAllText(path, Encoding.UTF8));

                if (dto == null || string.IsNullOrEmpty(dto.Signature) || string.IsNullOrEmpty(dto.Timestamp))
                {
                    DeleteProof("malformed proof (missing signature/timestamp)");
                    return false;
                }

                if (!DateTime.TryParse(dto.Timestamp, null,
                        System.Globalization.DateTimeStyles.RoundtripKind, out var signedAt))
                {
                    DeleteProof($"unparseable signed timestamp '{dto.Timestamp}'");
                    return false;
                }
                DateTime signedAtUtc = signedAt.ToUniversalTime();

                string hwid = _device.GetDeviceID();
                bool signatureValid = VerifyRsaSignature(dto, hwid).IsValid;

                // Expiry comes from the RAW signed string with explicit semantics — never
                // LicenseResponseDto.Expiry, whose DateTime.Today fallback would re-evaluate to
                // "the day of restore" on every boot. Empty = lifetime license; a non-empty but
                // unparseable value fails closed (treated as long-expired).
                bool hasExpiry = !string.IsNullOrWhiteSpace(dto.ExpiryString);
                DateTime expiryUtc = DateTime.MinValue;
                if (hasExpiry && DateTime.TryParse(dto.ExpiryString, out var parsedExpiry))
                    expiryUtc = parsedExpiry;

                bool statusActive =
                    string.Equals(dto.Status, "active", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(dto.Status, "success", StringComparison.OrdinalIgnoreCase);

                var verdict = OfflineEntitlementPolicy.Evaluate(
                    signatureValid,
                    statusActive,
                    hasExpiry,
                    expiryUtc,
                    signedAtUtc,
                    DateTime.UtcNow,
                    ReadProofWatermarkUtc());

                if (verdict != OfflineEntitlementVerdict.Grant)
                {
                    _logger?.LogWarning($"Offline entitlement REFUSED ({verdict}). Session stays at Free default.", SourceName);
                    // Tampered/copied proofs are evidence — remove them. GraceExpired/others keep the
                    // file: the next successful online verification simply overwrites it.
                    if (verdict == OfflineEntitlementVerdict.SignatureInvalid)
                        DeleteProof("RSA signature invalid — possible tampering or cross-machine copy");
                    return false;
                }

                var profile = MapDto(dto, hwid);
                profile.LastVerifiedUtc = signedAtUtc;
                _currentUser = profile;
                _security.SetOfflineContext(profile);

                DateTime graceEndsUtc = signedAtUtc.AddDays(OfflineEntitlementPolicy.GraceDays);
                _state.SetLicense(LicenseSyncStatus.CachedGrace, profile,
                    $"Offline entitlement — verified {signedAtUtc:dd MMM}, valid until {graceEndsUtc:dd MMM}");
                _logger?.LogInfo(
                    $"License restored from signed offline proof: {profile.Tier} (grace until {graceEndsUtc:yyyy-MM-dd}).",
                    SourceName);
                return true;
            }
            catch (Exception ex)
            {
                // File/JSON/IO problems degrade to the Free default — never into the license pipeline.
                _logger?.LogWarning($"Offline proof restore failed: {ex.Message}", SourceName);
                return false;
            }
        }

        private void PersistProof(string rawResponseJson, string signedTimestamp)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(rawResponseJson)) return;

                Directory.CreateDirectory(Paths.CacheDir);
                string path = ProofFilePath;
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, rawResponseJson, Encoding.UTF8);
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);

                AdvanceProofWatermark(signedTimestamp);
            }
            catch (Exception ex)
            {
                // Non-fatal: the live verification already succeeded; only offline grace is affected.
                _logger?.LogWarning($"Offline proof not persisted: {ex.Message}", SourceName);
            }
        }

        private void DeleteProof(string reason)
        {
            try
            {
                File.Delete(ProofFilePath);
                _logger?.LogWarning($"Offline proof deleted: {reason}.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"Offline proof delete failed ({reason}): {ex.Message}", SourceName);
            }
        }

        // ── Anti-rollback watermark (D4): newest signed server timestamp ever verified here. ──
        // Stored in _SYS_SYNC_STATE under a "_"-prefixed key (protected from orphan cleanup), so a
        // verified downgrade kills any restored copy of the older premium proof.

        private DateTime? ReadProofWatermarkUtc()
        {
            try
            {
                var state = _db?.GetSyncState(ProofWatermarkKey);
                if (state == null || string.IsNullOrEmpty(state.SourceVersion)) return null;
                return DateTime.TryParse(state.SourceVersion, null,
                        System.Globalization.DateTimeStyles.RoundtripKind, out var w)
                    ? w.ToUniversalTime()
                    : (DateTime?)null;
            }
            catch
            {
                // First-ever boot: _SYS_SYNC_STATE may not exist yet — no watermark is NOT a reject.
                return null;
            }
        }

        private void AdvanceProofWatermark(string signedTimestamp)
        {
            try
            {
                if (!DateTime.TryParse(signedTimestamp, null,
                        System.Globalization.DateTimeStyles.RoundtripKind, out var ts)) return;

                DateTime tsUtc = ts.ToUniversalTime();
                var current = ReadProofWatermarkUtc();
                if (current.HasValue && tsUtc <= current.Value) return;   // monotonic — never lowered

                _db?.SetSyncState(new SyncStateRecord
                {
                    EntityKey = ProofWatermarkKey,
                    SourceKey = "*",
                    SourceVersion = tsUtc.ToString("O"),
                    SyncStatus = "LICENSE_PROOF",
                    SyncedAt = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"Proof watermark not advanced: {ex.Message}", SourceName);
            }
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
                            $"[LicenseService] Server returned Status='active' but " +
                            $"ExpiryDate={p.ExpiryDate:yyyy-MM-dd} is in the past. " +
                            $"Overriding to Expired to enforce local security policy.",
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
            if (_state.Snapshot.Origin != AddinOrigin.UserAction) return null;
            return _statusBar?.BeginScope(name);
        }

        // ═══════════════════════════════════════════════════════════════════════════════
        // DATA TRANSFER OBJECTS
        // ═══════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// نتيجة التحقق من التوقيع — تُرجع سبب الفشل بدقة للتشخيص.
        /// </summary>
        private sealed class SignatureValidationResult
        {
            public bool IsValid { get; }
            public string FailureReason { get; }

            private SignatureValidationResult(bool isValid, string reason)
            {
                IsValid = isValid;
                FailureReason = reason;
            }

            public static SignatureValidationResult Ok()
                => new SignatureValidationResult(true, null);

            public static SignatureValidationResult Fail(string reason)
                => new SignatureValidationResult(false, reason);
        }

        /// <summary>
        /// استجابة السيرفر — يجب أن تطابق حقول Apps Script AuthEngine.verify() بدقة.
        /// </summary>
        private sealed class LicenseResponseDto
        {
            [JsonProperty("user")]
            public string User { get; set; }

            [JsonProperty("plan")]
            public string Plan { get; set; }

            [JsonProperty("status")]
            public string Status { get; set; }

            [JsonProperty("region")]
            public string Region { get; set; }

            // ── Expiry: نحتفظ بنسختين (نص خام للتوقيع + DateTime للمنطق) ──
            [JsonProperty("expiry")]
            public string ExpiryString { get; set; }

            /// <summary>
            /// نسخة DateTime من ExpiryString — تُستخدم في MapDto فقط.
            /// لا تستخدم هذه في بناء نص التوقيع (استخدم ExpiryString الخام).
            /// </summary>
            public DateTime? Expiry
            {
                get
                {
                    if (string.IsNullOrEmpty(ExpiryString)) return DateTime.Today;
                    if (DateTime.TryParse(ExpiryString, out var d)) return d;
                    return DateTime.Today;
                }
            }

            [JsonProperty("signature")]
            public string Signature { get; set; }

            /// <summary>
            /// ISO 8601 timestamp من السيرفر — يُستخدم لمنع replay attacks.
            /// </summary>
            [JsonProperty("timestamp")]
            public string Timestamp { get; set; }

            [JsonProperty("hwid")]
            public string Hwid { get; set; }
        }
    }
}