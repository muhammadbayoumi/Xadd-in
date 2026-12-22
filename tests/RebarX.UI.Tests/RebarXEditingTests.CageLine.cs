using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    // Cage's type line ends with the type's Mass per pile (#1378 study row 4, which the coordinator moved into #1299's line,
    // #1378 -7960577236): the value the sheet prints for the type in its by-type table, in that column's words and format and
    // in kg (#1378 Q2, -7945365417), in italics as a value the reading derives (#986); the dash where the sheet prints none
    // (#1449 A, -7957299383; the study's row 15). It follows the type's pile count, and comes before why the type is not
    // drawn, where it is not.
    public partial class RebarXEditingTests
    {
        // The words the sheet's by-type table heads the column with (BbsMasses.ByTypeColumns).
        private const string MassPerPileHeader = "Mass per pile";

        [Fact]
        public void Cage_line_ends_with_the_types_mass_per_pile_as_the_sheet_prints_it()
        {
            // P1, the example's type with its 24 piles, and P2 with its typed 4: each type's line shows the Mass per pile the
            // sheet prints for it, in the column's format, with kg.
            var store = TwoTypes();
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single();
                foreach (string mark in new[] { "P1", "P2" })
                {
                    rig.Content.ChooseCageType(mark);
                    CellValue printed = SheetMassPerPile(store, mark);
                    Assert.Equal(CellKind.Number, printed.Kind);
                    Assert.True(printed.Number > 0);

                    ChoiceRowRun mass = MassPart(row);
                    Assert.Equal("mass per pile ", mass.Words);
                    Assert.Equal(printed.Number.ToString(MassPerPileFormat(), CultureInfo.CurrentCulture) + " kg", mass.Value);
                    Assert.True(mass.Derived);
                }
            });
        }

        [Fact]
        public void Cage_line_shows_the_dash_for_the_mass_per_pile_of_a_type_of_no_pile()
        {
            // P2 types a count of 0 and no pile stands for it: an Info alone, so the sheet writes its bars and a Mass of 0 kg,
            // and prints no Mass per pile, the owner's (–) (#1449 A). The line shows that dash after "0 piles".
            Dictionary<string, object[][]> rows = TwoTypesRows();
            rows[PileTables.Types] = new[] { rows[PileTables.Types][0], Sheet.Row("P2", 900, 75, 12000, 0) };
            var store = new Store(rows);
            Assert.Equal(CellValue.Empty, SheetMassPerPile(store, "P2"));
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                rig.Content.ChooseCageType("P2");
                ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single();

                ChoiceRowRun mass = MassPart(row);
                Assert.Equal("0 piles", row.Line[row.Line.ToList().IndexOf(mass) - 1].Value);
                Assert.Equal("mass per pile ", mass.Words);
                Assert.Equal("\u2013", mass.Value);
                Assert.True(mass.Derived);
            });
        }

        [Fact]
        public void Cage_line_shows_the_dash_for_a_type_the_sheet_leaves_out()
        {
            // P2's spiral has no size: a V-01 stops its spiral, so the sheet leaves P2 out and prints no mass for it, though the
            // core holds a part of one (#310 -7651189388 answer 1; the study's row 15). The line shows the dash, as P2's row in
            // Pile types does, and P1's stays its own.
            Dictionary<string, object[][]> rows = TwoTypesRows();
            rows[PileTables.Spiral] = new[] { rows[PileTables.Spiral][0], Sheet.Row("P2", 1, 12000, 0, 150) };
            var store = new Store(rows);
            PileTypeSchedule p2 = ScheduleOf(store).Types.Single(t => t.Mark == "P2");
            Assert.NotEmpty(p2.Blocked);
            Assert.NotNull(BbsMasses.KgPerPile(p2));
            Assert.Equal(CellValue.Empty, SheetMassPerPile(store, "P2"));
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single();

                rig.Content.ChooseCageType("P2");
                Assert.Equal("\u2013", MassPart(row).Value);

                rig.Content.ChooseCageType("P1");
                Assert.Equal(SheetMassPerPile(store, "P1").Number.ToString(MassPerPileFormat(), CultureInfo.CurrentCulture) + " kg",
                             MassPart(row).Value);
            });
        }

        [Fact]
        public void Cage_line_shows_the_dash_for_a_type_the_core_builds_none_of()
        {
            // P2 typed twice: the core builds no type under the mark (V-03), and the sheet leaves it out. The row shows P2 once,
            // as the table first spells it, and its line the dash.
            Dictionary<string, object[][]> rows = TwoTypesRows();
            rows[PileTables.Types] = new[] { rows[PileTables.Types][0], rows[PileTables.Types][1], Sheet.Row("P2", 900, 75, 12000, 4) };
            var store = new Store(rows);
            Assert.DoesNotContain(ScheduleOf(store).Types, t => t.Mark == "P2");
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                rig.Content.ChooseCageType("P2");
                ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single();

                Assert.Equal(new[] { "P1", "P2" }, row.Items.Select(i => i.Text));
                Assert.Equal("\u2013", MassPart(row).Value);
            });
        }

        // The line's part that holds the type's Mass per pile: the one part with its words, right after the type's pile count,
        // and followed only by why the type is not drawn, where it is not.
        private static ChoiceRowRun MassPart(ChoiceRow row)
        {
            List<ChoiceRowRun> parts = row.Line.ToList();
            Assert.Single(parts, p => p.Words == "mass per pile ");
            int at = parts.FindIndex(p => p.Words == "mass per pile ");
            Assert.Matches("^[0-9]+ piles?$", parts[at - 1].Value);
            Assert.All(parts.Skip(at + 1), p => Assert.StartsWith("Not drawn", p.Words));
            return parts[at];
        }

        // The store's seven tables as one workbook, as Calculate reads them.
        private static WorkbookSnapshot WorkbookOf(Store store) =>
            Sheet.Workbook(RebarXTables.All.Select(schema => store.Tables.Read(schema).Snapshot).ToArray());

        // The core's schedule of the store's tables, as the sheet builds it.
        private static PileSchedule ScheduleOf(Store store) => PileSchedule.Build(PileInput.Read(WorkbookOf(store)).Project);

        // What the sheet prints in its by-type table's Mass per pile for the type (BbsMasses.Of).
        private static CellValue SheetMassPerPile(Store store, string mark)
        {
            ResultTable byType = BbsMasses.Of(BbsSchedule.Of(PileInput.Read(WorkbookOf(store)))).ByType;
            int column = BbsMasses.ByTypeColumns.ToList().FindIndex(c => c.Header == MassPerPileHeader);
            return byType.Rows.Single(r => r[0].Text == mark)[column];
        }

        // The number format of the sheet's Mass per pile.
        private static string MassPerPileFormat() => BbsMasses.ByTypeColumns.Single(c => c.Header == MassPerPileHeader).NumberFormat;
    }
}
