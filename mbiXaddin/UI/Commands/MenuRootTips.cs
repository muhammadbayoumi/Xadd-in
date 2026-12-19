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
            if (rows == null || string.IsNullOrWhiteSpace(controlKey)) return null;

            var topLevel = rows
                .Where(x => x != null && x.IS_ACTIVE && x.IsTopLevel &&
                            string.Equals(x.EffectiveControlKey, controlKey, StringComparison.OrdinalIgnoreCase) &&
                            x.IsVisibleInRegion(region))
                .Take(2)
                .ToList();

            var row = RootRow(topLevel);
            if (row == null) return null;

            string screenTip = Blank(row.SCREEN_TIP) ? null : row.SCREEN_TIP.Trim();
            string superTip = Blank(row.SUPER_TIP) ? null : row.SUPER_TIP.Trim();
            if (screenTip == null && superTip == null) return null;

            return new Tips(screenTip, superTip);
        }

        /// <summary>
        /// The row that stands for the whole control, given the control's active top-level rows visible in
        /// the region: the sole one, when it is a Library, ExportTree or ViewList node. Null otherwise.
        /// The one place this rule lives: FillMenu renders this row straight into the control, and For
        /// takes the control's tips from it, so the two cannot disagree on which row it is.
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
