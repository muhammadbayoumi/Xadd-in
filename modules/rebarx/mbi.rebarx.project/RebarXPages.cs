using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.ui.results;

namespace mbi.rebarx.ui
{
    /// <summary>One page of RebarX's tree: its place, its words and its tables, for any window.</summary>
    internal sealed class RebarXPage
    {
        internal RebarXPage(string id, string title, string section, bool showsDrawing, params (TableSchema Schema, string Caption)[] tables)
        {
            Id = id;
            // A page of one table is named as its sheet is, by the table's name in words ("PileTypes" reads "Pile types").
            Title = title ?? RebarXTables.Words(tables[0].Schema.TableId);
            Section = section;
            ShowsDrawing = showsDrawing;
            Tables = tables;
        }

        internal string Id { get; }

        internal string Title { get; }

        /// <summary>The heading the page stands under in the tree, or null for none.</summary>
        internal string Section { get; }

        /// <summary>Whether the page opens with the drawing of the pile type it shows (#1196), whose sheets it exports (#1315).</summary>
        internal bool ShowsDrawing { get; }

        /// <summary>The page's tables, in the order it shows them, each with its caption where the page holds more than one.</summary>
        internal IReadOnlyList<(TableSchema Schema, string Caption)> Tables { get; }

        /// <summary>Whether the tree counts the page's rows: a page of one table, but not Settings, whose one row is no count.</summary>
        internal bool CountsRows => Tables.Count == 1 && Id != RebarXPages.SettingsPage;
    }

    /// <summary>
    /// RebarX's page tree as data (#2066): which pages, in which order, under which heading, with which tables. Every window
    /// takes its tree from here, and a table's findings count in the page that shows it.
    /// </summary>
    internal static class RebarXPages
    {
        internal const string PileTypesPage = "pile-types";
        internal const string CagePage = "cage";
        internal const string PilesPage = "piles";
        internal const string PileCapsPage = "pile-caps";
        internal const string SchedulePage = "schedule";
        internal const string SettingsPage = "settings";

        // The two headings of the concept's list, under which an element's pages sit in the tree (v26,
        // docs/rebarx/pages/2026-12-16-piles-module-concept-v26/review-v26.html lines 187-188 and 594-597; README
        // "v22"): RebarX's input pages under Input, and its output pages under Output: the Bar schedule page, part 2d
        // (#1097). Settings is last, under neither, after a line.
        internal const string InputSection = "Input";
        internal const string OutputSection = "Output";

        /// <summary>The pages, in the tree's order.</summary>
        internal static readonly IReadOnlyList<RebarXPage> All = new[]
        {
            new RebarXPage(PileTypesPage, null, InputSection, true, (RebarXTables.PileTypes, null)),
            new RebarXPage(CagePage, "Cage", InputSection, true,
                           (RebarXTables.LongitudinalZones, "Longitudinal"), (RebarXTables.SpiralZones, "Spiral"), (RebarXTables.RingZones, "Rings")),
            new RebarXPage(PilesPage, null, InputSection, true, (RebarXTables.Piles, null)),
            new RebarXPage(PileCapsPage, null, InputSection, false, (RebarXTables.PileCaps, null)),
            // Calculate's output, read back, under Output (#1097): the concept's name for the page, which its first version gave
            // and v26 keeps (v1.html line 146), and its role (review-v26.html line 185).
            new RebarXPage(SchedulePage, "Bar schedule", OutputSection, false, (BbsTable.Schema, null)),
            // Last, under neither heading, after a line (v22).
            new RebarXPage(SettingsPage, null, null, false, (RebarXTables.Settings, null)),
        };

        /// <summary>The page with this id, or null.</summary>
        internal static RebarXPage Of(string id) => All.FirstOrDefault(page => string.Equals(page.Id, id, StringComparison.Ordinal));

        /// <summary>
        /// The section a table's findings count in: the page that shows it, as the window's sidebar counts a page (design-shell
        /// 5.3). Null for a table no page shows.
        /// </summary>
        internal static string SectionOf(string tableId) => Showing(tableId)?.Id;

        /// <summary>A table's caption on its page, where the page holds several tables (Cage's zones); null where it holds only it.</summary>
        internal static string CaptionOf(string tableId) =>
            Showing(tableId)?.Tables.First(t => string.Equals(t.Schema.TableId, tableId, StringComparison.Ordinal)).Caption;

        private static RebarXPage Showing(string tableId) =>
            All.FirstOrDefault(page => page.Tables.Any(t => string.Equals(t.Schema.TableId, tableId, StringComparison.Ordinal)));
    }
}
