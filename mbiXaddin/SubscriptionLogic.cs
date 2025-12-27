/* ========================================================================================================
 * CLASS: SubscriptionCommand (UI.Commands)
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة التصميمية:
 * 1. Reactive UI: الزر عبارة عن انعكاس لحظي لحالة النظام المركزية (AddinState).
 * 2. Scoped Action: استخدام BeginUserAction لضمان ظهور الـ StatusBar وتوجيهه للمستخدم.
 * 3. Thread Safety: تحديث واجهة الريبون من خلال خيط الواجهة الرئيسي حصراً.
 * 4. Logic Fix: إصلاح أخطاء مقارنة الكائنات بالـ Enums لضمان استقرار الكود.
 * ======================================================================================================== */

using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Office.Tools.Ribbon;
using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Security;

namespace mbiXaddin.UI.Commands
{
    public interface ISubscriptionCommand : IDisposable
    {
        void Initialize();
        Task ExecuteAsync();
    }

    public sealed class SubscriptionCommand : ISubscriptionCommand
    {
        private const string SourceName = "SubscriptionCmd";

        private readonly RibbonButton _btn;
        private readonly ILicenseService _license;
        private readonly IDeviceFingerprintService _device;
        private readonly ILoggerService _logger;
        private readonly IAddinState _state;

        private readonly SynchronizationContext _uiContext;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly string _hwid;

        public SubscriptionCommand(
            RibbonButton button,
            ILicenseService license,
            IDeviceFingerprintService device,
            ILoggerService logger,
            IAddinState state)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _license = license ?? throw new ArgumentNullException(nameof(license));
            _device = device ?? throw new ArgumentNullException(nameof(device));
            _logger = logger;
            _state = state ?? throw new ArgumentNullException(nameof(state));

            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            _hwid = _device.GetDeviceID() ?? "N/A";

            // الاشتراك في محرك الحالة المركزي
            _state.Changed += OnStateChanged;

            // الرسم الأولي بناءً على الحالة الحالية
            RefreshUi(_state.Snapshot); // استخدام .Snapshot لضمان جلب أحدث لقطة
        }

        public void Initialize()
        {
            // فحص الرخصة عند بدء التشغيل بصمت في الخلفية
            Task.Run(async () => {
                try
                {
                    await _license.CheckLicenseAsync(forceRefresh: false).ConfigureAwait(false);
                }
                catch { /* الأخطاء يتم معالجتها داخل خدمة الرخصة وتحديث الحالة تلقائياً */ }
            });
        }

        public async Task ExecuteAsync()
        {
            // 1. تفعيل وضع "فعل المستخدم" (UserAction) لإظهار الـ StatusBar
            using (_state.BeginUserAction())
            {
                // منع التكرار عند الضغط المتعدد
                if (!await _gate.WaitAsync(0)) return;

                try
                {
                    var snap = _state.Snapshot;

                    // 2. إذا كان الاشتراك نشطاً، نعرض المعلومات فقط
                    if (snap.License.User.Status == LicenseStatus.Active)
                    {
                        ShowInfoDialog(snap.License.User);
                        return;
                    }

                    // 3. التحقق من الاتصال (تصحيح الخطأ CS0019)
                    if (snap.Connectivity.Status == ConnectivityStatus.Offline)
                    {
                        PromptOfflineActivation();
                        return;
                    }

                    // 4. طلب تحديث الرخصة فورياً مع عرض التقدم في الـ StatusBar
                    await _license.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(false);

                    // 5. التحقق من النتيجة النهائية بعد الطلب
                    if (_state.Snapshot.License.User.Status != LicenseStatus.Active)
                    {
                        PromptActivationRequired();
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Subscription button action failed.", ex, SourceName);
                }
                finally
                {
                    _gate.Release();
                }
            }
        }

        // =====================================================================================
        // UI RENDERING (التفاعل مع الواجهة)
        // =====================================================================================

        private void OnStateChanged(AddinSnapshot snap)
        {
            // ضمان تحديث أزرار الريبون على خيط إكسل الرئيسي حصراً
            _uiContext.Post(_ => RefreshUi(snap), null);
        }

        private void RefreshUi(AddinSnapshot snap)
        {
            try
            {
                // أ. تعطيل/تفعيل الزر بناءً على انشغال النظام
                _btn.Enabled = !snap.IsBusy;

                // ب. تحديث شكل الزر حسب حالة الرخصة
                var user = snap.License.User;
                if (user.Status == LicenseStatus.Active)
                {
                    _btn.Label = $"🌟 {user.Tier}";
                    _btn.ScreenTip = $"Licensed to: {user.RegisteredName}";
                }
                else
                {
                    _btn.Label = "Activate";
                    _btn.ScreenTip = "Full Access Required";
                }

                // ج. تحديث الـ SuperTip الذكي (الذي يشرح للمستخدم ماذا يحدث الآن)
                _btn.SuperTip = BuildDetailedTip(snap);
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"UI Refresh skipped: {ex.Message}", SourceName);
            }
        }

        private string BuildDetailedTip(AddinSnapshot snap)
        {
            var user = snap.License.User;
            var statusMsg = snap.GetStatusDescription();

            if (user.Status == LicenseStatus.Active)
            {
                return $"Status: Active ✅\nPlan: {user.Tier}\nRegion: {user.RegionCode}\nExpiry: {user.ExpiryDate?.ToShortDateString() ?? "Lifetime"}\n\nID: {_hwid}";
            }

            return $"Current State: {statusMsg}\n\nClick to copy your Device ID and activate premium features.";
        }

        // =====================================================================================
        // DIALOGS
        // =====================================================================================

        private void ShowInfoDialog(UserProfile user)
        {
            var msg = $"✅ ACCOUNT ACTIVE\n\nUser: {user.RegisteredName}\nPlan: {user.Tier}\nRegion: {user.RegionCode}\nDevice: {_hwid}";
            MessageBox.Show(msg, "Subscription Details", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void PromptOfflineActivation()
        {
            CopyIdToClipboard();
            MessageBox.Show("⚠️ OFFLINE\n\nYour Device ID is copied to clipboard. Please connect to internet to verify license.", "No Connection", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void PromptActivationRequired()
        {
            CopyIdToClipboard();
            MessageBox.Show($"⚠️ ACTIVATION REQUIRED\n\nPlease send this ID to support:\n{_hwid}", "License Required", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
        }

        private void CopyIdToClipboard()
        {
            var t = new Thread(() => { try { Clipboard.SetText(_hwid); } catch { } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        public void Dispose()
        {
            _state.Changed -= OnStateChanged;
            _gate.Dispose();
        }
    }
}