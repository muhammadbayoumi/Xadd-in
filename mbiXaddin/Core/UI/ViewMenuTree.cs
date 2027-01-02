/* ========================================================================================================
 * FILE: ViewMenuTree.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * Arranges an entity's SYS_EXPORT_VIEWS rows into the one level a view list can have.
 *
 * WHY A DTO AND NOT ExportViewEntity. That entity is decorated for Newtonsoft and lives in Core.Entities;
 * file-linking it into UI.Tests would drag the JSON dependency into a project that deliberately has none.
 * The builder maps across at the boundary, and everything that DECIDES anything stays testable with
 * System alone — the same split LibraryMenuTree and ExportTreeBuilder already keep.
 *
 * ONE LEVEL, NOT MANY. A library nests as deep as its tagged columns; an export tree the same. A view
 * list has exactly one grouping column available — GROUP_NAME — so it has exactly one level, and saying
 * so plainly is better than a depth parameter that can only ever be 1.
 *
 * PARTIAL GROUPING IS A DEFECT, NOT A SHAPE. If some views carry GROUP_NAME and others do not, the
 * ungrouped ones have to go somewhere, and every available answer is a lie of some kind: invent a group
 * they were never put in, or float them loose where they read as belonging to whatever precedes them.
 * They are placed LAST, together, ungrouped — and the caller is told, so the author can finish the job
 * rather than discover the arrangement by staring at it.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Core.UI
{
    /// <summary>One SYS_EXPORT_VIEWS row, reduced to what a menu item needs.</summary>
    public sealed class ViewMenuItem
    {
        public string ViewKey { get; set; }
        public string Label { get; set; }
        public string ScreenTip { get; set; }
        public string SuperTip { get; set; }
        public string Icon { get; set; }
        public string GroupName { get; set; }
        public int SortOrder { get; set; }

        /// <summary>What the button shows. The key is the last resort, never a blank item.</summary>
        public string DisplayLabel =>
            !string.IsNullOrWhiteSpace(Label) ? Label.Trim() : (ViewKey ?? "(view)");
    }

    /// <summary>A GROUP_NAME and its views. <see cref="Name"/> is null for the ungrouped remainder.</summary>
    public sealed class ViewMenuGroup
    {
        public string Name { get; set; }
        public IReadOnlyList<ViewMenuItem> Items { get; set; }
        public bool IsUngrouped => string.IsNullOrWhiteSpace(Name);
    }

    public sealed class ViewMenuTree
    {
        public IReadOnlyList<ViewMenuGroup> Groups { get; set; }
        public int TotalViews { get; set; }

        /// <summary>True when at least one real group exists — i.e. when a layout has something to fold.</summary>
        public bool HasGroups => Groups != null && Groups.Any(g => !g.IsUngrouped);

        /// <summary>
        /// Some views carry GROUP_NAME and some do not. Reported, never silently arranged around: the
        /// menu is readable either way, so the author would have no reason to look.
        /// </summary>
        public bool IsPartiallyGrouped { get; set; }
    }

    public static class ViewMenuTreeBuilder
    {
        /// <summary>
        /// Groups by GROUP_NAME, ordering groups and items by SORT_ORDER then label.
        /// </summary>
        /// <param name="applyGrouping">
        /// False collapses everything into one ungrouped run — what MENU_LAYOUT=Flat asks for. The
        /// grouping is dropped HERE rather than ignored by the renderer, so the shape the log reports
        /// and the shape drawn are decided in one place.
        /// </param>
        public static ViewMenuTree Build(IEnumerable<ViewMenuItem> views, bool applyGrouping = true)
        {
            var all = (views ?? Enumerable.Empty<ViewMenuItem>()).Where(v => v != null).ToList();

            if (all.Count == 0)
                return new ViewMenuTree { Groups = new List<ViewMenuGroup>(), TotalViews = 0 };

            bool anyGrouped = all.Any(v => !string.IsNullOrWhiteSpace(v.GroupName));
            bool anyUngrouped = all.Any(v => string.IsNullOrWhiteSpace(v.GroupName));

            if (!applyGrouping || !anyGrouped)
                return new ViewMenuTree
                {
                    Groups = new List<ViewMenuGroup>
                    {
                        new ViewMenuGroup { Name = null, Items = Order(all) }
                    },
                    TotalViews = all.Count,

                    // Not a defect when grouping was switched off, or when nothing is grouped at all —
                    // both are coherent states an author can have meant.
                    IsPartiallyGrouped = false,
                };

            var groups = all
                .Where(v => !string.IsNullOrWhiteSpace(v.GroupName))
                .GroupBy(v => v.GroupName.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g => new
                {
                    Name = g.Key,
                    // A group inherits the earliest SORT_ORDER inside it, so ordering a view also
                    // orders its group and an author never has to number the groups separately.
                    MinOrder = g.Min(v => v.SortOrder),
                    Items = Order(g),
                })
                // No name tiebreak, for the same reason as the items: GroupBy yields keys in
                // first-appearance order, and a stable OrderBy leaves them there.
                .OrderBy(g => g.MinOrder)
                .Select(g => new ViewMenuGroup { Name = g.Name, Items = g.Items })
                .ToList();

            // Last, together: an ungrouped view floating between two groups reads as belonging to
            // whichever one precedes it.
            if (anyUngrouped)
                groups.Add(new ViewMenuGroup
                {
                    Name = null,
                    Items = Order(all.Where(v => string.IsNullOrWhiteSpace(v.GroupName))),
                });

            return new ViewMenuTree
            {
                Groups = groups,
                TotalViews = all.Count,
                IsPartiallyGrouped = anyUngrouped,
            };
        }

        /// <summary>
        /// SORT_ORDER, and NOTHING else — the stability of the sort is the second key.
        ///
        /// <para>
        /// This deliberately has no label tiebreak. SORT_ORDER is 0 on every live view, so a tiebreak is
        /// what actually decides the menu, and sorting by label is worse than useless on the data this
        /// feature exists for: seventeen "GARB BOQ [Oct 2025]"-style views came out alphabetically BY
        /// MONTH NAME — Apr 2024, Apr 2025, Dec 2016, Dec 2017 — which is not an order anyone can read.
        /// </para>
        /// <para>
        /// The rows arrive in the order the author wrote them in the sheet, and both this sort and the
        /// context's own OrderBy(GROUP_NAME).ThenBy(SORT_ORDER) are stable, so that order survives all
        /// the way to the menu untouched. It is the author's most direct statement of intent and it costs
        /// them nothing to express — the seventeen views are already newest-first in the sheet.
        /// </para>
        /// </summary>
        private static IReadOnlyList<ViewMenuItem> Order(IEnumerable<ViewMenuItem> items)
            => items.OrderBy(v => v.SortOrder).ToList();
    }

    /// <summary>
    /// What a split button shows for a table's views: what its click opens, what its menu holds, and the
    /// views that do not fit in the menu (#836, #861).
    /// </summary>
    public sealed class ViewSplitPlan
    {
        /// <summary>False when the table has no view: the button is hidden.</summary>
        public bool Visible { get; set; }

        /// <summary>The view the click opens: the first one. Null when hidden.</summary>
        public ViewMenuItem ClickView { get; set; }

        /// <summary>The views after the first, in order, as many as the menu holds.</summary>
        public IReadOnlyList<ViewMenuItem> MenuViews { get; set; }

        /// <summary>The views that did not fit in the menu, in order.</summary>
        public IReadOnlyList<ViewMenuItem> Overflow { get; set; }
    }

    public static class ViewSplitPlanner
    {
        /// <summary>
        /// The views a ribbon row names, in the row's order (#973). No names: every view, in the order given.
        /// A name that no view has goes to <paramref name="missing"/>; it never brings in another view.
        /// </summary>
        public static IReadOnlyList<ViewMenuItem> Pick(IEnumerable<ViewMenuItem> views,
            IEnumerable<string> names, out IReadOnlyList<string> missing)
        {
            var all = (views ?? Enumerable.Empty<ViewMenuItem>()).Where(v => v != null).ToList();
            var wanted = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (names != null)
            {
                foreach (var raw in names)
                {
                    if (raw == null) continue;
                    var name = raw.Trim();
                    if (name.Length == 0) continue;
                    if (seen.Add(name)) wanted.Add(name);
                }
            }

            if (wanted.Count == 0)
            {
                missing = Array.Empty<string>();
                return all;
            }

            var picked = new List<ViewMenuItem>();
            var absent = new List<string>();
            foreach (var name in wanted)
            {
                var match = all.FirstOrDefault(v =>
                    string.Equals(v.ViewKey, name, StringComparison.OrdinalIgnoreCase));
                if (match != null) picked.Add(match);
                else absent.Add(name);
            }

            missing = absent;
            return picked;
        }

        /// <summary>
        /// Plans a split button from a table's views, in the order given (the table already sorts them):
        /// the first is the click, the next <paramref name="menuSize"/> fill the menu, the rest overflow.
        /// </summary>
        public static ViewSplitPlan Plan(IEnumerable<ViewMenuItem> views, int menuSize)
        {
            if (menuSize < 0)
                throw new ArgumentOutOfRangeException(nameof(menuSize), menuSize, "menuSize cannot be negative.");

            var list = (views ?? Enumerable.Empty<ViewMenuItem>()).Where(v => v != null).ToList();
            if (list.Count == 0)
                return new ViewSplitPlan
                {
                    Visible = false,
                    ClickView = null,
                    MenuViews = new List<ViewMenuItem>(),
                    Overflow = new List<ViewMenuItem>(),
                };

            var rest = list.Skip(1).ToList();
            return new ViewSplitPlan
            {
                Visible = true,
                ClickView = list[0],
                MenuViews = rest.Take(menuSize).ToList(),
                Overflow = rest.Skip(menuSize).ToList(),
            };
        }
    }
}
