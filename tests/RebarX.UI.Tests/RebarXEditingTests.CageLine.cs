using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    // Cage's type line shows each value in its kind's look, as Pile types draws the same value (#1377 Q1 A, -7954919905):
    // - a typed value is upright;
    // - a blank Cover shows Settings' cover, inherited;
    // - a blank Pile count shows the piles Piles names the type with, derived.
    // Where Piles counts otherwise, a typed count stays on the line, upright: the masses go by the counted piles, and only
    // P-06 says so (Q1 A's own words). The page's legend line names the line's kinds with the tables' (#1596).
    //
    // The line ends with the type's Mass per pile (#1378 study row 4, which the coordinator moved into #1299's line, #1378
    // -7960577236). It is what Calculate prints for the type in the sheet's by-type table, for the tables as they stand, in
    // that column's words and format and in kg (#1378 Q2, -7945365417), derived. Where it prints none, the line shows the dash
    // (#1449 A, -7957299383; the study's row 15) as words, upright in the line's colour, as no value (#1299 stage 5 round 5,
    // reviewer 1's O3; round 6, reviewer 1's N1). It follows the type's pile count, and comes before why the type is not
    // drawn, where it is not.
    //
    // Each value nobody typed says, after it, what its cell says of it, so a screen reader hears where it comes from, as it
    // hears it of the cell (#1299 stage 5 round 6, reviewer 2's S1).
    public partial class RebarXEditingTests
    {
        // The words the sheet's by-type table heads the column with (BbsMasses.ByTypeColumns).
        private const string MassPerPileHeader = "Mass per pile";

        [Fact]
        public void Excel_signs_reach_the_mass_on_an_existing_Cage_line()
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                TableView[] zones = rig.Open(RebarXContent.CagePage);
                rig.Content.ChooseCageType("P1");
                double kg = SheetMassPerPile(store, "P1").Number;
                foreach (string culture in new[] { "de-DE", "en-US" })
                {
                    NumberFormatInfo signs = CultureInfo.GetCultureInfo(culture).NumberFormat;
                    foreach (TableView zone in zones) zone.NumberFormat = signs;
                    Assert.Equal(kg.ToString(MassPerPileFormat(), signs) + " kg", MassPart(rig.Content.TypeRow).Value);
                }
            });
        }

        [Fact]
        public void Excel_signs_reach_the_span_beside_Length()
        {
            var store = new Store();
            store.Tables.SetCell(PileTables.Longitudinal, Sheet.HeaderRow + 1, LengthHeader, CellValue.FromNumber(1.234));
            With(store, rig =>
            {
                TableView zone = rig.Open(RebarXContent.CagePage)[0];
                foreach (string culture in new[] { "de-DE", "en-US" })
                {
                    zone.NumberFormat = CultureInfo.GetCultureInfo(culture).NumberFormat;
                    var cells = Grid(zone).Rows[0].Cells;
                    Assert.Equal("0\u2013" + cells[LengthHeader].FormattedValue, cells[RebarXDerived.SpanHeader].FormattedValue);
                }
            });
        }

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
                    Assert.Equal(MassWords, mass.Words);
                    Assert.Equal(printed.Number.ToString(MassPerPileFormat(), CultureInfo.CurrentCulture) + " kg", mass.Value);
                    Assert.Equal(FallbackKind.Derived, mass.Kind);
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
                ShowsTheDash(mass);
            });
        }

        [Fact]
        public void Cage_line_shows_the_dash_for_a_type_the_sheet_leaves_out()
        {
            // P2 has no Diameter: a V-01 leaves out all its bars, so the sheet leaves P2 out and prints no mass for it (#310
            // -7651189388 answer 1; the study's row 15). The line shows the dash, as P2's row in
            // Pile types does, and P1's stays its own.
            Dictionary<string, object[][]> rows = TwoTypesRows();
            rows[PileTables.Types] = new[] { rows[PileTables.Types][0], Sheet.Row("P2", 0, 75, 12000, 4) };
            var store = new Store(rows);
            Assert.Empty(ScheduleOf(store).Types.Single(t => t.Mark == "P2").Bars);
            Assert.Equal(CellValue.Empty, SheetMassPerPile(store, "P2"));
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single();

                rig.Content.ChooseCageType("P2");
                ShowsTheDash(MassPart(row));

                rig.Content.ChooseCageType("P1");
                Assert.Equal(SheetMassPerPile(store, "P1").Number.ToString(MassPerPileFormat(), CultureInfo.CurrentCulture) + " kg",
                             MassPart(row).Value);
            });
        }

        [Fact]
        public void Cage_line_shows_the_mass_of_the_first_row_of_a_type_typed_twice()
        {
            // P2 typed twice: its first row is used (V-03, #1839). The row shows P2 once, as the table first spells it, and its line
            // that row's mass.
            Dictionary<string, object[][]> rows = TwoTypesRows();
            rows[PileTables.Types] = new[] { rows[PileTables.Types][0], rows[PileTables.Types][1], Sheet.Row("P2", 900, 75, 12000, 4) };
            var store = new Store(rows);
            Assert.Single(ScheduleOf(store).Types, t => t.Mark == "P2");
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                rig.Content.ChooseCageType("P2");
                ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single();

                Assert.Equal(new[] { "P1", "P2" }, row.Items.Select(i => i.Text));
                Assert.Equal(SheetMassPerPile(store, "P2").Number.ToString(MassPerPileFormat(), CultureInfo.CurrentCulture) + " kg",
                             MassPart(row).Value);
            });
        }

        [Fact]
        public void Cage_line_shows_the_mass_Calculate_prints_while_a_block_table_is_refused_and_says_why_nothing_is_drawn()
        {
            // RebarX_Parties refused, as Excel refuses a table while a cell in it is being edited. Calculate reads the seven pile
            // tables alone, so it prints P1's mass (#1598); the Drawing tab draws nothing, as a sheet's blocks print Parties. The
            // line shows the mass Calculate prints, read as Pile types' Mass per pile column reads it (#1378 part 2), the row
            // marks no type, and the line's end says once why nothing is drawn, in the words Parties' page says it with (#1299
            // stage 5 round 2).
            var store = TwoTypes();
            store.Counted.Refused.Add(RebarXTables.Parties.TableId);
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                rig.Content.ChooseCageType("P1");
                ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single();

                ChoiceRowRun mass = MassPart(row);
                Assert.Equal(SheetMassPerPile(store, "P1").Number.ToString(MassPerPileFormat(), CultureInfo.CurrentCulture) + " kg",
                             mass.Value);
                Assert.Equal(FallbackKind.Derived, mass.Kind);
                Assert.Equal("Not drawn: the table " + RebarXTables.Parties.DefaultName + " could not be read (Busy)",
                             row.Line.Last().Words);
                Assert.All(row.Items, item => Assert.Null(item.Error));
            });
        }

        [Fact]
        public void Cage_line_says_RebarX_could_not_read_which_types_it_draws_where_the_host_gives_no_hasher()
        {
            // With no hasher the core gives no read (RebarXRead.Of), so the Drawing tab draws nothing, and Calculate cannot run
            // either (RebarXModule). No table was refused: the line's end says why nothing is drawn in the words LeftOut logs
            // where working out the types fails, and its mass per pile is the dash, as Calculate prints none (#1299 stage 5
            // round 8, reviewer 2's O1).
            var store = TwoTypes();
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                rig.Content.ChooseCageType("P1");
                ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single();

                ShowsTheDash(MassPart(row));
                Assert.Equal("Not drawn: RebarX could not read which pile types it draws", row.Line.Last().Words);
                Assert.All(row.Items, item => Assert.Null(item.Error));
            }, make: context => new RebarXContent(context, store.Counted, hasher: null, workbook: Workbook, store: store));
        }

        [Fact]
        public void Cage_row_marks_a_type_the_Drawing_tab_leaves_out_with_its_reason_and_takes_the_mark_off_once_it_is_drawn()
        {
            // P2's spiral pitch is its bar's size: its turns run into each other (V-01), so the Drawing tab leaves P2 out and draws P1
            // (PileDrawings.Draw, #310 -7736065657). The row marks P2 with the tab's reason and P1 with none, and P2's line ends
            // with it (#1299 part c, reference map row 18; stage 5, no silent failure). The row works it out from the content's
            // one read of the tables, the one the tab draws from (RebarXResults.ReadOf, #1654): a pitch typed into P2's spiral,
            // the page left open, takes the mark off, as the tab then draws P2.
            Dictionary<string, object[][]> rows = TwoTypesRows();
            rows[PileTables.Spiral] = new[] { rows[PileTables.Spiral][0], Sheet.Row("P2", 1, 12000, 10, 10) };
            var store = new Store(rows);
            PileLeftOut left = Assert.Single(DrawingsOf(store).LeftOut);
            Assert.Equal(("P2", PileLeftOutReason.BarsCollide), (left.Mark, left.Reason));
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single();
                Assert.Equal(new[] { ("P1", (string)null), ("P2", "Not drawn (bars run into each other)") }, row.Items.Select(i => (i.Text, i.Error)));
                rig.Content.ChooseCageType("P2");
                Assert.Equal("Not drawn (bars run into each other)", row.Line.Last().Words);

                store.Tables.SetCell(PileTables.Spiral, Sheet.HeaderRow + 2, RebarXTables.HeaderOf(PileTables.Spiral, PileTables.Pitch),
                                     CellValue.FromNumber(150));
                store.Changed(PileTables.Spiral);
                rig.Context.RunPosted();
                Application.DoEvents();

                Assert.Empty(DrawingsOf(store).LeftOut);
                Assert.Equal(new[] { ("P1", (string)null), ("P2", (string)null) }, row.Items.Select(i => (i.Text, i.Error)));
                Assert.Equal("P2", row.Chosen);
                Assert.DoesNotContain(row.Line, p => p.Words.StartsWith("Not drawn", System.StringComparison.Ordinal));
            });
        }

        [Fact]
        public void Cage_line_shows_a_blank_Cover_as_Settings_cover_inherited_and_a_typed_one_upright()
        {
            // P1's Cover is blank: the line shows the cover P1 takes, Settings' 65 mm, as Pile types shows it in P1's blank cell,
            // Settings' value taken as it is, so inherited. P2 types its 75 mm: upright.
            Dictionary<string, object[][]> rows = TwoTypesRows();
            object[] settings = (object[])Example.Rows()[PileTables.Settings][0].Clone();
            settings[RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.Cover)] = 65;
            rows[PileTables.Settings] = new[] { settings };
            rows[PileTables.Types] = new[] { Sheet.Row("P1", 1200, null, 18000, 24), rows[PileTables.Types][1] };
            With(new Store(rows), rig =>
            {
                rig.Open(RebarXContent.CagePage);
                ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single();

                rig.Content.ChooseCageType("P1");
                ChoiceRowRun cover = Part(row, "cover ");
                Assert.Equal("65 mm", cover.Value);
                Assert.Equal(FallbackKind.Inherited, cover.Kind);

                rig.Content.ChooseCageType("P2");
                cover = Part(row, "cover ");
                Assert.Equal("75 mm", cover.Value);
                Assert.Null(cover.Kind);
            });
        }

        [Fact]
        public void Cage_line_shows_a_blank_Pile_count_as_the_piles_Piles_counts_derived_and_a_typed_one_upright()
        {
            // P1's Pile count is blank: the line shows the 24 piles Piles names P1 with, worked out as the core counts them, so
            // derived. P2 types its 4, and Piles names it nowhere: upright.
            Dictionary<string, object[][]> rows = TwoTypesRows();
            rows[PileTables.Types] = new[] { Sheet.Row("P1", 1200, 75, 18000, null), rows[PileTables.Types][1] };
            With(new Store(rows), rig =>
            {
                rig.Open(RebarXContent.CagePage);
                ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single();

                rig.Content.ChooseCageType("P1");
                ChoiceRowRun count = CountPart(row);
                Assert.Equal("24 piles", count.Value);
                Assert.Equal(FallbackKind.Derived, count.Kind);

                rig.Content.ChooseCageType("P2");
                count = CountPart(row);
                Assert.Equal("4 piles", count.Value);
                Assert.Null(count.Kind);
            });
        }

        [Fact]
        public void Cage_line_keeps_a_typed_count_Piles_counts_otherwise_with_the_mass_per_pile_Calculate_prints()
        {
            // P2 types 4, and Piles names it twice. The core counts the rows (#310 -7747486697, «من Piles إن وُجدت صفوف»): the
            // drawings and the sheet take 2 piles, the sheet's No. of members, and the typed 4 feeds only P-06, a Warning. The
            // owner's #1377 Q1 A (-7954919905) keeps a typed count on the row, upright, while its masses use the counted one,
            // and only P-06 says so. So the line shows the typed «4 piles» upright, and the mass per pile Calculate prints.
            Dictionary<string, object[][]> rows = TwoTypesRows();
            rows[PileTables.Piles] = new[]
            {
                Sheet.Row("K1", "P2", 1000, 2000, -2.5, -20.575, null, null, "PC1"), Sheet.Row("K2", "P2", 1003.6, 2000, -2.5, -20.575, null, null, "PC1"),
            };
            rows[PileTables.Caps] = new[] { Sheet.Row("PC1", 1500) };
            var store = new Store(rows);
            PileSchedule schedule = ScheduleOf(store);
            Assert.Equal(2, schedule.Types.Single(t => t.Mark == "P2").Piles);
            Assert.Contains(schedule.Issues, i => i.RuleId == PileRules.TypedCountDiffers);
            Assert.Equal(2, SheetByType(store, "P2", "No. of members").Number);
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                rig.Content.ChooseCageType("P2");
                ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single();

                ChoiceRowRun count = CountPart(row);
                Assert.Equal("4 piles", count.Value);
                Assert.Null(count.Kind);
                ChoiceRowRun mass = MassPart(row);
                Assert.Equal(SheetMassPerPile(store, "P2").Number.ToString(MassPerPileFormat(), CultureInfo.CurrentCulture) + " kg",
                             mass.Value);
                Assert.Equal(FallbackKind.Derived, mass.Kind);
            });
        }

        [Fact]
        public void Cage_line_says_of_each_value_nobody_typed_what_its_cell_says_of_it()
        {
            // A screen reader hears where a value on the line comes from, as it hears it of the same value's cell (#1299 stage 5
            // round 6, reviewer 2's S1; #1377 Q1 A: «UI Automation's description keeps saying where a blank's value comes
            // from»). P1's Cover and Pile count are blank: their cells in Pile types show Settings' cover and the counted piles
            // in italics, and say where each comes from, as their tooltips. The line says the same words after the same values.
            // Its mass per pile, worked out, says what its cell in Pile types' Mass per pile column says of it (#1378 part 2).
            // P2 types its values and says nothing more of them, as a typed cell says nothing.
            Dictionary<string, object[][]> rows = TwoTypesRows();
            rows[PileTables.Types] = new[] { Sheet.Row("P1", 1200, null, 18000, null), rows[PileTables.Types][1] };
            With(new Store(rows), rig =>
            {
                DataGridViewRow p1 = Grid(rig.Open(RebarXContent.PileTypesPage).Single()).Rows[0];
                string coverSays = p1.Cells[RebarXTables.HeaderOf(PileTables.Types, PileTables.Cover)].ToolTipText;
                string countSays = p1.Cells[RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount)].ToolTipText;
                Assert.False(string.IsNullOrEmpty(coverSays), "P1's blank Cover says nothing of its value");
                Assert.False(string.IsNullOrEmpty(countSays), "P1's blank Pile count says nothing of its value");
                string massSays = p1.Cells[RebarXResults.MassPerPile].ToolTipText;
                Assert.False(string.IsNullOrEmpty(massSays), "P1's Mass per pile says nothing of its value");

                rig.Open(RebarXContent.CagePage);
                ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single();
                rig.Content.ChooseCageType("P1");
                ChoiceRowRun cover = Part(row, "cover ");
                ChoiceRowRun count = CountPart(row);
                ChoiceRowRun mass = MassPart(row);
                Assert.Equal(coverSays, cover.Description);
                Assert.Equal(countSays, count.Description);
                Assert.Equal(massSays, mass.Description);
                string said = row.AccessibilityObject.Description;
                Assert.Contains("cover " + cover.Value + ", " + coverSays + Dot, said);
                Assert.Contains(Dot + count.Value + ", " + countSays + Dot, said);
                Assert.EndsWith(Dot + "mass per pile " + mass.Value + ", " + massSays, said);
                // The typed Diameter and Cage length say nothing more. The line says them in mock A's words, «Ø1,200» and
                // «cage 18,000 mm» (#1644 CG-09; #1299 stage 5 round 7, -7975079537), in the separators the cells show (#1395).
                Assert.StartsWith("P1" + Dot + "\u00d8" + "1200" + Dot + "cover ", said);
                Assert.Contains(Dot + "cage 18000 mm" + Dot, said);

                rig.Content.ChooseCageType("P2");
                Assert.Null(Part(row, "cover ").Description);
                Assert.Null(CountPart(row).Description);
                Assert.All(row.Line, part => Assert.True(part.Kind != null || part.Description == null, part + " says more of a typed value"));
            });
        }

        [Fact]
        public void Cage_legend_names_the_kinds_the_line_shows_at_each_choice_and_after_a_Recognize()
        {
            // The page's legend line names each kind of value Cage shows, its type line's among them (#1596, the legend's parts).
            // P1's blank Cover shows Settings' cover on the line, inherited, and Cage's tables show no inherited value: the
            // legend names «Inherited ↓» while P1 is chosen, and drops it for P2, which types its cover. The body made again at
            // a Recognize, its row and legend with it, still does.
            Dictionary<string, object[][]> rows = TwoTypesRows();
            rows[PileTables.Types] = new[] { Sheet.Row("P1", 1200, null, 18000, 24), rows[PileTables.Types][1] };
            With(new Store(rows), rig =>
            {
                rig.Open(RebarXContent.CagePage);
                const string withInherited = "Typed \u00B7 Inherited \u2193 \u00B7 Derived";
                const string without = "Typed \u00B7 Derived";

                rig.Content.ChooseCageType("P1");
                Assert.Equal(withInherited, LegendWords(rig));
                rig.Content.ChooseCageType("P2");
                Assert.Equal(without, LegendWords(rig));

                rig.Content.ChooseCageType("P1");
                Press(RecognizeAgain(rig, RebarXContent.CagePage));
                Application.DoEvents();
                Assert.Equal(withInherited, LegendWords(rig));
                rig.Content.ChooseCageType("P2");
                Assert.Equal(without, LegendWords(rig));
            });
        }

        // The words of Cage's legend line now shown: the labels of the line beside the row of pile types, in their order.
        private static string LegendWords(Rig rig)
        {
            ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single(r => !r.IsDisposed);
            FlowLayoutPanel legend = row.Parent.Controls.OfType<FlowLayoutPanel>().Single();
            return string.Concat(legend.Controls.Cast<Control>().Select(c => c.Text));
        }

        // The line's one part with these words before its value.
        private static ChoiceRowRun Part(ChoiceRow row, string words) => Assert.Single(row.Line, p => p.Words == words);

        // The line's part that holds the type's pile count: the one right before its Mass per pile.
        private static ChoiceRowRun CountPart(ChoiceRow row) => row.Line[row.Line.ToList().IndexOf(MassPart(row)) - 1];

        // The line's part that holds the type's Mass per pile: the one part whose words start with the column's, right after the
        // type's pile count, and followed only by why the type is not drawn, where it is not.
        private static ChoiceRowRun MassPart(ChoiceRow row)
        {
            List<ChoiceRowRun> parts = row.Line.ToList();
            Assert.Single(parts, p => p.Words.StartsWith(MassWords, System.StringComparison.Ordinal));
            int at = parts.FindIndex(p => p.Words.StartsWith(MassWords, System.StringComparison.Ordinal));
            Assert.Matches("^[0-9]+ piles?$", parts[at - 1].Value);
            Assert.All(parts.Skip(at + 1), p => Assert.StartsWith("Not drawn", p.Words));
            return parts[at];
        }

        // The Mass per pile's part where Calculate prints none: the dash after the column's words, as words, so it is drawn in
        // the line's colour, upright, as no value; it has no kind, and says nothing more (#1299 stage 5 round 5, reviewer 1's
        // O3; round 6, reviewer 1's N1).
        private static void ShowsTheDash(ChoiceRowRun mass)
        {
            Assert.Equal(MassWords + "\u2013", mass.Words);
            Assert.Equal(string.Empty, mass.Value);
            Assert.Null(mass.Kind);
            Assert.Null(mass.Description);
        }

        // The words before the line's Mass per pile: the sheet's header, lowercased as the line takes a header.
        private const string MassWords = "mass per pile ";

        // What the row puts between the line's parts, as a screen reader hears it (ChoiceRow's separator).
        private static readonly string Dot = " " + (char)0xB7 + " ";

        // The store's seven tables as one workbook, as Calculate reads them.
        private static WorkbookSnapshot WorkbookOf(Store store) =>
            Sheet.Workbook(RebarXTables.All.Select(schema => store.Tables.Read(schema).Snapshot).ToArray());

        // The core's schedule of the store's tables, as the sheet builds it.
        private static PileSchedule ScheduleOf(Store store) => PileSchedule.Build(PileInput.Read(WorkbookOf(store)).Project);

        // What the sheet prints in its by-type table's Mass per pile for the type (BbsMasses.Of).
        private static CellValue SheetMassPerPile(Store store, string mark) => SheetByType(store, mark, MassPerPileHeader);

        // What the sheet prints for the type in one of its by-type table's columns, named by its header (BbsMasses.Of).
        private static CellValue SheetByType(Store store, string mark, string header)
        {
            ResultTable byType = BbsMasses.Of(BbsSchedule.Of(PileInput.Read(WorkbookOf(store)))).ByType;
            int column = BbsMasses.ByTypeColumns.ToList().FindIndex(c => c.Header == header);
            Assert.True(column >= 0, header);
            return byType.Rows.Single(r => r[0].Text == mark)[column];
        }

        // What the Drawing tab draws of the store's tables, and what it leaves out, as the tab draws them (PileDrawings.Draw).
        private static PileDrawings DrawingsOf(Store store)
        {
            WorkbookSnapshot workbook = WorkbookOf(store);
            return PileDrawings.Draw(PileSchedule.Build(PileInput.Read(workbook).Project), workbook.Fingerprint);
        }

        // The number format of the sheet's Mass per pile.
        private static string MassPerPileFormat() => BbsMasses.ByTypeColumns.Single(c => c.Header == MassPerPileHeader).NumberFormat;
    }
}
