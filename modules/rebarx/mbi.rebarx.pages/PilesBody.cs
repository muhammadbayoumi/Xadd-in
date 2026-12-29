using System;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    /// <summary>
    /// The Piles page as data, for any window (#2067): the table's words, its two lists, and what a refused name says. Its columns,
    /// their formats and their checks are the schema's (<see cref="RebarXTables.Piles"/>). It has no worked-out column, no value
    /// in a blank cell, and nothing that follows a deletion. Add starts a pile with the last one's values, but its name (#1719).
    /// </summary>
    internal static class PilesBody
    {
        /// <summary>The page as its tables are read now. Nothing is kept: ask again once Piles, Pile types or Pile caps changed.</summary>
        /// <param name="read">How a table was read last.</param>
        internal static TablesBody Of(Func<TableSchema, ReadResult> read)
        {
            ReadResult piles = read(RebarXTables.Piles);
            return new TablesBody(new TablePart(RebarXTables.Piles)
                .WithAbout(RebarXTabs.HelpId)
                .WithWords(RebarXWords.Of(PileTables.Piles))
                .WithNoRows(piles.Found ? null : RebarXWords.Unread(RebarXTables.Piles, piles))
                .WithLists(Marks(PileTables.Type, read(RebarXTables.PileTypes), PileTables.Type, " is not a pile type in Pile types."),
                           Marks(PileTables.Cap, read(RebarXTables.PileCaps), PileTables.Cap, " is not a pile cap in Pile caps."))
                .WithRefusalWords(KeyFaults.Refused)
                .WithFaultsInFindings()
                .WithAddCopyingLast());
        }

        // A column that offers another table's names. A table not read offers none, which marks nothing.
        private static PickList Marks(string column, ReadResult source, string named, string offList) =>
            new PickList(RebarXTables.HeaderOf(PileTables.Piles, column), PileInput.Marks(source.Found ? source.Snapshot : null, named), v => v + offList);
    }
}
