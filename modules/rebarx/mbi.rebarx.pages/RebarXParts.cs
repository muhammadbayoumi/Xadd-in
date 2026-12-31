using System;
using System.Globalization;
using mbi.platform.editing;
using mbi.rebarx.ui;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    /// <summary>
    /// Each table's part of its page, for today's window and the web one (#2631), as the tables are read when it is asked for. The one place that says which
    /// body a table has. Null for a table that is no list of the user's: Settings and the bar schedule.
    /// </summary>
    internal sealed class RebarXParts
    {
        private readonly Func<TableSchema, ReadResult> _read;
        private readonly RebarXResults _results;
        private readonly CageZones _cage;

        internal RebarXParts(Func<TableSchema, ReadResult> read, RebarXResults results, CageZones cage)
        {
            _read = read;
            _results = results;
            _cage = cage;
        }

        internal TablePart Of(TableSchema schema, Func<NumberFormatInfo> numbers)
        {
            if (schema == RebarXTables.PileTypes) return PileTypesBody.Of(_read, _results).Tables[0];
            if (CageZones.IsZoneTable(schema)) return CageBody.Part(schema, _read, _results, _cage, numbers);
            if (schema == RebarXTables.Piles) return PilesBody.Of(_read).Tables[0];
            if (schema == RebarXTables.PileCaps) return PileCapsBody.Of(_read).Tables[0];
            if (RebarXPages.SectionOf(schema.TableId) == RebarXPages.TitleBlockPage)
            {
                var found = _read(schema);
                return TitleBlockBody.Part(schema, found.Found ? null : RebarXWords.Unread(schema, found));
            }
            return null;
        }
    }
}
