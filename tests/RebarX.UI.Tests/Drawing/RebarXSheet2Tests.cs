using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.cad;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Xunit;
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>
    /// RebarX's elevation sheet as a platform sheet (#1313, #1106 T5b part 1). Every place and size is read from the builders of
    /// the agreed pages: "s2" is docs/rebarx/pages/2026-12-21-sheet-2-content/build.py (rev 6; rev 7 for its main bars),
    /// "s11" is docs/rebarx/pages/2026-12-18-drawing-sheet-arranged/build.py (step 11), "blk" is
    /// docs/rebarx/pages/2026-12-21-a1-sheet-blocks/build.py, and "s3" is
    /// docs/rebarx/pages/2026-12-16-drawing-sheet-sections/build.py. A value the builders compute is the one they print
    /// for the example "example-p1-whole-mm" (rev 6 run on main, 2026-12-21). The builders' y runs down from the sheet's
    /// top; the sheet's runs up, so a builder's y is 594 less it.
    /// <para>
    /// The class sits in the namespace <c>RebarX.UI.Tests.Drawing</c>, with <see cref="MainBarsSceneTests"/>, so that the
    /// filter FullyQualifiedName~RebarX.UI.Tests.Drawing runs it: in RebarX.UI.Tests it matched nothing.
    /// </para>
    /// </summary>
    public class RebarXSheet2Tests
    {
        private const double Tolerance = 1e-9;
        private const double A1Height = 594;          // blk:27

        private static PileTypeSchedule Regular(int diameter, int length, int zones, int spirals, bool cap, bool laps)
            => Type(diameter, length, Enumerable.Range(0, zones).Select(i =>
                    new LongitudinalZoneRow(i, "P1", i * length / zones, (i + 1) * length / zones, diameter < 1000 ? 16 - i : 32 - 2 * i, diameter < 1000 ? 16 : 32)).ToArray(),
                Enumerable.Range(0, spirals).Select(i =>
                    new SpiralZoneRow(i, "P1", i * length / spirals, (i + 1) * length / spirals, 12, 150 + 25 * i)).ToArray(),
                cap ? 1500 : (double?)null, below: 100, lapSections: laps);

        private static void CheckPair(PlatformSheet sheet, double expected)
        {
            var font = SheetFont.Read(out _);
            foreach (string id in new[] { RebarXSheet2.HeadDetailSlot, RebarXSheet2.ToeDetailSlot })
            {
                var view = sheet.Find(id);
                Near(expected, view.Transform.Ratio);
                foreach (var part in view.Scene.Layers.SelectMany(layer => layer.Primitives))
                {
                    IEnumerable<Primitive> parts = part is Dimension dim ? dim.Parts(view.Transform.View) : new[] { part };
                    foreach (var label in parts.OfType<Label>())
                    {
                        Assert.True(label.Size == 3.5 || label.Size == 5);
                        Assert.True(view.Paper.Inflate(1e-6, 1e-6).Contains(FontMeasure.OnPaper(label, view.Transform, font)),
                                    id + " " + label.Text);
                    }
                }
            }
        }

        /// <summary>The ordinary pile grows one step. Its section and single bars keep their scale.</summary>
        [Fact]
        public void Sheet2_2575_Ordinary()
        {
            var sheet = SheetOf(PileSchedule.Build(BarScheduleFormTests.Case("01-simple-pile")).Types.Single());
            Near(20, sheet.Find("elevation").Transform.Ratio);
            Near(10, sheet.Find("section-A").Transform.Ratio);
            Near(10, sheet.Find("details-A").Transform.Ratio);
            CheckPair(sheet, 15);
        }

        /// <summary>Use the height above the reference to sheet 3.</summary>
        [Fact]
        public void Sheet2_2575_Wide()
        {
            var sheet = SheetOf(Regular(3000, 12000, 8, 1, false, false));
            Near(3000.0 / 88, sheet.Find("elevation").Transform.Ratio);
            CheckPair(sheet, 30);
        }

        /// <summary>Three sections leave room for a shorter stretch of cage with all the same notes.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        public void Sheet2_2575_ThreeSections(int spirals)
        {
            var type = Regular(3000, 60000, 3, spirals, false, false);
            var sheet = SheetOf(type);
            AssertClear(type, sheet);
            CheckPair(sheet, 30);
        }

        /// <summary>A pile whose details are already larger than its elevation keeps their scale, boxes and drawing.</summary>
        [Fact]
        public void Sheet2_2575_Unchanged()
        {
            var type = Regular(1200, 60000, 1, 1, true, false);
            var sheet = SheetOf(type);
            var before = RebarXSheet2.Layout.BeforeEnlargement(SheetSize.A1, type, SheetFont.Read(out _));
            Assert.True(before.HeadPlan.Ratio < RebarXSheet2.ElevationRatioOf(SheetSize.A1, type));
            foreach (var old in before.DetailViews(type, "v1"))
            {
                var now = sheet.Find(old.Id);
                Assert.Equal((old.Transform.Ratio, old.Paper), (now.Transform.Ratio, now.Paper));
                Assert.Equal(old.Scene.Layers.Select(l => (l.Id, l.Primitives.Count())), now.Scene.Layers.Select(l => (l.Id, l.Primitives.Count())));
            }
        }

        /// <summary>Shorter labels let pile 75 grow one step. Pile 79 still fits only at the elevation scale.</summary>
        [Theory]
        [InlineData(75, true)]
        [InlineData(79, false)]
        public void Sheet2_2575_EnlargeWhereTheLabelsFit(int number, bool enlarged)
        {
            var type = HardPile(number);
            double elevation = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type);
            Assert.True(RebarXSheet2.Layout.BeforeEnlargement(SheetSize.A1, type, SheetFont.Read(out _)).HeadPlan.Ratio > elevation);
            CheckPair(SheetOf(type), enlarged ? 15 : elevation);
        }

        /// <summary>Check both sheets with and without caps and lap sections.</summary>
        [Fact]
        public void Sheet2_2575_Grid()
        {
            // How many spiral and ring viewports printed on each sheet before #2575, in grid order.
            const string counts = "133113311331133113311331143113311431133114311331133113311331"
                                + "134113311441143113321431133114311432143114321431143114311432";
            int index = 0;
            var failures = new List<string>();
            foreach (int d in new[] { 600, 1200, 1800, 2400, 3000 })
            foreach (int length in new[] { 12000, 30000, 60000 })
            foreach (int zones in Enumerable.Range(1, 8))
            {
                var type = Regular(d, length, zones, zones % 4 < 2 ? 1 : 3, (zones + d / 600) % 2 == 0, zones > 4);
                Assert.False(PileScenes.Stops(type), $"{d}/{length}/{zones} {PileScenes.Refusal(type)}");
                var sheet = SheetOf(type);
                AssertClear(type, sheet);
                var pages = RebarXSheet3.Needed(SheetSize.A1, type) ? Enumerable.Range(0, RebarXSheet3.Count(SheetSize.A1, type))
                    .Select(i => RebarXSheet3.Of(SheetSize.A1, type, Title, Notes, Array.Empty<Party>(), Array.Empty<Revision>(),
                        Array.Empty<Reference>(), null, ProjectSheets.ScheduleOf(SheetSize.A1, type), "v1", new List<string>().AddRange, page: i)).ToArray() : new[] { sheet };
                int baseline = counts[index++] - '0';
                var views = pages.SelectMany(p => p.Viewports).ToArray();
                var boxes = views.Where(v => v.Id.StartsWith("details-")).ToArray();
                // A spiral and its ring can share one viewport at the larger scale.
                // Count the drawings, and check that each cut still has at most one box.
                Assert.InRange(boxes.Length, 1, PileSections.CutsOf(type).Count);
                int drawings = boxes.SelectMany(v => v.Scene.Layers).SelectMany(l => l.Primitives).OfType<Label>()
                    .Count(l => l.Text.StartsWith("SPIRAL ·") || l.Text.StartsWith("RING ·"));
                Assert.True(drawings >= baseline, $"{d}/{length}/{zones} has {drawings} drawings, expected at least {baseline}");
                foreach (var page in pages.Where(p => p != sheet))
                    RebarXSheet2.Check(page.Viewports.Skip(1).Select(v => (v.Id, v.Paper)).ToList(), RebarXSheet2.Inside(SheetSize.A1));
                var cuts = views.Where(v => v.Id.StartsWith("section-")).ToArray();
                Assert.Equal(PileSections.CutsOf(type).Count, cuts.Length);
                foreach (var view in views.Where(v => v.Id.StartsWith("details-") || v.Id.StartsWith("section-")))
                    Near(cuts[0].Transform.Ratio, view.Transform.Ratio);
                double ratio = sheet.Find(RebarXSheet2.HeadDetailSlot).Transform.Ratio;
                CheckPair(sheet, ratio);
                if (ratio > RebarXSheet2.ElevationRatioOf(SheetSize.A1, type)) failures.Add($"{d}/{length}/{zones}");
            }
            Assert.Equal(120, index);
            Assert.Empty(failures);
        }

        // tests/RebarX.Core.Tests/vectors/pile_schedule.json, the case "example-p1-whole-mm", built in code: P1, 1200 mm,
        // 18 m, 24 piles, its rounding to a whole mm; the vector has no cap. The projection is 40 bar diameters, as s2:68-71
        // runs the case (step 10's ANCH), and the bars that stop run one lap past their zone, as s2 drew them before #1494
        // (Bars past zone change One lap, #1500): its two longitudinal runs are then both lapped, as s2's main bars draw them.
        internal static PileTypeSchedule P1() => Schedule().Types.Single();

        // P1's 24 piles: a 6 × 4 grid 3.6 m apart from (1000, 2000), marked P1 to P24 in the table's order, west to east and
        // then south to north.
        private static PileRow[] Grid()
            => Enumerable.Range(0, 24).Select(i => new PileRow(i, "P" + (i + 1), "P1", 1000 + 3.6 * (i % 6), 2000 + 3.6 * (i / 6), -2.5, -20.5)).ToArray();

        // P1's project and the schedule built from it, so that a test takes both the type and its key plan (#1385):
        // KeyPlanPile's constructor is the core's own. The piles are P1's 24 unless others of type P1 are given. With
        // otherType, the key plan shows the whole project (KeyPlanPiles.Project), and a second type, P2, P1's type and zone
        // rows under its own mark, has one pile, Q1, at (1030, 2000): east of P1's grid, so P1's key plan shows it open.
        internal static PileSchedule Schedule(IReadOnlyList<PileRow> piles = null, bool otherType = false)
        {
            piles = piles ?? Grid();
            string[] types = otherType ? new[] { "P1", "P2" } : new[] { "P1" };
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 60, 100, roundAsCode: false,
                                    barShapeReference: BarShapeReference.Bs8666Of2005,     // P1's lengths, 2005's (#1555)
                                    cover: 75, projection: 40, keyPlanPiles: otherType ? KeyPlanPiles.Project : KeyPlanPiles.Type,
                                    barsPastZoneChange: BarsPastZoneChange.OneLap, maxLiftedCageLength: Example.AnyCage),
                types.Select((t, i) => new PileTypeRow(i, t, 1200, 75, 18000, t == "P1" ? piles.Count : 1)),
                types.SelectMany((t, i) => new[] { new LongitudinalZoneRow(2 * i, t, 0, 10000, 20, 25), new LongitudinalZoneRow(2 * i + 1, t, 10000, 18000, 10, 25) }),
                types.SelectMany((t, i) => new[] { new SpiralZoneRow(2 * i, t, 0, 3000, 12, 100), new SpiralZoneRow(2 * i + 1, t, 3000, 18000, 12, 150) }),
                types.Select((t, i) => new RingZoneRow(i, t, 0, 18000, 20, 2000)),
                otherType ? piles.Concat(new[] { new PileRow(piles.Count, "Q1", "P2", 1030, 2000, -2.5, -20.5) }) : piles);
            return PileSchedule.Build(project);
        }

        private static readonly TitleBlock Title = new TitleBlock("[Legal owner]", "[Project]", "[Client]", "[AB]", "[CD]", "[EF]",
                                                                  TitleBlock.DefaultStatus, "PRJ-RX", null);

        private static readonly IReadOnlyList<string> Notes = new[] { "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE." };

        [Theory]
        [InlineData("elevation")]
        [InlineData("section")]
        [InlineData("head")]
        [InlineData("toe")]
        [InlineData("bottom")]
        public void Concrete_on_screen_uses_the_area_role_and_keeps_its_outline(string part)
        {
            var type = P1();
            Scene scene = part switch
            {
                "elevation" => ElevationScene.Draw(type, "v1"),
                "section" => SectionScene.Draw(type, PileSections.CutsOf(type).First(), "v1"),
                "head" => Sheet2().Find(RebarXSheet2.HeadDetailSlot).Scene,
                "toe" => Sheet2().Find(RebarXSheet2.ToeDetailSlot).Scene,
                _ => Sheet2().Find(RebarXSheet2.ElevationId).Scene
            };
            var font = new TrueTypeFont(File.ReadAllBytes(SheetFontFile.Path));
            string svg = SceneSvg.Write(scene, SceneSvg.PaperOf(scene, 10), font, RebarXPrint.Palette);
            Assert.Contains("fill=\"var(--drawing-concrete-area,", svg);
            Assert.DoesNotContain("fill=\"var(--drawing-concrete,", svg);
            Assert.Contains("stroke=\"var(--drawing-concrete,", svg);
        }

        private static PlatformSheet Sheet2() => SheetOf(P1());

        // The elevation sheet of a type, under this class's title block and notes.
        internal static PlatformSheet SheetOf(PileTypeSchedule type) => RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, Math.Max(3, ProjectSheets.ScheduleOf(SheetSize.A1, type)), "v1", new List<string>().AddRange);

        // Cases 19 and 20. The four piles have a toe at 9,100 mm and a cage length of 9,000 mm.
        [Theory]
        [InlineData(8000)]
        [InlineData(10000)]
        public void ZoneWarning_keeps_the_typed_end_and_makes_sheet_2(int end)
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, 4) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 5000, 12, 25), new LongitudinalZoneRow(1, "P1", 5000, end, 12, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) },
                Enumerable.Range(0, 4).Select(i => new PileRow(i, "P" + i, "P1", 1000 + 3.6 * (i % 2), 2000 + 3.6 * (i / 2), -2, -11.1, cap: "PC1")),
                new[] { new PileCapRow(0, "PC1", 1500) });
            var schedule = PileSchedule.Build(project);
            var type = schedule.Types.Single();
            var warning = Assert.Single(schedule.Issues, i => i.RuleId == PileRules.ZonesDoNotCover);
            Assert.Equal(IssueSeverity.Warning, warning.Severity);
            Assert.Empty(warning.Blocks);
            if (end > 9100) Near(900, double.Parse(warning.Data["pastToe"], CultureInfo.InvariantCulture));
            else Assert.False(warning.Data.ContainsKey("pastToe"));
            Assert.Equal(9000, type.Row.CageLength);
            Assert.Equal(end, type.LongitudinalZones.Last().To);
            var bars = type.Placements.Where(b => b.Role == BarRole.Longitudinal).OrderByDescending(b => b.Bar.Bar).ToList();
            Assert.Equal(new[] { 7500, end - 5000 }, bars.Select(b => b.Bar.Length));
            Assert.All(bars, b => Assert.Equal(12, b.PerPile));
            Assert.Equal(end, bars.Last().To);
            Assert.False(type.DrawingStops);
            var sheet = SheetOf(type);
            var elevation = sheet.Find(RebarXSheet2.ElevationId);
            var toe = sheet.Find(RebarXSheet2.ToeDetailSlot);
            double Bottom(Viewport view, string id) => view.Scene.Layers.Single(l => l.Id == id).Primitives
                .OfType<Polyline>().SelectMany(p => p.Points).Min(p => p.Y);
            var lower = elevation.Scene.Layers.Where(l => l.Id.StartsWith("bar.", StringComparison.Ordinal))
                .SelectMany(l => l.Primitives).OfType<Polyline>().Where(p => p.Entity.Key == bars.Last().Mark);
            Near(-end / 1000.0, lower.SelectMany(p => p.Points).Min(p => p.Y));
            Near(-end / 1000.0, Bottom(toe, "toe.bar.20"));
            Near(-9.1, Bottom(toe, "toe.concrete"));
            Assert.True(Bottom(elevation, "detail-box.toe") < -Math.Max(end, 9100) / 1000.0);
        }

        [Theory]
        [InlineData(8700)]
        [InlineData(9750)]
        public void ZoneWarning_spiral_and_rings_keep_their_own_depth_in_the_toe_detail(int end)
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, end, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, end, 20, 2000) },
                new[] { new PileRow(0, "P1", "P1", 1000, 2000, -2, -11.1) });
            var schedule = PileSchedule.Build(project);
            Assert.Equal(2, schedule.Issues.Count(i => i.RuleId == PileRules.ZonesDoNotCover && i.Severity == IssueSeverity.Warning));
            var toe = SheetOf(schedule.Types.Single()).Find(RebarXSheet2.ToeDetailSlot);
            double Bottom(string id) => toe.Scene.Layers.Single(l => l.Id == id).Primitives
                .OfType<Polyline>().SelectMany(p => p.Points).Min(p => p.Y);
            Near(-end / 1000.0, Bottom("toe.spiral"));
            Near(-end / 1000.0, Bottom("toe.ring"));
            Near(-9.0, Bottom("toe.bar.25"));
            Near(-9.1, Bottom("toe.concrete"));
        }

        [Theory]
        [InlineData(9120, false)]
        [InlineData(9140, true)]
        public void ZoneWarning_shows_a_partial_last_half_turn_past_the_toe(int end, bool separate)
        {
            var zones = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, separate ? 9000 : end, 12, 150) };
            if (separate) zones.Add(new SpiralZoneRow(1, "P1", 9000, end, 16, 400));
            var project = new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) }, zones,
                new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) },
                new[] { new PileRow(0, "P1", "P1", 1000, 2000, -2, -11.1) });
            var type = PileSchedule.Build(project).Types.Single();
            var sheet = SheetOf(type);
            double Bottom(string view, string id) => sheet.Find(view).Scene.Layers.Single(l => l.Id == id)
                .Primitives.OfType<Polyline>().SelectMany(p => p.Points).Min(p => p.Y);
            Near(-end / 1000.0, Bottom(RebarXSheet2.ElevationId, "spiral"));
            Near(-end / 1000.0, Bottom(RebarXSheet2.ToeDetailSlot, "toe.spiral"));
        }

        [Theory]
        [InlineData(1, 3, 12000)]
        [InlineData(3, 1, 12000)]
        [InlineData(3, 1, 9000)]
        public void Bundle_stagger_review_keeps_the_elevation_and_bars_drawable(int top, int bottom, int stock)
        {
            var project = new PileProject(
                new PilePreferences(stock, double.NaN, 60, 40, 100, roundAsCode: false, projection: 40,
                                    maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", 1600, 75, 42500, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 13700, 13 * top, 32, top),
                        new LongitudinalZoneRow(1, "P1", 13700, 30100, 26, 32, 2),
                        new LongitudinalZoneRow(2, "P1", 30100, 42500, 13 * bottom, 32, bottom) },
                new[] { new SpiralZoneRow(0, "P1", 0, 42500, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 42500, 20, 2000) },
                new[] { new PileRow(0, "P-1", "P1", 100, 100, 0, -42.5) });
            var schedule = PileSchedule.Build(project);
            var sheet = SheetOf(schedule.Types.Single());
            Assert.NotNull(sheet.Find(RebarXSheet2.ElevationId));
            Assert.NotNull(sheet.Find(RebarXSheet2.MainBarsSlot));
            Assert.True(sheet.Find(RebarXSheet2.ToeDetailSlot).Paper.MaxX <= RebarXSheet2.BlocksColumn(SheetSize.A1).MinX);
            Assert.Equal(stock == 9000, schedule.Issues.Any(i => i.RuleId == PileRules.BundleStaggerShort));
        }

        // Case 21. Both bars of every pair continue through the change of size (#1579).
        [Theory]
        [InlineData(Example.AnyCage, 39)]
        [InlineData(double.NaN, 52)]
        public void ZoneWarning_draws_the_bundle_size_change_and_keeps_the_lap(double limit, int fullBars)
        {
            var project = new PileProject(
                new PilePreferences(12000, 43.75, 50, 48, 80, cover: 100, projection: 53.125, embedment: 75, bottomCover: 100, maxLiftedCageLength: limit),
                new[] { new PileTypeRow(0, "TP1", 1000, 100, 24900, 1) },
                new[] { new LongitudinalZoneRow(0, "TP1", 0, 20900, 26, 32, 2), new LongitudinalZoneRow(1, "TP1", 20900, 24900, 26, 25, 2) },
                new[] { new SpiralZoneRow(0, "TP1", 0, 20900, 16, 150), new SpiralZoneRow(1, "TP1", 20900, 24900, 12, 150) },
                new[] { new RingZoneRow(0, "TP1", 0, 24900, 20, 2000) },
                new[] { new PileRow(0, "P1", "TP1", 1000, 2000, -2, -27, cap: "PC1") },
                new[] { new PileCapRow(0, "PC1", 2500) });
            var schedule = PileSchedule.Build(project);
            var type = schedule.Types.Single();
            var warning = Assert.Single(schedule.Issues, i => i.RuleId == PileRules.BundleChange);
            Assert.Equal(IssueSeverity.Warning, warning.Severity);
            Assert.Empty(warning.Blocks);
            Assert.Equal(26, type.Lines.Count);
            Assert.All(type.Lines, line =>
            {
                Assert.Contains(line.Bars, b => b.Bar == 32 && b.To == 22300);
                Assert.Contains(line.Bars, b => b.Bar == 25 && b.From == 20900 && b.To == 24900);
            });
            Assert.Equal(fullBars, type.Bars.Where(b => b.Bar == 32 && b.Length == 12000).Sum(b => b.PerPile));
            Assert.Contains(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing && i.Severity == IssueSeverity.Warning);
            Assert.Contains(type.Bars, b => b.Role == BarRole.Ring);
            Assert.False(type.DrawingStops);
            Assert.NotNull(SheetOf(type).Find(RebarXSheet2.ElevationId));
        }

        private static void Near(double expected, double actual) => Assert.InRange(actual, expected - Tolerance, expected + Tolerance);

        // To within a millionth of a millimetre on paper.
        private static void Level(double expected, double actual) => Assert.InRange(actual, expected - 1e-6, expected + 1e-6);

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
            Box(681, 10, 831, 584, RebarXSheet2.BlocksColumn(SheetSize.A1));

            Layer frames = Sheet2().Viewports[0].Scene.Layers.Single(l => l.Id == "sheet.blocks");
            var boxes = JoinedColumnTests.Frames(Sheet2().Viewports[0].Scene, SheetSize.A1);
            Assert.Equal(4, boxes.Length);
            Assert.All(boxes, b => { Near(681, b.MinX); Near(831, b.MaxX); });
            Near(10, boxes.First().MinY);
            Assert.True(boxes.Last().MaxY < 584);
            Near(10 + SheetBlockContent.IsoTitleBlockHeightMm(), boxes.First().MaxY);
            Assert.Equal(new[] { "PROJECT", "NOTES", "LEGEND" }, frames.Primitives.OfType<Label>().Select(l => l.Text));

            // The title block filled from the title block's values (#1184), the drawing number made for the elevation sheet.
            string[] texts = Sheet2().Viewports[0].Scene.Layers.Where(l => l.Id == "block.title").SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToArray();
            Assert.Contains("PILE TYPE P1", texts);          // blk:223
            Assert.Contains("[AB]", texts);
            Assert.Contains("PRJ-RX-01", texts);
            Assert.Contains("1 OF 3", texts);                                         // blk:228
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
            // The band: from half the 6 mm gap right of the main bars (s2:567-569, 58 for P1's two runs:
            // x0 = M + 16, 24.8 to the second (#1772), + 7.2 at s2:459) to half the 4 mm gap left of the middle column (s2:573,
            // x_mid = ex + ELEV_W + 4 = 279.48), the frame's height.
            Box(61, 10, 277.48, 584, elevation.Paper);
            // The cut-off on the pile's axis: s2:571 nests the elevation at ex = 55.48 (s2:569, ELEV_LEFT 8.52 at s2:219),
            // M = 10 down; the axis is (LAY L + LAY R) / 2 = (83.775 + 143.775) / 2 in it (s11:363), the cut-off EL_TOP =
            // 68.4401544401544 down (s2:138, s11:363).
            Point2 cutOff = elevation.Transform.ToPaper(new Point2(0, 0));
            Near(55.48 + 113.775, cutOff.X);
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
        public void Sheet2_Elevation_IsNamedUnderItsCage_AsRev7NamesIt()
        {
            // #1361: «ELEVATION P1 · NTS», 5 mm, as step 2's elevation block writes it and rev 7 keeps it
            // (docs/rebarx/pages/2026-12-16-drawing-sheet-elevation-full/build.py:427): its line 7 mm over the block's foot, 567 of
            // its 574 mm, the block's top on the frame's (M = 10, s2:571), so 594 - 577 = 17 mm up the sheet. That is 13 mm under
            // the cage's foot, which stands TOP + ROOM = 30 + 524 mm under the frame's top (s11:358-360), 30 mm up, whatever the
            // type. The name is centred on the pile's axis, 55.48 + 113.775 for P1. The screen's title and its note on the cage's
            // proportion are not printed. P1 has no cap and is drawn at 1:20; the capped D1500 at 1:37.07 names itself in the same
            // place on paper, on its own axis.
            // The name's box, as the PDF lays it out, stands inside the elevation's box, which runs from the frame's inside
            // line up (Sheet2_Elevation_AtTheBuildersScaleAndPlace), and under the cage's foot (#1361 -7948222100: the caption
            // it replaces passed the frame by 0.48 mm, and the composer's check, Holding, counts no label).
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            (PlatformSheet Sheet, double? Axis)[] cases =
            {
                (Sheet2(), 55.48 + 113.775),
                (RebarXSheet2.Of(SheetSize.A1, OneRun(1500, 18000, 1500), Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange), null),
            };
            foreach ((PlatformSheet sheet, double? axis) in cases)
            {
                Viewport elevation = sheet.Find(RebarXSheet2.ElevationId);
                Label[] labels = elevation.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToArray();
                Label name = Assert.Single(labels, l => l.Text.StartsWith("ELEVATION ", StringComparison.Ordinal));
                Assert.Equal("ELEVATION P1 \u00B7 NTS", name.Text);
                Assert.Equal((5.0, SizeUnit.Paper, LabelAlignment.BottomCentre), (name.Size, name.Unit, name.Alignment));
                Point2 at = elevation.Transform.ToPaper(name.Anchor);
                Level(elevation.Transform.ToPaper(new Point2(0, 0)).X, at.X);
                if (axis.HasValue) Level(axis.Value, at.X);
                Level(30, elevation.Transform.ToPaper(new Point2(0, -18)).Y);
                Level(17, at.Y);
                Assert.DoesNotContain(labels, l => l.Text.StartsWith("drawn ", StringComparison.Ordinal) || l.Text.StartsWith("P1 \u00B7", StringComparison.Ordinal));

                Bounds box = FontMeasure.OnPaper(name, elevation.Transform, font);
                Assert.True(elevation.Paper.Contains(box), "The name's box " + box + " passes the elevation's " + elevation.Paper + ".");
                Assert.True(box.MaxY < 30, "The name's box " + box + " reaches the cage's foot, 30 mm up.");

                // #1328 b3a: each callout's lines stand in the elevation's box too, as SheetPdf lays them out.
                Label[] callouts = labels.Where(l => l.Size == RebarXSheet2.TextMm && l.Unit == SizeUnit.Paper && l.Alignment == LabelAlignment.MiddleLeft).ToArray();
                Assert.NotEmpty(callouts);
                foreach (Label line in callouts)
                {
                    Bounds lineBox = FontMeasure.OnPaper(line, elevation.Transform, font);
                    Assert.True(elevation.Paper.Contains(lineBox), "«" + line.Text + "»'s box " + lineBox + " passes the elevation's " + elevation.Paper + ".");
                }
            }
        }

        private static Polyline Line(Polyline[] pieces, string mark) => Assert.Single(pieces, p => p.Entity.Key == mark);

        private static Polyline[] MainBars(Viewport viewport)
            => viewport.Scene.Layers.Single(l => l.Id == "main-bars").Primitives.OfType<Polyline>().ToArray();

        [Fact]
        public void Sheet2_MainBars_StandLevelWithTheElevation()
        {
            // #1314 part a: the main bars are drawn in the elevation's own world, y the depth below the cut-off, and placed with
            // their origin on the elevation's cut-off, under its exaggeration (s2:652-653: at the elevation's own vertical scale, so
            // each bar stands level with the part of the pile it fills). The same mark has the same paper y at its top and at its
            // foot in the elevation and beside it.
            PlatformSheet sheet = Sheet2();
            Viewport bars = Assert.IsType<Viewport>(sheet.Find(RebarXSheet2.MainBarsSlot));
            Viewport elevation = Assert.IsType<Viewport>(sheet.Find(RebarXSheet2.ElevationId));
            Near(elevation.Scene.VerticalExaggeration, bars.Scene.VerticalExaggeration);

            Polyline[] pieces = MainBars(bars);
            Assert.Equal(4, pieces.Length);
            foreach (Polyline piece in pieces)
            {
                // P1's longitudinal marks, 01 to 04: the elevation draws each of them on both sides of the pile's axis.
                Polyline[] drawn = elevation.Scene.Layers.Where(l => l.Id.StartsWith("bar.", StringComparison.Ordinal)).SelectMany(l => l.Primitives).OfType<Polyline>().Where(p => p.Entity == piece.Entity).ToArray();
                Assert.NotEmpty(drawn);
                Point2 top = bars.Transform.ToPaper(piece.Points[0]), foot = bars.Transform.ToPaper(piece.Points[1]);
                foreach (Polyline line in drawn)
                {
                    Level(top.Y, elevation.Transform.ToPaper(line.Points[0]).Y);
                    Level(foot.Y, elevation.Transform.ToPaper(line.Points[1]).Y);
                }
            }
        }

        [Fact]
        public void Sheet2_MainBars_RunZeroStandsAt26mm()
        {
            // s2:567: x0 = M + 16 = 26; s2:661: the first run stands at x0, the second 24.8 mm on (#1772), and a lapped bar
            // 3.5 mm left of its run's line (BAR_GAP, s2:663). The viewport is at the elevation's 1:20 across, in the box the slot
            // kept: from the frame to half the 6 mm gap before the elevation (s2:567-569), the frame's height.
            Viewport bars = Assert.IsType<Viewport>(Sheet2().Find(RebarXSheet2.MainBarsSlot));
            Near(RebarXSheet2.ElevationRatio, bars.Transform.Ratio);
            Box(10, 10, 61, 584, bars.Paper);

            Polyline[] pieces = MainBars(bars);
            // The scene's origin is the first run's line, at the cut-off's level.
            Point2 origin = bars.Transform.ToPaper(new Point2(0, 0));
            Level(26, origin.X);
            Level(26, bars.Transform.ToPaper(pieces.First(p => p.Entity.Key == "P1-01").Points[0]).X);
            Level(22.5, bars.Transform.ToPaper(Line(pieces, "P1-02").Points[0]).X);
            Level(50.8, bars.Transform.ToPaper(pieces.Last(p => p.Entity.Key == "P1-01").Points[0]).X);
            Level(47.3, bars.Transform.ToPaper(Line(pieces, "P1-03").Points[0]).X);
        }

        [Fact]
        public void Sheet2_Sections_At1To10_InTheMiddleColumn()
        {
            var type = P1();
            PlatformSheet sheet = Sheet2();
            IReadOnlyList<SectionCut> cuts = PileSections.Cuts(18000, P1().LongitudinalZones, P1().SpiralZones, P1().RingZones);
            Assert.Equal(3, cuts.Count);

            // s2:584-604: the cap row 114.25 high (s2:578), then each section unit 167.04 by 150.25 (s2:530), 2 mm apart, the
            // stack 571 of the 574 mm centred (s2:582-584): the units at y = 127.75, 280.0 and 432.25 down, x_mid = 279.48.
            double[] tops = { 127.75, 280.0, 432.25 };
            for (int i = 0; i < cuts.Count; i++)
            {
                Viewport section = sheet.Find(RebarXSheet2.SectionId(cuts[i]));
                Assert.NotNull(section);
                Near(10, section.Transform.Ratio);                                   // s11:129, SEC_SCALE = 10.0
                Box(279.48, A1Height - tops[i] - 150.25, 279.48 + SectionUnits.Width(type,10), A1Height - tops[i], section.Paper);
                // The pile's axis at the unit's (72, 73): s3:131, cx = x0 + left + R, cy = EDGE + 10 + R, R = 60 at 1:10.
                Point2 axis = section.Transform.ToPaper(new Point2(0, 0));
                Near(SectionUnits.Axis(section.Paper, type, 10).X, axis.X);
                Near(A1Height - tops[i] - 73, axis.Y);
            }
            // The paper, the elevation, the main bars after it (#1314 part a), the details of the pile's head and toe (#1359, #1411) and the three sections, each with its details
            // after it (#1373): nothing else is printed.
            Assert.Equal(new[] { "paper", "elevation", "main-bars", "detail-pile-head", "detail-pile-toe", "section-A", "details-A", "section-B", "details-B", "section-C" },
                         sheet.Viewports.Select(v => v.Id));
        }

        [Fact]
        public void Sheet2_KeepsNoSlotForWhatItDraws()
        {
            PileTypeSchedule type = P1();
            IReadOnlyList<SheetSlot> slots = RebarXSheet2.Slots(SheetSize.A1, type);

            Assert.Equal("details-C", Assert.Single(slots).Id);
            // Nor is the pile head's detail (#1359): its viewport stands where s2:585 nests the cap section, 177.88 by 114.25 (its viewBox) at (279.48, 11.5) down.
            Box(279.48, A1Height - 11.5 - 114.25, 279.48 + 177.88, A1Height - 11.5, RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange).Find("detail-pile-head").Paper);
            // Nor the toe's beside it (#1411), 6 mm on (s2:588), 170.12 by 91 at (463.36, 34.75) down (s2:589).
            Box(463.36, A1Height - 34.75 - 91, 463.36 + 170.12, A1Height - 34.75, RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange).Find("detail-pile-toe").Paper);

            // None is printed: no viewport takes a slot's id or box.
            PlatformSheet sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange);
            Assert.All(slots, s => Assert.Null(sheet.Find(s.Id)));
            Assert.All(slots, s => Assert.DoesNotContain(sheet.Viewports, v => v.Paper.Equals(s.Paper)));
        }

        // P1 with three longitudinal runs and one spiral zone, as Sheet2_ThreeBarRuns_WidenTheMainBarsSlot_AsTheBuilderDoes
        // draws it: three cuts, one spiral zone and one ring zone.
        private static PileTypeSchedule ThreeRuns() => Type(1200, 18000,
            new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 30, 25), new LongitudinalZoneRow(1, "P1", 6000, 12000, 20, 25),
                    new LongitudinalZoneRow(2, "P1", 12000, 18000, 10, 25) },
            new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 100) });

        /// <summary>Rings of three bar sizes down an 18 m cage, changing at 3 m and 15 m, where these tests change the spiral: three ring details and no cut of their own.</summary>
        internal static RingZoneRow[] ThreeRingSizes() => new[] { new RingZoneRow(0, "P1", 0, 3000, 16, 2000), new RingZoneRow(1, "P1", 3000, 15000, 20, 2000), new RingZoneRow(2, "P1", 15000, 18000, 25, 2000) };

        [Fact]
        public void Three_ring_sizes_fit_beside_their_sections()
        {
            PileTypeSchedule type = Type(1200, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 15000, 12, 150),
                        new SpiralZoneRow(2, "P1", 15000, 18000, 12, 100) }, null, ThreeRingSizes());
            Assert.Equal(3, PileSections.CutsOf(type).Count);

            Assert.False(RebarXSheet3.Needed(SheetSize.A1, type));
            Assert.Null(RebarXSheet2.DetailsLeftOut(SheetSize.A1, type));
            var layout = RebarXSheet2.Layout.Of(SheetSize.A1, type).Sections;
            Near(10, layout.Ratio);
            Assert.Equal(5, layout.AllDetails.Count());
            PlatformSheet sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange);
            Assert.Equal(3, sheet.Viewports.Count(v => v.Id.StartsWith("details-", StringComparison.Ordinal)));
            string[] callouts = sheet.Find(RebarXSheet2.ElevationId).Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToArray();
            foreach (string ring in new[] { " 3 H16 @2000", " 6 H20 @2000", " 2 H25 @925" }) Assert.Single(callouts, t => t.Contains(ring));
            Assert.Empty(RebarXSheet2.Slots(SheetSize.A1, type).Where(s => s.Id.StartsWith("details-")));


            // A type whose details fit keeps them, and nothing is left out.
            Assert.Null(RebarXSheet2.DetailsLeftOut(SheetSize.A1, P1()));
            Assert.Contains(Sheet2().Viewports, v => v.Id.StartsWith("details-", StringComparison.Ordinal));
        }

        private static string[][] Assigned(PileTypeSchedule type)
            => RebarXSheet2.Assign(PileSections.CutsOf(type)).Select(items => items.Select(i => i.ToString()).ToArray()).ToArray();

        [Fact]
        public void Sheet2_Assign_keeps_both_details_with_every_cut()
        {
            Assert.Equal(new[] { new[] { "spiral 0-3000", "ring 0-18000" }, new[] { "spiral 3000-18000", "ring 0-18000" },
                new[] { "spiral 3000-18000", "ring 0-18000" } }, Assigned(RebarXSheet2Tests.P1()));
            Assert.All(Assigned(ThreeRuns()), row => Assert.Equal(new[] { "spiral 0-18000", "ring 0-18000" }, row));

            PileTypeSchedule one = Type(1200, 12000, new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 20, 25) },
                                        new[] { new SpiralZoneRow(0, "P1", 0, 12000, 12, 100) });
            Assert.Equal(new[] { new[] { "spiral 0-12000", "ring 0-12000" } }, Assigned(one));

            // A ring's detail carries the level of the cut it stands beside, which shows its zone.
            IReadOnlyList<SectionCut> cuts = PileSections.CutsOf(P1());
            Assert.All(RebarXSheet2.Assign(cuts)[2], i => Assert.Equal(cuts[2].At, i.At));
            Assert.Empty(RebarXSheet2.Assign(new SectionCut[0]));

            var run = new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25);
            var upper = new SpiralZoneRow(0, "P1", 0, 6000, 12, 100);
            var lower = new SpiralZoneRow(1, "P1", 6000, 18000, 12, 150);
            var whole = new RingZoneRow(0, "P1", 0, 18000, 20, 2000);
            IReadOnlyList<IReadOnlyList<DetailItem>> two = RebarXSheet2.Assign(new[]
            {
                new SectionCut("A", 3000, run, upper, whole), new SectionCut("B", 12000, run, lower, whole),
            });
            Assert.Equal(new[] { new[] { "spiral 0-6000", "ring 0-18000" }, new[] { "spiral 6000-18000", "ring 0-18000" } },
                         two.Select(items => items.Select(i => i.ToString()).ToArray()).ToArray());
            Assert.Equal(12000, two[1][1].At);

            var lowerRing = new RingZoneRow(0, "P1", 6000, 18000, 20, 2000);
            IReadOnlyList<IReadOnlyList<DetailItem>> four = RebarXSheet2.Assign(new[]
            {
                new SectionCut("A", 3000, run, upper, null), new SectionCut("B", 5000, run, upper, null),
                new SectionCut("C", 9000, run, lower, lowerRing), new SectionCut("D", 15000, run, lower, lowerRing),
            });
            Assert.Equal(DetailKind.Spiral, Assert.Single(four[1]).Kind);
            Assert.Equal(9000, four[2][1].At);
            Assert.Equal(15000, four[3][1].At);
            Assert.Throws<ArgumentNullException>(() => RebarXSheet2.Assign(null));
        }

        [Fact]
        public void Sheet2_Details_StandInTheirSlots_At1To10()
        {
            // Each detail starts 6 mm after its section. Include the second column
            // where the ring stands alongside its spiral.
            PileTypeSchedule type = P1();
            PlatformSheet sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange);
            IReadOnlyList<SectionCut> cuts = PileSections.CutsOf(type);
            var layout = RebarXSheet2.Layout.Of(SheetSize.A1, type).Sections;
            double[] tops = { 127.75, 280.0, 432.25 };
            for (int i = 0; i < 2; i++)
            {
                Viewport viewport = sheet.Find(RebarXSheet2.DetailsSlotId(cuts[i]));
                Assert.NotNull(viewport);
                Near(10, viewport.Transform.Ratio);
                Near(1, viewport.Scene.VerticalExaggeration);
                double left = 279.48 + SectionUnits.Width(type,10) + 6;
                Box(left, A1Height - tops[i] - 150.25, left + SectionUnits.DetailsWidth(type, 10, layout.Units[i].Details), A1Height - tops[i], viewport.Paper);
                Point2 origin = viewport.Transform.ToPaper(new Point2(0, 0));
                Level(left, origin.X);
                Level(layout.Row ? SectionUnits.Axis(layout.Units[i].Section, type, layout.Ratio).Y
                    : viewport.Paper.MinY + 3 - SectionUnits.ScaleDescent + DetailsScene.Height(type, layout.Units[i].Details, layout.Ratio), origin.Y);
                Assert.True(viewport.Paper.Inflate(1e-6, 1e-6).Contains(OnPaper(viewport, viewport.Scene.Layers.SelectMany(l => l.Primitives))));
            }

            // Only the first cut needs the common details.
            PileTypeSchedule three = ThreeRuns();
            PlatformSheet threeSheet = RebarXSheet2.Of(SheetSize.A1, three, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange);
            Assert.Equal(2, RebarXSheet2.Slots(SheetSize.A1, three).Count);
            Assert.Null(threeSheet.Find("details-C"));
            Assert.NotNull(threeSheet.Find("details-A"));
            Assert.Null(threeSheet.Find("details-B"));
        }

        [Fact]
        public void Sheet2_OneSectionType_HoldsItsSpiralAndRingDetailsSideBySide()
        {
            PileTypeSchedule type = Type(1200, 12000, new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 20, 25) },
                                         new[] { new SpiralZoneRow(0, "P1", 0, 12000, 12, 100) });
            PlatformSheet sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange);
            Viewport section = sheet.Find("section-A");
            Viewport details = sheet.Find("details-A");
            var items = RebarXSheet2.Layout.Of(SheetSize.A1, type).Sections.AllDetails.ToArray();
            Assert.Equal(2, items.Length);
            double height = DetailsScene.Height(type, items, RebarXSheet2.SectionRatio);

            Assert.True(height + 6 <= 150.25, height + " mm");
            Near(150.25, section.Paper.Height);
            Near(150.25, details.Paper.Height);
            Near(section.Paper.MinY, details.Paper.MinY);
            Level(SectionUnits.Axis(section.Paper, type, RebarXSheet2.SectionRatio).Y, details.Transform.ToPaper(new Point2(0, 0)).Y);
            Assert.DoesNotContain(RebarXSheet2.Slots(SheetSize.A1, type), s => s.Id.StartsWith("details-", StringComparison.Ordinal));
        }

        // Every bar mark a viewport draws: the entities of its bars.
        private static IEnumerable<string> Marks(Viewport viewport)
            => viewport.Scene.Layers.SelectMany(l => l.Primitives).Where(p => p.Entity.Kind == PileEntities.Bar).Select(p => p.Entity.Key);

        [Fact]
        public void Sheet2_EveryDrawingsMarks_AreTheSchedules()
        {
            // #1324: the marks the elevation, the sections, the main bars and the details draw are the schedule's
            // longitudinal, spiral and ring marks, none left out and none of their own.
            foreach (PileTypeSchedule type in new[] { P1(), ThreeRuns() })
            {
                PlatformSheet sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange);
                var drawn = new SortedSet<string>(sheet.Viewports.Where(v => v.Id != RebarXSheet2.PaperId).SelectMany(Marks), StringComparer.Ordinal);
                var scheduled = new SortedSet<string>(type.Bars.Where(b => b.Role == BarRole.Longitudinal || b.Role == BarRole.Spiral || b.Role == BarRole.Ring)
                                                          .Select(b => b.Mark), StringComparer.Ordinal);
                Assert.Equal(scheduled, drawn);
            }
        }

        /// <summary>Ten uneven counts (#2594) leave room for both details and the reference to the sections sheet.</summary>
        [Fact]
        public void Sheet2_TenUnevenCounts_KeepBothDetailsAndTheReference()
        {
            int[] ends = { 6000, 19500, 24500, 27000, 29500, 34000, 35500, 39000, 40000, 45000 };
            int[] counts = { 20, 18, 16, 14, 22, 16, 22, 12, 18, 22 };
            int[] sizes = { 25, 25, 20, 16, 32, 25, 32, 16, 12, 25 };
            var sheet = CheckUneven(ends, counts, sizes);
            var head = sheet.Find(RebarXSheet2.HeadDetailSlot);
            var toe = sheet.Find(RebarXSheet2.ToeDetailSlot);
            Near(154.52, RebarXSheet2.BlocksColumn(SheetSize.A1).MinX - head.Paper.MinX);
            Near(2, RebarXSheet2.BlocksColumn(SheetSize.A1).MinX - head.Paper.MaxX);
            Assert.True(toe.Paper.MaxY < head.Paper.MinY);
            var reference = Assert.Single(sheet.Viewports[0].Scene.Layers.Single(l => l.Id == RebarXSheet2.SeeSectionsId).Primitives.OfType<Label>());
            Assert.Equal("SECTIONS A TO H: SEE SHEETS 2–3", reference.Text);
            var font = SheetFont.Read(out _);
            Assert.True(FontMeasure.OnPaper(reference, sheet.Viewports[0].Transform, font).MaxX < RebarXSheet2.BlocksColumn(SheetSize.A1).MinX);
            foreach (var view in new[] { head, toe })
                foreach (var label in view.Scene.Layers.SelectMany(layer => layer.Primitives).OfType<Label>())
                    Assert.True(view.Paper.Contains(FontMeasure.OnPaper(label, view.Transform, font)), label.Text);
        }

        /// <summary>Uneven cages from 18 to 45 m in half-metre steps, with six to ten counts.</summary>
        [Fact]
        public void Sheet2_UnevenCounts_KeepAllViewsClear()
        {
            var random = new Random(2594);
            int[] bars = { 12, 16, 20, 25, 32 };
            int standard = 0;
            for (int pile = 0; pile < 60; pile++)
            {
                int n = random.Next(6, 11), length = random.Next(36, 91);
                var ends = Enumerable.Range(1, length - 1).OrderBy(_ => random.Next()).Take(n - 1)
                    .OrderBy(depth => depth).Concat(new[] { length }).Select(depth => depth * 500).ToArray();
                var counts = new int[n];
                var sizes = new int[n];
                for (int i = 0; i < n; i++)
                {
                    do { counts[i] = 2 * random.Next(6, 12); } while (i > 0 && counts[i] == counts[i - 1]);
                    sizes[i] = bars[random.Next(bars.Length)];
                }
                var sheet = CheckUneven(ends, counts, sizes);
                Bounds head = sheet.Find(RebarXSheet2.HeadDetailSlot).Paper, toe = sheet.Find(RebarXSheet2.ToeDetailSlot).Paper;
                if (toe.MaxY < head.MinY && Math.Abs(head.MaxX - head.MinX - 177.88) < 0.01) standard++;
            }
            // One under the other with the room for it, the head's detail keeps its standard width (#2594).
            Assert.True(standard > 0);
        }

        private static PileTypeSchedule Crowded(int diameter, double? cap, int[] ends, int[] counts, int[] sizes, int[] bundles, double spacing = 2000, double below = 100)
            => Type(diameter, ends.Last(), ends.Select((end, i) =>
                new LongitudinalZoneRow(i, "P1", i == 0 ? 0 : ends[i - 1], end, counts[i], sizes[i], bundles[i] == 2 ? 2 : double.NaN)).ToArray(),
                new[] { new SpiralZoneRow(0, "P1", 0, ends.Last(), 12, 150) }, cap, new[] { new RingZoneRow(0, "P1", 0, ends.Last(), 20, spacing) }, below: below);

        private static PileTypeSchedule Issue2875() => Crowded(2500, null,
            new[] { 1000, 4000, 5500, 8000, 11500, 13500, 16500, 20000, 20500, 22000, 23500, 24500, 26000, 26500 },
            new[] { 8, 24, 22, 16, 20, 18, 8, 10, 16, 20, 14, 20, 18, 24 },
            new[] { 20, 32, 16, 25, 20, 16, 32, 20, 32, 12, 20, 16, 20, 25 },
            new[] { 2, 1, 2, 2, 2, 1, 1, 1, 1, 1, 1, 1, 1, 2 });

        /// <summary>The bundle names on the issue pile stay inside the elevation.</summary>
        [Fact]
        public void Sheet2_2875_BundleNamesFit()
        {
            var type = Issue2875();
            var sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 4, "v1", new List<string>().AddRange);
            CheckColumn(sheet);
            AssertClear(type, sheet);
        }

        // Pile numbers are one-based. Replay the same inputs without building schedules
        // for the skipped piles when pinning one failure from the random run.
        private static IEnumerable<PileTypeSchedule> HardPiles(int count, int skip = 0, double spacing = 2000, double below = 100)
        {
            var random = new Random(2875);
            int[] bars = { 12, 16, 20, 25, 32 };
            for (int pile = 0; pile < count; pile++)
            {
                int n = random.Next(8, 15), length = random.Next(36, 91);
                var ends = Enumerable.Range(1, length - 1).OrderBy(_ => random.Next()).Take(n - 1)
                    .OrderBy(depth => depth).Concat(new[] { length }).Select(depth => depth * 500).ToArray();
                var counts = new int[n];
                var sizes = new int[n];
                var bundles = new int[n];
                for (int i = 0; i < n; i++)
                {
                    do { counts[i] = 2 * random.Next(4, 13); } while (i > 0 && counts[i] == counts[i - 1]);
                    sizes[i] = bars[random.Next(bars.Length)];
                    bundles[i] = random.Next(3) == 0 ? 2 : 1;
                }
                int diameter = new[] { 1200, 1500, 1800, 2200, 2500, 3000 }[random.Next(6)];
                double? cap = random.Next(2) == 0 ? null : 800;
                if (pile >= skip) yield return Crowded(diameter, cap, ends, counts, sizes, bundles, spacing, below);
            }
        }

        private static PileTypeSchedule HardPile(int number) => HardPiles(number, number - 1).Single();

        /// <summary>Where the main bars take the column, the sheet keeps its reference and warns.</summary>
        [Fact]
        public void Sheet2_2875_NarrowColumn()
        {
            var type = HardPile(237);
            var sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 4, "v1", new List<string>().AddRange);
            CheckColumn(sheet);
            Assert.Null(sheet.Find(RebarXSheet2.HeadDetailSlot));
            Assert.Null(sheet.Find(RebarXSheet2.ToeDetailSlot));
            AssertClear(type, sheet);
            var elevation = sheet.Find(RebarXSheet2.ElevationId);
            Assert.DoesNotContain(elevation.Scene.Layers, l => l.Id.StartsWith("detail-box.", StringComparison.Ordinal));
            var kept = elevation.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToArray();
            Assert.Contains("COVER 75", kept);
            Assert.Contains("BOTTOM COVER 100", kept);
            Assert.Contains("+1.5 TURNS", kept);
            Assert.Contains("AT TOP AND TOE", kept);
            Assert.Contains("(27) 2 H20 @2000,", kept);
            Assert.Contains("LAST 1925", kept);

            var broken = RebarXSheet2.Of(SheetSize.A1, HardPiles(237, 236, below: 4000).Single(), Title, Notes, [], [], [], null, 4, "v1", new List<string>().AddRange);
            Assert.Null(broken.Find(RebarXSheet2.ToeDetailSlot));
            Assert.Contains(broken.Find("elevation").Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>(),
                l => l.Text == "CAGE BOTTOM −46.500");

            var alternate = RebarXSheet2.Of(SheetSize.A1, HardPiles(237, 236, 1500).Single(), Title, Notes, [], [], [], null, 4, "v1", new List<string>().AddRange);
            Assert.Null(alternate.Find(RebarXSheet2.HeadDetailSlot));
            Assert.Null(alternate.Find(RebarXSheet2.ToeDetailSlot));
            var names = alternate.Find("elevation").Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>();
            // At 1500 the 44 m cage has 29 full spaces and 250 mm at each end (#298).
            // The final pair keeps its spacing. Its first run starts 250 below cut-off -2.500.
            Assert.Contains(names, l => l.Text == "TOP \u22122.750");
            Assert.Equal("(26) 2 H20 @1500", names.Last(l => l.Text.Contains(" H20 @")).Text);
            Assert.DoesNotContain(names, l => l.Text.StartsWith("LAST ", StringComparison.Ordinal));

            // At 500 the first ring is 75 down. The 425 left at the toe exceeds half
            // a spacing, so the elevation must still give LAST when both details are absent.
            var closer = RebarXSheet2.Of(SheetSize.A1, HardPiles(237, 236, 500).Single(), Title, Notes, [], [], [], null, 4, "v1", new List<string>().AddRange);
            Assert.Null(closer.Find(RebarXSheet2.HeadDetailSlot));
            Assert.Null(closer.Find(RebarXSheet2.ToeDetailSlot));
            var closeNames = closer.Find("elevation").Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>();
            Assert.Contains(closeNames, l => l.Text == "LAST 425");
            var paper = sheet.Viewports[0];
            var reference = Assert.Single(paper.Scene.Layers.Single(l => l.Id == RebarXSheet2.SeeSectionsId).Primitives.OfType<Label>());
            Assert.Contains("SEE SHEET 2", reference.Text.Replace('\n', ' '));
            Assert.True(OnPaper(paper, reference, SheetFont.Read(out _)).MaxX < RebarXSheet2.BlocksColumn(SheetSize.A1).MinX);
            string warning = RebarXSheet2.ScaleWarning(type, sheet);
            Assert.Contains("head and toe", warning);
            Assert.Contains("main bars", warning);
            Assert.Contains("Count and Bars per bundle", warning);
            Assert.Contains("Diameter", warning);
        }

        /// <summary>A real collision still stops the drawing.</summary>
        [Fact]
        public void Sheet2_2875_Collision()
        {
            var type = HardPile(119);
            Assert.True(type.BarsCollide);
            Assert.Throws<ArgumentException>(() => RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 4, "v1", new List<string>().AddRange));
        }

        /// <summary>Uneven counts, pairs, caps and short zones in a repeatable sample.</summary>
        [Fact]
        public void Sheet2_2875_UnevenCounts()
        {
            foreach (var type in HardPiles(16))
            {
                var sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 4, "v1", new List<string>().AddRange);
                AssertClear(type, sheet);
            }
        }

        private static void CheckColumn(PlatformSheet sheet)
        {
            var view = sheet.Find(RebarXSheet2.ElevationId);
            var parts = view.Scene.Layers.Single(l => l.Id == "annotation").Primitives;
            double end = CheckLeaders(parts);
            var font = SheetFont.Read(out _);
            var labels = parts.OfType<Label>().Where(l => l.Alignment == LabelAlignment.MiddleLeft && l.Anchor.X > end)
                              .OrderBy(l => l.Anchor.Y).ToArray();
            Assert.NotEmpty(labels);
            foreach (var label in labels)
            {
                Assert.Equal(RebarXSheet2.TextMm, label.Size);
                Assert.True(view.Paper.Contains(FontMeasure.OnPaper(label, view.Transform, font)), label.Text);
            }
            for (int i = 1; i < labels.Length; i++)
                Assert.True(view.Transform.ToPaper(labels[i].Anchor).Y - view.Transform.ToPaper(labels[i - 1].Anchor).Y
                            >= RebarXSheet2.TextMm + 0.125 - Tolerance);
        }

        /// <summary>The extra height must not leave crossing leaders or clipped lines.</summary>
        [Theory]
        [InlineData(8)]
        [InlineData(48)]
        [InlineData(65)]
        [InlineData(443)]
        public void Sheet2_2875_StackedDetails(int number)
        {
            var type = HardPile(number);
            var sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 4, "v1", new List<string>().AddRange);
            AssertClear(type, sheet);
            CheckColumn(sheet);
            var head = Assert.IsType<Viewport>(sheet.Find(RebarXSheet2.HeadDetailSlot));
            var toe = Assert.IsType<Viewport>(sheet.Find(RebarXSheet2.ToeDetailSlot));
            Assert.True(head.Paper.Height > 114.25 && toe.Paper.Height > 91);
            Near(2, RebarXSheet2.BlocksColumn(SheetSize.A1).MinX - head.Paper.MaxX);          // clear of the blocks' frame
            Near(2, RebarXSheet2.BlocksColumn(SheetSize.A1).MinX - toe.Paper.MaxX);
            Assert.True(head.Transform.Ratio <= 50);
            Assert.Equal(head.Transform.Ratio, toe.Transform.Ratio);
            foreach (var view in new[] { head, toe })
            {
                var font = SheetFont.Read(out _);
                var parts = view.Scene.Layers.SelectMany(l => l.Primitives).ToArray();
                foreach (var label in parts.OfType<Label>())
                    Assert.True(view.Paper.Contains(FontMeasure.OnPaper(label, view.Transform, font)), label.Text);
                CheckLeaders(parts);
            }
        }

        /// <summary>A leader from the cage's bottom rises clear of the words CAGE BOTTOM, which stand on its level.</summary>
        [Theory]
        [InlineData(10)]
        [InlineData(12)]
        [InlineData(19)]
        public void Sheet2_2875_ToeLeadersClearTheLevel(int number)
        {
            var toe = RebarXSheet2.Of(SheetSize.A1, HardPile(number), Title, Notes, [], [], [], null, 4, "v1", new List<string>().AddRange).Find(RebarXSheet2.ToeDetailSlot);
            var parts = toe.Scene.Layers.Single(l => l.Id == "toe.texts").Primitives;
            Bounds words = OnPaper(toe, parts.OfType<Label>().Single(l => l.Text.StartsWith("CAGE BOTTOM", StringComparison.Ordinal)), SheetFont.Read(out _));
            CheckLeaders(parts);
            var leaders = parts.Zip(parts.Skip(1), (a, b) => a is Marker ? b as Polyline : null).Where(p => p != null).ToArray();
            Assert.Equal(number == 10 ? 3 : 4, leaders.Length);
            Assert.Equal(number == 10 ? -28 : number == 12 ? -20 : -22, leaders.Last().Points.First().Y, 6);
            foreach (var leader in leaders)
            {
                var points = leader.Points.Select(toe.Transform.ToPaper).ToArray();
                for (int i = 1; i < points.Length; i++)
                    for (int k = 0; k <= 100; k++)
                    {
                        double x = points[i - 1].X + (points[i].X - points[i - 1].X) * k / 100, y = points[i - 1].Y + (points[i].Y - points[i - 1].Y) * k / 100;
                        Assert.False(x > words.MinX && x < words.MaxX && y > words.MinY + 1.5 && y < words.MaxY, "A leader runs through the level's words.");
                    }
            }
        }

        /// <summary>A dot just over a level's words rises with the one under them, whose leader would cross its own at the face.</summary>
        [Theory]
        [InlineData(0.2)]
        [InlineData(0.7)]
        [InlineData(3)]
        public void Sheet2_2875_LeadersOverTheLevel_DoNotCross(double over)
        {
            var bar = new EntityRef(PileEntities.Bar, "P1-01");
            DetailCallout Name(string words, double x, double y) => new DetailCallout(bar, words, x, new List<(double Low, double High)> { (y, y) });
            var parts = DetailParts.OrderedCallouts(new DetailParts.Paper(1), 20, 25, 12, 0,
                new[] { Name("(01)", 12, over), Name("(02)", 18, -1), Name("(03)", 5, -3) }, under: 0).ToList();
            CheckLeaders(parts);
        }

        // The slopes run between two common verticals. Their order at the dots
        // must also be their order where they reach the words.
        private static double CheckLeaders(IReadOnlyList<Primitive> parts)
        {
            var leaders = parts.Zip(parts.Skip(1), (a, b) => a is Marker ? b as Polyline : null)
                               .Where(p => p != null).OrderByDescending(p => p.Points.Last().Y).ToArray();
            Assert.NotEmpty(leaders);
            // Not at the ends alone: no piece of one leader crosses a piece of another.
            double Side(Point2 a, Point2 b, Point2 p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
            foreach (var one in leaders)
                foreach (var other in leaders.TakeWhile(l => l != one))
                    foreach (var (a, b) in one.Points.Zip(one.Points.Skip(1), (a, b) => (a, b)))
                        foreach (var (c, d) in other.Points.Zip(other.Points.Skip(1), (c, d) => (c, d)))
                            Assert.False(Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0, "Two leaders cross.");
            for (int i = 1; i < leaders.Length; i++)
            {
                Assert.True(leaders[i - 1].Points.First().Y > leaders[i].Points.First().Y);
                Assert.True(leaders[i - 1].Points.Last().Y > leaders[i].Points.Last().Y);
            }
            return leaders[0].Points.Last().X;
        }

        private static PlatformSheet CheckUneven(int[] ends, int[] counts, int[] sizes)
        {
            var type = Type(2200, ends.Last(), ends.Select((end, i) =>
                new LongitudinalZoneRow(i, "P1", i == 0 ? 0 : ends[i - 1], end, counts[i], sizes[i])).ToArray(),
                new[] { new SpiralZoneRow(0, "P1", 0, ends.Last(), 12, 150) }, below: 100);
            var sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 4, "v1", new List<string>().AddRange);
            AssertClear(type, sheet);
            Assert.Equal(sheet.Find(RebarXSheet2.HeadDetailSlot).Transform.Ratio, sheet.Find(RebarXSheet2.ToeDetailSlot).Transform.Ratio);
            Assert.NotNull(sheet.Find(RebarXSheet2.MainBarsSlot));
            return sheet;
        }

        [Fact]
        public void Sheet2_NothingOverlaps_AndAllInsideTheFrame()
        {
            PileTypeSchedule type = P1();
            PlatformSheet sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange);
            AssertClear(type, sheet);

            var missing = new List<string>();
            var overflow = RebarXSheet2.Of(SheetSize.A1, type, Title, Enumerable.Repeat("NOTE", 200).ToList(),
                [], [], [], null, 3, "v1", missing.AddRange);
            Assert.Equal(new[] { "NOTES" }, missing);
            Assert.DoesNotContain("notes", Blocks(overflow.Viewports[0].Scene));
            AssertClear(type, overflow);
        }

        internal static void AssertClear(PileTypeSchedule type, PlatformSheet sheet)
        {
            Bounds inside = SheetFrame.Inside(sheet.Size, SheetFrame.DefaultMarginMm);

            List<(string Id, Bounds Paper)> boxes = sheet.Viewports.Skip(1).Select(v => (v.Id, v.Paper))
                                                         .Concat(sheet.Find(RebarXSheet2.ElevationId) == null ? Enumerable.Empty<(string, Bounds)>() : RebarXSheet2.Slots(sheet.Size, type).Select(s => (s.Id, s.Paper)))
                                                         .Concat(new[] { ("blocks", RebarXSheet2.BlocksColumn(sheet.Size)) }).ToList();
            Assert.All(boxes, b => Assert.True(inside.Contains(b.Paper), b.Id));
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                {
                    Bounds a = boxes[i].Paper, b = boxes[j].Paper;
                    double across = Math.Min(a.MaxX, b.MaxX) - Math.Max(a.MinX, b.MinX), up = Math.Min(a.MaxY, b.MaxY) - Math.Max(a.MinY, b.MinY);
                    Assert.False(across > Tolerance && up > Tolerance, boxes[i].Id + " overlaps " + boxes[j].Id);
                }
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

        // A type built like P1 with the values a test changes: its diameter, its cage, its zones and its cap (75 mm
        // embedment, step 10's at docs/rebarx/pages/2026-12-18-drawing-sheet-by-sheet/build.py:79; 40 diameters' projection, :80).
        // Its ring zones are P1's one ring zone down the cage unless a test gives its own, none included.
        // These sheet-fit fixtures need exactly the ordinary zone cuts, without optional lap details.
        internal static PileTypeSchedule Type(double diameter, double cage, LongitudinalZoneRow[] longitudinal, SpiralZoneRow[] spirals, double? cap = null,
                                              RingZoneRow[] rings = null, double stock = 12000, double below = 0, bool lapSections = false)
        {
            var project = new PileProject(
                new PilePreferences(stock, 60, 60, 60, 100, roundAsCode: false,
                                    barShapeReference: BarShapeReference.Bs8666Of2005, cover: 75, projection: 40, embedment: 75, bottomCover: below,
                                    maxLiftedCageLength: Example.AnyCage, lapSections: lapSections ? LapSections.WhereNeeded : LapSections.None),
                new[] { new PileTypeRow(0, "P1", diameter, 75, cage, 24) }, longitudinal, spirals,
                rings ?? new[] { new RingZoneRow(0, "P1", 0, cage, 20, 2000) },
                Enumerable.Range(0, 24).Select(i => new PileRow(i, "P" + (i + 1), "P1", 1000 + 3.6 * (i % 6), 2000 + 3.6 * (i / 6), -2.5,
                                                                -2.5 - (cage + below) / 1000, cap: cap.HasValue ? "PC1" : null)),
                cap.HasValue ? new[] { new PileCapRow(0, "PC1", cap.Value) } : null);
            return PileSchedule.Build(project).Types.Single();
        }

        internal static Bounds OnPaper(Viewport viewport, IEnumerable<Primitive> primitives)
        {
            Bounds drawn = primitives.Where(p => !(p is Label)).Aggregate(Bounds.Empty, (b, p) => b.Union(p.Bounds));
            return Bounds.Of(new[]
            {
                viewport.Transform.ToPaper(new Point2(drawn.MinX, drawn.MinY)),
                viewport.Transform.ToPaper(new Point2(drawn.MaxX, drawn.MaxY)),
            });
        }

        [Fact]
        public void Sheet2_ShortCage_UnderP1sCap_KeepsTheCapInTheElevation()
        {
            // A 6 m cage under P1's 1500 mm cap: step 10's ROOM_CAP = 524 / (1 + 1425 / 6000) (build.py:93), so the cap's
            // 1425 mm above the cut-off take CAP_BAND = 524 - ROOM_CAP (:94) and its top stands TOP = 30 mm under the frame
            // (s11:360). With P1's 485.56 mm, the cap stood about 47 mm past the elevation's box.
            PileTypeSchedule type = Type(1200, 6000, new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 20, 25) },
                                         new[] { new SpiralZoneRow(0, "P1", 0, 6000, 12, 100) }, 1500);
            Assert.NotNull(type.Cap);
            Viewport elevation = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange).Find(RebarXSheet2.ElevationId);

            double cage = 524 / (1 + 1425.0 / 6000);
            Point2 cutOff = elevation.Transform.ToPaper(new Point2(0, 0));
            Near(A1Height - (10 + 30 + 524 - cage), cutOff.Y);
            Assert.InRange(cutOff.Y - elevation.Transform.ToPaper(new Point2(0, -6)).Y, cage - 1e-6, cage + 1e-6);

            Bounds cap = OnPaper(elevation, elevation.Scene.Layers.Single(l => l.Id == "cap").Primitives);
            Assert.True(elevation.Paper.Contains(cap), cap + " in " + elevation.Paper);
            // The cap's top at TOP under the frame, its marks in that band.
            Assert.InRange(cap.MaxY, A1Height - 40 - 1e-6, A1Height - 10);
            Assert.True(elevation.Paper.Contains(OnPaper(elevation, elevation.Scene.Layers.SelectMany(l => l.Primitives))));
        }

        [Fact]
        public void Sheet2_1500mmPile_ItsSectionStaysInItsBox()
        {
            // At 1:10 the corner text fits within the diameter and cover allowances.
            PileTypeSchedule type = Type(1500, 12000, new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 20, 25) },
                                         new[] { new SpiralZoneRow(0, "P1", 0, 12000, 12, 100) });
            PlatformSheet sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, RebarXSheet3.SheetsOf(SheetSize.A1, type), "v1", new List<string>().AddRange);
            Viewport section = sheet.Viewports.Single(v => v.Id.StartsWith("section-", StringComparison.Ordinal));

            Near(SectionUnits.Width(type, 10), section.Paper.Width);
            Near(180.25, section.Paper.Height);
            Point2 axis = section.Transform.ToPaper(new Point2(0, 0));
            Near(section.Paper.MaxX - 78, axis.X);
            Near(section.Paper.MaxY - 88, axis.Y);
            Bounds drawn = OnPaper(section, section.Scene.Layers.SelectMany(l => l.Primitives));
            Assert.True(section.Paper.Contains(drawn), drawn + " in " + section.Paper);
            Bounds pile = OnPaper(section, section.Scene.Layers.Single(l => l.Id == "concrete").Primitives);
            Assert.True(pile.MinX > section.Paper.MinX);
        }

        [Fact]
        public void Sheet2_ThreeBarRuns_WidenTheMainBarsSlot_AsTheBuilderDoes()
        {
            // Three longitudinal runs from x0 = M + 16 = 26 (s2:567): the first two are lapped (longer than a 12 m stock bar), so
            // the second stands 24.8 mm on, and the third, 7.5 m and one bar, 9.3 + 1.5 + 6 = 16.8 past that (#1772). It reaches
            // x + 1.2 (s2:460): the right edge is 68.8, where P1's slot ends at 58.
            PileTypeSchedule type = Type(1200, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 30, 25), new LongitudinalZoneRow(1, "P1", 6000, 12000, 20, 25),
                        new LongitudinalZoneRow(2, "P1", 12000, 18000, 10, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 100) });
            var runs = type.Placements.Where(b => b.Role == BarRole.Longitudinal).GroupBy(b => (b.From, b.To, b.Bar.Bar)).ToList();
            Assert.Equal(3, runs.Count);

            // The main bars are drawn now (#1314 part a): their box is their viewport's, the numbers the builder gives the slot.
            PlatformSheet sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange);
            Viewport mainBars = Assert.IsType<Viewport>(sheet.Find(RebarXSheet2.MainBarsSlot));
            double right = 26 + 24.8 + 16.8 + 1.2;
            Box(10, 10, right + 3, 584, mainBars.Paper);

            // The elevation and the middle column follow it (s2:569, s2:573), and nothing overlaps.
            Viewport elevation = sheet.Find(RebarXSheet2.ElevationId);
            Box(right + 3, 10, right + 6 - 8.52 + 220 + 2, 584, elevation.Paper);
            Near(right + 6 - 8.52 + 113.775, elevation.Transform.ToPaper(new Point2(0, 0)).X);
            Near(right + 6 - 8.52 + 224, sheet.Find(RebarXSheet2.HeadDetailSlot).Paper.MinX);
        }

        // Existing ink clearance checks start at the capitals, below the full line box.
        internal static Bounds OnPaper(Viewport viewport, Label label, TrueTypeFont font)
            => FontMeasure.OnPaper(label, viewport.Transform, font, fromCapitals: true);

        [Theory]
        [InlineData(800.0, 12000.0, null)]
        [InlineData(1000.0, 12000.0, null)]
        [InlineData(1200.0, 12000.0, null)]
        [InlineData(1500.0, 12000.0, null)]
        [InlineData(800.0, 18000.0, 1500.0)]
        [InlineData(1500.0, 18000.0, 1500.0)]
        [InlineData(1500.0, 6000.0, 1500.0)]
        [InlineData(2000.0, 9000.0, 1500.0)]
        [InlineData(2000.0, 6000.0, 1500.0)]
        public void Sheet2_TheLevels_StandInsideTheView_AndTheSoffitClearsTheCutOffs(double diameter, double cage, double? cap)
        {
            PileTypeSchedule type = OneRun(diameter, cage, cap);
            PlatformSheet sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange);
            Viewport elevation = sheet.Find(RebarXSheet2.ElevationId);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            List<Label> texts = elevation.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToList();
            foreach (Label l in texts.Where(l => l.Alignment == LabelAlignment.MiddleRight || l.Alignment == LabelAlignment.BottomRight))
            {
                Bounds box = OnPaper(elevation, l, font);
                Assert.True(box.MinX >= elevation.Paper.MinX, l.Text + " starts " + (elevation.Paper.MinX - box.MinX) + " mm outside the view");
            }
            if (cap.HasValue)
            {
                Label level = texts.Single(l => l.Text.StartsWith("SOFFIT", StringComparison.Ordinal));
                Bounds figures = OnPaper(elevation, level, font), slab = OnPaper(elevation, elevation.Scene.Layers.Single(l => l.Id == "cap").Primitives.Take(1));
                double foot = figures.MinY + Label.DescentPerEm * level.Em;
                Assert.True(slab.MinY < foot || slab.MinY > figures.MaxY, "the soffit " + slab.MinY + " runs through the cut-off, " + foot + " to " + figures.MaxY);
            }
        }

        [Theory]
        // #1707: a type of one run printed «MAI» and «LENGTHS», its column cut to its bar's line. One run of one bar, as case 01
        // (docs/rebarx/cases/01-simple-pile), and one that laps, under a cap and without one; then two runs and three. Last, one run
        // whose bars reach near the frame's top, through a thin cap or by their size (#1707's gate): its heading is under the bars.
        [InlineData(9000.0, 1500.0, 1, 25.0, false)]
        [InlineData(9000.0, null, 1, 25.0, false)]
        [InlineData(18000.0, 1500.0, 1, 25.0, false)]
        [InlineData(18000.0, null, 1, 25.0, false)]
        [InlineData(9000.0, 1500.0, 2, 25.0, false)]
        [InlineData(18000.0, null, 2, 25.0, false)]
        [InlineData(18000.0, 1500.0, 3, 25.0, false)]
        [InlineData(12000.0, 1000.0, 1, 32.0, true)]
        [InlineData(15000.0, 1000.0, 1, 32.0, true)]
        [InlineData(18000.0, 600.0, 1, 25.0, true)]
        [InlineData(9000.0, 800.0, 1, 25.0, true)]
        [InlineData(9000.0, 1500.0, 1, 40.0, false)]
        public void Sheet2_MainBars_EveryTextPrintsInFull(double cage, double? cap, int runs, double bar, bool under)
        {
            LongitudinalZoneRow[] zones = Enumerable.Range(0, runs).Select(i => new LongitudinalZoneRow(i, "P1", i * cage / runs, (i + 1) * cage / runs, 10 * (runs - i), bar)).ToArray();
            PileTypeSchedule type = Type(1200, cage, zones, new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, 150) }, cap);
            PlatformSheet sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange);
            Viewport bars = sheet.Find(RebarXSheet2.MainBarsSlot);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

            List<Label> labels = bars.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToList();
            List<Label> heading = labels.Where(l => l.Angle == 0 && l.Alignment == LabelAlignment.BottomLeft).ToList();
            Assert.Equal(new[] { "MAIN BARS", "LENGTHS TO THE ELEVATION'S SCALE" }, heading.Select(l => l.Text.Replace('\n', ' ')));
            Assert.Contains("\n", heading[1].Text);
            if (runs == 1 && bar == 25) Assert.Equal(cage > 12000, labels.Any(l => l.Text.Contains("LAP")));

            // Each text lies inside its viewport, which clips what passes it; the viewport's box is clear of the elevation's,
            // where the cap is drawn (Sheet2_NothingOverlaps_AndAllInsideTheFrame).
            Assert.All(labels, l => Assert.True(bars.Paper.Contains(OnPaper(bars, l, font)), l.Text + " " + OnPaper(bars, l, font) + " in " + bars.Paper));
            Assert.True(bars.Paper.MaxX <= sheet.Find(RebarXSheet2.ElevationId).Paper.MinX + Tolerance);

            // The title stands over its note, and both over every bar, or under them.
            Bounds title = OnPaper(bars, heading[0], font), note = OnPaper(bars, heading[1], font);
            Assert.True(title.MinY >= note.MaxY, title + " over " + note);
            Assert.All(MainBars(bars), line => Assert.True(under ? title.MaxY < bars.Transform.ToPaper(line.Points[1]).Y
                                                                 : note.MinY > bars.Transform.ToPaper(line.Points[0]).Y));
        }

        [Theory]
        // Piles the review of #1874 found, each wrong with one rule of the main bars' column broken: zones as short as the laps
        // over them, whose bars ran into one line; 1 m zones at the cage's top and foot, whose words ran into the heading; words
        // moved off the centring mark onto the bar beside; laps of bundles, whose lengths left the box. The zones are to, count and size; the last two are the bars in a bundle and the stock length.
        [InlineData(1500.0, 1500.0, "4000 18 25, 5500 18 20, 10000 18 16", 1, 12000)]
        [InlineData(1200.0, 1500.0, "5000 20 32, 6500 20 25, 14000 20 20", 1, 12000)]
        [InlineData(1400.0, 1000.0, "1000 28 25, 31500 24 25", 1, 12000)]
        [InlineData(1200.0, 1000.0, "29000 24 40, 30000 24 32", 1, 12000)]
        [InlineData(1400.0, 1500.0, "16000 32 25, 20000 32 20, 23500 32 16, 28500 32 16", 1, 12000)]
        [InlineData(1200.0, 600.0, "21000 34 20", 2, 12000)]
        [InlineData(1900.0, 1000.0, "1500 26 32, 8000 22 25, 9500 14 20, 19000 10 20", 1, 12000)]
        [InlineData(1500.0, null, "4000 18 40, 5500 18 32, 6000 18 25, 17500 18 20", 1, 12000)]
        [InlineData(1600.0, 1000.0, "4000 24 40, 6500 22 40, 7500 20 32, 9000 12 25", 1, 12000)]
        [InlineData(1600.0, 600.0, "3000 18 40, 17500 18 32, 19000 18 25, 23000 14 20", 1, 12000)]
        [InlineData(1600.0, 1000.0, "6500 38 25, 7000 38 20, 11000 38 16, 16500 32 16", 1, 12000)]
        [InlineData(1400.0, 1000.0, "8500 32 40, 13500 24 32, 18500 16 25, 23500 8 20", 1, 12000)]
        [InlineData(1800.0, 1000.0, "8000 30 20, 13000 34 20, 13500 34 25, 19000 34 32", 1, 12000)]
        [InlineData(2000.0, 1000.0, "3500 18 25, 26500 14 25, 28500 14 20", 1, 12000)]
        [InlineData(1600.0, null, "14000 20 20, 26000 18 16, 27500 18 16", 1, 12000)]
        [InlineData(1300.0, null, "14500 30 20, 16000 30 16", 1, 12000)]
        // With these short zones at Ø1100 the lap overlaps the next place by 10.7 mm (#1946).
        // Keep the same runs and size changes on a circle that actually fits them.
        [InlineData(1500.0, null, "4000 30 20, 4500 30 25, 5000 34 25, 6000 34 32", 1, 12000)]
        [InlineData(1400.0, null, "9000 26 20, 14000 18 16, 23500 18 16", 1, 9000)]
        [InlineData(900.0, 600.0, "29000 18 32", 1, 9000)]
        [InlineData(1200.0, 1500.0, "60000 24 25", 1, 9000)]
        [InlineData(1600.0, 1500.0, "16000 32 32, 17000 32 40, 29000 36 40, 31500 40 40", 1, 9000)]
        [InlineData(1700.0, 1500.0, "6000 32 32, 15000 28 32, 15500 22 25, 17000 20 25", 1, 9000)]
        [InlineData(1500.0, 1500.0, "8000 30 32, 15500 22 32, 21000 22 25, 31000 18 20", 1, 12000)]
        [InlineData(1200.0, 1000.0, "29000 24 40, 30000 24 32", 1, 18000)]
        [InlineData(1800.0, 600.0, "1500 24 20, 2500 24 25, 22500 24 32", 1, 9000)]
        [InlineData(1700.0, 1500.0, "12000 18 40, 23500 18 32, 27500 14 32", 1, 14000)]
        [InlineData(1500.0, null, "3500 18 25, 4500 16 20, 22000 14 16, 31500 6 16", 1, 12000)]
        public void Sheet2_MainBars_ReadCleanOnShortZones(double diameter, double? cap, string zones, int bundle, double stock)
        {
            double[][] rows = zones.Split(',').Select(z => z.Trim().Split(' ').Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToArray()).ToArray();
            PileTypeSchedule type = Type(diameter, rows.Last()[0],
                rows.Select((z, i) => new LongitudinalZoneRow(i, "P1", i == 0 ? 0 : rows[i - 1][0], z[0], (int)z[1], z[2], bundle > 1 ? bundle : double.NaN)).ToArray(),
                new[] { new SpiralZoneRow(0, "P1", 0, rows.Last()[0], 12, 150) }, cap, stock: stock);
            Assert.False(type.DrawingStops);
            Viewport bars = Assert.IsType<Viewport>(RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, RebarXSheet3.SheetsOf(SheetSize.A1, type), "v1", new List<string>().AddRange).Find(RebarXSheet2.MainBarsSlot));
            Assert.Empty(MainBarsFaults(bars));
            // Every bar of every run is there, with its words.
            string[] marks = MainBarsScene.Runs(type).SelectMany(run => run).Select(bar => bar.Mark).OrderBy(mark => mark, StringComparer.Ordinal).ToArray();
            Assert.Equal(marks, MainBars(bars).Select(piece => piece.Entity.Key).OrderBy(mark => mark, StringComparer.Ordinal));
            Assert.Equal(marks, bars.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Where(l => l.Entity.Kind == PileEntities.Bar)
                                    .Select(l => l.Entity.Key).OrderBy(mark => mark, StringComparer.Ordinal));
        }

        [Theory]
        // A bar size that changes near the cage's foot: the last bar's callout and its lap's stand over the foot, clear of one another
        // of the diameter, which stands right under it on a thin cap, and of the toe detail's leader (the reviews of #1874).
        [InlineData(30000.0, 1000.0, 800.0)]
        [InlineData(45000.0, 2000.0, 800.0)]
        [InlineData(45000.0, 1000.0, 800.0)]
        [InlineData(60000.0, 2000.0, 1500.0)]
        [InlineData(60000.0, 1000.0, 800.0)]
        [InlineData(60000.0, 500.0, 1500.0)]
        [InlineData(30000.0, 1000.0, 1500.0, 100.0)]
        [InlineData(30000.0, 2000.0, 1500.0, 100.0)]
        [InlineData(20000.0, 1000.0, 1500.0, 100.0)]
        [InlineData(60000.0, 1000.0, 800.0, 100.0)]
        [InlineData(45000.0, 2000.0, 800.0, 100.0)]
        public void Sheet2_Elevation_KeepsItsCalloutsOverTheCagesFoot(double cage, double last, double cap, double below = 0)
        {
            PileTypeSchedule type = Type(1200, cage, new[]
            {
                new LongitudinalZoneRow(0, "P1", 0, cage - last, 16, 32, double.NaN), new LongitudinalZoneRow(1, "P1", cage - last, cage, 16, 25, double.NaN),
            }, new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, 150) }, cap, below: below);
            Viewport view = Assert.IsType<Viewport>(RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, RebarXSheet3.SheetsOf(SheetSize.A1, type), "v1", new List<string>().AddRange).Find(RebarXSheet2.ElevationId));
            Label[] callouts = view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>()
                                   .Where(l => l.Alignment == LabelAlignment.MiddleLeft && l.Text.Length > 1 && !l.Text.StartsWith("BOTTOM", StringComparison.Ordinal)
                                               && !l.Text.StartsWith("DETAIL", StringComparison.Ordinal)).ToArray();
            Assert.Contains(callouts, l => l.Text.StartsWith("LAP", StringComparison.Ordinal));
            Assert.All(callouts, l => Assert.True(l.Anchor.Y * 1000 >= -cage - 1, l.Text + " stands under the cage's foot."));
            double[] levels = callouts.Select(l => view.Transform.ToPaper(l.Anchor).Y).OrderBy(y => y).ToArray();
            Assert.All(levels.Zip(levels.Skip(1), (low, high) => high - low), gap => Assert.True(gap > 1.4 * RebarXSheet2.TextMm, "Two callouts' lines meet."));
            Assert.All(view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Where(l => l.Text.StartsWith("BOTTOM", StringComparison.Ordinal)),
                       l => AssertClearOfToeLeader(view, l));
        }

        private static PileTypeSchedule SplitType(int diameter, int stock, int? cap, BarPastSizeChange past,
                                                  int[] zones, int bottom = 100, double bundle = double.NaN)
        {
            int cage = zones[zones.Length - 3];
            var main = Enumerable.Range(0, zones.Length / 3).Select(i => new LongitudinalZoneRow(i, "P1",
                i == 0 ? 0 : zones[3 * i - 3], zones[3 * i], zones[3 * i + 1], zones[3 * i + 2], bundle));
            var project = new PileProject(
                new PilePreferences(stock, double.NaN, double.NaN, double.NaN, 25, past, AddedBarsStart.OneLapAbove,
                                    roundAsCode: true, cover: 100, projection: 40, embedment: 75, bottomCover: bottom, lapSections: LapSections.WhereNeeded),
                new[] { new PileTypeRow(0, "P1", diameter, 100, cage, 1) }, main,
                new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, cage, 20, 2000) },
                new[] { new PileRow(0, "P1", "P1", 1000, 2000, -2, -2 - (cage + bottom) / 1000.0, cap: cap.HasValue ? "C" : null) },
                cap.HasValue ? new[] { new PileCapRow(0, "C", cap.Value) } : null);
            return PileSchedule.Build(project).Types.Single();
        }

        [Theory]
        [InlineData(1200, 12000, BarPastSizeChange.Larger, "B", 59000, 16, 32, 60000, 16, 25)]
        [InlineData(800, 12000, BarPastSizeChange.Larger, "G", 59000, 24, 32, 60000, 12, 25)]
        [InlineData(800, 9000, BarPastSizeChange.Smaller, "C", 30000, 24, 32, 58000, 12, 32, 60000, 12, 25)]
        public void Sheet2_SplitCage_LeaderMissesTheSectionLetter(int diameter, int stock, BarPastSizeChange past,
                                                                   string letter, params int[] zones)
        {
            var type = SplitType(diameter, stock, 800, past, zones);
            var view = Assert.IsType<Viewport>(RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, RebarXSheet3.SheetsOf(SheetSize.A1, type), "v1", new List<string>().AddRange).Find(RebarXSheet2.ElevationId));
            var all = view.Scene.Layers.SelectMany(l => l.Primitives).ToArray();
            var label = all.OfType<Label>().Single(l => l.Text == letter && l.Alignment == LabelAlignment.MiddleLeft);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            Bounds box = OnPaper(view, label, font);
            var lines = all.OfType<Polyline>().Where(l => l.Points.Count == 3 && l.Points[1].Y == l.Points[2].Y).ToList();
            Assert.NotEmpty(lines);
            foreach (var line in lines)
            {
                var a = view.Transform.ToPaper(line.Points[0]);
                var b = view.Transform.ToPaper(line.Points[1]);
                double left = Math.Max(a.X, box.MinX), right = Math.Min(b.X, box.MaxX);
                if (right <= left) continue;
                double Y(double x) => a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X);
                Assert.True(Math.Max(Y(left), Y(right)) < box.MinY || Math.Min(Y(left), Y(right)) > box.MaxY,
                            "A sloping leader crosses section " + letter);
            }
        }

        [Theory]
        [InlineData(66000, 40, true)]
        [InlineData(72000, 40, false)]
        [InlineData(75000, 40, false)]
        [InlineData(80000, 40, false)]
        [InlineData(80000, 32, false)]
        public void Sheet2_SixMetreStockKeepsTheLastBarLabelsApart(int length, int diameter, bool triples)
        {
            var type = triples
                ? SplitType(2500, 6000, 800, BarPastSizeChange.Larger, new[] { length, 18, diameter }, 100, 3)
                : SplitType(1200, 6000, null, BarPastSizeChange.Larger, new[] { length, 16, diameter });
            var bars = Assert.IsType<Viewport>(RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, RebarXSheet3.SheetsOf(SheetSize.A1, type), "v1", new List<string>().AddRange).Find(RebarXSheet2.MainBarsSlot));
            Assert.Empty(MainBarsFaults(bars));
        }

        [Theory]
        [InlineData(false, 45000)]
        [InlineData(false, 60000)]
        [InlineData(false, 66000)]
        [InlineData(true, 55000)]
        public void Sheet2_SplitCage_SixMetreStockKeepsLapLengthsInsideTheFrame(bool bundled, int length)
        {
            var type = bundled
                ? SplitType(2500, 6000, 800, BarPastSizeChange.Smaller, new[] { 38000, 18, 25, length, 12, 32 }, bundle: 3)
                : SplitType(1200, 6000, null, BarPastSizeChange.Larger, new[] { length, 16, 40 });
            var sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, RebarXSheet3.SheetsOf(SheetSize.A1, type), "v1", new List<string>().AddRange);
            if (bundled)
            {
                var failures = new List<string>();
                SheetTextFitTests.Check("Fourteen cages", sheet, failures);
                Assert.Empty(failures);
                Assert.Equal(10, RebarXSheet3.Needed(SheetSize.A1, type) ? RebarXSheet3.SectionRatioOf(SheetSize.A1, type) : sheet.Find("section-A").Transform.Ratio);
            }
            var bars = Assert.IsType<Viewport>(sheet.Find(RebarXSheet2.MainBarsSlot));
            Assert.Empty(MainBarsFaults(bars));
            var laps = bars.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>()
                           .Where(l => l.Text.StartsWith("LAP", StringComparison.Ordinal)).ToList();
            Assert.NotEmpty(laps);
            if (!bundled)
            {
                Assert.Equal((int)Math.Ceiling((length + 1600 - 6000) / 3600.0), laps.Count);
                Assert.All(laps, l => Assert.Equal("LAP 2400 mm (60d)", l.Text.Replace('\n', ' ')));
            }
        }

        [Fact]
        public void Sheet2_SplitCage_TheLastBarsWordsStandBesideItsShortPiece()
        {
            var type = SplitType(1200, 12000, null, BarPastSizeChange.Larger, new[] { 47500, 16, 32, 48000, 16, 25 }, bottom: 300);
            var bars = Assert.IsType<Viewport>(RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, RebarXSheet3.SheetsOf(SheetSize.A1, type), "v1", new List<string>().AddRange).Find(RebarXSheet2.MainBarsSlot));
            var piece = MainBars(bars).OrderBy(p => Math.Abs(p.Points[0].Y - p.Points[1].Y)).First();
            var label = bars.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Single(l => l.Entity.Key == piece.Entity.Key);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            Bounds words = OnPaper(bars, label, font);
            var ys = piece.Points.Select(p => bars.Transform.ToPaper(p).Y);
            Assert.True(words.MinY < ys.Max() && words.MaxY > ys.Min(), label.Text + " misses its 500 mm bar.");
            Assert.Empty(MainBarsFaults(bars));
        }

        // The six multi-cage prints from #1874's third review, with the stock and the cap from each print.
        [Theory]
        [InlineData(800, 12000, null, BarPastSizeChange.Larger, 15000, 24, 32, 28000, 12, 32, 30000, 12, 25)] // y056
        [InlineData(1500, 12000, null, BarPastSizeChange.Larger, 15000, 24, 32, 28000, 12, 32, 30000, 12, 25)] // y068
        [InlineData(800, 9000, null, BarPastSizeChange.Smaller, 47000, 24, 32, 48000, 12, 25)] // y103
        [InlineData(1500, 9000, null, BarPastSizeChange.Smaller, 47000, 24, 32, 48000, 12, 25)] // y115
        [InlineData(800, 11500, null, BarPastSizeChange.Larger, 57000, 12, 40, 66000, 12, 40)] // q188
        [InlineData(800, 12000, 2000, BarPastSizeChange.Larger, 14000, 6, 32, 45000, 6, 40, 48000, 6, 25)] // q216
        public void Sheet2_BottomCover_ClearsTheToeLeaderOnSplitCages(int diameter, int stock, int? cap,
                                                                      BarPastSizeChange past, params int[] zones)
        {
            var type = SplitType(diameter, stock, cap, past, zones);
            Assert.True(type.Cages.Count > 1);
            var sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, RebarXSheet3.SheetsOf(SheetSize.A1, type), "v1", new List<string>().AddRange);
            var view = sheet.Find(RebarXSheet2.ElevationId);
            Assert.DoesNotContain(view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>(), l => l.Text == "BOTTOM COVER 100");
            var toe = sheet.Find(RebarXSheet2.ToeDetailSlot);
            var cover = Assert.Single(toe.Scene.Layers.SelectMany(l => l.Primitives).OfType<Dimension>(),
                                      d => d.From.X == d.To.X && d.Text == "100");
            Assert.Equal(0.1, Math.Abs(cover.To.Y - cover.From.Y), 6);
        }

        private static PileTypeSchedule DenseRings(int zones, double spacing, int capThickness, bool runs = false, int below = 100)
        {
            int height = 9000 / zones;
            var project = new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, 1) },
                runs ? new[] { new LongitudinalZoneRow(0, "P1", 0, 3000, 16, 32), new LongitudinalZoneRow(1, "P1", 3000, 6000, 12, 25),
                               new LongitudinalZoneRow(2, "P1", 6000, 9000, 10, 16) }
                     : new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) },
                runs ? new[] { new SpiralZoneRow(0, "P1", 0, 4500, 12, 100), new SpiralZoneRow(1, "P1", 4500, 9000, 12, 200) }
                     : new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) },
                Enumerable.Range(0, zones).Select(i => new RingZoneRow(i, "P1", i * height, (i + 1) * height, 20, spacing)),
                new[] { new PileRow(0, "P1", "P1", 1000, 2000, -2, -11 - below / 1000.0, cap: "PC1") },
                new[] { new PileCapRow(0, "PC1", capThickness) });
            return Assert.Single(PileSchedule.Build(project).Types);
        }

        [Theory]
        [InlineData(40, 83, 1500)]
        [InlineData(52, 64, 1500)]
        [InlineData(54, 61, 1500)]
        public void Dense_ring_callouts_keep_every_last_gap_clear_of_the_toe(int zones, int spacing, int capThickness)
        {
            var type = DenseRings(zones, spacing, capThickness);
            var sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange);
            var view = sheet.Find(RebarXSheet2.ElevationId);
            AssertDenseCallouts(view, zones, spacing, true);
            var gaps = new[] { view, sheet.Find(RebarXSheet2.HeadDetailSlot), sheet.Find(RebarXSheet2.ToeDetailSlot) }
                .SelectMany(v => v.Scene.Layers).SelectMany(l => l.Primitives).OfType<Label>()
                .SelectMany(l => l.Text.Split('\n')).Where(s => s.StartsWith("LAST ")).ToList();
            int height = 9000 / zones;
            Assert.Equal(zones - 1, gaps.Count(s => s == "LAST " + (height - 2 * spacing)));
            Assert.Single(gaps, s => s == "LAST " + (height - 75 - spacing));
            AssertRingLeaders(view, type);
        }

        [Theory]
        [InlineData(40, 83, 4500)]
        [InlineData(45, 74, 1500)]
        [InlineData(50, 67, 1500)]
        public void Dense_ring_callouts_fit_the_elevation_even_when_the_separate_head_detail_overflows(int zones, int spacing, int capThickness)
        {
            // These three types already exceed the separate detail-pile-head box on main at d92358d9.
            // Build the sheet's elevation with both leaders, the actual layout and the same paper bounds check.
            var type = DenseRings(zones, spacing, capThickness);
            var layout = RebarXSheet2.Layout.Of(SheetSize.A1, type);
            RebarXSheet2.Check(layout.Boxes(), RebarXSheet2.Inside(SheetSize.A1));
            double ratio = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type), exaggeration = RebarXSheet2.ElevationExaggeration(SheetSize.A1, type);
            double reach = Math.Min(layout.CutOff.X - layout.Elevation.MinX, layout.Elevation.MaxX - layout.CutOff.X) * ratio;
            var scene = RebarXSheet2.LightHelix(ElevationScene.Draw(type, "v1", exaggeration, reach, ratio));
            var head = HeadDetailScene.OnElevation(type, layout.HeadPlan, scene, ratio, exaggeration, reach, layout.Elevation.MaxY - layout.CutOff.Y);
            var toe = ToeDetailScene.OnElevation(SheetSize.A1, type, layout.ToePlan, scene, ratio, exaggeration, reach);
            var elevation = new Scene(scene.LocalOrigin, scene.Layers.Concat(new[] { head, toe }).ToList(), scene.VerticalExaggeration, scene.Version);
            var transform = RebarXSheet2.Placed(layout.Elevation, ratio, elevation.VerticalExaggeration, layout.CutOff);
            var view = RebarXSheet2.Holding(new Viewport(RebarXSheet2.ElevationId, elevation, transform));
            AssertDenseCallouts(view, zones, spacing, false);
            AssertRingLeaders(view, type);
        }

        [Theory]
        [InlineData(34, 2100)]
        [InlineData(37, 2100)]
        [InlineData(40, 2100)]
        [InlineData(40, 100)]
        [InlineData(50, 100)]
        public void Dense_ring_callouts_clear_the_shaft_and_elevation_name(int zones, int below)
        {
            var type = DenseRings(zones, zones == 50 ? 66.6 : 83.2, 1500, below == 100, below);
            var view = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange).Find(RebarXSheet2.ElevationId);
            var items = view.Scene.Layers.Single(l => l.Id == "annotation").Primitives;
            var labels = items.OfType<Label>().ToArray();
            double Y(Label l) => view.Transform.ToPaper(l.Anchor).Y;
            var name = labels.Single(l => l.Text.StartsWith("ELEVATION "));
            var column = labels.Where(l => l.Alignment == LabelAlignment.MiddleLeft && l.Text.Length > 1).OrderBy(Y).ToArray();
            Assert.DoesNotContain(column, l => l.Text == "COVER 100");
            Assert.All(column.Zip(column.Skip(1), (a, b) => Y(b) - Y(a)), gap => Assert.True(gap > RebarXSheet2.TextMm));
            if (below == 100)
            {
                Assert.NotEmpty(type.Laps);
                Assert.Contains(labels, l => l.Text == "B");
                Assert.DoesNotContain(column, l => l.Text == "BOTTOM COVER 100");
                var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
                Assert.True(OnPaper(view, column.First(), font).MinY > OnPaper(view, name, font).MaxY);
                AssertClearOfToeLeader(view, column.First());
            }
            else
            {
                Assert.True(PileBottom.Broken(type));
                var shaft = view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Dimension>().Single(d => d.Text == "UNREINFORCED 2100");
                Assert.True(Y(column.First()) - view.Transform.ToPaper(shaft.TextAt.Value).Y > 2 * RebarXSheet2.TextMm);
            }
            AssertRingLeaders(view, type);
        }

        private static void AssertRingLeaders(Viewport view, PileTypeSchedule type)
        {
            var items = view.Scene.Layers.Single(l => l.Id == "annotation").Primitives;
            var leaders = items.OfType<Polyline>().Where(p => type.Rings.Any(r => r.Mark == p.Entity.Key)).ToArray();
            var dots = items.OfType<Marker>().Where(p => type.Rings.Any(r => r.Mark == p.Entity.Key)).ToArray();
            var runs = type.RingZones.SelectMany(z => DetailParts.RingRuns(type, z)).ToArray();
            Assert.Equal(runs.Length, dots.Length);
            Assert.Equal(dots.Length, leaders.Length);
            for (int i = 0; i < dots.Length; i++)
            {
                Assert.Contains(runs[i].Rings,
                    r => r.Mark == dots[i].Entity.Key && Math.Abs(r.Diameter / 2000 - dots[i].Point.X) < 1e-6 && Math.Abs(r.At + 1000 * dots[i].Point.Y) < 1e-6);
                if (i == 0) continue;
                var upper = leaders[i - 1].Points;
                var lower = leaders[i].Points;
                // Between successive vertices both lines are straight, so checking their ends suffices.
                double At(IReadOnlyList<Point2> points, double x)
                {
                    var a = points[0];
                    var b = points[1];
                    return x >= b.X ? b.Y : a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X);
                }
                foreach (var p in upper.Concat(lower).Where(p => p.X >= Math.Max(upper[0].X, lower[0].X)))
                    Assert.True(At(upper, p.X) > At(lower, p.X));
            }
        }

        private static void AssertDenseCallouts(Viewport view, int zones, int spacing, bool details)
        {
            int height = 9000 / zones;
            var labels = view.Scene.Layers.Single(l => l.Id == "annotation").Primitives.OfType<Label>()
                .Where(l => l.Alignment == LabelAlignment.MiddleLeft && l.Text.Length > 1).ToArray();
            Assert.Equal(details ? 0 : 1, labels.Count(l => l.Text == "COVER 100"));
            Assert.Equal(details ? 0 : 1, labels.Count(l => l.Text == "BOTTOM COVER 100"));
            Assert.Equal(zones, labels.Count(l => l.Text.Contains(" H20 @" + spacing)));
            if (details) Assert.Contains(labels, l => l.Text.EndsWith("LAST " + (height - 2 * spacing), StringComparison.Ordinal));
            else
            {
                Assert.Equal(zones - 1, labels.Count(l => l.Text.EndsWith("LAST " + (height - 2 * spacing), StringComparison.Ordinal)));
                Assert.Equal(1, labels.Count(l => l.Text.EndsWith("LAST " + (height - 75 - spacing), StringComparison.Ordinal)));
            }
            var centres = labels.Select(l => view.Transform.ToPaper(l.Anchor).Y).OrderBy(y => y).ToArray();
            Assert.All(centres.Zip(centres.Skip(1), (a, b) => b - a), gap => Assert.True(gap > RebarXSheet2.TextMm));
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            Assert.All(labels, label =>
            {
                AssertClearOfToeLeader(view, label);
                Assert.True(view.Paper.Contains(OnPaper(view, label, font)), label.Text);
            });
        }

        private static void AssertClearOfToeLeader(Viewport view, Label cover)
        {
            // The leader slopes down to the name. The cover can miss its long leg and still
            // print across the short leg and the first letters of DETAIL: PILE TOE (#1874, q216).
            var toe = view.Scene.Layers.Single(l => l.Id == "detail-box.toe");
            double centre = view.Transform.ToPaper(cover.Anchor).Y;
            double caption = view.Transform.ToPaper(toe.Primitives.OfType<Label>().Single().Anchor).Y;
            double leader = toe.Primitives.OfType<Polyline>().Last().Points.Max(p => view.Transform.ToPaper(p).Y);
            Assert.True(centre - caption > RebarXSheet2.TextMm, cover.Text + " meets the toe detail's name.");
            Assert.True(centre - leader > RebarXSheet2.TextMm / 2, "The toe detail's leader runs through " + cover.Text + ".");
        }

        [Fact]
        public void Sheet2_Elevation_SaysCageJoint_OnlyWhereACageEnds()
        {
            // 30 m, cages of one stock bar, 12 m: two joints. The same bars in one cage of any length have the two laps and no joint (#1222).
            string[] Words(double lifted)
            {
                var project = new PileProject(new PilePreferences(12000, 60, 60, 60, 100, cover: 75, maxLiftedCageLength: lifted),
                                              new[] { new PileTypeRow(0, "P1", 1200, 75, 30000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 30000, 16, 25) },
                                              new[] { new SpiralZoneRow(0, "P1", 0, 30000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 30000, 20, 2000) }, new PileRow[0]);
                PileTypeSchedule type = PileSchedule.Build(project).Types.Single();
                return RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 4, "v1", new List<string>().AddRange).Find(RebarXSheet2.ElevationId).Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>()
                                   .Select(l => l.Text).Where(text => text == "CAGE JOINT" || text.StartsWith("LAP", StringComparison.Ordinal)).ToArray();
            }
            Assert.Equal(new[] { "LAP 1500 mm (60d)", "CAGE JOINT", "LAP 1500 mm (60d)", "CAGE JOINT" }, Words(12000));
            Assert.Equal(new[] { "LAP 1500 mm (60d)", "LAP 1500 mm (60d)" }, Words(Example.AnyCage));
        }

        // What cannot be read in the main bars' column: a text out of the box, on the frame's centring mark, on a line or on another
        // text; a bar's words that are not beside it; two bars drawn as one line; a bar drawn twice.
        private static IReadOnlyList<string> MainBarsFaults(Viewport bars)
        {
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            Primitive[] all = bars.Scene.Layers.SelectMany(l => l.Primitives).ToArray();
            Label[] texts = all.OfType<Label>().ToArray();
            Bounds[] boxes = texts.Select(l => OnPaper(bars, l, font)).ToArray();
            Bounds Line(Point2 a, Point2 b) => Bounds.Of(new[] { bars.Transform.ToPaper(a), bars.Transform.ToPaper(b) });
            Bounds[] lines = all.OfType<Polyline>().SelectMany(p => p.Points.Zip(p.Points.Skip(1), Line)).ToArray();
            (EntityRef Entity, Bounds At)[] pieces = MainBars(bars).Select(p => (p.Entity, Line(p.Points[0], p.Points[1]))).ToArray();
            var mark = new Bounds(10, 296.65, 10 + SheetFrame.CentringMarkReachMm, 297.35);
            bool Meet(Bounds a, Bounds b) => a.MinX < b.MaxX && b.MinX < a.MaxX && a.MinY < b.MaxY && b.MinY < a.MaxY;

            var faults = new List<string>();
            for (int i = 0; i < texts.Length; i++)
            {
                string text = texts[i].Text;
                if (!bars.Paper.Contains(boxes[i])) faults.Add("out of the box: " + text);
                if (Meet(boxes[i], mark)) faults.Add("on the centring mark: " + text);
                if (lines.Any(line => Meet(boxes[i], line))) faults.Add("on a line: " + text);
                for (int j = i + 1; j < texts.Length; j++) if (Meet(boxes[i], boxes[j])) faults.Add("on another text: " + text + ", " + texts[j].Text);
                if (texts[i].Entity.Kind == PileEntities.Bar
                    && !pieces.Any(p => p.Entity == texts[i].Entity && Math.Abs(p.At.MinX - 1.2 - bars.Transform.ToPaper(texts[i].Anchor).X) < 0.01
                                        && boxes[i].MinY < p.At.MaxY && p.At.MinY < boxes[i].MaxY)) faults.Add("not beside its bar: " + text);
            }
            for (int i = 0; i < pieces.Length; i++)
                for (int j = i + 1; j < pieces.Length; j++)
                    if (pieces[i].Entity == pieces[j].Entity && Math.Abs(pieces[i].At.MinX - pieces[j].At.MinX) < 0.01
                        && Math.Abs(pieces[i].At.MinY - pieces[j].At.MinY) < 0.01) faults.Add("twice: " + pieces[i].Entity.Key);
                    else if (Math.Abs(pieces[i].At.MinX - pieces[j].At.MinX) < 0.01 && pieces[i].At.MinY < pieces[j].At.MaxY + 0.5 && pieces[j].At.MinY < pieces[i].At.MaxY + 0.5)
                        faults.Add("as one line: " + pieces[i].Entity.Key + ", " + pieces[j].Entity.Key);
            return faults;
        }

        [Theory]
        // Every bar carries its own words, level with it and beside it, whatever the stock and the cage (#1874's review): long runs
        // of 6, 9 and 12 m bars, whose words stood by other bars or off the sheet, and a short last bar over the heading at the foot.
        // Two runs that lap one at one depth have that lap once.
        [InlineData(1200.0, 1500.0, "30000 16 25", 6000.0)]
        [InlineData(1200.0, 1500.0, "24000 16 25", 6000.0)]
        [InlineData(1500.0, 1500.0, "60000 24 25", 9000.0)]
        [InlineData(1500.0, 1500.0, "72000 24 25", 12000.0)]
        [InlineData(1000.0, 800.0, "12000 12 32, 24500 12 25", 12000.0)]
        [InlineData(1200.0, 1500.0, "5000 12 32, 10000 24 32, 16000 24 25", 12000.0)]
        // A short bar that starts at the centring mark, and a short one alone at the cage's foot.
        [InlineData(1500.0, 2000.0, "11500 11 32, 24000 8 25", 14000.0)]
        [InlineData(1200.0, 1500.0, "41000 11 25, 42000 11 20", 12000.0)]
        public void Sheet2_MainBars_EveryBarHasItsOwnWordsBesideIt_AndEveryLapIsWrittenOnce(double diameter, double cap, string zones, double stock)
        {
            double[][] rows = zones.Split(',').Select(z => z.Trim().Split(' ').Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToArray()).ToArray();
            PileTypeSchedule type = Type(diameter, rows.Last()[0],
                rows.Select((z, i) => new LongitudinalZoneRow(i, "P1", i == 0 ? 0 : rows[i - 1][0], z[0], (int)z[1], z[2])).ToArray(),
                new[] { new SpiralZoneRow(0, "P1", 0, rows.Last()[0], 12, 150) }, cap, stock: stock);
            Viewport bars = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 4, "v1", new List<string>().AddRange).Find(RebarXSheet2.MainBarsSlot);
            Primitive[] all = bars.Scene.Layers.SelectMany(l => l.Primitives).ToArray();
            Label[] texts = all.OfType<Label>().ToArray();
            string[] Marks(IEnumerable<EntityRef> of) => of.Where(e => e.Kind == PileEntities.Bar).Select(e => e.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
            Assert.Equal(Marks(MainBars(bars).Select(p => p.Entity)), Marks(texts.Select(l => l.Entity)));
            Assert.Empty(MainBarsFaults(bars));
            Assert.Equal(texts.Count(l => l.Text.StartsWith("LAP", StringComparison.Ordinal)),
                         all.OfType<Polyline>().Where(p => p.Points.Count == 4).Select(p => (p.Points[0].X, p.Points[0].Y, p.Points[2].Y)).Distinct().Count());
        }

        [Fact]
        public void Sheet2_MainBars_ALastBarShorterThanItsWords_HasThemBesideIt()
        {
            // A run of three whose last bar is too short for its words under its lap: it stands left of the bar it laps, and every
            // bar's words 1.2 mm left of the bar itself (#1741).
            PileTypeSchedule type = Type(1200, 22100, new[] { new LongitudinalZoneRow(0, "P1", 0, 22100, 13, 32) }, new[] { new SpiralZoneRow(0, "P1", 0, 22100, 12, 150) });
            Viewport bars = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange).Find(RebarXSheet2.MainBarsSlot);
            Polyline[] pieces = MainBars(bars);
            Assert.Equal(3, pieces.Length);
            Polyline last = pieces.OrderBy(p => p.Points[0].Y).First();
            Assert.True(last.Points[0].X < pieces.Max(p => p.Points[0].X), "the last bar stands on the column's line");
            Label words = bars.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Single(l => l.Entity == last.Entity);
            Level(bars.Transform.ToPaper(last.Points[0]).X - 1.2, bars.Transform.ToPaper(words.Anchor).X);
        }

        [Theory]
        // #1762: a single column, every bar on its line (a 9 m run, each bar one piece); and an 18 m run, whose lines are two lapped
        // stock bars, one on the line and one left of it where they lap (MainBarsScene's piece.Left), so that the words of a bar
        // on the line and of one left of it are both met. The places the bars stand at: one, or a line and a lapped bar's.
        [InlineData(9000.0, 1)]
        [InlineData(18000.0, 2)]
        public void Sheet2_MainBars_EveryBarsWords_StandWordsOffMmFromTheirBar(double cage, int places)
        {
            // The gap from the words' box to the line's centre is MainBarsScene's WordsOffMm, 1.2 mm (s2:669), alone. The font's box
            // adds nothing on that side: the words are set by their bottom on the anchor (BottomCentre) and read from below, so
            // their bottom faces the bar and is the box's edge by it. What the font adds lies inside the box, away from the bar:
            // the descent, 0.251 em, between that edge and the baseline.
            const double wordsOff = 1.2, by = 0.01;
            Viewport bars = RebarXSheet2.Of(SheetSize.A1, OneRun(1200, cage, null), Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange).Find(RebarXSheet2.MainBarsSlot);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

            // Each bar's line on paper.
            (EntityRef Mark, double X, double Top, double Foot)[] lines = MainBars(bars).Select(p =>
            {
                Point2 top = bars.Transform.ToPaper(p.Points[0]), foot = bars.Transform.ToPaper(p.Points[1]);
                return (p.Entity, top.X, top.Y, foot.Y);
            }).ToArray();
            Assert.Equal(places, lines.Select(l => l.X).Distinct().Count());

            List<Label> words = bars.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Where(l => l.Entity.Kind == PileEntities.Bar).ToList();
            Assert.Equal(lines.Length, words.Count);
            foreach (Label label in words)
            {
                Bounds box = OnPaper(bars, label, font);
                // The bar it names, of its mark and level with its words: the nearest of its lines right of them, the side they stand on.
                double[] right = lines.Where(l => l.Mark == label.Entity && l.X >= box.MaxX && l.Foot < box.MaxY && box.MinY < l.Top)
                                      .Select(l => l.X).OrderBy(x => x).ToArray();
                Assert.True(right.Length > 0, label.Text + " " + box + " has no bar of its mark at its level, right of it.");
                Assert.InRange(right[0] - box.MaxX, wordsOff - by, wordsOff + by);
            }
        }

        [Fact]
        public void Sheet2_MainBars_WhereTwoRunsLapOne_TheRunOfMoreBarsSharesItsColumn()
        {
            // 24 H32 over 24 H25, two of which stop at 24 m: (03), 22 bars, is drawn beside the H32 it laps, and (05), 2, on its own.
            PileTypeSchedule type = Type(1200, 32000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 24, 32), new LongitudinalZoneRow(1, "P1", 12000, 24000, 24, 25), new LongitudinalZoneRow(2, "P1", 24000, 32000, 22, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 32000, 12, 150) }, 1500);
            Viewport bars = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 4, "v1", new List<string>().AddRange).Find(RebarXSheet2.MainBarsSlot);
            Label[] labels = bars.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToArray();
            double At(string count) => labels.Where(l => l.Text.Contains(count)).Min(l => bars.Transform.ToPaper(l.Anchor).X);
            Assert.InRange(Math.Abs(At(" 22 H25 ") - At(" 24 H32 ")), 0, 3.6);
            Assert.True(At(" 2 H25 ") > At(" 24 H32 ") + 9);
        }

        [Fact]
        public void Sheet2_TheCapsTopLevel_IsClearOfTheFramesCentringMark()
        {
            // Three sizes of main bars in one column leave the middle column so far left that the frame's top mark, 420 mm across
            // and 10 mm down from the frame, ran through «CAP TOP −0.575» in the pile head's detail (#1772).
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            int atTheMark = 0;
            string levels = "";
            foreach (double cap in new[] { 600.0, 800, 1000, 1200, 1500, 1800, 2000, 2500 })
            {
                PileTypeSchedule type = Type(1200, 18000,
                    new[] { new LongitudinalZoneRow(0, "P1", 0, 5000, 12, 32), new LongitudinalZoneRow(1, "P1", 5000, 10000, 12, 25), new LongitudinalZoneRow(2, "P1", 10000, 18000, 12, 20) },
                    new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 150) }, cap);
                Viewport head = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, RebarXSheet3.SheetsOf(SheetSize.A1, type), "v1", new List<string>().AddRange).Find(RebarXSheet2.HeadDetailSlot);
                Bounds level = OnPaper(head, head.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Single(l => l.Text.StartsWith("CAP TOP", StringComparison.Ordinal)), font);
                levels += cap + ": " + level + "; ";
                if (level.MaxY <= 584 - SheetFrame.CentringMarkReachMm) continue;
                atTheMark++;
                Assert.True(level.MinX > 420 + 1 || level.MaxX < 420 - 1, cap + ": " + level + " meets the mark at 420");
            }
            Assert.True(atTheMark > 0, "No level stands at the mark's height, so nothing was tried: " + levels);
        }

        [Theory]
        // The main bars' column by itself (#1772, #1741, #1725, #1655): what stands beside a bar is clear of every other bar, bracket
        // and text, for one zone and up to five, for a last bar shorter than its words (16-bundled-bars' (05), struck through by the
        // bar it laps), for a size change, and under a thin cap. The last three types got no elevation sheet.
        [InlineData(1200.0, 1500.0, "5000 12 25, 9000 6 25", 2)]
        [InlineData(1200.0, 1500.0, "5000 12 32, 10000 12 25, 18000 12 20", 1)]
        [InlineData(1000.0, null, "13700 26 32", 1)]
        [InlineData(1200.0, 600.0, "3000 18 25, 6000 12 25, 9000 6 25", 3)]
        // A run's own lap and the size change under it, 31 mm apart on paper: nearer than their words are long. Then two
        // short bars, one under the other: the second's words have no room in the first's column, so it has its own.
        [InlineData(1200.0, 1500.0, "10750 22 32, 32000 22 25", 2)]
        [InlineData(1200.0, 1500.0, "10750 22 32, 13300 22 25, 32000 22 20", 2)]
        [InlineData(1500.0, 1500.0, "14000 36 25, 19000 24 25, 24000 12 25", 3)]
        [InlineData(1200.0, 1500.0, "12000 24 32, 24000 24 25, 32000 22 20", 3)]
        [InlineData(1800.0, null, "6000 50 25, 12000 40 25, 18000 30 25, 24000 20 25, 30000 10 25", 5)]
        public void Sheet2_MainBars_StandClose_AndNothingCrossesTheirWords(double diameter, double? cap, string zones, int columns)
        {
            double[][] rows = zones.Split(',').Select(z => z.Trim().Split(' ').Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToArray()).ToArray();
            PileTypeSchedule type = Type(diameter, rows.Last()[0],
                rows.Select((z, i) => new LongitudinalZoneRow(i, "P1", i == 0 ? 0 : rows[i - 1][0], z[0], (int)z[1], z[2])).ToArray(),
                new[] { new SpiralZoneRow(0, "P1", 0, rows.Last()[0], 12, 150) }, cap);
            Viewport bars = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 4, "v1", new List<string>().AddRange).Find(RebarXSheet2.MainBarsSlot);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            Primitive[] all = bars.Scene.Layers.SelectMany(l => l.Primitives).ToArray();

            // The lines' places across: a column's bars 3.5 mm apart, and the columns no more than 24.8 mm.
            double[] at = MainBars(bars).Select(p => Math.Round(bars.Transform.ToPaper(p.Points[0]).X, 6)).Distinct().OrderBy(x => x).ToArray();
            double[] gaps = at.Zip(at.Skip(1), (a, b) => b - a).Where(gap => gap > 3.6).ToArray();
            Assert.Equal(columns, gaps.Length + 1);
            Assert.All(gaps, gap => Assert.InRange(gap, 9.4, 24.9));

            Label[] texts = all.OfType<Label>().ToArray();
            Bounds[] lines = all.OfType<Polyline>().SelectMany(p => p.Points.Zip(p.Points.Skip(1), (a, b) => (a, b)))
                                .Select(s => Bounds.Of(new[] { bars.Transform.ToPaper(s.a), bars.Transform.ToPaper(s.b) })).ToArray();
            bool Meet(Bounds a, Bounds b) => a.MinX < b.MaxX && b.MinX < a.MaxX && a.MinY < b.MaxY && b.MinY < a.MaxY;
            foreach (Label text in texts)
            {
                Bounds box = OnPaper(bars, text, font);
                Assert.True(bars.Paper.Contains(box) || text.Text.Contains("ELEVATION") || text.Text == "MAIN BARS", text.Text + " " + box + " in " + bars.Paper);
                Assert.All(lines, line => Assert.False(Meet(box, line), text.Text + " " + box + " is crossed by a line at " + line));
                Assert.All(texts.Where(other => other != text), other => Assert.False(Meet(box, OnPaper(bars, other, font)), text.Text + " over " + other.Text));
            }
        }

        [Theory]
        // #1734: a bar's words give its mark in brackets, «(01) 12 H25», and are the longer for them.
        // Beside the bars, in the elevation's callouts and under the details, they print whole and over no other text of their view,
        // what its dimensions write included (#1762).
        // The next two are wide piles without a cap, at 1:20, whose callouts reach nearest the view's edge: the first with two sizes
        // of main bars, so that a ring zone names two marks. Their last digit was cut, «@2000» printing as «@200» (#1743's gate).
        [InlineData(800.0, 9000.0, 1500.0, 25.0)]
        [InlineData(1200.0, 18000.0, 1500.0, 25.0)]
        [InlineData(1500.0, 30000.0, null, 25.0)]
        [InlineData(2500.0, 18000.0, 1500.0, 25.0)]
        [InlineData(2480.0, 18000.0, null, 20.0)]
        [InlineData(2700.0, 18000.0, null, 25.0)]
        // Wide piles under thick caps, whose ring's «@1000» and «@2000» printed as «@100» and «@20» (#1837's gate).
        [InlineData(2400.0, 9000.0, 2500.0, 25.0)]
        [InlineData(2500.0, 6000.0, 2000.0, 25.0)]
        // Wider piles still (#1757): without a cap, and under one as thick as the short cage is long.
        [InlineData(3000.0, 18000.0, null, 25.0)]
        [InlineData(3200.0, 18000.0, null, 25.0)]
        [InlineData(3000.0, 6000.0, 2500.0, 25.0)]
        public void Sheet2_EveryBarsWords_PrintInFull_ClearOfEachOther(double diameter, double cage, double? cap, double lower)
        {
            PileTypeSchedule type = Type(diameter, cage,
                new[] { new LongitudinalZoneRow(0, "P1", 0, cage / 2, 20, 25), new LongitudinalZoneRow(1, "P1", cage / 2, cage, 10, lower) },
                new[] { new SpiralZoneRow(0, "P1", 0, cage / 2, 12, 100), new SpiralZoneRow(1, "P1", cage / 2, cage, 12, 150) }, cap);
            PlatformSheet sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

            var slots = new List<string>();
            foreach (Viewport viewport in sheet.Viewports)
            {
                // Every text of the view: its labels, and what its dimensions write, which the scene holds as Dimension and
                // ArcDimension and lays out only as each is drawn (CentringMarksTests reads them so).
                List<Label> texts = viewport.Scene.Layers.SelectMany(l => l.Primitives)
                    .SelectMany(p => p is Dimension d ? d.Parts(viewport.Transform.View)
                                     : p is ArcDimension a ? a.Parts(viewport.Transform.View) : new[] { p })
                    .OfType<Label>().Where(l => l.Unit == SizeUnit.Paper).ToList();
                foreach (Label words in texts.Where(l => l.Text.StartsWith("(", StringComparison.Ordinal)))
                {
                    Bounds box = OnPaper(viewport, words, font);
                    string where = viewport.Id + ": " + words.Text + " " + box;
                    Assert.True(viewport.Paper.Contains(box), where + " in " + viewport.Paper);
                    foreach (Label other in texts.Where(l => l != words))
                    {
                        Bounds its = OnPaper(viewport, other, font);
                        Assert.False(box.MinX < its.MaxX && its.MinX < box.MaxX && box.MinY < its.MaxY && its.MinY < box.MaxY, where + " over " + other.Text + " " + its);
                    }
                    slots.Add(viewport.Id);
                }
            }
            Assert.Contains(RebarXSheet2.MainBarsSlot, slots);
            Assert.Contains(RebarXSheet2.ElevationId, slots);
            Assert.Contains(slots, slot => slot != RebarXSheet2.MainBarsSlot && slot != RebarXSheet2.ElevationId);      // a detail's
        }

        [Theory]
        // #1458: the elevation's own texts at the sheet's height. A narrow pile under a thin cap (docs/rebarx/cases/14-thin-cap),
        // whose bars ran through «CAP TOP» and «SOFFIT», and caps whose soffit is 3.6 and 2 mm of paper under the cut-off, the
        // second of which struck «0.00» through (docs/rebarx/cases/02-lapped-bars).
        // The first two read as + where a main bar crossed their minus signs (#1460).
        [InlineData(600.0, 9000.0, 300.0)]
        [InlineData(800.0, 9000.0, 400.0)]
        [InlineData(800.0, 9000.0, 600.0)]
        [InlineData(1200.0, 9000.0, 1500.0)]
        [InlineData(1200.0, 18000.0, 1500.0)]
        [InlineData(1500.0, 6000.0, 1500.0)]
        // Wide piles under thick caps, which left the words no room beside them (#1837's gate).
        [InlineData(2400.0, 9000.0, 2500.0)]
        [InlineData(2500.0, 6000.0, 2000.0)]
        public void Sheet2_TheCapsWords_StandClearOfThePile_AndNoLineCrossesTheCutOffsLevel(double diameter, double cage, double cap)
        {
            // Use H12 on small piles to keep the lap shorter than the ring.
            PileTypeSchedule type = Type(diameter, cage, new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 20, 25) }, new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, 150) }, cap,
                                         new[] { new RingZoneRow(0, "P1", 0, cage, diameter > 600 ? 20 : 12, 2000) });
            Viewport elevation = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange).Find(RebarXSheet2.ElevationId);
            Bounds detail = OnPaper(elevation, elevation.Scene.Layers.Single(l => l.Id == "detail-box.head").Primitives.Take(1));
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            List<Label> texts = elevation.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToList();
            Bounds pile = OnPaper(elevation, elevation.Scene.Layers.Single(l => l.Id == "concrete").Primitives);
            Bounds slab = OnPaper(elevation, elevation.Scene.Layers.Single(l => l.Id == "cap").Primitives.Take(1));

            foreach (string start in new[] { "CAP TOP", "SOFFIT" })
            {
                Bounds box = OnPaper(elevation, Assert.Single(texts, l => l.Text.StartsWith(start, StringComparison.Ordinal)), font);
                Assert.True(box.MaxX < pile.MinX || box.MinX > pile.MaxX, start + " " + box + " over the pile " + pile);
                Assert.True(box.MaxX < detail.MinX || box.MinX > detail.MaxX, start + " " + box + " over the detail's box " + detail);
                if (start == "SOFFIT") Assert.True(box.MinX > slab.MinX && box.MaxX < slab.MaxX);
                else Assert.True(elevation.Paper.Contains(box) && box.MinY + Label.DescentPerEm * RebarXSheet2.TextMm / Label.CapHeightPerEm > slab.MaxY, box + " over " + slab);
            }

            // The figures: from the baseline, 0.251 em over the box's foot, to the capitals' height.
            Label level = Assert.Single(texts, l => l.Text.StartsWith("SOFFIT", StringComparison.Ordinal));
            Bounds figures = OnPaper(elevation, level, font);
            double foot = figures.MinY + Label.DescentPerEm * level.Em;
            Assert.True(slab.MinY < foot || slab.MinY > figures.MaxY, "the soffit, " + slab.MinY + ", runs through the cut-off, " + foot + " to " + figures.MaxY);
        }

        [Theory]
        // The frame's left centring mark ends 10 mm inside it, in the first run's words: it met the last figure of the length of
        // docs/rebarx/cases/01-simple-pile's bar, and struck through a lapped bar's (#1837's gate).
        [InlineData(1200.0, 9000.0, 1500.0)]
        [InlineData(800.0, 30000.0, null)]
        [InlineData(1000.0, 24900.0, 2500.0)]
        public void Sheet2_TheFirstRunsWords_StandClearOfTheCentringMark(double diameter, double cage, double? cap)
        {
            Viewport bars = RebarXSheet2.Of(SheetSize.A1, OneRun(diameter, cage, cap), Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange).Find(RebarXSheet2.MainBarsSlot);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            double end = SheetFrame.DefaultMarginMm + SheetFrame.CentringMarkReachMm, middle = SheetSize.A1.Height / 2;
            List<Label> words = bars.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Where(l => l.Text.Contains("L = ")).ToList();
            Assert.NotEmpty(words);
            Assert.All(words, l =>
            {
                Bounds box = OnPaper(bars, l, font);
                Assert.True(box.MinX > end + 0.5 || box.MinY > middle + 0.5 || box.MaxY < middle - 0.5, l.Text + " " + box + " on the mark");
            });
        }

        [Fact]
        public void Sheet2_ABarsWords_StandBetweenItsLaps_WhereItsLengthHoldsThem()
        {
            // docs/rebarx/cases/16-bundled-bars: 26.6 m of H32 in three bars. The third, 5.4 m, laps the second 1.4 m, which stands
            // 3.5 mm left of it, where its words were: its middle put them across the second's end (#1261).
            PileTypeSchedule type = Type(1000, 24900, new[] { new LongitudinalZoneRow(0, "P1", 0, 24900, 13, 32) }, new[] { new SpiralZoneRow(0, "P1", 0, 24900, 12, 150) }, 2500);
            Viewport bars = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange).Find(RebarXSheet2.MainBarsSlot);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            List<Bounds> lines = bars.Scene.Layers.Single(l => l.Id == "main-bars").Primitives.Select(p => OnPaper(bars, new[] { p })).ToList();
            Assert.Equal(3, lines.Count);
            foreach (Label words in bars.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Where(l => l.Text.Contains("L = ")))
            {
                Bounds box = OnPaper(bars, words, font);
                Assert.All(lines, line => Assert.False(line.MinX < box.MaxX && line.MaxX > box.MinX && line.MinY < box.MaxY && line.MaxY > box.MinY, words.Text + " " + box + " over " + line));
            }
        }

        [Theory]
        // #1707's gate: at 1:20 the sections of a pile this wide leave no room for the heading beside them. Its sheet printed before
        // the heading took any, and still does, without it; a narrower one has both.
        [InlineData(3500.0, true)]
        [InlineData(3600.0, true)]
        public void Sheet2_OneRun_WithNoRoomForItsHeading_IsDrawnWithoutIt(double diameter, bool heading)
        {
            Viewport bars = RebarXSheet2.Of(SheetSize.A1, OneRun(diameter, 9000, 1500), Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange).Find(RebarXSheet2.MainBarsSlot);
            Assert.Equal(heading ? 2 : 0, bars.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Count(l => l.Alignment == LabelAlignment.BottomLeft));
            Near(heading ? 26 + 23 + 3 : 26 + 1.2 + 3, bars.Paper.MaxX);
            Assert.NotEmpty(MainBars(bars));
        }

        [Theory]
        // #1707: the room its heading takes moves a one-run type's elevation and sections, and takes no sheet and no scale from it:
        // the piles that the elevation sheet drew at 1:10 before it, up to 1800 mm (#1340), still are.
        [InlineData(900.0)]
        [InlineData(1200.0)]
        [InlineData(1500.0)]
        [InlineData(1800.0)]
        public void Sheet2_OneRunsHeading_KeepsTheSectionsScale(double diameter)
        {
            foreach (double cage in new[] { 9000.0, 18000.0 })
            {
                PileTypeSchedule type = OneRun(diameter, cage, 1500);
                PlatformSheet sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange);
                Assert.Null(RebarXSheet2.DetailsLeftOut(SheetSize.A1, type));
                Assert.All(sheet.Viewports.Where(v => v.Id.StartsWith("section-", StringComparison.Ordinal)),
                           v => Near(RebarXSheet2.SectionRatio, v.Transform.Ratio));
            }
        }

        [Fact]
        public void Sheet2_ATypeThatCannotFit_IsRefused_NamingTheBox()
        {
            // P1's three cuts on a 3100 mm pile: even at 1:25 (#1670), units 154.25 mm tall need 114.25 + 3 x 156.25 = 583 mm
            // down the middle column, which has 574.
            PileTypeSchedule wide = Type(3100, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150) });
            var e = Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Of(SheetSize.A1, wide, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange));
            Assert.Contains("\"" + RebarXSheet2.HeadDetailSlot + "\"", e.Message);
            Assert.Contains("583 mm", e.Message);
            Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Slots(SheetSize.A1, wide));

            // A drawing that passes its box is refused, never clipped: P1's section in a box 100 mm wide.
            PileTypeSchedule p1 = P1();
            Scene scene = SectionScene.Draw(p1, PileSections.CutsOf(p1)[0], "v1");
            var small = new Bounds(300, 100, 400, 250);
            var drawn = new Viewport("section-A", scene, PaperTransform.AtRatio(small, 10, 1, new Point2(-0.02, 0)));
            var past = Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Holding(drawn));
            Assert.Contains("\"section-A\"", past.Message);
        }

        // An 18 m cage under a 1500 mm cap that the pile's head enters 75 mm: step 10's ROOM_CAP draws the cage
        // 524 / (1 + 1425 / 18000) = 485.56 mm tall (docs/rebarx/pages/2026-12-18-drawing-sheet-by-sheet/build.py:93), and the
        // cap at the same scale down: 1500 x 485.56 / 18000 = 40.46 mm thick.
        private const double CageUnderCap = 524 / (1 + 1425.0 / 18000), CapDrawn = 1500 * CageUnderCap / 18000;

        // A type with one longitudinal run, one stretch of spiral and so one cut, under a cap of the thickness given, or none:
        // the middle column then holds piles up to 1800 mm (#1340).
        private static PileTypeSchedule OneRun(double diameter, double cage, double? cap)
            => Type(diameter, cage, new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 20, 25) },
                    new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, 150) }, cap);

        [Theory]
        // #1329's answer «1. ≤ cap thickness» (-7909608315): 1:20 across, unless the pile would be drawn wider than its cap is
        // drawn thick; then max(20, D / 40.46). D600 is 30 mm wide at 1:20 and stays; D1200, D1500 and D1800 go to 1:29.66,
        // 1:37.07 and 1:44.48. The owner's page printed 1:44.49 for D1800: it divided by the thickness rounded, 40.46 mm.
        [InlineData(600.0, 20.0)]
        [InlineData(1200.0, 29.66)]
        [InlineData(1500.0, 37.07)]
        [InlineData(1800.0, 44.48)]
        public void Sheet2_ElevationRatio_DrawsThePileNoWiderThanItsCapIsDrawnThick(double diameter, double page)
        {
            PileTypeSchedule type = OneRun(diameter, 18000, 1500);
            double ratio = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type);
            Assert.Equal(page, ratio, 2);
            Near(Math.Max(20, diameter / CapDrawn), ratio);

            // The cage keeps its height on the sheet at any scale across, so the exaggeration grows with the ratio: past 1:20,
            // to the pile's diameter over the cap's thickness.
            Near(CageUnderCap * ratio / 18000, RebarXSheet2.ElevationExaggeration(SheetSize.A1, type));
            if (ratio > 20) Near(diameter / 1500, RebarXSheet2.ElevationExaggeration(SheetSize.A1, type));

            // A type without a cap is at 1:20 (#1329: an uncapped type is unchanged), up to 88 mm wide: a wider one leaves its
            // callouts too little room at the sheet's text height (#1261).
            Near(Math.Max(20, diameter / 88), RebarXSheet2.ElevationRatioOf(SheetSize.A1, OneRun(diameter, 18000, null)));
            Near(2700 / 88.0, RebarXSheet2.ElevationRatioOf(SheetSize.A1, OneRun(2700, 18000, null)));
        }

        [Theory]
        // The right break retains its original reach. The left clears the longest level and its zigzag.
        [InlineData(800.0, 40.0)]
        [InlineData(1500.0, 40.46)]
        [InlineData(1800.0, 40.46)]
        public void Sheet2_ACappedPile_IsDrawnAtItsRatio_AndItsCapFitsTheBox(double diameter, double pile)
        {
            PileTypeSchedule type = OneRun(diameter, 18000, 1500);
            PlatformSheet sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange);
            double ratio = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type);
            Viewport elevation = sheet.Find(RebarXSheet2.ElevationId);
            Near(ratio, elevation.Transform.Ratio);

            Bounds concrete = OnPaper(elevation, elevation.Scene.Layers.Single(l => l.Id == "concrete").Primitives);
            Assert.Equal(pile, concrete.Width, 2);
            Level(diameter / ratio, concrete.Width);
            IReadOnlyList<Primitive> capLayer = elevation.Scene.Layers.Single(l => l.Id == "cap").Primitives;
            Bounds drawn = OnPaper(elevation, capLayer);
            var font = new TrueTypeFont(File.ReadAllBytes(SheetFontFile.Path));
            double axis = elevation.Transform.ToPaper(new Point2(0, 0)).X;
            double words = elevation.Scene.Layers.Single(l => l.Id == "annotation").Primitives.OfType<Label>()
                .Where(l => l.Text.StartsWith("CAP TOP ") || l.Text.StartsWith("SOFFIT ") || l.Text == "PILE EMBEDMENT")
                .Max(l => SheetFont.PrintedMm(l.Text));
            double right = concrete.Width / 2 + 4 * concrete.Width / 110 + 8.8 + words;
            Level(right, drawn.MaxX - axis);
            Level(right, axis - drawn.MinX);
            Assert.True(elevation.Paper.Contains(drawn), drawn + " in " + elevation.Paper);

            // The cap is drawn its 1500 mm thick at the cage's scale down, 40.46 mm, no thinner than the pile is wide; the cage
            // keeps its 485.56 mm.
            Level(CapDrawn, OnPaper(elevation, capLayer.Take(1)).Height);
            Assert.True(concrete.Width <= CapDrawn + 1e-6, concrete.Width + " wide under a cap drawn " + CapDrawn + " thick");
            Point2 cutOff = elevation.Transform.ToPaper(new Point2(0, 0));
            Level(CageUnderCap, cutOff.Y - elevation.Transform.ToPaper(new Point2(0, -18)).Y);

            // The main bars are drawn at the elevation's scale: on paper they stand where s2 puts them, the run's line at 26 mm
            // (s2:567) and its lapped bar 3.5 mm left of it (s2:663), and each piece level with its bar in the elevation.
            Viewport bars = sheet.Find(RebarXSheet2.MainBarsSlot);
            Near(ratio, bars.Transform.Ratio);
            Near(elevation.Scene.VerticalExaggeration, bars.Scene.VerticalExaggeration);
            Polyline[] pieces = MainBars(bars);
            Assert.Equal(new[] { "P1-01", "P1-02" }, pieces.Select(p => p.Entity.Key).OrderBy(m => m, StringComparer.Ordinal));
            Level(26, bars.Transform.ToPaper(Line(pieces, "P1-01").Points[0]).X);
            Level(22.5, bars.Transform.ToPaper(Line(pieces, "P1-02").Points[0]).X);
            foreach (Polyline piece in pieces)
            {
                Point2 top = bars.Transform.ToPaper(piece.Points[0]), foot = bars.Transform.ToPaper(piece.Points[1]);
                Polyline[] drawnBars = elevation.Scene.Layers.Where(l => l.Id.StartsWith("bar.", StringComparison.Ordinal)).SelectMany(l => l.Primitives).OfType<Polyline>().Where(p => p.Entity == piece.Entity).ToArray();
                Assert.NotEmpty(drawnBars);
                foreach (Polyline line in drawnBars)
                {
                    Level(top.Y, elevation.Transform.ToPaper(line.Points[0]).Y);
                    Level(foot.Y, elevation.Transform.ToPaper(line.Points[1]).Y);
                }
            }
        }

        [Fact]
        public void Sheet2_ACapWiderThanTheBox_StopsAtItsEdges_BetweenBreakLines()
        {
            // #1329's break-line answer (-7909260086): a 1500 mm pile on a 6 m cage under a 1500 mm cap. The cage is drawn
            // 524 / (1 + 1425 / 6000) = 423.43 mm tall and the cap 105.86 mm thick, so the pile stays at 1:20, 75 mm wide, and
            // its cap would be drawn 3.0727 x 75 = 230.45 mm wide, past the elevation's box. The main bars' heading takes what the
            // box's left side can spare (#1261): the pile's axis stands 94.273 mm from it, the pile's half, 18 pixels and the 44 mm
            // of the cap's words with half a millimetre, and 108.225 mm from its right side. So the cap stops 94.273 mm out on
            // each side, its left break's zigzag on the box's left side.
            PileTypeSchedule type = OneRun(1500, 6000, 1500);
            Near(RebarXSheet2.ElevationRatio, RebarXSheet2.ElevationRatioOf(SheetSize.A1, type));
            Viewport elevation = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange).Find(RebarXSheet2.ElevationId);
            Near(20, elevation.Transform.Ratio);

            Point2 axis = elevation.Transform.ToPaper(new Point2(0, 0));
            double reach = 37.5 + 4 * 75 / 110.0 + 8.8 + SheetFont.PrintedMm("PILE EMBEDMENT") + 0.5;
            Level(reach, axis.X - elevation.Paper.MinX);
            Level(108.225, elevation.Paper.MaxX - axis.X);
            Level(75, OnPaper(elevation, elevation.Scene.Layers.Single(l => l.Id == "concrete").Primitives).Width);

            IReadOnlyList<Primitive> capLayer = elevation.Scene.Layers.Single(l => l.Id == "cap").Primitives;
            Bounds cap = OnPaper(elevation, capLayer);
            reach -= 0.5;
            Level(2 * reach, cap.Width);
            Level(elevation.Paper.MinX + 0.5, cap.MinX);
            Level(axis.X + reach, cap.MaxX);
            // The slab stops 4 of the elevation's pixels (1500 / 110 mm at 1:20) inside each, where its break line stands.
            double pixel = 1500 / 110.0 / 20;
            Bounds slab = OnPaper(elevation, capLayer.Take(1));
            Level(elevation.Paper.MinX + 0.5 + 4 * pixel, slab.MinX);
            Level(axis.X + reach - 4 * pixel, slab.MaxX);
            foreach (Primitive line in capLayer.Skip(3))
            {
                Bounds breakLine = OnPaper(elevation, new[] { line });
                Level(8 * pixel, breakLine.Width);
                Assert.True(Math.Abs(breakLine.Centre.X - slab.MinX) < 1e-6 || Math.Abs(breakLine.Centre.X - slab.MaxX) < 1e-6,
                            "a break line about each end of the slab");
            }
        }

        [Fact]
        public void Sheet2_AnExaggerationNoSceneTakes_IsRefused_NamingTheTypesScaleAcross()
        {
            // A cap a thousandth of a millimetre thick: the pile would be drawn no wider than that, so the cage is drawn 1.2
            // million times as tall as true, which no scene takes (Scene.TakesExaggeration). Of refuses the type before it draws
            // anything, naming the scale across the type's own ratio gives.
            PileTypeSchedule type = OneRun(1200, 18000, 0.001);
            Assert.False(Scene.TakesExaggeration(RebarXSheet2.ElevationExaggeration(SheetSize.A1, type)));
            var e = Assert.Throws<ArgumentException>(() => RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange));
            Assert.Contains("at 1:" + RebarXSheet2.ElevationRatioOf(SheetSize.A1, type).ToString("0.##", CultureInfo.InvariantCulture) + " across", e.Message);
            Assert.DoesNotContain("1:20 across", e.Message);
        }

        [Fact]
        public void Sheet2_Of_RefusesOverlappingBoxes_NamingBoth()
        {
            // The corners now let a 4500 mm pile fit. A slightly larger pile still passes the blocks.
            PileTypeSchedule type = Type(4900, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 100) });
            var e = Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange));
            Assert.Contains("\"details-A\"", e.Message);
            Assert.Contains("\"blocks\"", e.Message);
            Assert.Contains("overlap", e.Message);
        }

        [Fact]
        public void Sheet2_Blocks_HoldTheirContent()
        {
            PlatformSheet sheet = Sheet2();
            Scene paper = sheet.Viewports[0].Scene;
            string[] Texts(IEnumerable<Primitive> primitives) => primitives.OfType<Label>().Select(l => l.Text).ToArray();
            IReadOnlyList<Primitive> Content(string id) => paper.Layers.Single(l => l.Id == "block." + id).Primitives;

            Bounds project = Frame(paper, "PROJECT"), notes = Frame(paper, "NOTES");
            Near(SheetBlockContent.ProjectHeightMm(), project.Height);
            Near(SheetBlockContent.NotesHeightMm(Notes.Count), notes.Height);

            IReadOnlyList<Primitive> expectedProject = SheetBlockContent.Project(project, "[Project]", null, null);
            Assert.Equal(expectedProject.Count, Content("project").Count);
            Assert.Equal(Texts(expectedProject), Texts(Content("project")));
            Assert.Contains("[Project]", Texts(Content("project")));

            Assert.DoesNotContain("revisions", Blocks(paper));
            Assert.DoesNotContain("references", Blocks(paper));

            // The title block: its subtitle (blk:224) and its scale (blk:228).
            string[] title = Texts(Content("title"));
            Assert.Contains("24 PILES \u00B7 DIAMETER 1200 \u00B7 ELEVATION AND SECTIONS", title);
            Assert.Contains("AS SHOWN", title);
        }

        [Fact]
        public void Sheet2_TitleBlock_IsDatedByTheNewestRevision()
        {
            // #755, ruling A: the DATE cell gives the newest revision's date, the table's last row's, here the seventh of seven,
            // past the five the revisions block shows. Without a revision the cell is blank: the title block has two labels
            // fewer. A newest row with no date leaves it blank too: an older row's date is not the current revision's.
            Revision[] revisions = Enumerable.Range(0, 7).Select(i => new Revision(i, i.ToString(CultureInfo.InvariantCulture),
                "2026-12-" + (14 + i).ToString(CultureInfo.InvariantCulture), "ISSUE " + i, "", "", "")).ToArray();
            string[] TitleTexts(IReadOnlyList<Revision> list) => BlockTexts(Paper(Array.Empty<Party>(), list, Array.Empty<Reference>()), "title");

            string[] dated = TitleTexts(revisions), blank = TitleTexts(Array.Empty<Revision>());
            Assert.Equal(new[] { "PRJ-RX-01-6", "6", "2026-12-20" }, dated.Except(blank));
            Assert.Equal(blank.Length + 2, dated.Length);
            var undated = blank.ToList();
            undated.Insert(undated.IndexOf("DATE"), "7");
            undated[undated.IndexOf("PRJ-RX-01")] = "PRJ-RX-01-7";      // the number ends with the mark in the REV. cell (#2923)
            Assert.Equal(undated, TitleTexts(revisions.Concat(new[] { new Revision(7, "7", "", "ISSUE 7", "", "", "") }).ToArray()));
        }

        // ---- the parties, the revisions and the references, from their tables (#1360) ---------------------------------

        // The six party blocks: their id in SheetBlocks.OwnerOrder, their label and their role.
        private static readonly (string Id, string Label, PartyRole Role)[] PartyBlocks =
        {
            ("contractor", "CONTRACTOR", PartyRole.Contractor),
            ("contractor-designer", "CONTRACTOR'S DESIGNER", PartyRole.ContractorDesigner),
            ("owner-consultant", "OWNER'S CONSULTANT", PartyRole.OwnerConsultant),
            ("owner-designer", "OWNER'S DESIGNER", PartyRole.OwnerDesigner),
            ("pmo", "PROJECT MANAGEMENT (PMO)", PartyRole.Pmo),
            ("owner", "OWNER", PartyRole.Owner),
        };

        // P1's elevation sheet with the parties, the revisions and the references given: its paper scene.
        private static Scene Paper(IReadOnlyList<Party> parties, IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references)
            => RebarXSheet2.Of(SheetSize.A1, P1(), Title, Notes, parties, revisions, references, null, 3, "v1", new List<string>().AddRange).Viewports[0].Scene;

        // A block's texts: the labels of its layer, which the sheet adds only when the block has content.
        private static string[] BlockTexts(Scene paper, string id)
            => paper.Layers.Single(l => l.Id == "block." + id).Primitives.OfType<Label>().Select(l => l.Text).ToArray();

        // A block's frame box, found by its label as Sheet2_Blocks_HoldTheirContent finds one.
        internal static Bounds Frame(Scene paper, string label)
        {
            Layer frames = paper.Layers.Single(l => l.Id == "sheet.blocks");
            var boxes = JoinedColumnTests.Frames(paper, SheetSize.A1);
            return boxes.Single(b => b.Contains(frames.Primitives.OfType<Label>().Single(l => l.Text == label).Anchor));
        }

        // A layer's labels' anchors, by text: each text is the layer's once.
        private static Point2 Anchor(Layer layer, string text) => Assert.Single(layer.Primitives.OfType<Label>(), l => l.Text == text).Anchor;

        [Fact]
        public void Sheet2_EachPartyBlock_PrintsItsRolesParty()
        {
            // One party per role, each of its texts its role's own, given in no role's order: a block prints its own role's
            // party, wherever it comes in the list, and no other's.
            PartyRole[] order = { PartyRole.Owner, PartyRole.Pmo, PartyRole.OwnerDesigner, PartyRole.OwnerConsultant, PartyRole.ContractorDesigner, PartyRole.Contractor };
            IReadOnlyList<Party> parties = order.Select(role => new Party(0, role, "Name " + role, "\u0639\u0631\u0628\u064A " + (int)role, "Address " + role)).ToArray();
            Scene paper = Paper(parties, Array.Empty<Revision>(), Array.Empty<Reference>());

            foreach (var (id, _, role) in PartyBlocks)
                Assert.Equal(new[] { "Name " + role, "\u0639\u0631\u0628\u064A " + (int)role, "Address " + role }, BlockTexts(paper, id));
        }

        [Fact]
        public void Sheet2_APartyBlockWithNoParty_IsEmpty()
        {
            // Only a contractor: its block prints it, and a role with no party has no layer at all.
            IReadOnlyList<Party> parties = new[] { new Party(0, PartyRole.Contractor, "Acme Builders", "", "Jeddah") };
            Scene paper = Paper(parties, Array.Empty<Revision>(), Array.Empty<Reference>());
            Scene bare = Sheet2().Viewports[0].Scene;

            Assert.Equal(new[] { "Acme Builders", "Jeddah" }, BlockTexts(paper, "contractor"));
            foreach (string other in PartyBlocks.Select(b => b.Id).Where(id => id != "contractor"))
                Assert.DoesNotContain(paper.Layers, l => l.Id == "block." + other);

            Near(SheetBlockContent.PartyHeightMm(), Frame(paper, "CONTRACTOR").Height);
            foreach (var (id, label, _) in PartyBlocks)
            {
                Assert.DoesNotContain(bare.Layers.Single(l => l.Id == "sheet.blocks").Primitives.OfType<Label>(), l => l.Text == label);
                if (id != "contractor")
                    Assert.DoesNotContain(paper.Layers.Single(l => l.Id == "sheet.blocks").Primitives.OfType<Label>(), l => l.Text == label);
            }
        }

        [Fact]
        public void Sheet2_APartysBlankArabicNameAndAddress_PrintOnlyItsName()
        {
            IReadOnlyList<Party> parties = new[] { new Party(0, PartyRole.Pmo, "The PMO", "", "") };
            Scene paper = Paper(parties, Array.Empty<Revision>(), Array.Empty<Reference>());

            Assert.Equal(new[] { "The PMO" }, BlockTexts(paper, "pmo"));
        }

        [Fact]
        public void Sheet2_TwoPartiesOfOneRole_TheFirstPrints()
        {
            // PileInput never gives two parties of one role, as Role is the table's key; the rule is for a caller that does:
            // the first in the list's order prints.
            IReadOnlyList<Party> parties = new[] { new Party(0, PartyRole.Owner, "First", "", ""), new Party(1, PartyRole.Owner, "Second", "", "") };
            Scene paper = Paper(parties, Array.Empty<Revision>(), Array.Empty<Reference>());

            string[] texts = BlockTexts(paper, "owner");
            Assert.Contains("First", texts);
            Assert.DoesNotContain("Second", texts);
        }

        [Fact]
        public void Sheet2_Revisions_PrintOldestToNewest()
        {
            IReadOnlyList<Revision> revisions = new[]
            {
                new Revision(0, "0", "2026-01-01", "FOR APPROVAL", "AB", "CD", "EF"),
                new Revision(1, "1", "2026-02-01", "REVISED", "AB", "CD", "EF"),
                new Revision(2, "2", "2026-03-01", "FOR CONSTRUCTION", "AB", "CD", "EF"),
            };
            Layer block = Paper(Array.Empty<Party>(), revisions, Array.Empty<Reference>()).Layers.Single(l => l.Id == "block.revisions");

            foreach (string text in new[] { "0", "1", "2", "2026-01-01", "2026-02-01", "2026-03-01", "FOR APPROVAL", "REVISED", "FOR CONSTRUCTION", "AB", "CD", "EF" })
                Assert.Contains(block.Primitives.OfType<Label>(), l => l.Text == text);

            // The table grows upward (SheetBlockContent.Revisions): the newest revision is the highest, each older one below it.
            Assert.True(Anchor(block, "2").Y > Anchor(block, "1").Y);
            Assert.True(Anchor(block, "1").Y > Anchor(block, "0").Y);
        }

        [Fact]
        public void Sheet2_SixRevisions_ShowTheLastFive()
        {
            // Six revisions, 0 to 5, in a block of five rows: the last five print, 1 to 5, and 0 is left out.
            IReadOnlyList<Revision> revisions = Enumerable.Range(0, 6).Select(i => new Revision(i, "" + i, "2026-01-0" + (i + 1), "D" + i, "AB", "CD", "EF")).ToArray();
            Scene paper = Paper(Array.Empty<Party>(), revisions, Array.Empty<Reference>());

            string[] texts = BlockTexts(paper, "revisions");
            Assert.All(Enumerable.Range(1, 5), i => Assert.Contains("D" + i, texts));
            Assert.DoesNotContain("D0", texts);
            Near(SheetBlockContent.RevisionsHeightMm(5, 5), Frame(paper, "REVISIONS").Height);
        }

        [Fact]
        public void Sheet2_References_PrintInTheirOrder()
        {
            IReadOnlyList<Reference> references = new[] { new Reference(0, "GENERAL ARRANGEMENT", "GA-001"), new Reference(1, "PILE LAYOUT", "PL-002") };
            Scene paper = Paper(Array.Empty<Party>(), Array.Empty<Revision>(), references);
            Layer block = paper.Layers.Single(l => l.Id == "block.references");

            string[] texts = block.Primitives.OfType<Label>().Select(l => l.Text).ToArray();
            foreach (string text in new[] { "GENERAL ARRANGEMENT", "GA-001", "PILE LAYOUT", "PL-002" }) Assert.Contains(text, texts);

            // The header on top, then a row for each document in the list's order: the first is the higher.
            Assert.True(Anchor(block, "GA-001").Y > Anchor(block, "PL-002").Y);

            Near(SheetBlockContent.ReferencesHeightMm(2), Frame(paper, "REFERENCE DRAWINGS AND DOCUMENTS").Height);
        }

        [Fact]
        public void Sheet2_RawOverflowKeepsTheDrawing()
        {
            var references = Enumerable.Range(0, 200).Select(i => new Reference(i, "GENERAL ARRANGEMENT", "GA-" + i)).ToArray();
            var type = P1();
            var missing = new List<string>();
            Assert.Throws<ArgumentNullException>(() => RebarXSheet2.Of(SheetSize.A1, type, Title, Notes,
                Array.Empty<Party>(), Array.Empty<Revision>(), references, null, 3, "v1", leftOut: null));
            var sheet = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, Array.Empty<Party>(), Array.Empty<Revision>(),
                references, null, 3, "v1", leftOut: missing.AddRange);
            Assert.Equal(new[] { "REFERENCE DRAWINGS AND DOCUMENTS" }, missing);
            Assert.DoesNotContain("references", Blocks(sheet.Viewports[0].Scene));
            Assert.Contains("title", Blocks(sheet.Viewports[0].Scene));
        }

        [Fact]
        public void Sheet2_NullLists_AreRefused()
        {
            PileTypeSchedule type = P1();
            IReadOnlyList<Party> parties = new[] { new Party(0, PartyRole.Owner, "The owner", "", "") };
            IReadOnlyList<Revision> revisions = new[] { new Revision(0, "0", "2026-01-01", "FOR APPROVAL", "AB", "CD", "EF") };
            IReadOnlyList<Reference> references = new[] { new Reference(0, "GENERAL ARRANGEMENT", "GA-001") };

            // A null list is refused by its name, with the other null checks.
            Assert.Equal("parties", Assert.Throws<ArgumentNullException>(() => RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, null, revisions, references, null, 3, "v1", new List<string>().AddRange)).ParamName);
            Assert.Equal("revisions", Assert.Throws<ArgumentNullException>(() => RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, parties, null, references, null, 3, "v1", new List<string>().AddRange)).ParamName);
            Assert.Equal("references", Assert.Throws<ArgumentNullException>(() => RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, parties, revisions, null, null, 3, "v1", new List<string>().AddRange)).ParamName);

            // Before anything is composed: a type whose sheet cannot be laid out (Sheet2_ATypeThatCannotFit_IsRefused_NamingTheBox)
            // is refused for its null list first.
            PileTypeSchedule wide = Type(1500, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) },
                                         new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150) });
            Assert.Equal("references", Assert.Throws<ArgumentNullException>(() => RebarXSheet2.Of(SheetSize.A1, wide, Title, Notes, parties, revisions, null, null, 3, "v1", new List<string>().AddRange)).ParamName);

            // A list that holds a null item is refused by its name too.
            Assert.Equal("parties", Assert.Throws<ArgumentException>(() => RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, new Party[] { null }, revisions, references, null, 3, "v1", new List<string>().AddRange)).ParamName);
            Assert.Equal("revisions", Assert.Throws<ArgumentException>(() => RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, parties, new Revision[] { null }, references, null, 3, "v1", new List<string>().AddRange)).ParamName);
            Assert.Equal("references", Assert.Throws<ArgumentException>(() => RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, parties, revisions, new Reference[] { null }, null, 3, "v1", new List<string>().AddRange)).ParamName);
        }

        [Fact]
        public void Sheet2_TheFiveArgumentOf_IsTheNewOneWithNoRows()
        {
            // The five-argument Of is the new one with no parties, revisions or references: the same block layers, each with
            // the same texts in the same order.
            Scene five = Sheet2().Viewports[0].Scene;
            Scene eight = Paper(Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>());

            string[] ids = Blocks(five);
            Assert.NotEmpty(ids);
            Assert.Equal(ids, Blocks(eight));
            foreach (string id in ids) Assert.Equal(BlockTexts(five, id), BlockTexts(eight, id));
        }

        // The ids of the blocks that have a layer, in the scene's order.
        private static string[] Blocks(Scene paper)
            => paper.Layers.Select(l => l.Id).Where(id => id.StartsWith("block.", StringComparison.Ordinal)).Select(id => id.Substring("block.".Length)).ToArray();

        // ---- the key plan, from the schedule's key plan piles (#1385) ---------------------------------------------------

        private const string KeyPlanLabel = "KEY PLAN (NTS)";

        // A type's elevation sheet with the key plan given, and no parties, revisions or references: its paper scene.
        private static Scene KeyPlanPaper(PileTypeSchedule type, IReadOnlyList<KeyPlanPile> keyPlan)
            => RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), keyPlan, 3, "v1", new List<string>().AddRange).Viewports[0].Scene;

        // The elevation sheet of the schedule's type of that mark, with the key plan the schedule gives it.
        private static Scene KeyPlanPaper(PileSchedule schedule, string mark = "P1")
        {
            PileTypeSchedule type = schedule.Types.Single(t => t.Mark == mark);
            return KeyPlanPaper(type, schedule.KeyPlan(type));
        }

        private static Layer KeyPlanLayer(Scene paper) => paper.Layers.Single(l => l.Id == "block.keyplan");

        // The room the plan's piles are fitted in (#1385): from 25 mm right of the box's left side to 45 mm left of its right
        // side, and from 14 mm below its top to 16 mm above its foot.
        private static Bounds Room(Bounds box)
            => new Bounds(box.MinX + 25, box.MaxY - 14 - (box.Height - 30), box.MinX + 25 + (box.Width - 70), box.MaxY - 14);

        // A key plan's markers, in the order drawn.
        private static Marker[] Markers(Scene paper) => KeyPlanLayer(paper).Primitives.OfType<Marker>().ToArray();

        [Fact]
        public void Sheet2_KeyPlan_DrawsEachPileWithItsMark()
        {
            // P1's 24 piles, all its own (the default, KeyPlanPiles.Type): a dot 3.2 mm across for each, in the table's order,
            // and its mark centred 2.6 mm above it, 1.8 mm high.
            Layer layer = KeyPlanLayer(KeyPlanPaper(Schedule()));

            Marker[] markers = layer.Primitives.OfType<Marker>().ToArray();
            Assert.Equal(24, markers.Length);
            Assert.All(markers, m =>
            {
                Assert.Equal(MarkerKind.Dot, m.Kind);
                Near(3.2, m.Size);
                Assert.Equal(SizeUnit.Paper, m.Unit);
                Assert.Equal(SheetRoles.Text, m.Role);
            });
            for (int i = 0; i < markers.Length; i++)
            {
                Label mark = Assert.Single(layer.Primitives.OfType<Label>(), l => l.Text == "P" + (i + 1));
                Near(markers[i].Point.X, mark.Anchor.X);
                Near(markers[i].Point.Y + 2.6, mark.Anchor.Y);
                Near(1.8, mark.Size);
                Assert.Equal(LabelAlignment.BottomCentre, mark.Alignment);
            }
            // No two piles of the grid share a place.
            Assert.Equal(24, markers.Select(m => m.Point).Distinct().Count());
        }

        /// <summary>The column reserves the exact minimum, capped at four rows.</summary>
        [Theory]
        [InlineData(1, 34)]
        [InlineData(2, 37)]
        [InlineData(4, 51)]
        [InlineData(5, 51)]
        public void KeyPlanRoom(int rows, double height)
        {
            var schedule = Schedule(Enumerable.Range(0, rows).Select(i =>
                new PileRow(i, "P" + i, "P1", 1000, 2000 + i, -2.5, -20.5)).ToArray());
            var type = schedule.Types.Single();
            var plan = schedule.KeyPlan(type);
            RebarXSheet2.Column(SheetSize.A1, 100, Array.Empty<Revision>(), 0, plan, out double over);
            RebarXSheet2.Column(SheetSize.A1, 100, Array.Empty<Revision>(), 0, null, out double empty);
            Near(height, over - empty + SheetBlocks.LabelBandMm);
            if (rows > 4) return; // Taller plans use the same space as four rows.
            var box = new Bounds(0, 0, 150, height);
            var parts = RebarXSheet2.KeyPlan(box, type, plan);
            var page = SheetSize.A1.Paper;
            var paper = new PaperTransform(page, 1, 1, page.Centre);
            var font = SheetFont.Read(out _);
            var ink = parts.OfType<Label>().ToDictionary(l => l.Text,
                l => FontMeasure.OnPaper(l, paper, font, fromCapitals: true));
            var arrow = Assert.Single(parts.OfType<Symbol>());
            Assert.True(arrow.Anchor.Y - paper.PaperLength(arrow.Size, SizeUnit.Device) / 2 > ink.Single(p => p.Key.StartsWith("PILE TYPE")).Value.MaxY);
            foreach (var mark in plan.Select(p => ink[p.Pile.Row.Mark]))
                foreach (var dot in parts.OfType<Marker>())
                    Assert.True(mark.MaxY < dot.Point.Y - dot.Size / 2 || mark.MinY > dot.Point.Y + dot.Size / 2);
        }

        [Theory]
        [InlineData(1, 34, 5)]
        [InlineData(2, 37, 6)]
        [InlineData(3, 44, 7)]
        [InlineData(4, 51, 9)]
        public void Sheet2_KeyPlan_KeepsItsLeastRoom_HoweverLongTheLists(int rows, double least, int fewer)
        {
            // Check every list length up to the existing continuation threshold.
            PileSchedule schedule = Schedule(Grid().Take(6 * rows).ToArray());
            PileTypeSchedule type = schedule.Types.Single(t => t.Mark == "P1");
            int composed = 0;
            int withPlan = References(type, schedule.KeyPlan(type), paper =>
            {
                composed++;
                Assert.Equal(6 * rows, Markers(paper).Length);
                Assert.True(Frame(paper, KeyPlanLabel).Height >= least - 1e-9);
            });

            Assert.Equal(withPlan + 2, composed);

            // List pagination still reserves the former minimum band without piles.
            int without = References(type, new KeyPlanPile[0], paper => Assert.DoesNotContain(paper.Layers, l => l.Id == "block.keyplan"));
            Assert.Equal(fewer, without - withPlan);
        }

        // How many references the type's sheet takes, each sheet on the way checked.
        private static int References(PileTypeSchedule type, IReadOnlyList<KeyPlanPile> keyPlan, Action<Scene> check)
        {
            int entries = KeyPlanPaper(type, keyPlan).Layers.Single(l => l.Id == "block.legend").Primitives.OfType<Label>().Count() / 2;
            for (int count = 0; count < 200; count++)
            {
                Reference[] references = Enumerable.Range(0, count).Select(i => new Reference(i, "GENERAL ARRANGEMENT", "GA-" + i)).ToArray();
                var boxes = RebarXSheet2.Column(SheetSize.A1, Notes.Count, Array.Empty<Revision>(), count, keyPlan, out double over,
                    entries);
                var missing = new List<string>();
                var paper = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], references, keyPlan, 3, "v1", missing.AddRange).Viewports[0].Scene;
                var actual = Blocks(paper);
                Assert.Contains("title", actual);
                var filled = boxes.Where(b => b.Id == "title" || b.Id == "project" || b.Id == "legend" || b.Id == "notes"
                    || b.Id == "references" && count > 0 || b.Id == "keyplan" && keyPlan.Count > 0);
                var expected = new SheetColumn(filled.Reverse().ToArray()).Stack(RebarXSheet2.BlocksColumn(SheetSize.A1));
                Assert.Equal(expected.LeftOut, missing);
                Assert.Equal(keyPlan.Count > 0 && !expected.LeftOut.Contains(KeyPlanLabel), actual.Contains("keyplan"));
                check(paper);
                if (over <= 0) continue;

                // Pagination reserves even the empty boxes. Also cross the actual joined column's limit.
                Assert.Empty(missing);
                if (keyPlan.Count > 0)
                {
                    double spare = RebarXSheet2.BlocksColumn(SheetSize.A1).Height - filled.Sum(b => b.Height);
                    int firstDrop = Enumerable.Range(count + 1, 200 - count).First(n =>
                        SheetBlockContent.ReferencesHeightMm(n) - SheetBlockContent.ReferencesHeightMm(count) > spare + 1e-9);
                    var longer = Enumerable.Range(0, firstDrop).Select(i => new Reference(i, "GENERAL ARRANGEMENT", "GA-" + i)).ToArray();
                    var overflow = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], longer, keyPlan, 3, "v1", missing.AddRange);
                    Assert.Equal(new[] { KeyPlanLabel }, missing);
                    var kept = Blocks(overflow.Viewports[0].Scene);
                    Assert.DoesNotContain("keyplan", kept);
                    Assert.Contains("title", kept);
                }
                return count - 1;
            }
            throw new InvalidOperationException("200 references still fit.");
        }

        [Fact]
        public void Sheet2_KeyPlan_OtherTypesPilesAreOpen()
        {
            // The whole project's key plan: on P1's sheet, Q1, P2's pile, is a ring under its mark, and P1's 24 are dots; the
            // caption counts P1's own. On P2's sheet it is the other way round, and the caption counts Q1 alone.
            Layer layer = KeyPlanLayer(KeyPlanPaper(Schedule(otherType: true)));
            Marker[] markers = layer.Primitives.OfType<Marker>().ToArray();
            Assert.Equal(25, markers.Length);

            Marker ring = Assert.Single(markers, m => m.Kind == MarkerKind.Ring);
            Point2 q1 = Anchor(layer, "Q1");
            Near(q1.X, ring.Point.X);
            Near(q1.Y - 2.6, ring.Point.Y);
            Assert.Equal(24, markers.Count(m => m.Kind == MarkerKind.Dot));
            Assert.Equal("PILE TYPE P1: THIS DRAWING (24 PILES)", Assert.Single(layer.Primitives.OfType<Label>(), l => l.Text.StartsWith("PILE TYPE", StringComparison.Ordinal)).Text);

            Layer other = KeyPlanLayer(KeyPlanPaper(Schedule(otherType: true), "P2"));
            Marker[] theirs = other.Primitives.OfType<Marker>().ToArray();
            Marker dot = Assert.Single(theirs, m => m.Kind == MarkerKind.Dot);
            Near(Anchor(other, "Q1").Y - 2.6, dot.Point.Y);
            Near(Anchor(other, "Q1").X, dot.Point.X);
            Assert.Equal(24, theirs.Count(m => m.Kind == MarkerKind.Ring));
            Assert.Equal("PILE TYPE P2: THIS DRAWING (1 PILE)", Assert.Single(other.Primitives.OfType<Label>(), l => l.Text.StartsWith("PILE TYPE", StringComparison.Ordinal)).Text);
        }

        [Fact]
        public void Sheet2_KeyPlan_FitsItsRoomAndIsCentred()
        {
            // P1's grid, 18 m east to west and 10.8 m south to north, is wider than its room for its height: it fills the
            // room's width side to side and stands in the middle of its height.
            Scene paper = KeyPlanPaper(Schedule());
            Bounds room = Room(Frame(paper, KeyPlanLabel));
            Assert.True(room.Width / 18 < room.Height / 10.8);
            Point2[] points = Markers(paper).Select(m => m.Point).ToArray();
            Assert.All(points, p =>
            {
                Assert.InRange(p.X, room.MinX - 1e-6, room.MaxX + 1e-6);
                Assert.InRange(p.Y, room.MinY - 1e-6, room.MaxY + 1e-6);
            });
            Bounds plan = Bounds.Of(points);
            Level(room.MinX, plan.MinX);
            Level(room.MaxX, plan.MaxX);
            Level(room.Centre.Y, plan.Centre.Y);
            Assert.True(plan.Height < room.Height - 1);
            // One scale both ways: P1 to P2 is 3.6 m east and P1 to P7 3.6 m north, and both are drawn as long.
            Level(points[1].X - points[0].X, points[6].Y - points[0].Y);

            // The grid's west column alone, P1, P7, P13 and P19, is a line south to north: it fills the room's height and
            // stands on the middle of its width.
            Scene column = KeyPlanPaper(Schedule(Grid().Where((p, i) => i % 6 == 0).ToArray()));
            Bounds columnRoom = Room(Frame(column, KeyPlanLabel));
            Point2[] line = Markers(column).Select(m => m.Point).ToArray();
            Assert.Equal(4, line.Length);
            Assert.All(line, p => Level(columnRoom.Centre.X, p.X));
            Level(columnRoom.MinY, line.Min(p => p.Y));
            Level(columnRoom.MaxY, line.Max(p => p.Y));
        }

        [Fact]
        public void Sheet2_KeyPlan_NorthIsUp()
        {
            // The whole project's key plan, P1's grid and Q1 east of it: a pile further north is drawn higher, one further east
            // further right, and two on one line of the grid level. So Q1, the furthest east, is drawn the furthest right, and
            // P19 to P24, the grid's north row, the highest.
            PileSchedule schedule = Schedule(otherType: true);
            PileTypeSchedule type = schedule.Types.Single(t => t.Mark == "P1");
            IReadOnlyList<KeyPlanPile> plan = schedule.KeyPlan(type);
            Marker[] markers = Markers(KeyPlanPaper(type, plan));
            Assert.Equal(plan.Count, markers.Length);

            int Sign(double d) => Math.Abs(d) < 1e-9 ? 0 : Math.Sign(d);
            for (int a = 0; a < plan.Count; a++)
                for (int b = 0; b < plan.Count; b++)
                {
                    PileRow first = plan[a].Pile.Row, second = plan[b].Pile.Row;
                    Assert.Equal(Sign(first.X.Value - second.X.Value), Sign(markers[a].Point.X - markers[b].Point.X));
                    Assert.Equal(Sign(first.Y.Value - second.Y.Value), Sign(markers[a].Point.Y - markers[b].Point.Y));
                }

            int q1 = plan.Select((k, i) => (k, i)).Single(p => p.k.Pile.Row.Mark == "Q1").i;
            Assert.Equal(markers.Max(m => m.Point.X), markers[q1].Point.X);
            double top = markers.Max(m => m.Point.Y);
            Assert.Equal(new[] { "P19", "P20", "P21", "P22", "P23", "P24" },
                         plan.Where((k, i) => markers[i].Point.Y == top).Select(k => k.Pile.Row.Mark));
        }

        [Fact]
        public void Sheet2_KeyPlan_HasTheNorthArrowAndCaption()
        {
            Scene paper = KeyPlanPaper(Schedule());
            Bounds box = Frame(paper, KeyPlanLabel);
            Layer layer = KeyPlanLayer(paper);

            Symbol arrow = Assert.Single(layer.Primitives.OfType<Symbol>());
            Assert.Equal(SymbolKind.NorthArrow, arrow.Kind);
            Near(box.MaxX - 18, arrow.Anchor.X);
            Assert.Empty(layer.Primitives.OfType<Polygon>());
            Assert.DoesNotContain(layer.Primitives.OfType<Label>(), l => l.Text == "N");

            // The caption, centred 4 mm above the box's foot, 1.8 mm high: the type, and how many of its piles the plan shows.
            Label caption = Assert.Single(layer.Primitives.OfType<Label>(), l => l.Text.StartsWith("PILE TYPE", StringComparison.Ordinal));
            Assert.Equal("PILE TYPE P1: THIS DRAWING (24 PILES)", caption.Text);
            Near(box.Centre.X, caption.Anchor.X);
            Near(box.MinY + 4, caption.Anchor.Y);
            Near(1.8, caption.Size);
            Assert.Equal(LabelAlignment.BottomCentre, caption.Alignment);

            // Every text as the other blocks' texts are (SheetBlockContent): paper sized, level, in the text's role. Nothing
            // names an entity, and the block holds nothing more than the 24 dots, their marks, the north symbol and the caption.
            Assert.All(layer.Primitives.OfType<Label>(), l =>
            {
                Assert.Equal(SizeUnit.Paper, l.Unit);
                Assert.Equal(0, l.Angle);
                Assert.Equal(SheetRoles.Text, l.Role);
            });
            Assert.All(layer.Primitives, p => Assert.True(p.Entity.IsEmpty));
            Assert.Equal(24 + 24 + 2, layer.Primitives.Count);
        }

        [Fact]
        public void Sheet2_KeyPlan_OnePile_IsCentredAndSingular()
        {
            // A project of one pile: its plan has no extent either way, so the pile stands in the middle of the room, and the
            // caption counts one pile, as the title block does (#1413).
            Scene paper = KeyPlanPaper(Schedule(Grid().Take(1).ToArray()));
            Bounds room = Room(Frame(paper, KeyPlanLabel));
            Layer layer = KeyPlanLayer(paper);

            Marker pile = Assert.Single(layer.Primitives.OfType<Marker>());
            Assert.Equal(MarkerKind.Dot, pile.Kind);
            Level(room.Centre.X, pile.Point.X);
            Level(room.Centre.Y, pile.Point.Y);
            Assert.Contains(layer.Primitives.OfType<Label>(), l => l.Text == "PILE TYPE P1: THIS DRAWING (1 PILE)");
            Assert.Contains(BlockTexts(paper, "title"), t => t.StartsWith("1 PILE ", StringComparison.Ordinal));
        }

        [Fact]
        public void Sheet2_KeyPlan_ABlankMark_DrawsItsDotAlone()
        {
            // A pile with no mark is a Warning (P-02), so it stays on the key plan: P2's mark left blank, its dot is drawn and
            // no label for it, blank or other.
            PileRow[] piles = Grid();
            piles[1] = new PileRow(1, " ", "P1", 1000 + 3.6, 2000, -2.5, -20.5);
            Layer layer = KeyPlanLayer(KeyPlanPaper(Schedule(piles)));

            Assert.Equal(24, layer.Primitives.OfType<Marker>().Count());
            Label[] labels = layer.Primitives.OfType<Label>().ToArray();
            Assert.Equal(23 + 1, labels.Length);
            Assert.DoesNotContain(labels, l => string.IsNullOrWhiteSpace(l.Text) || l.Text == "P2");
        }

        [Fact]
        public void Sheet2_KeyPlan_CaptionCountsThePilesOnThePlan()
        {
            // The caption counts the type's piles the plan shows, as #1385 says (the #1408 gate's SHOULD-2). P24 has no
            // coordinates, so it is left off the plan: 23 dots and "(23 PILES)", while the title block still counts 24.
            PileRow[] piles = Grid();
            piles[23] = new PileRow(23, "P24", "P1", null, null, -2.5, -20.5);
            Scene paper = KeyPlanPaper(Schedule(piles));
            Layer layer = KeyPlanLayer(paper);

            Assert.Equal(23, layer.Primitives.OfType<Marker>().Count());
            Assert.Contains(layer.Primitives.OfType<Label>(), l => l.Text == "PILE TYPE P1: THIS DRAWING (23 PILES)");
            Assert.Contains(BlockTexts(paper, "title"), t => t.StartsWith("24 PILES", StringComparison.Ordinal));
        }

        [Fact]
        public void Sheet2_KeyPlan_CaptionHasNoCount_WithNoneOfTheTypesPiles()
        {
            // The owner, 2 January 2027 (#3103): P1's piles have no coordinates, so the plan shows P2's Q1 alone, as a ring,
            // and the caption names P1 without "(0 PILES)".
            PileRow[] piles = Grid().Select(p => new PileRow(p.Row, p.Mark, p.Type, null, null, -2.5, -20.5)).ToArray();
            Scene paper = KeyPlanPaper(Schedule(piles, otherType: true));
            Layer layer = KeyPlanLayer(paper);

            Assert.Equal(MarkerKind.Ring, Assert.Single(layer.Primitives.OfType<Marker>()).Kind);
            Assert.Equal("PILE TYPE P1: THIS DRAWING",
                Assert.Single(layer.Primitives.OfType<Label>(), l => l.Text.StartsWith("PILE TYPE", StringComparison.Ordinal)).Text);
            Assert.Contains(BlockTexts(paper, "title"), t => t.StartsWith("24 PILES", StringComparison.Ordinal));
        }

        [Fact]
        public void Sheet2_KeyPlan_NullOrEmpty_DrawsNothing()
        {
            PileSchedule schedule = Schedule();
            PileTypeSchedule type = schedule.Types.Single();
            var withPlan = Frame(KeyPlanPaper(type, schedule.KeyPlan(type)), KeyPlanLabel);
            foreach (IReadOnlyList<KeyPlanPile> none in new IReadOnlyList<KeyPlanPile>[] { null, Array.Empty<KeyPlanPile>() })
            {
                Scene paper = KeyPlanPaper(type, none);
                Assert.DoesNotContain(paper.Layers, l => l.Id == "block.keyplan");
                Assert.DoesNotContain(paper.Layers.Single(l => l.Id == "sheet.blocks").Primitives.OfType<Label>(), l => l.Text == KeyPlanLabel);
                Near(withPlan.MinY, JoinedColumnTests.Frames(paper, SheetSize.A1).Last().MaxY);
            }
        }

        [Fact]
        public void Sheet2_KeyPlan_NullItem_IsRefused()
        {
            // A key plan that holds a null item is refused by its name, as a list of the other blocks is
            // (Sheet2_NullLists_AreRefused), wherever the item stands.
            PileSchedule schedule = Schedule();
            PileTypeSchedule type = schedule.Types.Single();
            foreach (KeyPlanPile[] keyPlan in new[] { new KeyPlanPile[] { null }, schedule.KeyPlan(type).Concat(new KeyPlanPile[] { null }).ToArray() })
            {
                var e = Assert.Throws<ArgumentException>(() => RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, Array.Empty<Party>(), Array.Empty<Revision>(),
                                                                               Array.Empty<Reference>(), keyPlan, 3, "v1", new List<string>().AddRange));
                Assert.Equal("keyPlan", e.ParamName);
            }
        }

        [Fact]
        public void Sheet2_TheEightArgumentOf_IsTheNewOneWithNoKeyPlan()
        {
            // The eight-argument Of is the nine-argument one with no key plan: the same block layers, each with the same texts
            // in the same order, and none for the key plan.
            Scene eight = Paper(Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>());
            Scene nine = KeyPlanPaper(P1(), null);

            string[] ids = Blocks(eight);
            Assert.NotEmpty(ids);
            Assert.DoesNotContain("keyplan", ids);
            Assert.Equal(ids, Blocks(nine));
            foreach (string id in ids) Assert.Equal(BlockTexts(eight, id), BlockTexts(nine, id));
        }

        /// <summary>
        /// The white behind a dimension's figure on the sheet's page (#1344). P1's cover, in its sections, and the distance to its
        /// first ring, in the pile head's detail, are 75 mm: shorter on paper than their figure, so their lines run behind it.
        /// The figure is written last, over one white box, so none of them shows between the 7 and the 5, and no figure's box
        /// takes any of a dimension's own line.
        /// </summary>
        [Fact]
        public void Sheet2_AFiguresWhiteHidesWhatRunsBehindIt_AndLeavesEveryDimensionsLineWhole()
        {
            PlatformSheet sheet = Sheet2();
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            string content = SheetPdf.Content(sheet, font, FontSubset.Of(font, SheetPdf.TextOf(sheet))).Text;
            string At(Point2 p) => PdfContent.Number(p.X) + " " + PdfContent.Number(p.Y);

            var covers = new List<string>();
            foreach (Viewport viewport in sheet.Viewports)
            {
                foreach (Dimension dimension in viewport.Scene.Layers.SelectMany(layer => layer.Primitives).OfType<Dimension>().Where(d => d.Halo))
                {
                    // Its lines on paper as they are written, one stroke after another: the line itself is before the two ticks,
                    // and a leader after them where the figure is placed away.
                    IReadOnlyList<Primitive> parts = dimension.Parts(viewport.Transform.View);
                    var figure = Assert.IsType<Label>(parts[parts.Count - 1]);
                    Point2[][] lines = parts.Take(parts.Count - 1).Select(part => Assert.IsType<Polyline>(part).Points.Select(viewport.Transform.ToPaper).ToArray()).ToArray();
                    string strokes = string.Concat(lines.Select(line => At(line[0]) + " m\n" + At(line[1]) + " l\nS\n"));
                    int start = content.IndexOf(strokes, StringComparison.Ordinal);
                    Assert.True(start >= 0, dimension.Text + " in " + viewport.Id + ": its lines are not written one after another.");

                    // Then the white box, and the figure on it. No white from there on covers the dimension's own line.
                    string after = content.Substring(start + strokes.Length);
                    Assert.True(after.StartsWith("1 g\n", StringComparison.Ordinal), dimension.Text + " in " + viewport.Id + ": its figure is not written after its ticks.");
                    Point2[] line = lines[lines.Length - (dimension.TextAt.HasValue ? 4 : 3)];
                    Bounds ink = Bounds.Of(line).Inflate(PrintPalette.ThinMm / 2 - 1e-4, PrintPalette.ThinMm / 2 - 1e-4);
                    List<Bounds> boxes = WhiteBoxes(after);
                    Assert.All(boxes, box => Assert.False(box.Intersects(ink), dimension.Text + " in " + viewport.Id + ": a white box covers its line."));

                    if (dimension.Text != "75") continue;
                    covers.Add(viewport.Id);
                    Bounds letters = OnPaper(viewport, figure, font), white = boxes[0];
                    // The figure's capitals, from their foot to their head: the font's descent is left out.
                    letters = new Bounds(letters.MinX, letters.MaxY - figure.Size, letters.MaxX, letters.MaxY);
                    Assert.True(white.Contains(new Point2(letters.MinX, letters.MinY)) && white.Contains(new Point2(letters.MaxX, letters.MaxY)), viewport.Id + ": the box is smaller than the figure.");
                    Assert.Contains(lines, l => Bounds.Of(l).Intersects(white));                          // a line runs behind it
                    Assert.DoesNotContain(Strokes(after), l => Bounds.Of(l).Intersects(letters));         // and none is drawn over it
                }
            }

            Assert.Contains(RebarXSheet2.HeadDetailSlot, covers);
            Assert.Contains("section-A", covers);
        }

        // The boxes filled in the paper's white: four corners each, after "1 g".
        private static List<Bounds> WhiteBoxes(string content)
            => content.Split(new[] { "1 g\n" }, StringSplitOptions.None).Skip(1)
                      // White leader dots are curves. Only the closed, four-sided fills are text backgrounds.
                      .Where(path => path.Split('\n').Take(6).Select(line => line.Split(' ').Last())
                          .SequenceEqual(new[] { "m", "l", "l", "l", "h", "f" }))
                      .Select(path => Bounds.Of(path.Substring(0, path.IndexOf("h\nf\n", StringComparison.Ordinal)).TrimEnd('\n').Split('\n').Select(Place).ToArray())).ToList();

        // The straight pieces the content strokes.
        private static IEnumerable<Point2[]> Strokes(string content)
        {
            var pieces = new List<Point2[]>();
            Point2 last = default(Point2);
            foreach (string op in content.Split('\n'))
            {
                if (op.EndsWith(" m", StringComparison.Ordinal)) last = Place(op);
                else if (op.EndsWith(" l", StringComparison.Ordinal))
                {
                    pieces.Add(new[] { last, Place(op) });
                    last = Place(op);
                }
                else if (op == "S")
                {
                    foreach (Point2[] piece in pieces) yield return piece;
                    pieces.Clear();
                }
                else if (op == "f" || op == "f*" || op == "n") pieces.Clear();
            }
        }

        // The point an operator goes to: its two numbers.
        private static Point2 Place(string op)
        {
            string[] numbers = op.Split(' ');
            return new Point2(double.Parse(numbers[0], CultureInfo.InvariantCulture), double.Parse(numbers[1], CultureInfo.InvariantCulture));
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
