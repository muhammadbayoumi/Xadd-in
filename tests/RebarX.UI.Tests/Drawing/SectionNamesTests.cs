using System;
using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>Bar names on the sections printed on sheets 2 and 3.</summary>
    public class SectionNamesTests
    {
        private static PileTypeSchedule Pile(int diameter = 1200, int count = 12, bool fewer = false,
                                             int bundle = 1, bool ring = true, int length = 9000)
        {
            int cover = diameter == 300 ? 50 : 100;
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 60, 100, roundAsCode: false, barShapeReference: BarShapeReference.Bs8666Of2005,
                                    cover: cover, projection: 40, embedment: 75, bottomCover: 100, maxLiftedCageLength: Example.AnyCage,
                                    showLapSections: true),
                new[] { new PileTypeRow(0, "P1", diameter, cover, length, 1) },
                fewer ? new[] { new LongitudinalZoneRow(0, "P1", 0, 5000, count, 25), new LongitudinalZoneRow(1, "P1", 5000, length, count / 2, 25) }
                      : new[] { new LongitudinalZoneRow(0, "P1", 0, length, count, bundle > 1 ? 32 : 25, bundle) },
                new[] { new SpiralZoneRow(0, "P1", 0, length, 12, 150) },
                ring ? new[] { new RingZoneRow(0, "P1", 0, length, 20, 2000) } : Array.Empty<RingZoneRow>(),
                new[] { new PileRow(0, "P1", "P1", 0, 0, -2, -2 - (length + 100) / 1000.0) }, null);
            return PileSchedule.Build(project).Types.Single();
        }

        private static Scene Print(PileTypeSchedule type, SectionCut cut = null, double ratio = 10)
            => SectionScene.OnSheet(type, cut ?? PileSections.CutsOf(type).First(), ratio, "v");

        private static Primitive[] Names(Scene scene) => scene.Layers.Single(l => l.Id == "callouts").Primitives.ToArray();
        private static Marker[] Bars(Scene scene) => scene.Layers.Where(l => l.Id.StartsWith("bar.")).SelectMany(l => l.Primitives).OfType<Marker>().ToArray();
        private static double Radius(Marker m) => Math.Sqrt(m.Point.X * m.Point.X + m.Point.Y * m.Point.Y);

        /// <summary>Section A of cases 01 and 03, in order down the sheet.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void SectionA(bool fewer)
        {
            var names = Names(Print(Pile(fewer: fewer)));
            var labels = names.OfType<Label>().OrderByDescending(l => l.Anchor.Y).ToArray();
            Assert.Equal(fewer
                ? new[] { "(03) \u00B7 H12 @150", "(02) \u00B7 6 H25", "(01) \u00B7 6 H25", "(05) \u00B7 H20" }
                : new[] { "(02) \u00B7 H12 @150", "(01) \u00B7 12 H25", "(04) \u00B7 H20" }, labels.Select(l => l.Text));
            int[] angles = fewer ? new[] { 75, 60, 30, 15 } : new[] { 75, 60, 15 };
            for (int i = 0; i < labels.Length; i++)
            {
                var dot = names.OfType<Marker>().Single(m => m.Entity.Key == labels[i].Entity.Key);
                Assert.InRange(Math.Atan2(dot.Point.Y, dot.Point.X) * 180 / Math.PI, angles[i] - 0.1, angles[i] + 0.1);
            }
        }

        private static PileTypeSchedule Case16()
        {
            var project = new PileProject(
                new PilePreferences(12000, 43.75, 50, 48, 80, cover: 100, projection: 53.125, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "TP1", 1000, 100, 24900, 1) },
                new[] { new LongitudinalZoneRow(0, "TP1", 0, 20900, 26, 32, 2), new LongitudinalZoneRow(1, "TP1", 20900, 24900, 13, 32) },
                new[] { new SpiralZoneRow(0, "TP1", 0, 20900, 16, 150), new SpiralZoneRow(1, "TP1", 20900, 24900, 12, 150) },
                new[] { new RingZoneRow(0, "TP1", 0, 24900, 20, 2000) },
                new[] { new PileRow(0, "P1", "TP1", 1000, 2000, -2, -27, cap: "PC1") },
                new[] { new PileCapRow(0, "PC1", 2500) });
            return PileSchedule.Build(project).Types.Single();
        }

        /// <summary>Only a complete bundle with different marks needs a second line.</summary>
        [Theory]
        [InlineData("A", 1, "(01) + (03)")]
        [InlineData("C", 1, null)]
        [InlineData("D", 1, "(01) + (03) + (03)")]
        [InlineData("A", 9500, null)]
        [InlineData("A", 22000, null)]
        public void MarksOfOneBundle(string row, double at, string expected)
        {
            var type = ElevationSceneTests.BundleTrialType(row);
            var zone = PileScenes.LongitudinalZones(type).Single(z => z.From <= at && at < z.To);
            Assert.Equal(expected, SectionScene.BundleMarks(type, at, zone));
        }

        /// <summary>Case 16 shows the pair at B only. A cuts a lap and C cuts singles.</summary>
        [Theory]
        [InlineData(10)]
        [InlineData(20)]
        public void BundleMarksBelowTheName(double ratio)
        {
            var type = Case16();
            var cuts = PileSections.CutsOf(type);
            Assert.Equal(new[] { "A", "B", "C" }, cuts.Select(c => c.Letter));
            foreach (var cut in cuts)
            {
                Assert.DoesNotContain(SectionScene.Draw(type, cut, "v").Layers, l => l.Id == "bundle.marks");
                var scene = Print(type, cut, ratio);
                if (cut.Letter != "B")
                {
                    Assert.DoesNotContain(scene.Layers, l => l.Id == "bundle.marks");
                    continue;
                }
                var name = Assert.Single(scene.Layers.Single(l => l.Id == "bar.bundles").Primitives.OfType<Label>());
                var marks = Assert.IsType<Label>(Assert.Single(scene.Layers.Single(l => l.Id == "bundle.marks").Primitives));
                Assert.Equal("13\u00D72H32", name.Text);
                Assert.Equal("(01) + (04)", marks.Text);
                Assert.Equal(0, marks.Anchor.X);
                Assert.Equal(DetailParts.RowMm, (name.Anchor.Y - marks.Anchor.Y) * 1000 / ratio, 8);
            }
        }

        /// <summary>Where four of twelve pairs stop at a zone's end, the pairs are not all of the same marks: none is named for all.</summary>
        [Fact]
        public void PairsOfDifferentMarksHaveNoOneName()
        {
            var type = PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 14000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 7000, 24, 25, 2), new LongitudinalZoneRow(1, "P1", 7000, 14000, 16, 25, 2) },
                new[] { new SpiralZoneRow(0, "P1", 0, 14000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 14000, 20, 2000) },
                Array.Empty<PileRow>(), null)).Types.Single();
            var pairs = type.Lines.SelectMany(l => l.Bars).Where(b => b.From <= 1).GroupBy(b => b.Place)
                            .Select(p => string.Join("+", p.Select(b => b.Mark).OrderBy(m => m, StringComparer.Ordinal))).ToArray();
            Assert.Equal(12, pairs.Length);
            Assert.True(pairs.Distinct().Count() > 1);
            Assert.Null(SectionScene.BundleMarks(type, 1, PileScenes.LongitudinalZones(type).First()));
        }

        /// <summary>In a small pile the ring's line, or a bar, would run through the marks' row, so it is left out.</summary>
        [Theory]
        [InlineData(500, 2, true, false)]
        [InlineData(500, 2, false, false)]
        [InlineData(800, 2, true, true)]
        [InlineData(700, 3, true, false)]
        [InlineData(1000, 3, true, true)]
        public void BundleMarksStandClearOfTheRing(int diameter, int bundle, bool ring, bool written)
        {
            // The bars of a bundle lap 1.3 laps apart inside the one cage, so each has a mark of its own.
            var type = PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", diameter, 100, 14000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 14000, 5 * bundle, 16, bundle) },
                new[] { new SpiralZoneRow(0, "P1", 0, 14000, 12, 150) },
                ring ? new[] { new RingZoneRow(0, "P1", 0, 14000, 20, 2000) } : Array.Empty<RingZoneRow>(), Array.Empty<PileRow>(), null)).Types.Single();
            var cut = PileSections.CutsOf(type).First(c => SectionScene.BundleMarks(type, c.At, c.Longitudinal) != null);
            Assert.Equal(written, Print(type, cut).Layers.Any(l => l.Id == "bundle.marks"));
        }

        /// <summary>A cut below the last main bars has no zone to name.</summary>
        [Fact]
        public void NoBundleMarksBelowTheMainBars()
        {
            var type = RebarXSheet2Tests.Type(1200, 9000, new[] { new LongitudinalZoneRow(0, "P1", 0, 8000, 12, 25) },
                                              new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) });
            var cut = PileSections.CutsOf(type).Single(c => c.Longitudinal == null);
            Assert.Null(SectionScene.BundleMarks(type, cut.At, cut.Longitudinal));
            var scene = Print(type, cut);
            Assert.Empty(Bars(scene));
            Assert.DoesNotContain(scene.Layers, l => l.Id == "bundle.marks");
        }

        /// <summary>Every cut counts the dots of each mark, including both bars where a mark laps itself.</summary>
        [Fact]
        public void MainBarCountsMatchDotsAtEveryCut()
        {
            var bundled = Case16();
            foreach (var type in new[] { Pile(), Pile(fewer: true), bundled, Pile(length: 30000) })
            foreach (var cut in PileSections.CutsOf(type))
            {
                var scene = Print(type, cut);
                var dots = Bars(scene);
                var counts = Names(scene).OfType<Label>().Where(l => dots.Any(d => d.Entity.Key == l.Entity.Key))
                    .ToDictionary(l => l.Entity.Key, l => int.Parse(l.Text.Split(' ')[2]));
                if (type == bundled && cut.Letter == "A") Assert.Equal(52, dots.Length);
                Assert.Equal(dots.Length, counts.Values.Sum());
                foreach (var mark in dots.GroupBy(d => d.Entity.Key))
                    Assert.Equal(mark.Count(), counts[mark.Key]);
            }
        }

        /// <summary>Each mark at a lap of pairs has one dot on its own bar's outside.</summary>
        [Fact]
        public void LapOfPairs()
        {
            var type = Pile(1000, 26, bundle: 2, length: 18000);
            var scene = Print(type, PileSections.CutsOf(type).First(c => c.AtLap));
            var names = Names(scene);
            var groups = Bars(scene).GroupBy(b => b.Entity.Key).ToArray();
            Assert.True(groups.Length >= 3);
            Assert.Equal(groups.Length + 2, names.OfType<Label>().Count());
            foreach (var group in groups)
            {
                Assert.Single(names.OfType<Label>(), l => l.Entity.Key == group.Key);
                var dot = names.OfType<Marker>().Single(m => m.Entity.Key == group.Key);
                Assert.Contains(group, b => Math.Abs(Radius(dot) - Radius(b) - b.Size / 2) < 1e-8 &&
                                            Math.Abs(dot.Point.X * b.Point.Y - dot.Point.Y * b.Point.X) < 1e-8 &&
                                            dot.Point.X * b.Point.X + dot.Point.Y * b.Point.Y > 0);
            }
        }

        /// <summary>The words fit and level leaders clear the bars and one another.</summary>
        [Theory]
        [InlineData(600)]
        [InlineData(700)]
        [InlineData(900)]
        [InlineData(1200)]
        [InlineData(2000)]
        [InlineData(450, 9)]        // on these two the places furthest right have a bar in their leader's way
        [InlineData(600, 24)]
        public void Placement(int diameter, int bars = 12)
        {
            var type = Pile(diameter, bars);
            double ratio = diameter == 2000 ? 20 : 10, mm = ratio / 1000, r = diameter / ratio / 2;
            foreach (var cut in PileSections.CutsOf(type))
            {
                var scene = Print(type, cut, ratio);
                var names = Names(scene);
                Assert.Equal(3, names.OfType<Label>().Count());
                foreach (var label in names.OfType<Label>())
                {
                    var dot = names.OfType<Marker>().Single(m => m.Entity.Key == label.Entity.Key);
                    var line = names.OfType<Polyline>().Single(p => p.Entity.Key == label.Entity.Key);
                    Assert.Equal(dot.Point, line.Points.First());
                    Assert.Equal(dot.Point.Y, line.Points.Last().Y);
                    Assert.Equal(dot.Point.Y, label.Anchor.Y);
                    Assert.Equal(0.8, (label.Anchor.X - line.Points.Last().X) / mm, 6);
                    Assert.True(label.Halo);
                    double near = Math.Max(0, Math.Abs(label.Anchor.Y / mm) - 3.5);
                    Assert.True(near >= r || Math.Sqrt(r * r - near * near) + 1 <= label.Anchor.X / mm - 0.8);
                    Assert.All(Bars(scene).Where(b => b.Point.X > dot.Point.X + 1e-9),
                               b => Assert.True(Math.Abs(b.Point.Y - dot.Point.Y) >= b.Size / 2 + 0.6 * mm));
                    Assert.All(names.OfType<Marker>().Where(m => m != dot), m => Assert.True(Math.Abs(m.Point.Y - dot.Point.Y) >= 1.45 * 3.5 * mm));
                }
            }
        }

        /// <summary>Even where clearance runs out, every mark stays.</summary>
        [Fact]
        public void Crowded() => Assert.Equal(4, Names(Print(Pile(300, 8, true))).OfType<Label>().Count());

        /// <summary>The two circles keep their names among touching bars.</summary>
        [Theory]
        [InlineData(1200)]
        [InlineData(750)]
        public void NoGap(int diameter)
        {
            var scene = Print(Pile(diameter, 48, bundle: 3));
            var names = Names(scene);
            foreach (string id in new[] { "spiral", "ring" })
            {
                var circle = scene.Layers.Single(l => l.Id == id).Primitives.OfType<Arc>().Single();
                Assert.Single(names.OfType<Label>(), l => l.Entity.Key == circle.Entity.Key);
                Assert.Equal(circle.Radius, Radius(names.OfType<Marker>().Single(m => m.Entity.Key == circle.Entity.Key)), 8);
            }
        }

        /// <summary>A section without a ring names just the main bars and spiral.</summary>
        [Fact]
        public void NoRing() => Assert.Equal(2, Names(Print(Pile(ring: false))).OfType<Label>().Count());

        /// <summary>Only smaller units at 1:10 gain room.</summary>
        [Fact]
        public void Width()
        {
            Assert.Equal(167.04, SectionUnits.Width(Pile(), 10), 6);
            Assert.Equal(142.25, SectionUnits.Width(Pile(800), 10), 6);
            foreach (int diameter in new[] { 300, 700, 1200, 1500, 2000, 2700 })
                Assert.Equal(47.04 + diameter / 20.0, SectionUnits.Width(Pile(diameter), 20), 6);
        }

        /// <summary>The window keeps the original primitives, before the three sheet layers.</summary>
        [Fact]
        public void Window()
        {
            var type = Pile();
            var cut = PileSections.CutsOf(type).First();
            var window = SectionScene.Draw(type, cut, "v").Layers;
            var sheet = Print(type, cut).Layers;
            Assert.Equal(new[] { "concrete", "spiral", "ring", "bar.1" }, window.Select(l => l.Id));
            Assert.Equal(new[] { "dimensions", "callouts", "title" }, sheet.Skip(window.Count).Select(l => l.Id));
            Assert.Equivalent(window, sheet.Take(window.Count).ToArray(), strict: true);
        }
    }
}
