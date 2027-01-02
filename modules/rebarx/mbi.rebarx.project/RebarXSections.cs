using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.ui.results;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// Which section of RebarX holds which table. A finding counts in the section of its table (design-shell 5.3), so the project half needs it. What a
    /// section is called and shows is a page's: the pages' half makes a page of each, in this order, under the same id.
    /// </summary>
    internal static class RebarXSections
    {
        internal const string PileTypes = "pile-types";
        internal const string Cage = "cage";
        internal const string Piles = "piles";
        internal const string PileCaps = "pile-caps";
        internal const string TitleBlock = "title-block";
        internal const string Schedule = "schedule";
        internal const string Settings = "settings";

        private static readonly IReadOnlyList<(string Id, IReadOnlyList<TableSchema> Tables)> All = new (string, IReadOnlyList<TableSchema>)[]
        {
            (PileTypes, new[] { RebarXTables.PileTypes }),
            (Cage, new[] { RebarXTables.LongitudinalZones, RebarXTables.SpiralZones, RebarXTables.RingZones }),
            (Piles, new[] { RebarXTables.Piles }),
            (PileCaps, new[] { RebarXTables.PileCaps }),
            (TitleBlock, new[] { RebarXTables.Parties, RebarXTables.Revisions, RebarXTables.References }),
            (Schedule, new[] { BbsTable.Schema }),
            (Settings, new[] { RebarXTables.Settings }),
        };

        /// <summary>The ids, in the window's order.</summary>
        internal static IEnumerable<string> Ids => All.Select(s => s.Id);

        /// <summary>The tables of a section, in their order.</summary>
        internal static IReadOnlyList<TableSchema> TablesOf(string id) => All.First(s => s.Id == id).Tables;

        /// <summary>The section a table's findings count in; null for a table that is in none.</summary>
        internal static string SectionOf(string tableId) => All.FirstOrDefault(s => s.Tables.Any(t => string.Equals(t.TableId, tableId, StringComparison.Ordinal))).Id;
    }
}
