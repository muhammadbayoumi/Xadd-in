using System;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    /// <summary>Pile types with the current defaults and counts, and results read whenever the cells are shown.</summary>
    internal static class PileTypesBody
    {
        internal static TablesBody Of(Func<TableSchema, ReadResult> read, RebarXResults results)
        {
            var types = RebarXTables.PileTypes;
            var found = read(types);
            var settings = read(RebarXTables.Settings);
            var piles = read(RebarXTables.Piles);
            return new TablesBody(new TablePart(types)
                .WithWords(RebarXWords.Of(PileTables.Types))
                .WithNoRows(found.Found ? null : RebarXWords.Unread(types, found))
                .WithFallbacks(RebarXDerived.TypeFallbacks(settings.Found ? settings.Snapshot : null, piles.Found ? piles.Snapshot : null))
                .WithDerived(results.TypeColumns(types))
                .WithRefusalWords(KeyFaults.Refused)
                .WithFaultsInFindings()
                .WithAddCopyingLast());
        }
    }
}
