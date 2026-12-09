using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.UI;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Network;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.UI;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Collections.Generic;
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
        private readonly RibbonButton _btn;
        private readonly ILicenseService _license;
        private readonly INetworkMonitor _network;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly ILoggerService _logger;
        private readonly IIconService _iconService;
        // Narrow Core capability (IRemoteTextFetcher) — used only to refresh the license-plans catalog.
        private readonly IRemoteTextFetcher _http;

        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        /// <summary>
        /// The consecutive-click window. Shared with the other four buttons (ClickThrottle); the phrase
        /// and log label are bound here, beside the button.
        /// </summary>
        private readonly ClickThrottle _throttle =
            new ClickThrottle("checked your subscription", "Subscription check");

        private readonly string _hwid;
        private readonly string _pcName;

        // Captured during construction (Ribbon load → UI thread) so the activation dialog, which is
        // shown from an off-UI-thread async continuation, can be marshalled back onto the UI/STA thread.
        private readonly SynchronizationContext _uiContext;

        // Single COM adapter for this button — applies views on change and refreshes the icon (7-A/14-A).
        private readonly RibbonButtonApplier _applier;

        public SubscriptionCommand(
            RibbonButton button,
            ILicenseService license,
            INetworkMonitor network,
            IAddinState state,
            IStatusBarService statusBar,
            IDeviceFingerprintService device,
            ILoggerService logger,
            IIconService iconService,
            IRemoteTextFetcher http = null)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _license = license ?? throw new ArgumentNullException(nameof(license));
            _network = network ?? throw new ArgumentNullException(nameof(network));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _statusBar = statusBar ?? throw new ArgumentNullException(nameof(statusBar));
            _logger = logger;
            _iconService = iconService ?? throw new ArgumentNullException(nameof(iconService)); // ← the new line here
            _http = http; // optional — used only to refresh the license-plans catalog in the background

            _hwid = (device != null) ? device.GetDeviceID() : "N/A";
            _pcName = Environment.MachineName;

            // We are on the UI thread here (Ribbon load). Fall back to a WinForms context so the
            // dialog still shows if this is ever constructed off-thread (e.g. in a test host).
            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

            // Build the COM applier before the first render so RefreshUi can push through it.
            _applier = new RibbonButtonApplier(_btn, _btn.Name, _iconService, _logger);

            // Subscribe to state changes, then do the initial render.
            _state.Changed += OnStateChanged;
            RefreshUi(_state.Snapshot);
        }

        public void Initialize()
        {
            Task.Run(async () => {
                try { await _license.CheckLicenseAsync().ConfigureAwait(false); }
                catch (Exception ex) { _logger?.LogDebug($"Background license refresh failed: {ex.Message}", "Subscription"); }
            });

            // No plans prefetch here any more. The plans are read live in ExecuteAsync, in the moment
            // before the activation dialog opens, because prices change and a remembered one shown to
            // somebody about to pay is worse than none. Warming a cache nobody reads would be waste.
        }

        public async Task ExecuteAsync()
        {
            using (_state.BeginUserAction(BootLane.License))
            {
                // Bail out BEFORE touching license state. Previously Running was set before the gate,
                // so an early return here left the license stuck in Running (the reset finally lives
                // inside the scope below, which this return never reaches).
                if (!await _gate.WaitAsync(0))
                {
                    _logger?.LogWarning(
                        "Subscription click ignored — this button is already working.", "Subscription");
                    return;
                }

                // THE GATE IS HELD FROM HERE. The try opens the moment it is taken so the finally at
                // the bottom is the ONE place that releases it — on every path, including the throttle
                // return just below. Each early return used to carry its own _gate.Release(), which was
                // correct but left the next early return anyone adds one line away from leaking the gate
                // and killing the button for the rest of the Excel session.
                try
                {

                    // Same throttle as the other four. A licence check is a full network round trip and
                    // returns quickly, so without this a user can fire one per click.
                    if (_throttle.ShouldRefuse(out ClickRefusal refusal))
                    {
                        _logger?.LogWarning(refusal.LogMessage, "Subscription");
                        DialogHelper.Say(refusal.Copy);
                        return;
                    }

                    using (var scope = _statusBar.BeginScope("Subscription"))
                    {
                        try
                        {
                            _logger?.LogInfo("Manual subscription sync initiated.");
                            _state.SetLicense(LicenseSyncStatus.Running);

                            // 1. Network check
                            // 18-A: ConfigureAwait(TRUE), like AssetCommand, IconCommand and UpdateCommand.
                            // The offline box below, the account card, the expiry warning and the activation
                            // dialog are all modal WinForms windows parented to Excel. On
                            // ConfigureAwait(false) they were raised from a thread-pool thread — which is
                            // why this file grew SendToUi, used for the activation dialog and for none of
                            // the others. Resuming on the UI thread is the fix those three needed.
                            await _network.RequestProbeAsync(userInvoked: true).ConfigureAwait(true);

                            if (!_state.Snapshot.IsOnline)
                            {
                                _state.SetLicense(LicenseSyncStatus.Failed);

                                // Was the only one of the five to call being offline an ERROR, with its own
                                // title. Being offline is not a failure of the add-in, and a red box for the
                                // fact four neighbours reported in yellow is the drift this shared copy
                                // exists to end.
                                DialogHelper.Say(CommandDialogCopy.Offline(
                                    "verify your subscription",
                                    "Your current plan stays active on this device in the meantime."));
                                // We don't call Complete here because the state is Failed; Dispose will perform the normal cleanup
                                return;
                            }

                            // STAMP HERE: the run has PROCEEDED past the connectivity abort. IconCommand has always stamped here —
                            // only once a sync attempt actually goes ahead — and the other four stamped on entry, so a
                            // click turned away offline still started the clock and refused the user's next, legitimate
                            // click for a run that never happened. Worse, the refusal then said the button HAD just done
                            // the work. All five now stamp where the work begins.
                            _throttle.Stamp();

                            // 2. License check
                            // LicenseService is the SOLE writer of the license outcome (Succeeded /
                            // Failed / CachedGrace) — an unconditional Succeeded here used to mark a
                            // FAILED check as verified, which is exactly the spoof the deletion gate
                            // was moved to SecurityContext.IsTierVerified to survive.
                            // 18-A: TRUE — the three dialogs below are modal and parented to Excel.
                            // See the note on the probe await above.
                            await _license.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(true);

                            var snap = _state.Snapshot;
                            var user = snap.User;

                            // 3. Handle the results and show the Dialogs
                            if (snap.IsLicenseActive)
                            {
                                // KEPT as an account card, by the owner's decision. This is the one dialog
                                // of the five that is not "nothing to report" — the user clicks precisely to
                                // SEE these values, and nothing else in the add-in surfaces them. Only the
                                // exclamation mark went, to match the register of the other four.
                                DialogHelper.ShowInfo(
                                    $"Welcome, {user.RegisteredName}\n\n" +
                                    $"Plan: {user.Tier}\n" +
                                    $"Region: {FormatRegion(user.RegionCode)}\n" +
                                    $"Expires: {FormatDate(user.ExpiryDate)}\n\n" +
                                    "Your subscription is active and all features are available.",
                                    "Subscription active");
                            }
                            else if (user.Status == LicenseStatus.Expired)
                            {
                                DialogHelper.ShowWarning(
                                    $"The subscription for {user.RegisteredName} expired on {FormatDate(user.ExpiryDate)}.\n\n" +
                                    "Please renew to restore access to your plan features.",
                                    "Subscription Expired");
                                // A completion message reflecting the expired state
                                scope.Complete("Subscription Expired.");
                            }
                            else
                            {
                                // Device not registered → show the activation dialog (HWID + plan + Copy/Send/website).
                                //
                                // The plans are read live every time the dialog opens — nothing is cached,
                                // because the owner edits prices whenever they like and a remembered price put
                                // in front of somebody about to pay is worse than no price at all.
                                //
                                // STARTED, NOT AWAITED. Awaiting it here is what put a six-second stall in
                                // front of the user, and it was measured: plans.json is served by
                                // raw.githubusercontent.com, which answers 503 under load, and the retry
                                // backoff (~2s then ~4s) outran the six-second patience budget this call used
                                // to impose — so the wait always ended in an empty picker anyway. The dialog
                                // now opens immediately and fills its picker when the read lands, which also
                                // lets all three attempts finish instead of being cut off mid-schedule.
                                var plansTask = LicensePlanCatalog.FetchAsync(
                                    _http, Endpoints.PlansUri.AbsoluteUri, _logger);

                                ShowActivationDialog(plansTask);

                                // A completion message reflecting the need for activation
                                scope.Complete("Activation Required.");
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger?.LogError("Sync pipeline crashed", ex);
                            _state.SetLicense(LicenseSyncStatus.Failed);
                            // In the event of a fatal error, the Dispose in the using will clear the status bar
                        }
                        finally
                        {
                            // Add this line to ensure the button is unlocked again if the operation fails or does not complete
                            // If the state is still Running when we reach here, it means there is a problem, so we reset it to Idle
                            if (_state.Snapshot.LicenseCheck.Status == LicenseSyncStatus.Running)
                            {
                                _state.SetLicense(LicenseSyncStatus.Idle);
                            }

                            // The gate is NOT released here any more — the outer finally owns it, so
                            // that every path out of this method releases it exactly once.
                        }
                    }
                }
                finally
                {
                    // One release, every path. See the note where the try opens.
                    _gate.Release();
                }
            }
        }

        private void OnStateChanged(AddinSnapshot snap)
        {
            // No need for Post — AddinState.Notify guarantees execution on the UI Thread
            RefreshUi(snap);
        }

        private void RefreshUi(AddinSnapshot snap)
        {
            try
            {
                var user = snap.User ?? new UserProfile();

                // The LABEL is derived from license-lane facts only (via IsLicensePending) — never the
                // global boot-busy flag — so the tier shows the instant the verdict lands (bug fix, 1-A).
                // The ENABLE gate (CanUseLicense) keeps the button locked until the data lane is ready
                // (2-A), so a click cannot race the boot data sync.
                // Pass the CHECK OUTCOME (verified/grace/failed) so the label is honest about HOW we
                // know the tier — not just whether a profile is active (L-1/L-2).
                var status = snap.LicenseCheck.Status;
                // MOCK (#225 SF1 a, stage 4 of 2026-12-09; never merges): "licence=failed|offline" in the live file
                // draws the button as a failed check online, or an offline one, with no usable entitlement would.
                string mockLicence = StudyMockLive.Licence;
                bool mockFailed = string.Equals(mockLicence, "failed", StringComparison.OrdinalIgnoreCase);
                bool mock = mockFailed || string.Equals(mockLicence, "offline", StringComparison.OrdinalIgnoreCase);
                var view = LicenseButtonView.From(
                    blocked: snap.IsBlockedByRequiredUpdate,
                    pending: !mock && snap.IsLicensePending,
                    online: mock ? mockFailed : snap.IsOnline,
                    licenseActive: !mock && snap.IsLicenseActive,
                    verified: !mock && status == LicenseSyncStatus.Succeeded,
                    grace: !mock && status == LicenseSyncStatus.CachedGrace,
                    failed: mock ? mockFailed : status == LicenseSyncStatus.Failed,
                    suspended: !mock && user.Status == LicenseStatus.Suspended,
                    expired: !mock && user.Status == LicenseStatus.Expired,
                    tierName: user.Tier.ToString(),
                    registeredName: user.RegisteredName,
                    enabled: snap.CanUseLicense);

                // SuperTip stays command-side (cosmetic, formatted). The applier writes only on change.
                _applier.Apply(view, BuildDetailedSuperTip(snap));
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"Failed to refresh Subscription UI: {ex.Message}");
            }
        }

        private string BuildDetailedSuperTip(AddinSnapshot snap)
        {
            // FIRST, like the label — and like the three sibling buttons, all of which lead with the
            // lock sentence. Without this the button read "License Locked", was disabled, and its
            // tooltip still showed the whole account panel ending in "Click to manually refresh" — a
            // call to action on a control that cannot be clicked, with no mention of the lock at all.
            if (snap.IsBlockedByRequiredUpdate)
                return "A required add-in update must be installed before licence actions are available.";

            var user = snap.User;
            string netStatus = snap.IsOnline ? "Online" : "Offline";

            // Fetch the time of the last check attempt from the state engine.
            // "hh:mm tt", not "hh:mm:tt" — the stray colon rendered "03:15:PM" on this button while
            // every other tooltip in the same ribbon group printed "03:15 PM".
            string lastCheckStr = snap.LicenseCheck.UtcTime > DateTime.MinValue
                ? snap.LicenseCheck.UtcTime.ToLocalTime().ToString("dd MMM, hh:mm tt")
                : "Never";

            // Lane-scoped, like the label this SuperTip is supposed to match. The global IsBusy stays
            // true for the whole boot, so this claimed "Connecting to Secure Server..." while the icon
            // or asset lane was downloading and the licence lane had long since finished — a tooltip
            // describing another lane's work on a button that was already enabled and telling the truth.
            if (snap.LicenseCheck.Status == LicenseSyncStatus.Running)
                return "Connecting to Secure Server...\n\nPlease wait while we verify your account entitlements.";

            // Honest verification state (mirrors LicenseButtonView): live-verified, offline grace proof,
            // a failed re-check, or never checked yet.
            string verification;
            switch (snap.LicenseCheck.Status)
            {
                case LicenseSyncStatus.Succeeded: verification = "Verified (live)"; break;
                case LicenseSyncStatus.CachedGrace: verification = "Offline entitlement (pending verification)"; break;
                case LicenseSyncStatus.Failed: verification = "Last check failed"; break;
                default: verification = "Not verified yet"; break;
            }

            string info = $"Workstation: {_pcName}\n\n" +
                          $"Account: {user.RegisteredName}\n" +
                          $"Tier: {user.Tier}\n" +
                          $"Region: " + FormatRegion(user.RegionCode) + "\n" +
                          $"Expiry: {FormatDate(user.ExpiryDate)}\n\n" +
                          $"Network: {netStatus}\n" +
                          $"Verification: {verification}\n" +
                          $"Device ID: {_hwid}\n" +
                          $"Last Sync: {lastCheckStr}\n\n";

            // Grace: surface the signed-proof validity window carried in the check message.
            if (snap.LicenseCheck.Status == LicenseSyncStatus.CachedGrace && !string.IsNullOrEmpty(snap.LicenseCheck.Error))
                info += $"⏳ {snap.LicenseCheck.Error}\n\n";

            // Trailing hint. Active is checked BEFORE offline so a grace/last-known entitlement still
            // reads as usable when offline (parity with the label).
            if (snap.IsLicenseActive)
                return info + "Click to manually refresh your subscription status.";

            // The `verified` guard the LABEL has and this did not. LicenseButtonView refuses to announce
            // a suspension or an expiry the server has not confirmed THIS session — deliberately, so a
            // stale cached profile can never accuse a paying customer. The tooltip asserted it anyway:
            // the button read "Retry Verification" or "Subscribe" while the tooltip underneath it said
            // "EXPIRED: Your access has ended".
            bool verified = snap.LicenseCheck.Status == LicenseSyncStatus.Succeeded;

            if (verified && user.Status == LicenseStatus.Suspended)
                return info + "⛔ SUSPENDED: Your account is on hold. Please contact support.";

            if (verified && user.Status == LicenseStatus.Expired)
                return info + "⚠️ EXPIRED: Your access has ended. Click to check for renewal.";

            if (snap.LicenseCheck.Status == LicenseSyncStatus.Failed && snap.IsOnline)
                return info + "⚠️ Could not verify your license right now. Click to retry.";

            if (!snap.IsOnline)
                return info + "⚠️ CONNECTION ERROR: Check your internet and click to retry.";

            return info + "Click here to activate your license or copy your Device ID.";
        }

        private string FormatDate(DateTime? date)
        {
            // The required format: 28 December 2025
            return date.HasValue ? date.Value.ToString("dd MMMM yyyy") : "Lifetime";
        }

        /// <summary>
        /// Shows the license-activation dialog on the UI/STA thread.
        /// <para>
        /// The awaits in ExecuteAsync now resume on the UI thread, so this normally arrives already on
        /// it and <see cref="SendToUi"/> runs the action inline. It is kept rather than removed: it is
        /// the backstop that was carrying this one dialog while its three siblings — raised on the same
        /// continuation and NOT marshalled — were being shown from a thread-pool thread. Send, not Post,
        /// because it must block until the modal dialog closes, before scope.Complete runs.
        /// </para>
        /// </summary>
        private void ShowActivationDialog(Task<IReadOnlyList<LicensePlan>> plansTask)
        {
            SendToUi(() =>
            {
                try
                {
                    var owner = DialogHelper.GetExcelOwner();
                    using (var dlg = new LicenseActivationDialog(_hwid, _pcName, plansTask))
                    {
                        if (owner != null) dlg.ShowDialog(owner);
                        else dlg.ShowDialog();
                    }
                }
                catch (Exception ex)
                {
                    // Never let a UI glitch swallow the activation path — fall back to a plain warning.
                    _logger?.LogError("Activation dialog failed to show", ex);
                    DialogHelper.ShowWarning(
                        "This device is not registered.\n\n" +
                        "Please contact support with your Device ID to activate your license:\n" +
                        _hwid,
                        "Activation Required");
                }
            });
        }

        /// <summary>Runs <paramref name="action"/> synchronously on the UI thread (or inline if none captured).</summary>
        private void SendToUi(Action action)
        {
            if (_uiContext != null) _uiContext.Send(_ => action(), null);
            else action();
        }

        // ── Helpers ───────────────────────────────────────────────────────────────

        /// <summary>
        /// Convert the region code into readable text with a suitable Emoji.
        /// "GLOBAL" or empty → "🌍 Global"
        /// "EG"             → "🇪🇬 Egypt (EG)"
        /// "SA"             → "🇸🇦 Saudi Arabia (SA)"
        /// any other code  → "📍 XX"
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