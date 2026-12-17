using mbiXaddin.Core.Logging;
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
                [typeof(RibbonGallery)] = new GalleryAccessor(),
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

        private sealed class GalleryAccessor : RibbonControlAccessor
        {
            public override string GetLabel(object control) => ((RibbonGallery)control).Label;
            public override RibbonControlSize GetSize(object control) => ((RibbonGallery)control).ControlSize;
            public override void SetIcon(object control, Image image, string officeImageId)
            {
                var gallery = (RibbonGallery)control;
                gallery.Image = image;
                if (officeImageId != null) gallery.OfficeImageId = officeImageId;
                gallery.ShowImage = true;
            }
        }
    }

    // ════════════════════════════════════════════════════════════════════════════
    // IconRef — Decision 2-A: the SINGLE icon-reference resolver.
    //
    // Replaces four divergent implementations that each re-derived "is this a file or an Office
    // built-in id?" with DIFFERENT precedence and fallback:
    //   • RibbonContentBuilder.ApplyButtonIcon   (Mso: first, file, fall back to bare id)
    //   • RibbonContentBuilder.ApplySubMenuIcon  (same, but bailed out if iconService was null)
    //   • RibbonContentBuilder.CreateViewButton  (raw OfficeImageId only — no file support)
    //   • RibbonControlService.ApplyIcon         (file FIRST, no fall-back to id on a miss)
    // The worst symptom: "Mso:Table.Insert" (a dot inside an Mso id) rendered differently depending
    // on which menu built the control. The dot-vs-Mso contract itself is documented on
    // RibbonControlEntity.ICON — this is its one enforcement point.
    //
    // ONE canonical precedence now, applied through the accessor registry above (so every ribbon
    // control type — button/menu/split/toggle, including VSTO's internal *Impl subclasses — is
    // handled by one strategy):
    //   1. "Mso:" prefix  → strip → Office built-in id
    //   2. contains "."   → custom file via IconService; on a miss, FALL THROUGH to (3)
    //   3. otherwise      → treat as a bare Office built-in id
    //
    // Lives in this file (not its own) because it is the accessor registry's only production
    // consumer besides IconService — one cohesive "apply icon things to ribbon controls" unit.
    // ════════════════════════════════════════════════════════════════════════════
    public static class IconRef
    {
        private const string SourceName = "IconRef";

        // Where a caller with no logger of its own (the static menu builders) still reports a bad icon.
        // Set once at ribbon load, beside DialogHelper.Initialize; null before that and in tests (#700).
        private static ILoggerService _fallbackLogger;

        /// <summary>Gives IconRef the add-in's logger for callers that pass none. Called once from ribbon load.</summary>
        public static void Initialize(ILoggerService logger) => _fallbackLogger = logger;

        /// <summary>
        /// Resolves <paramref name="icon"/> per the canonical precedence and applies it to
        /// <paramref name="control"/>. Null-safe on every argument.
        /// </summary>
        /// <param name="isLarge">
        /// null → derive from the control's own ControlSize; otherwise force large/small (menu items
        /// pass false; callers that precomputed the size pass it explicitly).
        /// </param>
        /// <param name="logger">
        /// Optional — static callers (RibbonContentBuilder, the menu builders) pass none; failures then go to
        /// the logger given to <see cref="Initialize"/>, and only before that to the debug trace.
        /// </param>
        /// <param name="context">Names what the icon belongs to. Where the icon comes from the config, the cell
        /// as <see cref="ConfigCell.Name"/> gives it (e.g. "SYS_EXPORT_VIEWS: 'T_X.V_Y' ICON").
        /// </param>
        /// <returns>true if an icon (image or Office id) was applied.</returns>
        public static bool Apply(
            object control,
            string icon,
            IIconService iconService,
            ILoggerService logger,
            string context,
            bool? isLarge = null)
        {
            if (control == null || string.IsNullOrWhiteSpace(icon)) return false;

            var accessor = RibbonControlAccessor.For(control);
            if (accessor == null)
            {
                Trace(logger, $"{context}{ConfigCell.Arrow}no icon accessor for {control.GetType().Name}; the control keeps its default icon" +
                    FindingCodes.Suffix(FindingCodes.CfgIconUnsupported));
                return false;
            }

            string value = icon.Trim();

            // 1. Explicit Office built-in id.
            if (value.StartsWith("Mso:", StringComparison.OrdinalIgnoreCase))
                return TrySetOfficeId(accessor, control, value.Substring(4), logger, context);

            // 2. Custom file via IconService. A name with a dot is meant as a file, so a miss is the one
            // line for this name (#700); the Office-id attempt below then runs quietly.
            string fileMiss = null;
            if (value.Contains(".") && iconService != null)
            {
                try
                {
                    bool large = isLarge ?? (accessor.GetSize(control) == RibbonControlSize.RibbonControlSizeLarge);
                    Image img = iconService.GetIcon(value, large);
                    if (img != null)
                    {
                        // Borrowed shared master — the IconService cache owns and disposes it.
                        accessor.SetIcon(control, image: img, officeImageId: null);
                        return true;
                    }
                    // File not found on disk — fall through to treat the value as an Office id.
                    fileMiss = "no icon file by that name";
                }
                catch (Exception ex)
                {
                    fileMiss = "the icon file could not be loaded: " + ex.Message;
                }
            }

            if (fileMiss != null)
                Trace(logger, $"{context}{ConfigCell.Arrow}icon '{value}': {fileMiss}; trying it as an Office image id" +
                    FindingCodes.Suffix(FindingCodes.CfgIconNotFound));

            // 3. Bare Office built-in id.
            return TrySetOfficeId(accessor, control, value, logger, context, quiet: fileMiss != null);
        }

        private static bool TrySetOfficeId(
            RibbonControlAccessor accessor, object control, string officeId, ILoggerService logger, string context,
            bool quiet = false)
        {
            try
            {
                accessor.SetIcon(control, image: null, officeImageId: officeId);
                return true;
            }
            catch (Exception ex)
            {
                // An unknown built-in Office image id is non-fatal — the control keeps its default.
                // quiet: the file miss above is already this name's one line.
                if (!quiet)
                    Trace(logger, $"{context}{ConfigCell.Arrow}icon '{officeId}' is not an Office image id ({ex.Message}); " +
                        "the control keeps its default icon" + FindingCodes.Suffix(FindingCodes.CfgIconInvalid));
                return false;
            }
        }

        // An icon name that does not resolve is a config finding the owner fixes in the sheet: Warn
        // ([GUIDE] Log.md §2.4, #706 answer A). It was Debug, below what even a Developer build keeps in view (#700).
        private static void Trace(ILoggerService logger, string message)
        {
            logger = logger ?? _fallbackLogger;
            if (logger != null) logger.LogWarning(message, SourceName);
            else System.Diagnostics.Debug.WriteLine($"[{SourceName}] {message}");
        }
    }
}