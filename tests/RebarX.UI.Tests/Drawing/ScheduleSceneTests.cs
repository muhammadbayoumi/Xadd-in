using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>Schedule figures from cases 01, 11, 12 (P3) and 16, and the paper layout of #788.</summary>
    public class ScheduleSceneTests
    {
        private static readonly Bounds Room = RebarXSheet3.Room(SheetSize.A1);

        private static PileTypeSchedule Case(int number = 1, int? piles = 4, int pitch = 150,
                                             BarShapeReference edition = BarShapeReference.Bs8666Of2020)
        {
            bool pairs = number == 16;
            string m = number == 12 ? "P3" : "P1";
            int depth = pairs ? 24900 : 9000;
            var settings = new PilePreferences(12000, pairs ? 43.75 : 60, pairs ? 50 : 48, 48, pairs ? 80 : 100,
                cover: 100, projection: pairs ? 53.125 : 40, embedment: 75, bottomCover: 100, barShapeReference: edition);
            var main = pairs ? new[] { new LongitudinalZoneRow(0, m, 0, 20900, 26, 32, 2), new LongitudinalZoneRow(1, m, 20900, depth, 13, 32) }
                : number == 11 ? new[] { new LongitudinalZoneRow(0, m, 0, 4500, 12, 25), new LongitudinalZoneRow(1, m, 4500, depth, 6, 25) }
                : new[] { new LongitudinalZoneRow(0, m, 0, depth, number == 12 ? 16 : 12, 25) };
            var spiral = pairs ? new[] { new SpiralZoneRow(0, m, 0, 20900, 16, 150), new SpiralZoneRow(1, m, 20900, depth, 12, 150) }
                : number == 11 ? new[] { new SpiralZoneRow(0, m, 0, 3000, 12, 100), new SpiralZoneRow(1, m, 3000, 6000, 12, 150),
                                         new SpiralZoneRow(2, m, 6000, depth, 12, 100) }
                : new[] { new SpiralZoneRow(0, m, 0, depth, 12, pitch) };
            return PileSchedule.Build(new PileProject(settings,
                new[] { new PileTypeRow(0, m, pairs ? 1000 : number == 12 ? 1500 : 1200, 100, depth, number == 12 ? 2 : piles) },
                main, spiral, new[] { new RingZoneRow(0, m, 0, depth, 20, 2000) }, Array.Empty<PileRow>())).Types.Single();
        }

        private static IEnumerable<Label> Labels(PileTypeSchedule type, string references = null) =>
            ScheduleScene.Layers(type, Room, references).SelectMany(l => l.Primitives).OfType<Label>();

        private static string Text(Layer table) => string.Join(" ", table.Primitives.OfType<Label>().Select(l => l.Text));

        /// <summary>All printed cells, including the dimensions on the four sketches.</summary>
        [Fact]
        public void SimplePile()
        {
            var layers = ScheduleScene.Layers(Case(), Room);
            Assert.Equal("BAR\nMARK TYPE\nAND\nSIZE NO. IN\nEACH LENGTH\nmm SHAPE\nCODE SHAPE AND ITS\nDIMENSIONS MASS OF\nONE BAR\nkg BARS' MASS\nIN EACH\nkg REMARK " +
                "P1-01 H25 12 10000 00 38.53 462.4 P1-02 H12 16 12000 77 10.65 170.5 " +
                "P1-03 H12 1 11450 77 10.17 10.2 P1-04 H20 6 3850 75 9.49 57.0", Text(layers[0]));
            var ink = layers.Skip(1).Where(l => l.Role == SheetRoles.Text).SelectMany(l => l.Primitives).ToList();
            Assert.Equal("10000 \u00D81000 @150 3.86 T \u00D81000 @150 3.68 T \u00D8925 LAP 960",
                string.Join(" ", ink.OfType<Label>().Where(l => layers[0].Primitives[0].Bounds.Contains(l.Anchor)).Select(l => l.Text)));
            Assert.Equal(new[] { 2, 9, 9, 2 }, ink.OfType<Polyline>().Select(p => p.Points.Count));
            Assert.Equal(3.6 * ScheduleScene.Factor(Case(), Room), Assert.Single(ink.OfType<Arc>()).Radius, 8);
        }

        /// <summary>The totals also match expected.json for each case.</summary>
        [Theory]
        [InlineData(1, "H12 H20 H25 TOTAL PER PILE, kg 180.7 57.0 462.4 700.1 4 PILES, kg 722.5 227.9 1849.6 2800.0")]
        [InlineData(11, "H12 H20 H25 TOTAL PER PILE, kg 238.7 57.0 358.4 654.1 4 PILES, kg 954.4 227.9 1433.4 2615.7")]
        [InlineData(12, "H12 H20 H25 TOTAL PER PILE, kg 236.0 70.7 616.5 923.2 2 PILES, kg 471.9 141.3 1233.1 1846.3")]
        [InlineData(16, "H12 H16 H20 H32 TOTAL PER PILE, kg 64.8 587.1 100.2 4382.7 5134.8 4 PILES, kg 259.3 2348.1 400.7 17530.9 20539.0")]
        public void Summary(int number, string expected) =>
            Assert.Equal("TYPE AND SIZE " + expected, Text(ScheduleScene.Layers(Case(number), Room).Last(l => l.Role == SheetRoles.TableBorder)));

        // Vary the mark count independently of cutting rules on a fresh, test-only schedule.
        private static void Set(object item, string name, object value) =>
            item.GetType().GetField("<" + name + ">k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(item, value);

        /// <summary>Both tables share their edges through the change from width to height governing.</summary>
        [Theory]
        [InlineData(null, 68.5)]
        [InlineData("P1-03 01", 73.5)]
        public void FitsRoom(string references, double fixedHeight)
        {
            var type = Case();
            var bars = type.Bars;
            for (int n = 1; n <= 40; n++)
            {
                Set(type, "Bars", Enumerable.Range(0, n).Select(i => bars[i % bars.Count]).ToArray());
                double f = ScheduleScene.Factor(type, Room, references);
                if (n == 4 || n == 8) Assert.Equal(2.953, f, 3);
                if (n == 10 && references == null) Assert.Equal(2.897, f, 3);
                var edges = ScheduleScene.Layers(type, Room, references).Where(l => l.Role == SheetRoles.TableBorder)
                    .Select(l => l.Primitives[0].Bounds).ToArray();
                Assert.Equal(2, edges.Length);
                Assert.Equal(edges[0].MinX, edges[1].MinX, 8);
                Assert.Equal(edges[0].MaxX, edges[1].MaxX, 8);
                Assert.Equal(Room.Centre.X, edges[0].Centre.X, 8);
                Assert.Equal(Room.MaxY - 14 - 9 * f, edges[0].MaxY, 8);
                const double inset = 14 - 1e-8;
                var safe = new Bounds(Room.MinX + inset, Room.MinY + inset, Room.MaxX - inset, Room.MaxY - inset);
                Assert.All(edges, b => Assert.True(safe.Contains(b)));
                Assert.Equal(211 * f, edges[0].Width, 8);
                Assert.Equal(Room.MaxY - 14 - (fixedHeight + n * 12) * f, edges[1].MinY, 8);
            }
        }

        /// <summary>Measure every line at its actual anchor against the cell edges, including sketch labels.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(16)]
        [InlineData(108)]
        public void FontFits(int number)
        {
            var type = Case(number);
            if (number == 108) Set(type.Bars[0], "Mark", "P12-108");
            var measure = FontMeasure.Of(SheetFont.Read(out _));
            double f = ScheduleScene.Factor(type, Room);
            foreach (var label in Labels(type))
            {
                double x = (label.Anchor.X - Room.Centre.X) / f + 105.5;
                double y = (Room.MaxY - 14 - label.Anchor.Y) / f;
                double[] edges = { 0, 211 };
                if (y >= 9 && y < 24 + 12 * type.Bars.Count) edges = new double[] { 0, 16, 30, 45, 63, 78, 140, 159, 181, 211 };
                if (y > 49 + 12 * type.Bars.Count)
                {
                    int units = number == 16 ? 7 : 6;
                    edges = new[] { 0.0 }.Concat(Enumerable.Range(2, units - 1).Select(i => 211.0 * i / units)).ToArray();
                }
                double em = label.Size / Label.CapHeightPerEm / f;
                Assert.Equal(y < 9 || label.Text == "SUMMARY" ? 5 : 3.5, em, 8);
                var box = measure(label, em);
                double w = box.Width;
                if (y >= 9 && y < 24 + 12 * type.Bars.Count)
                {
                    double middle = y < 24 ? 16.5 : 30 + 12 * Math.Floor((y - 24) / 12);
                    Assert.True(Math.Abs(y - middle) + box.Height / 2 <= (y < 24 ? 7.5 : 6), label.Text);
                }
                else if (y > 49 + 12 * type.Bars.Count)
                {
                    Assert.True(box.Height <= 6.5);
                    if (x < edges[1]) Assert.Equal(SheetTable.CellPaddingMm, x, 8);
                    else if (y > 55.5 + 12 * type.Bars.Count)
                    {
                        Assert.Equal(LabelAlignment.MiddleRight, label.Alignment);
                        Assert.Equal(SheetTable.CellPaddingMm, edges.First(e => e > x) - x, 8);
                    }
                }
                double left = x + Label.BoxOffset(label.Alignment).Across * w;
                Assert.InRange(left, edges.Last(e => e <= x + 1e-8) - 1e-8, edges.First(e => e > x + 1e-8) - w + 1e-8);
            }
        }

        /// <summary>Zero is known but both zero and missing counts have no masses to print.</summary>
        [Theory]
        [InlineData(1, " \u00B7 1 PILE")]
        [InlineData(0, " \u00B7 0 PILES")]
        [InlineData(null, "")]
        public void Counts(int? piles, string suffix)
        {
            var texts = Labels(Case(piles: piles)).Select(l => l.Text).ToArray();
            Assert.Contains("BAR SCHEDULE \u00B7 PILE TYPE P1" + suffix, texts);
            Assert.Contains(piles == 1 ? "1 PILE, kg" : "ALL PILES, kg", texts);
            Assert.Equal(piles == 1 ? 0 : 12, texts.Count(t => t == "-"));
        }

        /// <summary>Omissions are explicit and an empty schedule has no summary.</summary>
        [Fact]
        public void Omitted()
        {
            var type = Case(pitch: 0);
            var texts = Labels(type).Select(l => l.Text).ToList();
            Assert.Contains("NOT IN THIS SCHEDULE: SPIRAL. SEE THE WARNINGS.", texts);
            Assert.Contains("TOTAL WRITTEN", texts);
            Assert.Contains("00", texts);
            Assert.Contains("75", texts);
            Assert.DoesNotContain("77", texts);
            string references = "P1-03 01";
            double At(string start) => Labels(type, references).Single(l => l.Text.StartsWith(start, StringComparison.Ordinal)).Anchor.Y;
            double f = ScheduleScene.Factor(type, Room, references);
            Assert.Equal(5 * f, At("\u00D8 OUTSIDE") - At("FOR CUTTING"), 8);
            Assert.Equal(5 * f, At("FOR CUTTING") - At("NOT IN THIS"), 8);
            Assert.Equal((2.5 + 4 + 4.5) * f, At("NOT IN THIS") - At("SUMMARY"), 8);
            Set(type, "Bars", Array.Empty<ScheduleBar>());
            Set(type, "Blocked", Enum.GetValues(typeof(BarRole)));
            references = null;
            Assert.Equal(5 * ScheduleScene.Factor(type, Room), At("\u00D8 OUTSIDE") - At("NOT IN THIS"), 8);
            texts = Labels(type).Select(l => l.Text).ToList();
            Assert.DoesNotContain(texts, t => t.StartsWith("FOR CUTTING", StringComparison.Ordinal));
            Assert.Contains("NOT IN THIS SCHEDULE: LONGITUDINAL, SPIRAL, RINGS. SEE THE WARNINGS.", texts);
            Assert.Contains("BAR\nMARK", texts);
            Assert.DoesNotContain("SUMMARY", texts);
        }

        /// <summary>A ring zone with no room makes the schedule partial: the line is on the sheet, in the table's width, and the total is of what is written (#2975).</summary>
        [Fact]
        public void Ring_zone_left_out()
        {
            var type = BarScheduleFormTests.RingZones(150, (0, 6000, 12), (6000, 12000, 32));
            const string line = "NOT IN THIS SCHEDULE: THE RINGS FROM 6000 TO 12000. SEE THE WARNINGS.";
            var labels = Labels(type).ToList();
            Assert.Contains("TOTAL WRITTEN", labels.Select(l => l.Text));
            double f = ScheduleScene.Factor(type, Room);
            Label left = labels.Single(l => l.Text == line);
            Assert.Equal((2.5 + 4 + 4.5) * f, left.Anchor.Y - labels.Single(l => l.Text == "SUMMARY").Anchor.Y, 8);
            Label Wide(double ems) => ScheduleScene.Layers(type, Room, null, _ => ems).SelectMany(l => l.Primitives).OfType<Label>().Single(l => l.Text == line);
            Assert.Equal(left.Size, Wide(1).Size, 8);
            Assert.Equal(left.Size / 2, Wide(2 * 211 * f * Label.CapHeightPerEm / left.Size).Size, 8);
        }

        /// <summary>Edition determines steel and machine culture cannot change any text.</summary>
        [Theory]
        [InlineData(BarShapeReference.Bs8666Of2005, "ar-EG")]
        [InlineData(BarShapeReference.Bs8666Of2020, "de-DE")]
        public void EditionAndCulture(BarShapeReference edition, string culture)
        {
            var type = Case(edition: edition);
            var expected = Labels(type).Select(l => l.Text).ToArray();
            Assert.Contains(BarShapes.SteelLetter(edition) + "25", expected);
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);
                Assert.Equal(expected, Labels(type).Select(l => l.Text));
            }
            finally { CultureInfo.CurrentCulture = previous; }
        }
    }
}
