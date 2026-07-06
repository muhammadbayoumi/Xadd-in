using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.UI;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.UI.Commands
{
    public interface ISubscriptionCommand : IDisposable
    {
        void Initialize();
        Task ExecuteAsync();
    }

    public sealed class SubscriptionCommand : ISubscriptionCommand
    {
        private const string SourceName = "SubCommand";
        private readonly RibbonButton _btn;
        private readonly ILicenseService _license;
        private readonly INetworkMonitor _network;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly ILoggerService _logger;
        private readonly IIconService _iconService;

        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly string _hwid;
        private readonly string _pcName;

        public SubscriptionCommand(
            RibbonButton button,
            ILicenseService license,
            INetworkMonitor network,
            IAddinState state,
            IStatusBarService statusBar,
            IDeviceFingerprintService device,
            ILoggerService logger,
            IIconService iconService)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _license = license ?? throw new ArgumentNullException(nameof(license));
            _network = network ?? throw new ArgumentNullException(nameof(network));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _statusBar = statusBar ?? throw new ArgumentNullException(nameof(statusBar));
            _logger = logger;
            _iconService = iconService ?? throw new ArgumentNullException(nameof(iconService)); // ← السطر الجديد هنا

            _hwid = (device != null) ? device.GetDeviceID() : "N/A";
            _pcName = Environment.MachineName;

            // الاشتراك في أحداث تغيير الحالة
            _state.Changed += OnStateChanged;

            // التحديث الأولي للواجهة
            RefreshUi(_state.Snapshot);
        }

        public void Initialize()
        {
            Task.Run(async () => {
                try { await _license.CheckLicenseAsync().ConfigureAwait(false); }
                catch (Exception ex) { _logger?.LogDebug($"Background license refresh failed: {ex.Message}", "Subscription"); }
            });
        }

        public async Task ExecuteAsync()
        {
            _state.SetLicense(LicenseSyncStatus.Running);
            using (_state.BeginUserAction())
            {
                if (!await _gate.WaitAsync(0)) return;

                using (var scope = _statusBar.BeginScope("Subscription"))
                {
                    try
                    {
                        _logger?.LogInfo("Manual subscription sync initiated.");
                        //_state.SetDataSync(LicenseSyncStatus.Running);
                        _state.SetLicense(LicenseSyncStatus.Running);

                        // 1. فحص الشبكة
                        //scope.Update("Connectivity", "Checking server availability...");
                        await _network.RequestProbeAsync(userInvoked: true).ConfigureAwait(false);

                        if (!_state.Snapshot.IsOnline)
                        {
                            _state.SetLicense(LicenseSyncStatus.Failed);
                            DialogHelper.ShowError(
                                "Unable to reach the licensing server.\n\n" +
                                "Please check your internet connection and try again.",
                                "Connection Failed");
                            // لا نستدعي Complete هنا لأن الحالة فاشلة، الـ Dispose سيقوم بالتنظيف العادي
                            return;
                        }

                        // 2. فحص الرخصة
                        //scope.Update("Authentication", "Verifying subscription status...");
                        // LicenseService is the SOLE writer of the license outcome (Succeeded /
                        // Failed / CachedGrace) — an unconditional Succeeded here used to mark a
                        // FAILED check as verified, which is exactly the spoof the deletion gate
                        // was moved to SecurityContext.IsTierVerified to survive.
                        await _license.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(false);

                        var snap = _state.Snapshot;
                        var user = snap.User;

                        // 3. معالجة النتائج وعرض الـ Dialogs
                        if (snap.IsLicenseActive)
                        {
                            DialogHelper.ShowInfo(
                                $"Welcome, {user.RegisteredName}!\n\n" +
                                $"Plan: {user.Tier}\n" +
                                $"Region: {FormatRegion(user.RegionCode)}\n" +
                                $"Expires: {FormatDate(user.ExpiryDate)}\n\n" +
                                "Your subscription is active and all features are available.",
                                "Subscription Active");

                            // بعد إغلاق النافذة، نعلن النجاح النهائي في شريط الحالة
                            //scope.Complete("Account Synchronized.");
                        }
                        else if (user.Status == LicenseStatus.Expired)
                        {
                            DialogHelper.ShowWarning(
                                $"The subscription for {user.RegisteredName} expired on {FormatDate(user.ExpiryDate)}.\n\n" +
                                "Please renew to restore access to your plan features.",
                                "Subscription Expired");
                            // رسالة نهاية تعبر عن حالة انتهاء الصلاحية
                            scope.Complete("Subscription Expired.");
                        }
                        else
                        {
                            CopyHwidToClipboard();
                            DialogHelper.ShowWarning(
                                "This device is not registered.\n\n" +
                                "Your Device ID has been copied to the clipboard.\n" +
                                "Please send it to support to activate your license.",
                                "Activation Required");

                            // رسالة نهاية تعبر عن الحاجة للتفعيل
                            scope.Complete("Activation Required.");
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogError("Sync pipeline crashed", ex);
                        _state.SetLicense(LicenseSyncStatus.Failed);
                        // في حالة الخطأ الجسيم، سيقوم الـ Dispose في الـ using بمسح شريط الحالة
                    }
                    finally
                    {
                        // أضف هذا السطر لضمان فتح الزر مرة أخرى إذا فشلت العملية أو لم تكتمل
                        // إذا كانت الحالة لا تزال Running عند الوصول إلى هنا، فهذا يعني وجود مشكلة، فنعديدها لـ Idle
                        if (_state.Snapshot.LicenseCheck.Status == LicenseSyncStatus.Running)
                        {
                            _state.SetLicense(LicenseSyncStatus.Idle);
                        }

                        _gate.Release();
                    }
                }
            }
        }

        private void OnStateChanged(AddinSnapshot snap)
        {
            // لا حاجة لـ Post — AddinState.Notify يضمن التنفيذ على UI Thread
            RefreshUi(snap);
        }

        private void RefreshUi(AddinSnapshot snap)
        {
            try
            {
                // Gate on the License LANE only (2-A) — enables as soon as the license check finishes
                // its first pass, without waiting for the whole boot pipeline.
                _btn.Enabled = snap.CanUseLicense;
                var user = snap.User;

                // 1. حفظ النص القديم للمقارنة لاحقاً
                string oldLabel = _btn.Label;

                // متغيرات مؤقتة لتخزين القيم الجديدة
                string newLabel = oldLabel;
                string newScreenTip = _btn.ScreenTip;

                // 2. تحديد النص الجديد بناءً على الحالة (نغير المتغيرات فقط)
                bool isInitialCheckPending = snap.IsOnline && snap.LicenseCheck.UtcTime == DateTime.MinValue;

                if (snap.IsBusy || snap.LicenseCheck.Status == LicenseSyncStatus.Running || isInitialCheckPending)
                {
                    newLabel = "License";
                    newScreenTip = "Updating Status";
                }
                else if (!snap.IsOnline)
                {
                    newLabel = "Offline";
                    newScreenTip = "Network Connection Required";
                }
                else if (snap.IsLicenseActive)
                {
                    newLabel = user.Tier.ToString();
                    newScreenTip = "Licensed: " + user.RegisteredName;
                }
                else if (user.Status == LicenseStatus.Expired)
                {
                    newLabel = "Expired";
                    newScreenTip = "Subscription Ended";
                }
                else
                {
                    newLabel = "Subscribe";
                    newScreenTip = "Activation Required";
                }

                // 3. تطبيق القيم الجديدة على الزر
                _btn.Label = newLabel;
                _btn.ScreenTip = newScreenTip;

                // 4. التحديث الموجه: إذا تغير النص الفعلي، نحدث الأيقونة فوراً!
                if (oldLabel != newLabel)
                {
                    if (_iconService != null && _iconService.IsManifestLoaded)
                    {
                        _iconService.RefreshIconForControl(_btn, _btn.Name);
                    }
                }

                _btn.SuperTip = BuildDetailedSuperTip(snap);
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"Failed to refresh Subscription UI: {ex.Message}");
            }
        }

        private string BuildDetailedSuperTip(AddinSnapshot snap)
        {
            var user = snap.User;
            string netStatus = snap.IsOnline ? "Online" : "Offline";

            // جلب وقت آخر محاولة فحص من محرك الحالة
            string lastCheckStr = snap.LicenseCheck.UtcTime > DateTime.MinValue
                ? snap.LicenseCheck.UtcTime.ToLocalTime().ToString("dd MMM, hh:mm:tt")
                : "Never";

            if (snap.IsBusy)
                return "Connecting to Secure Server...\n\nPlease wait while we verify your account entitlements.";
            string info = $"Workstation: {_pcName}\n\n" +
                          $"Account: {user.RegisteredName}\n" +
                          $"Tier: {user.Tier}\n" +
                          $"Region: " + FormatRegion(user.RegionCode) + "\n" +   // ← السطر الجديد
                          $"Expiry: {FormatDate(user.ExpiryDate)}\n\n" +
                          $"Network: {netStatus}\n" +
                          $"Device ID: {_hwid}\n" +
                          $"Last Sync: {lastCheckStr}\n\n";

            if (!snap.IsOnline)
                return info + "⚠️ CONNECTION ERROR: Check your internet and click to retry.";

            if (snap.IsLicenseActive)
                return info + "Click to manually refresh your subscription status.";

            if (user.Status == LicenseStatus.Expired)
                return info + "⚠️ EXPIRED: Your access has ended. Click to check for renewal.";

            return info + "Click here to activate your license or copy your Device ID.";
        }

        private string FormatDate(DateTime? date)
        {
            // التنسيق المطلوب: 28 December 2025
            return date.HasValue ? date.Value.ToString("dd MMMM yyyy") : "Lifetime";
        }

        // استبدل ميثود ShowManagedDialog بالكامل في أسفل الكلاس
        private void ShowManagedDialog(string title, string content, MessageBoxIcon icon)
        {
            DialogHelper.ShowMessage(content, title, icon);
        }

        private void CopyHwidToClipboard()
        {
            var t = new Thread(() => {
                try { Clipboard.SetText(_hwid); }
                catch { /* intentional: clipboard can be locked by another app — copy is best-effort */ }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        // ── Helpers ───────────────────────────────────────────────────────────────

        /// <summary>
        /// تحويل رمز المنطقة إلى نص مقروء مع Emoji مناسب.
        /// "GLOBAL" أو فارغ → "🌍 Global"
        /// "EG"             → "🇪🇬 Egypt (EG)"
        /// "SA"             → "🇸🇦 Saudi Arabia (SA)"
        /// أي رمز آخر      → "📍 XX"
        /// </summary>
        private static string FormatRegion(string regionCode)
        {
            if (string.IsNullOrWhiteSpace(regionCode)) return "🌍 Global";

            switch (regionCode.ToUpperInvariant())
            {
                case "GLOBAL": return "🌍 Global";
                case "EG": return "🇪🇬 Egypt (EG)";
                case "SA": return "🇸🇦 Saudi Arabia (SA)";
                case "AE": return "🇦🇪 UAE (AE)";
                case "KW": return "🇰🇼 Kuwait (KW)";
                case "QA": return "🇶🇦 Qatar (QA)";
                case "BH": return "🇧🇭 Bahrain (BH)";
                case "JO": return "🇯🇴 Jordan (JO)";
                case "LB": return "🇱🇧 Lebanon (LB)";
                default: return "📍 " + regionCode.ToUpperInvariant();
            }
        }
        public void Dispose()
        {
            _state.Changed -= OnStateChanged;
            _gate.Dispose();
        }
    }
}