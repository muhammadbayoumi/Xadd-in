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
    /// <summary>
    /// Cage's three zone tables as data (#2631), each showing the chosen type's zones alone (<see cref="CageZones"/>). Where a type is chosen, Type and No. are
    /// the page's to fill; with none they stay the user's to type. A part holds the type chosen as it was made: ask again after another choice.
    /// </summary>
    internal static class CageBody
    {
        internal static TablesBody Of(Func<TableSchema, ReadResult> read, RebarXResults results, CageZones cage,
                                      Func<NumberFormatInfo> numbers, RowChoice choice = null)
        {
            string chosen = cage.CageType;
            return new TablesBody(choice, RebarXPages.Of(RebarXPages.CagePage).Tables
                .Select(t => Part(t.Schema, read, results, cage, numbers)).ToArray(),
                () => chosen == null ? null : CageStrip.Of(results.Core.Current, chosen, numbers()));
        }

        internal static TablePart Part(TableSchema schema, Func<TableSchema, ReadResult> read, RebarXResults results,
                                       CageZones cage, Func<NumberFormatInfo> numbers, string draft = null)
        {
            var found = read(schema);
            var words = RebarXWords.Of(schema.TableId);
            var chosen = draft ?? cage.CageType;
            string type = RebarXTables.HeaderOf(schema.TableId, PileTables.Type);
            var part = new TablePart(schema)
                .WithAbout(RebarXTabs.HelpId)
                .WithCaption(RebarXPages.CaptionOf(schema.TableId))
                .WithWords(new TablePartWords(words.Add, words.NewRow, cage.EmptyWords(schema, words), words.RowMarks))
                .WithNoRows(found.Found ? null : RebarXWords.Unread(schema, found))
                .WithDerived(RebarXDerived.ZoneSpans(schema, numbers).Concat(results.ZoneColumns(schema)))
                .WithLists(cage.BarSizes(schema, numbers()))
                .Showing(values => chosen == null || PileMarks.Comparer.Equals(PileInput.MarkOf(values[type]), chosen), chosen)
                .WithAddCopyingLast(writeCopy: chosen != null)
                .FollowingChoices(PileTables.Types, name => Part(schema, read, results, cage, numbers, name),
                    values => cage.CanChoose(PileInput.MarkOf(values[type])))
                .WithRefusalWords(KeyFaults.Refused)
                .WithFaultsInFindings();

            if (!cage.Fills(schema)) return part;
            return part.WithNewRow(row => CageZones.ZoneFill(schema, chosen, row), type,
                    RebarXTables.HeaderOf(schema.TableId, RebarXTables.Zone))
                .WithAfterDelete(cage.ZoneNumbersOf(schema));
        }
    }
}
