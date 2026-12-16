/* ========================================================================================================
 * FILE: ModuleCommand.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * One module's ribbon group and entry button (design 2.4.3 and 2.5.5; part (b4) of M1, #127). It owns the
 * group's Visible and the button's Enabled, Label, ScreenTip, SuperTip and Click, and nothing else writes them
 * (guard G4). Its decisions are pure: ModuleButtonView.ForEntry draws, ClickActionFor answers a press.
 *
 * It names no mbi.* type (rule L1, guard G1c). The press reaches the module through ModuleSession, the one host
 * file that calls into PlatformBridge, so nothing of a module loads before the first press.
 *
 * It does not subscribe to the state itself. The ribbon draws it from ApplyStateToControls, after the
 * required-update latch has seen the notification, so "blocked" is the latch's answer, as the button's words must
 * hold through the install until the update lands (design 2.4.3; #180 row 25). No click throttle: the owner,
 * 2026-12-13, #180 row 47.
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Modules;
using mbiXaddin.Core.UI;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Interop;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Telemetry;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.UI.Modules;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.UI.Commands
{
    /// <summary>One module's group and entry button: draws them from the state and opens the module on a press.</summary>
    public sealed class ModuleCommand : IDisposable
    {
        private const string SourceName = "ModuleCmd";

        private readonly ModuleDescriptor _module;
        private readonly EntryCommandDescriptor _entry;
        private readonly RibbonGroup _group;
        private readonly RibbonButton _button;
        private readonly IAddinState _state;
        private readonly ITelemetryService _telemetry;
        private readonly ILoggerService _log;
        private readonly RibbonButtonApplier _applier;
        private readonly bool _developerBuild;

        /// <summary>The view last drawn, so an unchanged state costs no COM writes, and the press knows the state.</summary>
        private ModuleRibbonView? _drawn;

        /// <summary>The latch's answer at the last draw: a press reads the flag or the latch (design 2.4.3).</summary>
        private bool _blocked;

        private bool _disposed;

        public ModuleCommand(
            ModuleDescriptor module,
            RibbonGroup group,
            RibbonButton button,
            IAddinState state,
            IIconService icons,
            ILoggerService logger,
            ITelemetryService telemetry = null)
        {
            _module = module ?? throw new ArgumentNullException(nameof(module));
            _group = group ?? throw new ArgumentNullException(nameof(group));
            _button = button ?? throw new ArgumentNullException(nameof(button));
            _entry = module.Commands[0];
            _state = state;
            _log = logger;
            _telemetry = telemetry;
            _developerBuild = LogMode.Current == RuntimeMode.Developer;
            _applier = new RibbonButtonApplier(_button, _entry.ButtonControl, icons, logger);

            _button.Click += OnClick;
        }

        /// <summary>The module this command draws.</summary>
        public ModuleDescriptor Module => _module;

        /// <summary>Whether the module's group shows after the last draw; the Module toggle follows it (D-M2).</summary>
        public bool GroupVisible => _drawn?.GroupVisible ?? false;

        /// <summary>
        /// Draws the group and the button from the snapshot, with <paramref name="blocked"/> the update latch's answer.
        /// UI thread: the ribbon calls it from ApplyStateToControls. Never throws.
        /// </summary>
        public void Render(AddinSnapshot snap, bool blocked)
        {
            if (snap == null || _disposed) return;
            _blocked = blocked;

            try
            {
                ModuleRibbonView view = Decide(snap, blocked);
                if (_drawn.HasValue && _drawn.Value.Equals(view)) return;

                if (view.GroupVisible) _applier.Apply(view.Button, view.SuperTip);
                if (_group.Visible != view.GroupVisible) _group.Visible = view.GroupVisible;

                if (!_drawn.HasValue || _drawn.Value.State != view.State)
                    _log?.LogDebug($"Module '{_module.Id}' button: {view}.", SourceName);

                _drawn = view;
            }
            catch (Exception ex)
            {
                // The next notification draws again; a drawing glitch must not break the state path.
                _log?.LogWarning($"Module '{_module.Id}' button could not be drawn: {ex.Message}", SourceName);
            }
        }

        private ModuleRibbonView Decide(AddinSnapshot snap, bool blocked)
            => ModuleButtonView.ForEntry(
                _module,
                ModuleStatuses.Of(snap.Modules, _module.Id),
                _developerBuild,
                blocked,
                snap.IsLicenseReady,
                snap.IsLicenseActive,
                snap.User?.Tier ?? LicenseTier.Free);

        private void OnClick(object sender, RibbonControlEventArgs e) => _ = ExecuteAsync();

        /// <summary>
        /// A press (design 2.4.3): decide again, since a click can race a state change, then open the module through
        /// <see cref="ModuleSession"/>. Every failure is logged and shown here; nothing escapes to the ribbon.
        /// </summary>
        public async Task ExecuteAsync()
        {
            if (_disposed) return;

            AddinSnapshot snap = _state?.Snapshot;
            if (snap == null) return;

            ModuleRibbonView view = Decide(snap, ModuleButtonView.PressBlocked(_blocked, snap.IsBlockedByRequiredUpdate));
            ModuleClickAction action = ModuleButtonView.ClickActionFor(view.State);

            if (action == ModuleClickAction.ShowLocked)
            {
                DialogHelper.Say(new DialogCopy(_module.DisplayName, ModuleButtonCopy.Locked(_module.DisplayName), DialogTone.Info));
                return;
            }

            if (action != ModuleClickAction.Open)
            {
                // The button is drawn disabled in every such state, so this press raced the state change.
                _log?.LogWarning($"Module '{_module.Id}' press ignored: the button is {view.State}.", SourceName);
                return;
            }

            // The module id only; never a workbook or a path (design 3.4 step 3).
            _telemetry?.TrackEvent("Module_Open_Click", SourceName, _module.Id);
            var sw = Stopwatch.StartNew();
            try
            {
                bool opened = await ModuleSession.OpenAsync(_module.Id, _entry.CommandId, OwnerWindow()).ConfigureAwait(true);
                _log?.LogInfo($"Module '{_module.Id}' press: opened={opened}, ms={sw.ElapsedMilliseconds}.", SourceName);
            }
            catch (Exception ex)
            {
                // The runtime contains the module's own failures (ring 1); this is the host's, so it says so once.
                _log?.LogError($"Module '{_module.Id}' press failed.", ex, SourceName);
                DialogHelper.Say(CommandDialogCopy.Failed("open " + _module.DisplayName));
            }
        }

        /// <summary>
        /// The handle of the window the user pressed from: the active window, read at the press, since Excel's
        /// application handle moves with the active workbook (SP-S, #131). Excel's own window when none is active.
        /// </summary>
        private IntPtr OwnerWindow()
        {
            Excel.Application app = Globals.ThisAddIn.Application;
            Excel.Window window = null;
            try
            {
                window = app.ActiveWindow;
                return new IntPtr(window != null ? window.Hwnd : app.Hwnd);
            }
            catch (Exception ex)
            {
                // The module then opens with no owner window; the trace says why (DialogHelper.GetExcelOwner does the same).
                _log?.LogDebug($"Module '{_module.Id}' press: no owner window ({ex.GetType().Name}: {ex.Message}).", SourceName);
                return IntPtr.Zero;
            }
            finally
            {
                ComInterop.Release(window);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _button.Click -= OnClick; }
            catch (Exception ex) { _log?.LogWarning($"Module '{_module.Id}' command dispose: {ex.Message}", SourceName); }
        }
    }
}
