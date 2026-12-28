using System;
using System.Globalization;
using mbi.platform.editing;
using mbi.rebarx.ui;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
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
            return null;
        }
    }
}
