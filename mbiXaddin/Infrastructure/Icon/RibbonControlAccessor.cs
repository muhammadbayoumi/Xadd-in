using Microsoft.Office.Core;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace mbiXaddin.Infrastructure.Icon
{
    // ════════════════════════════════════════════════════════════════════════════
    // PHASE 2 — NEW FILE (Decision 4-A)
    //
    // Replaces three parallel switch statements (GetControlLabel,
    // GetControlSize, SetControlIcon) plus the IconCapableTypes array with
    // a single Strategy Registry.
    //
    // HOTFIX (post-Phase-3 regression): VSTO's real runtime control types are
    // internal wrappers (RibbonButtonImpl, RibbonMenuImpl, RibbonSplitButtonImpl,
    // RibbonToggleButtonImpl) that inherit from the public types. Dictionary
    // lookup by concrete type misses them — we now walk the registry using
    // IsAssignableFrom, matching the old switch-pattern semantics.
    // ════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Strategy for reading/writing icon-related properties on a ribbon control
    /// whose concrete type is known only at runtime (via reflection).
    /// </summary>
    public abstract class RibbonControlAccessor
    {
        public abstract string GetLabel(object control);
        public abstract RibbonControlSize GetSize(object control);
        public abstract void SetIcon(object control, Image image, string officeImageId);

        // ── Registry ──────────────────────────────────────────────────────

        private static readonly IReadOnlyDictionary<Type, RibbonControlAccessor> _registry;

        static RibbonControlAccessor()
        {
            var dict = new Dictionary<Type, RibbonControlAccessor>
            {
                [typeof(RibbonButton)] = new ButtonAccessor(),
                [typeof(RibbonSplitButton)] = new SplitButtonAccessor(),
                [typeof(RibbonToggleButton)] = new ToggleAccessor(),
                [typeof(RibbonMenu)] = new MenuAccessor(),
            };
            _registry = dict;
            SupportedTypes = dict.Keys.ToArray();
        }

        /// <summary>
        /// Returns the accessor for the given control's runtime type, or null if
        /// the type is not registered.
        ///
        /// IMPORTANT: VSTO's real runtime types are internal wrappers like
        /// RibbonButtonImpl that inherit from the public RibbonButton type.
        /// Direct dictionary lookup by concrete type therefore misses them.
        /// We walk the registry and use IsAssignableFrom so every subclass
        /// (including VSTO's *Impl classes) resolves correctly — matching the
        /// semantics of the old switch-pattern-matching code.
        /// </summary>
        public static RibbonControlAccessor For(object control)
        {
            if (control == null) return null;
            var actualType = control.GetType();

            // Exact-match fast path — used by tests and any future direct registry additions.
            if (_registry.TryGetValue(actualType, out var accessor))
                return accessor;

            // Walk registry for base-type match — catches VSTO's internal *Impl classes.
            // Registry has 4 entries, so this is effectively constant-time.
            foreach (var kvp in _registry)
            {
                if (kvp.Key.IsAssignableFrom(actualType))
                    return kvp.Value;
            }

            return null;
        }

        /// <summary>
        /// All control types that have a registered accessor. Used by
        /// IconService for reflection-based field discovery (replaces the old
        /// IconCapableTypes array).
        /// </summary>
        public static IReadOnlyCollection<Type> SupportedTypes { get; }

        // ── Concrete accessors ────────────────────────────────────────────
        // Each accessor is a lightweight stateless singleton — one instance
        // shared across all calls for its type.

        private sealed class ButtonAccessor : RibbonControlAccessor
        {
            public override string GetLabel(object control) => ((RibbonButton)control).Label;
            public override RibbonControlSize GetSize(object control) => ((RibbonButton)control).ControlSize;
            public override void SetIcon(object control, Image image, string officeImageId)
            {
                var btn = (RibbonButton)control;
                btn.Image = image;
                if (officeImageId != null) btn.OfficeImageId = officeImageId;
                btn.ShowImage = true;
            }
        }

        private sealed class SplitButtonAccessor : RibbonControlAccessor
        {
            public override string GetLabel(object control) => ((RibbonSplitButton)control).Label;
            public override RibbonControlSize GetSize(object control) => ((RibbonSplitButton)control).ControlSize;
            public override void SetIcon(object control, Image image, string officeImageId)
            {
                var split = (RibbonSplitButton)control;
                split.Image = image;
                if (officeImageId != null) split.OfficeImageId = officeImageId;
                // NOTE: RibbonSplitButton has no ShowImage property — matches original behavior.
            }
        }

        private sealed class ToggleAccessor : RibbonControlAccessor
        {
            public override string GetLabel(object control) => ((RibbonToggleButton)control).Label;
            public override RibbonControlSize GetSize(object control) => ((RibbonToggleButton)control).ControlSize;
            public override void SetIcon(object control, Image image, string officeImageId)
            {
                var toggle = (RibbonToggleButton)control;
                toggle.Image = image;
                if (officeImageId != null) toggle.OfficeImageId = officeImageId;
                toggle.ShowImage = true;
            }
        }

        private sealed class MenuAccessor : RibbonControlAccessor
        {
            public override string GetLabel(object control) => ((RibbonMenu)control).Label;
            public override RibbonControlSize GetSize(object control) => ((RibbonMenu)control).ControlSize;
            public override void SetIcon(object control, Image image, string officeImageId)
            {
                var menu = (RibbonMenu)control;
                menu.Image = image;
                if (officeImageId != null) menu.OfficeImageId = officeImageId;
                // NOTE: RibbonMenu has no ShowImage property — matches original behavior.
            }
        }
    }
}