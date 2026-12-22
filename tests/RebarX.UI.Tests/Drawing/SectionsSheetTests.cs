using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>
    /// Where a pile type's sections and their details go (#1521). Sheet 2's middle column takes them at 1:10, else at 1:20
    /// (the owner's choice A), the details always at their sections' scale. A type of more than three cuts has them all on
    /// its sections sheet, its sheet 3 (<see cref="RebarXSheet3"/>), the owner's answers (a) to (d) of 2026-12-22.
    /// </summary>
    public class SectionsSheetTests
    {
        private const double Tolerance = 1e-6;

        private static readonly TitleBlock Title = new TitleBlock("[Legal owner]", "[Project]", "[Client]", "[AB]", "[CD]", "[EF]",
                                                                  TitleBlock.DefaultStatus, "PRJ-RX", null);

        private static readonly IReadOnlyList<string> Notes = new[] { "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE." };

        // P1's two runs of main bars: 20 T25 to 10 m, then 10 T25 to the toe.
        private static LongitudinalZoneRow[] TwoRuns()
            => new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) };

        private static SpiralZoneRow Spiral(int row, double from, double to, double pitch) => new SpiralZoneRow(row, "P1", from, to, 12, pitch);

        // P1's zones on the diameter given: three cuts, at the top, at 3 m where the spiral opens out and at 10 m where the
        // main bars change.
        private static PileTypeSchedule Three(double diameter)
            => RebarXSheet2Tests.Type(diameter, 18000, TwoRuns(), new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 18000, 150) });

        // P1's zones with the spiral closed up again over the last 3 m: four cuts, A to D. Each shows a detail: the three
        // spiral zones beside A, B and D, and the ring beside C, the first cut with none (Assign).
        private static PileTypeSchedule Four(double diameter)
            => RebarXSheet2Tests.Type(diameter, 18000, TwoRuns(),
                                      new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) });

        private static PlatformSheet Sheet2(PileTypeSchedule type, int sheets)
            => RebarXSheet2.Of(type, Title, Notes, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, sheets, "v1");

        private static PlatformSheet Sheet3(PileTypeSchedule type, int sheets = 4)
            => RebarXSheet3.Of(type, Title, Notes, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, sheets, "v1");

        private static Viewport[] Named(PlatformSheet sheet, string prefix)
            => sheet.Viewports.Where(v => v.Id.StartsWith(prefix, StringComparison.Ordinal)).ToArray();

        // The details' titles, SPIRAL ... and RING ..., each ending with its scale.
        private static IEnumerable<string> DetailTitles(Viewport details)
            => details.Scene.Layers.Single(l => l.Id == "details.texts").Primitives.OfType<Label>().Select(l => l.Text)
                      .Where(t => t.StartsWith("SPIRAL ", StringComparison.Ordinal) || t.StartsWith("RING ", StringComparison.Ordinal));

        private static string[] TitleBlockTexts(PlatformSheet sheet)
            => sheet.Viewports[0].Scene.Layers.Where(l => l.Id == "block.title").SelectMany(l => l.Primitives).OfType<Label>()
                    .Select(l => l.Text).ToArray();

        private static void Near(double expected, double actual) => Assert.InRange(actual, expected - Tolerance, expected + Tolerance);

        private static void Box(double minX, double minY, double maxX, double maxY, Bounds actual)
        {
            Near(minX, actual.MinX);
            Near(minY, actual.MinY);
            Near(maxX, actual.MaxX);
            Near(maxY, actual.MaxY);
        }

        [Fact]
        public void Sheet2_SectionsTooTallAt1To10_AreDrawnAt1To20_WithTheirDetailsAt1To20()
        {
            // P1's three cuts on a 1500 mm pile. At 1:10 its units, 197.04 by 180.25 mm, need 114.25 + 3 x (2 + 180.25) = 661 mm
            // of the column's 574, with the details or without. At 1:20 they are 122.04 by 105.25 mm and need
            // 114.25 + 3 x (2 + 105.25) = 436 mm. The details, at 1:20 too, make none of them grow.
            PileTypeSchedule type = Three(1500);
            PlatformSheet sheet = Sheet2(type, 3);
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));

            Viewport[] sections = Named(sheet, "section-"), details = Named(sheet, "details-");
            Assert.Equal(new[] { "section-A", "section-B", "section-C" }, sections.Select(v => v.Id));
            Assert.Equal(new[] { "details-A", "details-B", "details-C" }, details.Select(v => v.Id));
            Assert.All(sections.Concat(details), v => Near(20, v.Transform.Ratio));
            Assert.All(details.SelectMany(DetailTitles), t => Assert.EndsWith("   1:20", t));

            // The stack centred in the frame's 574 mm, (574 - 436) / 2 = 69 mm under its top: the head and toe row, then the
            // units 2 mm apart, each with its details' box 6 mm right of it, 1350 / 20 + 20 = 87.5 mm wide.
            Bounds head = RebarXSheet2.Slots(type).Single(s => s.Id == RebarXSheet2.HeadDetailSlot).Paper;
            Near(584 - 69, head.MaxY);
            double x = head.MinX, top = 584 - 69 - 114.25 - 2;
            for (int i = 0; i < 3; i++)
            {
                Box(x, top - 105.25, x + 122.04, top, sections[i].Paper);
                Box(x + 128.04, top - 105.25, x + 128.04 + 87.5, top, details[i].Paper);
                top -= 105.25 + 2;
            }

            // Sheet 2 draws the sections, so its title block still names them.
            Assert.Contains("24 PILES \u00B7 DIA. 1,500 \u00B7 CAGE 18,000 \u00B7 ELEVATION, SECTIONS AND BAR SCHEDULE", TitleBlockTexts(sheet));
        }

        [Fact]
        public void Sheet2_SectionsTooWideAt1To10_AreDrawnAt1To20()
        {
            // #1541: with two runs of main bars and cover 75, a pile over about 1,650 mm had its section and its details' box
            // at 1:10 pass into the blocks column, whatever its number of cuts. At 1:20 they take half the room the pile did.
            // P1's main bars and one spiral zone give two cuts, at the top and at 10 m where the main bars change.
            foreach (double diameter in new[] { 1700.0, 1800, 2400 })
            {
                PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000, TwoRuns(), new[] { Spiral(0, 0, 18000, 150) });
                Assert.Equal(2, PileSections.CutsOf(type).Count);
                PlatformSheet sheet = Sheet2(type, 3);
                Viewport[] drawn = Named(sheet, "section-").Concat(Named(sheet, "details-")).ToArray();
                Assert.Equal(4, drawn.Length);
                Assert.All(drawn, v => Near(20, v.Transform.Ratio));
                Assert.All(drawn, v => Assert.True(v.Paper.MaxX <= RebarXSheet2.BlocksColumn.MinX, v.Id + " " + v.Paper));
            }

            // A 1600 mm pile still fits the column at 1:10.
            PileTypeSchedule fits = RebarXSheet2Tests.Type(1600, 18000, TwoRuns(), new[] { Spiral(0, 0, 18000, 150) });
            Assert.All(Named(Sheet2(fits, 3), "section-"), v => Near(10, v.Transform.Ratio));
        }

        [Fact]
        public void Sheet2_ATypeTooTallEvenAt1To20_IsRefused_NamingTheBoxAndTheScale()
        {
            // P1's three cuts on a 2500 mm pile: at 1:20 its units are 30.25 + 125 = 155.25 mm tall and need
            // 114.25 + 3 x (2 + 155.25) = 586 mm of the column's 574.
            PileTypeSchedule type = Three(2500);
            var e = Assert.Throws<InvalidOperationException>(() => Sheet2(type, 3));
            Assert.Equal("The box \"detail-pile-head\" and 3 sections at 1:20, each 155.25 mm tall, need 586 mm down the middle "
                         + "column and the frame's drawing area has 574 mm: the pile type does not fit sheet 2.", e.Message);
            Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Slots(type));
            Assert.Throws<InvalidOperationException>(() => RebarXSheet2.DetailsLeftOut(type));
        }

        [Fact]
        public void Sheet2_DetailsThatOverflowAt1To20_AreLeftOut_AndTheReasonNamesTheScale()
        {
            // A 2400 mm pile of one run of main bars whose three cuts each show a spiral zone of their own: the ring's detail
            // goes beside the last (Assign) and makes that unit grow at 1:20, so the column with the details needs more than
            // 574 mm. Without them it needs 114.25 + 3 x (2 + 150.25) = 571 mm: sheet 2 is drawn at 1:20 without them, and says so.
            PileTypeSchedule type = RebarXSheet2Tests.Type(2400, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                                                           new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) });
            IReadOnlyList<IReadOnlyList<DetailItem>> details = RebarXSheet2.Assign(PileSections.CutsOf(type));
            Assert.Equal(2, details[2].Count);
            double last = DetailsScene.Height(type, details[2], 20) + 2 * 3;
            Assert.True(last > 150.25, last + " mm");
            double with = 114.25 + 2 * (2 + 150.25) + 2 + last;
            Assert.Equal("The spiral and ring details do not fit the middle column at 1:20 (" + with.ToString("0.##", CultureInfo.InvariantCulture)
                         + " of 574 mm); sheet 2 is drawn without them.", RebarXSheet2.DetailsLeftOut(type));

            PlatformSheet sheet = Sheet2(type, 3);
            Assert.Empty(Named(sheet, "details-"));
            Assert.All(Named(sheet, "section-"), v => Near(20, v.Transform.Ratio));
            Assert.Equal(new[] { "details-A", "details-B", "details-C" },
                         RebarXSheet2.Slots(type).Select(s => s.Id).Where(id => id.StartsWith("details-", StringComparison.Ordinal)));
        }

        [Fact]
        public void Sheet2_OfATypeWithMoreThanThreeCuts_KeepsTheHeadAndToeRowAlone()
        {
            // The owner's (c) and (d) on #1521: a type of more than three cuts has every section on its sections sheet. Sheet 2
            // draws no section and no detail; its middle column holds the head and toe row, centred in the frame's height.
            PileTypeSchedule type = Four(1200);
            Assert.Equal(4, PileSections.CutsOf(type).Count);
            Assert.True(RebarXSheet3.Needed(type));
            PlatformSheet sheet = Sheet2(type, 4);
            Assert.Empty(Named(sheet, "section-"));
            Assert.Empty(Named(sheet, "details-"));
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            Assert.Equal(new[] { RebarXSheet2.HeadDetailSlot, RebarXSheet2.ToeDetailSlot }, RebarXSheet2.Slots(type).Select(s => s.Id));

            // Under the row, 2 mm down, the line that sends the reader there, at the views' title size: the row and the line,
            // 114.25 + 2 + 5 mm, centred in the frame's height (the coordinator's ruling on #1521's Q3, in #788's form).
            Bounds head = RebarXSheet2.Slots(type)[0].Paper;
            Near(584 - (574 - 121.25) / 2, head.MaxY);
            Label see = Assert.Single(sheet.Viewports[0].Scene.Layers.Single(l => l.Id == RebarXSheet2.SeeSectionsId).Primitives.OfType<Label>());
            Assert.Equal("SECTIONS A TO D: SEE SHEET 3", see.Text);
            Near(head.MinX, see.Anchor.X);
            Near(head.MinY - 2, see.Anchor.Y);
            Assert.Equal(LabelAlignment.TopLeft, see.Alignment);
            Near(5, see.Size);
            Assert.Equal(3, RebarXSheet3.SectionsSheetOf(type));
            Assert.Equal(4, RebarXSheet3.SheetsOf(type));
            Assert.Equal(2, RebarXSheet3.SectionsSheetOf(RebarXSheet2Tests.P1()));
            Assert.Equal(3, RebarXSheet3.SheetsOf(RebarXSheet2Tests.P1()));
            Assert.DoesNotContain(Sheet2(RebarXSheet2Tests.P1(), 3).Viewports[0].Scene.Layers, l => l.Id == RebarXSheet2.SeeSectionsId);

            string[] texts = TitleBlockTexts(sheet);
            Assert.Contains("PILE TYPE P1: REINFORCEMENT DETAILS", texts);
            Assert.Contains("24 PILES \u00B7 DIA. 1,200 \u00B7 CAGE 18,000 \u00B7 ELEVATION AND BAR SCHEDULE", texts);
            Assert.Contains("PRJ-RX-P1-02", texts);
            Assert.Contains("2 OF 4", texts);

            // Its sections sheet is its sheet 3, so it has 3 sheets at least.
            Assert.Throws<ArgumentOutOfRangeException>(() => Sheet2(type, 2));
        }

        [Fact]
        public void Sheet3_IsMade_OnlyForMoreThanThreeCuts()
        {
            PileTypeSchedule p1 = RebarXSheet2Tests.P1();
            Assert.Equal(3, PileSections.CutsOf(p1).Count);
            Assert.False(RebarXSheet3.Needed(p1));
            Assert.Equal("type", Assert.Throws<ArgumentException>(() => Sheet3(p1)).ParamName);
            Assert.Throws<ArgumentException>(() => RebarXSheet3.SectionRatioOf(p1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Sheet3(Four(1200), 2));
            Assert.Throws<ArgumentNullException>(() => RebarXSheet3.Needed(null));
            Assert.Throws<ArgumentNullException>(() => RebarXSheet3.Of(Four(1200), null, Notes, Array.Empty<Party>(), Array.Empty<Revision>(),
                                                                        Array.Empty<Reference>(), null, 4, "v1"));
        }

        [Fact]
        public void Sheet3_DrawsEverySection_ItsDetailsBeside_At1To10_InColumnsCentredInTheRoom()
        {
            // Four cuts of a 1200 mm pile: units 167.04 by 150.25 mm, none grown by its details. Three stand in a column,
            // 3 x 150.25 + 2 x 2 = 454.75 mm of the room's 574; the fourth starts a second column 6 mm to the right. A column is
            // a unit, 6 mm and the details' box, 1050 / 10 + 20 = 125 mm: 298.04 mm. The two take 602.08 mm of the room's 671,
            // so 34.46 mm stand either side, and the columns' tops stand 59.625 mm under the frame's.
            PileTypeSchedule type = Four(1200);
            PlatformSheet sheet = Sheet3(type);
            Assert.Equal(new[] { RebarXSheet2.PaperId, "section-A", "details-A", "section-B", "details-B", "section-C", "details-C",
                                 "section-D", "details-D" }, sheet.Viewports.Select(v => v.Id));
            Box(10, 10, 681, 584, RebarXSheet3.Room);
            Near(10, RebarXSheet3.SectionRatioOf(type));
            Viewport[] sections = Named(sheet, "section-"), details = Named(sheet, "details-");
            Assert.All(sections.Concat(details), v => Near(10, v.Transform.Ratio));
            Assert.All(details.SelectMany(DetailTitles), t => Assert.EndsWith("   1:10", t));

            double left = 10 + (671 - 602.08) / 2, top = 584 - (574 - 454.75) / 2;
            Near(44.46, left);
            Near(584 - 59.625, top);
            for (int i = 0; i < 3; i++)
            {
                double y = top - i * (150.25 + 2);
                Box(left, y - 150.25, left + 167.04, y, sections[i].Paper);
                Box(left + 173.04, y - 150.25, left + 298.04, y, details[i].Paper);
            }
            double second = left + 298.04 + 6;
            Box(second, top - 150.25, second + 167.04, top, sections[3].Paper);
            Box(second + 173.04, top - 150.25, second + 298.04, top, details[3].Paper);
            Near(left - 10, 681 - (second + 298.04));

            // Each section's axis at its unit's place, as on sheet 2 (s3:131): 3 + 9 + 60 mm across and 3 + 10 + 60 mm down.
            Point2 axis = sections[0].Transform.ToPaper(new Point2(0, 0));
            Near(left + 72, axis.X);
            Near(top - 73, axis.Y);
        }

        [Fact]
        public void Sheet3_TitleBlock_NamesTheSectionsSheet_AndTheBlocksStandAsOnSheet2()
        {
            // The owner's (b): «PILE TYPE <mark>: SECTIONS», the type's sheet 3, its drawing number made for sheet 3.
            PileTypeSchedule type = Four(1200);
            PlatformSheet three = Sheet3(type), two = Sheet2(type, 4);
            string[] texts = TitleBlockTexts(three);
            Assert.Contains("PILE TYPE P1: SECTIONS", texts);
            Assert.Contains("24 PILES \u00B7 DIA. 1,200 \u00B7 CAGE 18,000 \u00B7 SECTIONS, SPIRAL AND RING DETAILS", texts);
            Assert.Contains("PRJ-RX-P1-03", texts);
            Assert.Contains("3 OF 4", texts);

            // The paper space is sheet 2's but for the title block and the line that sends the reader here: the frame, its grid
            // and every block in the same place, holding the same (the owner on #660: the notes in the same place on every sheet).
            Scene paper3 = three.Viewports[0].Scene, paper2 = two.Viewports[0].Scene;
            Assert.Equal(paper2.Layers.Select(l => l.Id).Where(id => id != RebarXSheet2.SeeSectionsId), paper3.Layers.Select(l => l.Id));
            foreach (Layer layer in paper2.Layers.Where(l => l.Id != "block.title" && l.Id != RebarXSheet2.SeeSectionsId))
                Assert.Equal(layer.Primitives.Select(p => (p.Bounds, (p as Label)?.Text)),
                             paper3.Layers.Single(l => l.Id == layer.Id).Primitives.Select(p => (p.Bounds, (p as Label)?.Text)));
        }

        [Fact]
        public void Sheet3_TooWideAt1To10_IsDrawnAt1To20()
        {
            // Four cuts of a 1500 mm pile. At 1:10 its units, 180.25 mm tall, stand three to a column, and two columns, each
            // 197.04 + 6 + 155 = 358.04 mm wide, need 722.08 mm of the room's 671. At 1:20 the four stand in one column,
            // 4 x 105.25 + 3 x 2 = 427 mm tall and 122.04 + 6 + 87.5 = 215.54 mm wide, centred in the room.
            PileTypeSchedule type = Four(1500);
            PlatformSheet sheet = Sheet3(type);
            Near(20, RebarXSheet3.SectionRatioOf(type));
            Viewport[] sections = Named(sheet, "section-"), details = Named(sheet, "details-");
            Assert.Equal(4, sections.Length);
            Assert.Equal(4, details.Length);
            Assert.All(sections.Concat(details), v => Near(20, v.Transform.Ratio));
            Assert.All(details.SelectMany(DetailTitles), t => Assert.EndsWith("   1:20", t));
            double left = 10 + (671 - 215.54) / 2, top = 584 - (574 - 427) / 2.0;
            for (int i = 0; i < 4; i++)
                Box(left, top - i * 107.25 - 105.25, left + 122.04, top - i * 107.25, sections[i].Paper);
        }

        [Fact]
        public void Sheet3_TooWideEvenAt1To20_IsRefused_NamingTheBox()
        {
            // Four cuts of a 3300 mm pile at 1:20: units 30.25 + 165 = 195.25 mm tall stand two to a column, and two columns,
            // each 212.04 + 6 + 3150 / 20 + 20 = 395.54 mm wide, need 797.08 mm of the room's 671. The first passes the frame.
            PileTypeSchedule type = Four(3300);
            var e = Assert.Throws<InvalidOperationException>(() => Sheet3(type));
            Assert.StartsWith("The box \"section-A\" ", e.Message);
            Assert.EndsWith(" passes the frame's drawing area (10, 10)-(831, 584). The sections at 1:20 do not fit the pile type's sections sheet.",
                            e.Message);
        }
    }
}
