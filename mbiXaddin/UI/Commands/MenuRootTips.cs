/* ========================================================================================================
 * FILE: MenuRootTips.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * Says which tooltip a data-driven ribbon menu's own button shows on hover, from _SYS_RIBBON_CONTROLS.
 *
 * A single button takes its ScreenTip and SuperTip from its row when the ribbon loads
 * (RibbonControlService.BindButton). A menu did not: its rows are read only when it opens (FillMenu),
 * and a tooltip shows before that, so SCREEN_TIP and SUPER_TIP on a menu's row never reached the screen.
 * The owner asked for the AASHTO button to name its issuer on hover (#705, 2026-12-19).
 *
 * The rule: a menu's tips come from the ONE row that stands for the whole control, the same row FillMenu
 * renders straight into it: the control's sole top-level row, active and visible in the region, when that
 * row is a Library, ExportTree or ViewList node. Only the row's own cells count. A menu of several
 * top-level rows, or of one ordinary item, has no such row, and keeps the tips it was built with.
 *
 * The same row names the button (#707, owner 2026-12-19, «Row, then view, then code»): its LABEL, else
 * its view's LABEL in SYS_EXPORT_VIEWS, else the label typed in mbiXRibbon.Designer.cs. The order single
 * buttons follow in RibbonControlService.ResolveDisplay.
 *
 * Pure (System, System.Linq and RibbonControlEntity) so it is unit-tested directly.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Entities;

namespace mbiXaddin.UI.Commands
{
    /// <summary>The tooltip a data-driven menu's own button shows, decided from its rows.</summary>
    internal static class MenuRootTips
    {
        /// <summary>A menu button's tooltip: its title and its body. Either may be null.</summary>
        internal sealed class Tips
        {
            public Tips(string screenTip, string superTip)
            {
                ScreenTip = screenTip;
                SuperTip = superTip;
            }

            public string ScreenTip { get; }
            public string SuperTip { get; }
        }

        /// <summary>
        /// The tips for <paramref name="controlKey"/> in <paramref name="region"/>, or null when no row
        /// stands for the control, or that row's SCREEN_TIP and SUPER_TIP are both blank.
        /// </summary>
        internal static Tips For(IEnumerable<RibbonControlEntity> rows, string controlKey, string region)
        {
            var row = Root(rows, controlKey, region);
            if (row == null) return null;

            string screenTip = Blank(row.SCREEN_TIP) ? null : row.SCREEN_TIP.Trim();
            string superTip = Blank(row.SUPER_TIP) ? null : row.SUPER_TIP.Trim();
            if (screenTip == null && superTip == null) return null;

            return new Tips(screenTip, superTip);
        }

        /// <summary>
        /// What a bound menu's button shows: the row's tips (see <see cref="For"/>), each one falling back to
        /// the tip the menu was built with when the row gives none, so a region whose row has no tips puts
        /// the built ones back. Either may be null; the caller clamps them to the ribbon's limit.
        /// </summary>
        internal static Tips Resolve(IEnumerable<RibbonControlEntity> rows, string controlKey, string region,
                                     string builtScreenTip, string builtSuperTip)
        {
            var tips = For(rows, controlKey, region);
            return new Tips(tips?.ScreenTip ?? builtScreenTip, tips?.SuperTip ?? builtSuperTip);
        }

        /// <summary>
        /// The name a bound menu's button shows (#707): the LABEL of the row that stands for the control,
        /// else that row's view LABEL (<paramref name="viewLabel"/>; null when the row names no view),
        /// else <paramref name="builtLabel"/>, the label the menu was built with. A blank cell does not count.
        /// </summary>
        internal static string ResolveLabel(IEnumerable<RibbonControlEntity> rows, string controlKey, string region,
                                            Func<RibbonControlEntity, string> viewLabel, string builtLabel)
        {
            var row = Root(rows, controlKey, region);
            if (row == null) return builtLabel;

            if (!Blank(row.LABEL)) return row.LABEL.Trim();

            string fromView = viewLabel?.Invoke(row);
            return Blank(fromView) ? builtLabel : fromView.Trim();
        }

        /// <summary>
        /// The row that stands for <paramref name="controlKey"/> in <paramref name="region"/> (see
        /// <see cref="RootRow"/>), or null.
        /// </summary>
        internal static RibbonControlEntity Root(IEnumerable<RibbonControlEntity> rows, string controlKey, string region)
        {
            if (rows == null || string.IsNullOrWhiteSpace(controlKey)) return null;
            return RootRow(TopLevel(VisibleIn(ForControl(rows, controlKey), region)));
        }

        // ── The rows of one control, in the steps FillMenu takes them. FillMenu and For both use these, so the
        //    menu's contents and its hover tooltip are read from the same rows. ──

        /// <summary>The active rows whose control key is <paramref name="controlKey"/>, matched without case.</summary>
        internal static List<RibbonControlEntity> ForControl(IEnumerable<RibbonControlEntity> rows, string controlKey)
            => (rows ?? Enumerable.Empty<RibbonControlEntity>())
                .Where(x => x != null && x.IS_ACTIVE &&
                            string.Equals(x.EffectiveControlKey, controlKey, StringComparison.OrdinalIgnoreCase))
                .ToList();

        /// <summary>The rows visible in <paramref name="region"/>.</summary>
        internal static List<RibbonControlEntity> VisibleIn(IEnumerable<RibbonControlEntity> rows, string region)
            => rows.Where(x => x.IsVisibleInRegion(region)).ToList();

        /// <summary>The top-level rows, in ORDER.</summary>
        internal static List<RibbonControlEntity> TopLevel(IEnumerable<RibbonControlEntity> rows)
            => rows.Where(x => x.IsTopLevel).OrderBy(x => x.ORDER).ToList();

        /// <summary>
        /// The row that stands for the whole control, given the control's top-level rows (see
        /// <see cref="TopLevel"/>): the sole one, when it is a Library, ExportTree or ViewList node. Null
        /// otherwise. The one place this rule lives: FillMenu renders this row straight into the control,
        /// and For takes the control's tips from it.
        /// </summary>
        internal static RibbonControlEntity RootRow(IReadOnlyList<RibbonControlEntity> topLevel)
        {
            if (topLevel == null || topLevel.Count != 1) return null;

            var row = topLevel[0];
            if (row == null) return null;
            return row.IsLibraryNode || row.IsExportTreeNode || row.IsViewListNode ? row : null;
        }

        private static bool Blank(string s) => string.IsNullOrWhiteSpace(s);
    }
}
