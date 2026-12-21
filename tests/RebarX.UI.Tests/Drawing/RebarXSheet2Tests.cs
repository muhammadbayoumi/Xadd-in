using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using mbi.cad;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// RebarX's sheet 2 as a platform sheet (#1313, #1106 T5b part 1). Every place and size is read from the builders of
    /// the agreed pages: "s2" is docs/rebarx/pages/2026-12-21-sheet-2-content/build.py (rev 6), "s11" is
    /// docs/rebarx/pages/2026-12-18-drawing-sheet-arranged/build.py (step 11), "blk" is
    /// docs/rebarx/pages/2026-12-21-a1-sheet-blocks/build.py, and "s3" is
    /// docs/rebarx/pages/2026-12-16-drawing-sheet-sections/build.py. A value the builders compute is the one they print
    /// for the example "example-p1-whole-mm" (rev 6 run on main, 2026-12-21). The builders' y runs down from the sheet's
    /// top; the sheet's runs up, so a builder's y is 594 less it.
    /// </summary>
    public class RebarXSheet2Tests
    {
        private const double Tolerance = 1e-9;
        private const double A1Height = 594;          // blk:27

        // tests/RebarX.Core.Tests/vectors/pile_schedule.json, the case "example-p1-whole-mm", built in code: P1, 1200 mm,
        // 18 m, 24 piles, its rounding to a whole mm; the vector has no cap.
        private static PileTypeSchedule P1()
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 60, 100, cutLengthRounding: CutLengthRounding.OneMm, cover: 75),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 18000, 24) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 18000, 20, 2000) },
                Enumerable.Range(0, 24).Select(i => new PileRow(i, "P" + (i + 1), "P1", 1000 + 3.6 * (i % 6), 2000 + 3.6 * (i / 6), -2.5, -20.5)));
            return PileSchedule.Build(project).Types.Single();
        }

        private static readonly TitleBlock Title = new TitleBlock("[Legal owner]", "[Project]", "[Client]", "[AB]", "[CD]", "[EF]",
                                                                  TitleBlock.DefaultStatus, "PRJ-RX", null);

        private static readonly IReadOnlyList<string> Notes = new[] { "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE." };

        private static PlatformSheet Sheet2() => RebarXSheet2.Of(P1(), Title, Notes, 3, "v1");

        private static void Near(double expected, double actual) => Assert.InRange(actual, expected - Tolerance, expected + Tolerance);

        private static void Box(double minX, double minY, double maxX, double maxY, Bounds actual)
        {
            Near(minX, actual.MinX);
            Near(minY, actual.MinY);
            Near(maxX, actual.MaxX);
            Near(maxY, actual.MaxY);
        }

        [Fact]
        public void Sheet2_IsA1Landscape_WithTheFrame()
        {
            PlatformSheet sheet = Sheet2();

            // blk:27, W, H = 841.0, 594.0: A1 landscape; s2:82 takes the frame and blocks from it.
            Assert.Equal("A1", sheet.Size.Name);
            Assert.Equal(841, sheet.Size.Width);
            Assert.Equal(594, sheet.Size.Height);

            // The frame and the blocks are one viewport at 1:1 over the whole sheet, drawn first.
            Viewport paper = sheet.Viewports[0];
            Assert.Equal(RebarXSheet2.PaperId, paper.Id);
            Assert.Equal(sheet.Size.Paper, paper.Paper);
            Assert.Equal(1, paper.Transform.Scale);
            Layer frame = paper.Scene.Layers.Single(l => l.Id == "sheet.frame");
            // blk:27, M = 10.0, and blk:49, the frame 10 mm in on every side.
            Box(10, 10, 831, 584, Bounds.Of(Assert.IsType<Polyline>(frame.Primitives.Single()).Points));
            // blk:54-68: the ISO 5457 grid reference and centring marks.
            Assert.Contains(paper.Scene.Layers, l => l.Id == "sheet.grid");
        }

        [Fact]
        public void Sheet2_BlocksColumn_Is150mm_AtTheRight()
        {
            // blk:28, RW = 150; blk:29, XR = W - M - RW = 681; s2:63 asserts it. The column runs the frame's height (blk:119-124).
            Box(681, 10, 831, 584, RebarXSheet2.BlocksColumn);

            Layer frames = Sheet2().Viewports[0].Scene.Layers.Single(l => l.Id == "sheet.blocks");
            List<Bounds> boxes = frames.Primitives.OfType<Polyline>().Select(p => Bounds.Of(p.Points)).ToList();
            // The owner's order, bottom to top, the optional code block left out (SheetBlocks.OwnerOrder, blk:116-117).
            Assert.Equal(SheetBlocks.OwnerOrder.Count - 1, boxes.Count);
            Assert.All(boxes, b => { Near(681, b.MinX); Near(831, b.MaxX); });
            // The title block on the frame's bottom, the key plan filling to its top (blk:121-124).
            Near(10, boxes.Min(b => b.MinY));
            Near(584, boxes.Max(b => b.MaxY));
            Near(10 + SheetBlockContent.TitleBlockHeightMm(), boxes.OrderBy(b => b.MinY).First().MaxY);
            // Each block's label (blk:146-188), the title block without one.
            string[] labels = frames.Primitives.OfType<Label>().Select(l => l.Text).ToArray();
            Assert.Equal(new[]
            {
                "CONTRACTOR", "CONTRACTOR'S DESIGNER", "OWNER'S CONSULTANT", "OWNER'S DESIGNER", "PROJECT MANAGEMENT (PMO)",
                "PROJECT", "OWNER", "REVISIONS", "REFERENCE DRAWINGS AND DOCUMENTS", "NOTES", "KEY PLAN (NTS)",
            }, labels);

            // The title block filled from the title block's values (#1184), the drawing number made for sheet 2.
            string[] texts = Sheet2().Viewports[0].Scene.Layers.Where(l => l.Id == "block.title").SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToArray();
            Assert.Contains("PILE TYPE P1: REINFORCEMENT DETAILS", texts);          // blk:223
            Assert.Contains("[AB]", texts);
            Assert.Contains("PRJ-RX-P1-02", texts);
            Assert.Contains("2 OF 3", texts);                                         // blk:228
            // The notes from ProjectNotes (#1186).
            Assert.Contains(Sheet2().Viewports[0].Scene.Layers.Single(l => l.Id == "block.notes").Primitives.OfType<Label>(), l => l.Text == Notes[0]);
        }

        [Fact]
        public void Sheet2_Elevation_AtTheBuildersScaleAndPlace()
        {
            Viewport elevation = Sheet2().Find(RebarXSheet2.ElevationId);

            Assert.NotNull(elevation);
            // s11:354, ELEV_PILE_W = s10.D / s10.SC: the pile drawn at 1:20 across.
            Near(20, elevation.Transform.Ratio);
            // The band: from half the 6 mm gap right of the main bars (s2:567-569, main_bars returns 71.2 for P1's two runs:
            // x0 = M + 16, COL_W = 38 at s2:424, + 7.2 at s2:459) to half the 4 mm gap left of the middle column (s2:573,
            // x_mid = ex + ELEV_W + 4 = 292.68), the frame's height.
            Box(74.2, 10, 290.68, 584, elevation.Paper);
            // The cut-off on the pile's axis: s2:571 nests the elevation at ex = 68.68 (s2:569, ELEV_LEFT 8.52 at s2:219),
            // M = 10 down; the axis is (LAY L + LAY R) / 2 = (83.775 + 143.775) / 2 in it (s11:363), the cut-off EL_TOP =
            // 68.4401544401544 down (s2:138, s11:363).
            Point2 cutOff = elevation.Transform.ToPaper(new Point2(0, 0));
            Near(68.68 + 113.775, cutOff.X);
            Near(A1Height - (10 + 68.4401544401544), cutOff.Y);

            // The cage at the builder's height down (s11:358, s2.ROOM = s10.ROOM_CAP; step 10's builder,
            // docs/rebarx/pages/2026-12-18-drawing-sheet-by-sheet/build.py:93, ROOM / (1 + ABOVE / CAGE) = 524 / (1 + 1425 / 18000)
            // = 485.56 mm), not the Drawing tab's 4 D.
            Point2 foot = elevation.Transform.ToPaper(new Point2(0, -18));
            Assert.InRange(cutOff.Y - foot.Y, 485.555, 485.565);
            Near(524 / (1 + 1425.0 / 18000), cutOff.Y - foot.Y);
            Near(524 / (1 + 1425.0 / 18000) * 20 / 18000, elevation.Scene.VerticalExaggeration);
        }

        [Fact]
        public void Sheet2_Sections_At1To10_InTheMiddleColumn()
        {
            PlatformSheet sheet = Sheet2();
            IReadOnlyList<SectionCut> cuts = PileSections.Cuts(18000, P1().LongitudinalZones, P1().SpiralZones, P1().RingZones);
            Assert.Equal(3, cuts.Count);

            // s2:584-604: the cap row 114.25 high (s2:578), then each section unit 167.04 by 150.25 (s2:530), 2 mm apart, the
            // stack 571 of the 574 mm centred (s2:582-584): the units at y = 127.75, 280.0 and 432.25 down, x_mid = 292.68.
            double[] tops = { 127.75, 280.0, 432.25 };
            for (int i = 0; i < cuts.Count; i++)
            {
                Viewport section = sheet.Find(RebarXSheet2.SectionId(cuts[i]));
                Assert.NotNull(section);
                Near(10, section.Transform.Ratio);                                   // s11:129, SEC_SCALE = 10.0
                Box(292.68, A1Height - tops[i] - 150.25, 292.68 + 167.04, A1Height - tops[i], section.Paper);
                // The pile's axis at the unit's (72, 73): s3:131, cx = x0 + left + R, cy = EDGE + 10 + R, R = 60 at 1:10.
                Point2 axis = section.Transform.ToPaper(new Point2(0, 0));
                Near(292.68 + 72, axis.X);
                Near(A1Height - tops[i] - 73, axis.Y);
            }
            // The paper, the elevation and the three sections: nothing else is printed.
            Assert.Equal(new[] { "paper", "elevation", "section-A", "section-B", "section-C" }, sheet.Viewports.Select(v => v.Id));
        }

        [Fact]
        public void Sheet2_Slots_AreReserved_AndEmpty()
        {
            PileTypeSchedule type = P1();
            IReadOnlyList<SheetSlot> slots = RebarXSheet2.Slots(type);

            Assert.Equal(new[] { "main-bars", "detail-pile-head", "detail-pile-toe", "details-A", "details-B", "details-C" }, slots.Select(s => s.Id));
            Dictionary<string, Bounds> at = slots.ToDictionary(s => s.Id, s => s.Paper);
            // The main bars: from the frame to half the 6 mm gap before the elevation (s2:567-569), the frame's height.
            Box(10, 10, 74.2, 584, at["main-bars"]);
            // The head's detail where s2:585 nests the cap section, 177.88 by 114.25 (its viewBox) at (292.68, 11.5) down.
            Box(292.68, A1Height - 11.5 - 114.25, 292.68 + 177.88, A1Height - 11.5, at["detail-pile-head"]);
            // The toe's detail beside it, 6 mm on (s2:588), 170.12 by 91 at (476.56, 34.75) down (s2:589).
            Box(476.56, A1Height - 34.75 - 91, 476.56 + 170.12, A1Height - 34.75, at["detail-pile-toe"]);
            // Each section's details 6 mm right of the widest unit (s2:593, xd = 465.72), as wide as the largest A at 1:10
            // and 20 mm (s2:606: the spirals' 1050), level with its unit.
            double[] tops = { 127.75, 280.0, 432.25 };
            string[] letters = { "A", "B", "C" };
            for (int i = 0; i < 3; i++)
                Box(465.72, A1Height - tops[i] - 150.25, 465.72 + 105 + 20, A1Height - tops[i], at["details-" + letters[i]]);

            // None is printed: no viewport takes a slot's id or box.
            PlatformSheet sheet = RebarXSheet2.Of(type, Title, Notes, 3, "v1");
            Assert.All(slots, s => Assert.Null(sheet.Find(s.Id)));
            Assert.All(slots, s => Assert.DoesNotContain(sheet.Viewports, v => v.Paper.Equals(s.Paper)));
        }

        [Fact]
        public void Sheet2_NothingOverlaps_AndAllInsideTheFrame()
        {
            PileTypeSchedule type = P1();
            PlatformSheet sheet = RebarXSheet2.Of(type, Title, Notes, 3, "v1");
            Bounds inside = SheetFrame.Inside(sheet.Size, SheetFrame.DefaultMarginMm);

            List<(string Id, Bounds Paper)> boxes = sheet.Viewports.Skip(1).Select(v => (v.Id, v.Paper))
                                                         .Concat(RebarXSheet2.Slots(type).Select(s => (s.Id, s.Paper)))
                                                         .Concat(new[] { ("blocks", RebarXSheet2.BlocksColumn) }).ToList();
            Assert.All(boxes, b => Assert.True(inside.Contains(b.Paper), b.Id));
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                {
                    Bounds a = boxes[i].Paper, b = boxes[j].Paper;
                    double across = Math.Min(a.MaxX, b.MaxX) - Math.Max(a.MinX, b.MinX), up = Math.Min(a.MaxY, b.MaxY) - Math.Max(a.MinY, b.MinY);
                    Assert.False(across > Tolerance && up > Tolerance, boxes[i].Id + " overlaps " + boxes[j].Id);
                }

            // A notes block too tall for the column is refused by the stack, not drawn over another block.
            Assert.ThrowsAny<ArgumentException>(() => RebarXSheet2.Of(type, Title, Enumerable.Repeat("NOTE", 200).ToList(), 3, "v1"));
        }

        [Fact]
        public void Sheet2_Overlap_IsRefused_NamingBothBoxes()
        {
            var e = Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Check(new[]
            {
                ("elevation", new Bounds(74.2, 10, 290.68, 584)),
                ("main-bars", new Bounds(10, 10, 80, 584)),
            }, SheetFrame.Inside(SheetSize.A1, SheetFrame.DefaultMarginMm)));
            Assert.Contains("\"elevation\"", e.Message);
            Assert.Contains("\"main-bars\"", e.Message);

            var outside = Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Check(new[]
            {
                ("elevation", new Bounds(5, 10, 290.68, 584)),
            }, SheetFrame.Inside(SheetSize.A1, SheetFrame.DefaultMarginMm)));
            Assert.Contains("\"elevation\"", outside.Message);
        }

        [Fact]
        public void Sheet2_WritesAPdf_AndADwg()
        {
            PlatformSheet sheet = Sheet2();

            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            byte[] pdf = SheetPdf.Write(sheet, font);
            Assert.True(pdf.Length > 0);
            // The screen's flatten takes it too.
            Assert.NotNull(SheetScene.Of(sheet));
            // And the DWG's document (SheetCad, mbi.cad).
            Assert.NotEmpty(SheetCad.Build(sheet).Entities);
        }
    }
}
