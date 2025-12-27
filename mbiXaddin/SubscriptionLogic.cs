using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Office.Tools.Ribbon;
using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.UI;

namespace mbiXaddin.UI.Commands
{
    /// <summary>
    /// Contract for the Subscription Command.
    /// </summary>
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

        private readonly SynchronizationContext _uiContext;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly string _hwid;

        public SubscriptionCommand(
            RibbonButton button,
            ILicenseService license,
            INetworkMonitor network,
            IAddinState state,
            IStatusBarService statusBar,
            IDeviceFingerprintService device,
            ILoggerService logger)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _license = license ?? throw new ArgumentNullException(nameof(license));
            _network = network ?? throw new ArgumentNullException(nameof(network));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _statusBar = statusBar ?? throw new ArgumentNullException(nameof(statusBar));
            _logger = logger;

            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            _hwid = device.GetDeviceID() ?? "N/A";

            // Subscribe to global state changes
            _state.Changed += OnStateChanged;

            // Initial UI Sync
            RefreshUi(_state.Snapshot);
        }

        public void Initialize()
        {
            // Background silent check on startup
            _ = Task.Run(async () => {
                try { await _license.CheckLicenseAsync().ConfigureAwait(false); } catch { }
            });
        }

        public async Task ExecuteAsync()
        {
            using (_state.BeginUserAction()) // تفعيل سياق تفاعل المستخدم (يظهر الـ StatusBar)
            {
                // منع النقرات المتعددة أثناء المعالجة
                if (!await _gate.WaitAsync(0)) return;

                try
                {
                    _logger?.LogInfo("User requested manual subscription sync.");

                    // 1. القفل اليدوي الصريح (The Atomic Lock)
                    // نضع حالة المزامنة على Running فوراً. 
                    // هذا يضمن أن خاصية IsBusy في النظام ستظل True مهما تغيرت حالة الشبكة.
                    _state.SetSync(SyncStatus.Running);

                    // 2. فحص الاتصال (بما أننا في UserAction، سيظهر التقدم للمستخدم)
                    _statusBar.SetMessage("Re-checking network status...");
                    await _network.RequestProbeAsync(userInvoked: true).ConfigureAwait(false);

                    // حتى لو انتهى فحص الشبكة هنا، الزر سيظل معطلاً (Disabled) لأننا لم نغير حالة Sync بعد
                    if (!_state.Snapshot.IsOnline)
                    {
                        // إرجاع الحالة إلى Failed لفك قفل الزر قبل عرض الرسالة
                        _state.SetSync(SyncStatus.Failed);

                        ShowManagedDialog("Connectivity Required",
                            "A stable internet connection is needed to verify your subscription tier.\n\n" +
                            "Please check your cables/WiFi and try again.", MessageBoxIcon.Warning);
                        return;
                    }

                    // 3. فحص الرخصة (تحديث البيانات من السيرفر)
                    _statusBar.SetMessage("Synchronizing plan with secure server...");
                    await _license.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(false);

                    // 4. فك القفل النهائي (The Atomic Unlock)
                    // الآن فقط، نضع الحالة على Succeeded. في هذه اللحظة فقط سيصبح الزر Enabled
                    _state.SetSync(SyncStatus.Succeeded);

                    var snap = _state.Snapshot;
                    if (snap.IsLicenseActive)
                    {
                        ShowManagedDialog("Subscription Verified",
                            $"🌟 Welcome, {snap.License.User.RegisteredName}!\n\n" +
                            $"Plan: {snap.License.User.Tier}\n" +
                            $"Expires: {snap.License.User.ExpiryDate?.ToShortDateString() ?? "Lifetime"}\n\n" +
                            "All premium features are fully unlocked.", MessageBoxIcon.Information);
                    }
                    else
                    {
                        ShowManagedDialog("Activation Required",
                            "No active license found for this device.\n\n" +
                            "Your Device ID has been copied to clipboard. Please send it to support for activation.", MessageBoxIcon.Exclamation);
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Manual sync failed", ex);
                    // ضمان فك القفل في حالة حدوث خطأ غير متوقع
                    _state.SetSync(SyncStatus.Failed);
                }
                finally
                {
                    _gate.Release();
                }
            }
        }

        private void OnStateChanged(AddinSnapshot snap)
        {
            // Marshal UI updates to the Excel Main Thread
            _uiContext.Post(_ => RefreshUi(snap), null);
        }

        private void RefreshUi(AddinSnapshot snap)
        {
            try
            {
                // 1. التعطيل المركزي (الزر يتبع حالة انشغال النظام أو عدم التهيئة)
                _btn.Enabled = !snap.IsBusy;

                var user = snap.License.User;

                // 2. فحص هل الرخصة "جاهزة تماماً للعرض"؟
                bool isLicenseReady = snap.IsLicenseActive && user.Tier != LicenseTier.Free;

                if (snap.IsBusy)
                {
                    // نستخدم "Syncing..." فقط إذا كان هناك تقدم فعلي
                    _btn.Label = "Syncing...";
                }
                else if (isLicenseReady)
                {
                    // الانتقال المباشر للباقة: 🌟 Premium / 🌟 Standard
                    _btn.Label = $"🌟 {user.Tier}";
                    _btn.ScreenTip = $"Licensed to: {user.RegisteredName}";
                }
                else
                {
                    // الحالة الافتراضية إذا لم تكن هناك رخصة أو فشل الفحص
                    _btn.Label = "Activate";
                    _btn.ScreenTip = "Subscription Required";
                }

                _btn.SuperTip = BuildDetailedSuperTip(snap);
            }
            catch { }
        }

        private string BuildDetailedSuperTip(AddinSnapshot snap)
        {
            var user = snap.License.User;
            string netStatus = snap.IsOnline ? "Online ✅" : "Offline ❌";

            if (snap.IsBusy)
                return "Connecting to Server...\n\nUpdating your credentials and subscription tier. This only takes a few seconds.";

            if (snap.IsLicenseActive)
            {
                return $"Plan: {user.Tier}\n" +
                       $"User: {user.RegisteredName}\n" +
                       $"Expires: {user.ExpiryDate?.ToShortDateString() ?? "Lifetime"}\n" +
                       $"Region: {user.RegionCode}\n" +
                       $"Connectivity: {netStatus}\n\n" +
                       $"Device ID: {_hwid}\n\n" +
                       "Click to view details or re-sync your account.";
            }

            return $"Plan: Free / Unactivated\n" +
                   $"Connectivity: {netStatus}\n" +
                   $"Status: {snap.GetStatusDescription()}\n\n" +
                   "Access Restricted: Unlock automated tools and premium features by activating your license.\n\n" +
                   "Click here to attempt activation or copy your Device ID.";
        }

        private void ShowManagedDialog(string title, string content, MessageBoxIcon icon)
        {
            // 1. Indicate in StatusBar that a dialog is waiting
            _statusBar.SetMessage("Action Required: Please check the dialog box...");

            // 2. Safe Clipboard copy (STA Thread)
            var t = new Thread(() => { try { Clipboard.SetText(_hwid); } catch { } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();

            // 3. Show Modal Dialog
            MessageBox.Show(content, title, MessageBoxButtons.OK, icon);

            // 4. Clear status
            _statusBar.Clear();
        }

        public void Dispose()
        {
            _state.Changed -= OnStateChanged;
            _gate.Dispose();
        }
    }
}