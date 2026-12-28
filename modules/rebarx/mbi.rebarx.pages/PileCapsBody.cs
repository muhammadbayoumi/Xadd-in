using System;
using mbi.platform.editing;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    internal static class PileCapsBody
    {
        internal static TablesBody Of(Func<TableSchema, ReadResult> read)
        {
            var caps = RebarXTables.PileCaps;
            var found = read(caps);
            return new TablesBody(new TablePart(caps)
                .WithWords(RebarXWords.Of(caps.TableId))
                .WithNoRows(found.Found ? null : RebarXWords.Unread(caps, found))
                .WithRefusalWords(KeyFaults.Refused)
                .WithFaultsInFindings());
        }
    }
}
