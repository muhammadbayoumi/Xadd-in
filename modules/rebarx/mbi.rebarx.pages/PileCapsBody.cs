using System;
using mbi.platform.editing;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    /// <summary>The Pile caps page as data (#2631): the table's words and its refusals. It has no list and no worked-out column.</summary>
    internal static class PileCapsBody
    {
        internal static TablesBody Of(Func<TableSchema, ReadResult> read)
        {
            var caps = RebarXTables.PileCaps;
            var found = read(caps);
            return Table(found.Found ? null : RebarXWords.Unread(caps, found));
        }

        internal static TablesBody Table(string whyNoRows = null)
        {
            var caps = RebarXTables.PileCaps;
            return new TablesBody(new TablePart(caps)
                .WithAbout(RebarXTabs.HelpId)
                .WithWords(RebarXWords.Of(caps.TableId))
                .WithNoRows(whyNoRows)
                .WithRefusalWords(KeyFaults.Refused)
                .WithFaultsInFindings()
                .WithAddCopyingLast());
        }
    }
}
