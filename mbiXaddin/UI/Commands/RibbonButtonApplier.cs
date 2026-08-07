// RibbonButtonApplier.cs — the single COM adapter that pushes a computed RibbonButtonView onto a
// VSTO ribbon control. Shared by SubscriptionCommand and DataCommand (Decision 7-A), so the
// "write the properties + refresh the icon when the label changes" rule lives in exactly one place.
//
// It mirrors the PROVEN inline pattern used by the Update/Icon button commands: always write the
// properties, and refresh the icon only when the label changed, comparing against the control's LIVE
// label. An earlier "skip when unchanged" early-out (perf optimization) reduced the ribbon's
// invalidation cadence and made the icon visibly lag the label update on these two buttons, so it was
// removed to match the other buttons' behavior exactly.

using mbiXaddin.Core.UI;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Core.Logging;
using Microsoft.Office.Tools.Ribbon;
using System;

namespace mbiXaddin.UI.Commands
{
    internal sealed class RibbonButtonApplier
    {
        private readonly object _control;
        private readonly string _controlName;
        private readonly IIconService _icons;
        private readonly ILoggerService _logger;

        /// <summary>Last state key applied, for callers that pass one. Null for label-driven controls.</summary>
        private string _appliedState;

        public RibbonButtonApplier(object control, string controlName, IIconService icons, ILoggerService logger)
        {
            _control = control ?? throw new ArgumentNullException(nameof(control));
            _controlName = controlName;
            _icons = icons;
            _logger = logger;
        }

        /// <summary>
        /// Applies <paramref name="view"/> (+ the separately-built <paramref name="superTip"/>) to the
        /// control, and refreshes the icon only when the LABEL actually changed (the icon is keyed by
        /// label via StateIcons). Never throws — a rendering glitch must not bubble into the
        /// state-notification path.
        /// </summary>
        /// <param name="stateKey">
        /// Optional StateIcons key for a control whose LABEL cannot identify its state — because the
        /// label is deliberately fixed, or because it carries a count. Passing one also changes WHEN
        /// the icon refreshes: by the state rather than by the label, since two different states can
        /// legitimately share a caption. Null keeps the label-driven behaviour every other button uses.
        /// </param>
        public void Apply(RibbonButtonView view, string superTip, string stateKey = null)
        {
            try
            {
                // Compare against the LIVE control label, exactly like the Update/Icon commands do.
                string oldLabel = ReadLabel();

                WriteProperties(view, superTip);

                bool changed = stateKey == null
                    ? !string.Equals(oldLabel, view.Label, StringComparison.Ordinal)
                    : !string.Equals(_appliedState, stateKey, StringComparison.Ordinal);

                // Directed icon refresh: only when it actually changed AND the manifest is loaded.
                // Guarded because the icon manifest may not be ready yet during early boot.
                if (changed
                    && _icons != null
                    && _icons.IsManifestLoaded
                    && !string.IsNullOrEmpty(_controlName))
                {
                    _icons.RefreshIconForControl(_control, _controlName, stateKey);
                    _appliedState = stateKey;
                }
            }
            catch (Exception ex)
            {
                // Observability without crashing the UI thread (rule #6: never swallow silently).
                _logger?.LogDebug($"RibbonButtonApplier.Apply failed for '{_controlName}': {ex.Message}");
            }
        }

        private string ReadLabel()
        {
            if (_control is RibbonButton b) return b.Label ?? "";
            if (_control is RibbonSplitButton s) return s.Label ?? "";
            return "";
        }

        // RibbonButton and RibbonSplitButton do not expose these properties through a shared settable
        // base, so branch on the concrete VSTO type. Explicit and reflection-free (bias: explicit).
        //
        // Every text is clamped to the ribbon's 1024-char limit (RibbonText.Clamp) before assignment: a
        // dynamic SuperTip (e.g. the Data sync report) can exceed it, and the COM setter would otherwise
        // throw ArgumentException mid-write — leaving Enabled (set last) stale. Clamping keeps the whole
        // write atomic.
        private void WriteProperties(RibbonButtonView view, string superTip)
        {
            if (_control is RibbonButton b)
            {
                b.Label = RibbonText.Clamp(view.Label);
                b.ScreenTip = RibbonText.Clamp(view.ScreenTip);
                b.SuperTip = RibbonText.Clamp(superTip);
                b.Enabled = view.Enabled;
            }
            else if (_control is RibbonSplitButton s)
            {
                s.Label = RibbonText.Clamp(view.Label);
                s.ScreenTip = RibbonText.Clamp(view.ScreenTip);
                s.SuperTip = RibbonText.Clamp(superTip);
                s.Enabled = view.Enabled;
            }
        }
    }
}
