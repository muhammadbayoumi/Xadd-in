using System;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    internal static class CageBody
    {
        internal static TablesBody Of(Func<TableSchema, ReadResult> read, RebarXResults results, CageZones cage,
                                      Func<NumberFormatInfo> numbers) =>
            new TablesBody(RebarXPages.Of(RebarXPages.CagePage).Tables
                .Select(t => Part(t.Schema, read, results, cage, numbers)).ToArray());

        internal static TablePart Part(TableSchema schema, Func<TableSchema, ReadResult> read, RebarXResults results,
                                       CageZones cage, Func<NumberFormatInfo> numbers)
        {
            var found = read(schema);
            var words = RebarXWords.Of(schema.TableId);
            var part = new TablePart(schema)
                .WithCaption(RebarXPages.CaptionOf(schema.TableId))
                .WithWords(new TablePartWords(words.Add, words.NewRow, cage.EmptyWords(schema, words), words.RowMarks))
                .WithNoRows(found.Found ? null : RebarXWords.Unread(schema, found))
                .WithDerived(RebarXDerived.ZoneSpans(schema, numbers).Concat(results.ZoneColumns(schema)))
                .WithLists(cage.BarSizes(schema, numbers()))
                .Showing(cage.ZonesOf(schema))
                .WithRefusalWords(KeyFaults.Refused)
                .WithFaultsInFindings();

            if (!cage.Fills(schema)) return part;
            var chosen = cage.CageType;
            return part.WithNewRow(row => CageZones.ZoneFill(schema, chosen, row),
                    RebarXTables.HeaderOf(schema.TableId, PileTables.Type),
                    RebarXTables.HeaderOf(schema.TableId, RebarXTables.Zone))
                .WithAfterDelete(cage.ZoneNumbersOf(schema));
        }
    }
}
