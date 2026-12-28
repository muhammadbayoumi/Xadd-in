using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.window.core;
using mbi.window.pages;
using Sheet = RebarX.UI.Tests.Sheet;
using Xunit;
using static mbi.rebarx.ui.RebarXTables;

namespace RebarX.Pages.Tests
{
    public class PileGuideTests
    {
        private static FactsBody Show(RebarXRead read, int index = 0, NumberFormatInfo numbers = null)
        {
            var row = read.Reads[Piles].Snapshot.Rows[index];
            return RebarXDetails.Of(read, "piles", new PageSelection(Piles.TableId, row.Key, row.SheetRow),
                numbers ?? NumberFormatInfo.InvariantInfo);
        }

        internal static IEnumerable<Label> Labels(FactsBody body) => body.Sections.First().Sketches
            .SelectMany(s => s.Scene.Layers).SelectMany(l => l.Primitives).OfType<Label>();

        [Theory]
        [InlineData(1.2, -8, "Platform|Cut-off 1.20 m|±0.00 datum|Toe -8.00 m")]
        [InlineData(612, 600, "Platform|Cut-off 612.00 m|Toe 600.00 m|±0.00 datum")]
        public void A_blank_platform_does_not_stop_the_others_from_their_order(double cut, double toe, string expected)
        {
            var body = Pile(cut, toe, null);
            Assert.Equal(expected.Split('|').Where(s => ShowsUnreadInputs || s != "Platform"), Labels(body)
                .Where(l => new[] { "Platform", "±", "Toe", "Cut-off" }.Any(n => l.Text.StartsWith(n))).OrderByDescending(l => l.Anchor.Y).Select(l => l.Text));
            Fits(body);
        }

        private static FactsBody Pile(object cut, object toe, object platform, object east = null, string mark = "A")
        {
            var cells = Sheet.Row(mark, "P1", east, 2000, cut, toe, platform, null, mark).ToList();
            if (!ShowsUnreadInputs) cells.RemoveAt(6);
            return Show(RebarXDetailsTests.Typed(null, null, (Piles, new[] { cells.ToArray() })));
        }

        [Fact]
        public void Simple_pile()
        {
            var read = RebarXDetailsTests.Case(1).Current;
            var body = Show(read);
            Assert.Equal(new[] { "Plan · P-01", "Section · P-01" }, body.Sections[0].Sketches.Select(s => s.Caption));
            var texts = Labels(body).Select(l => l.Text).ToArray();
            foreach (string text in new[] { "N", "E", "Pile P-01", "Type P1", "Easting 1000.000 m", "Northing", "2000.000 m",
                "Cut-off -2.00 m", "Toe -11.10 m", "±0.00 datum", "Cap PC1" }) Assert.Contains(text, texts);
            Assert.Equal(ShowsUnreadInputs, texts.Contains("Platform"));
            var local = Labels(Show(read, numbers: CultureInfo.GetCultureInfo("de-DE").NumberFormat));
            Assert.Contains(local, l => l.Text == "Toe -11,10 m");
            Assert.Contains(local, l => l.Text == "Easting 1000,000 m");
        }

        [Theory]
        [InlineData(-2, -11)]
        [InlineData(1, -8)]
        public void The_pile_stands_upright_under_the_dashed_cap(double cut, double toe)
        {
            var sketches = Pile(cut, toe, 2).Sections[0].Sketches;
            var plan = sketches[0].Scene.Layers.SelectMany(l => l.Primitives);
            Assert.Equal("drawing.section-cut", Assert.Single(plan.OfType<Arc>()).Stroke.Role);
            Assert.Equal(2, plan.OfType<Polyline>().Count(p => p.Stroke.Kind == LineKind.Dashed));
            var blocks = sketches[1].Scene.Layers.SelectMany(l => l.Primitives).OfType<Polyline>().Where(p => p.Closed);
            var shaft = blocks.Single(p => p.Stroke.Role == "drawing.section-cut").Bounds;
            var cap = blocks.Single(p => p.Stroke.Kind == LineKind.Dashed).Bounds;
            Assert.Equal(shaft.MaxY, cap.MinY);
            Assert.True(cap.MinX < shaft.MinX && cap.MaxX > shaft.MaxX);
            Assert.True(shaft.Height > 2.5 * shaft.Width);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("abc")]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData("error")]
        public void A_missing_or_wrong_value_keeps_the_line(object cut)
        {
            var body = Pile(Equals(cut, "error") ? Sheet.Error(2042) : cut, 12, -1.5);
            var labels = Labels(body).ToArray();
            Assert.Contains(labels, l => l.Text == "Easting");
            Assert.Contains(labels, l => l.Text == (cut == null ? "Cut-off" : "Cut-off –"));
            Assert.True(labels.Single(l => l.Text.StartsWith("±")).Anchor.Y > labels.Single(l => l.Text.StartsWith("Cut-off")).Anchor.Y);
            IEnumerable<Point2> Lines(FactsBody b) => b.Sections[0].Sketches.SelectMany(s => s.Scene.Layers)
                .SelectMany(l => l.Primitives).OfType<Polyline>().SelectMany(p => p.Points);
            Assert.NotEmpty(Lines(body));
            Assert.Equal(Lines(Pile(null, 12, -1.5, 1000)), Lines(body));
        }

        [Theory]
        [InlineData(1.2, -8, -1.5, "Cut-off 1.20 m|±0.00 datum|Platform -1.50 m|Toe -8.00 m")]
        [InlineData(-11, -2, -1.5, "Platform -1.50 m|±0.00 datum|Cut-off -11.00 m|Toe -2.00 m")]
        [InlineData(612, 600, 615, "Platform 615.00 m|Cut-off 612.00 m|Toe 600.00 m|±0.00 datum")]
        [InlineData(0, -2, 0, "Platform 0.00 m|±0.00 datum|Cut-off 0.00 m|Toe -2.00 m")]
        public void Levels(double cut, double toe, double platform, string expected)
        {
            var body = Pile(cut, toe, platform);
            var levels = Labels(body).Where(l => new[] { "Platform", "±", "Toe", "Cut-off" }.Any(n => l.Text.StartsWith(n)))
                .OrderByDescending(l => l.Anchor.Y).ToArray();
            Assert.Equal(expected.Split('|').Where(s => ShowsUnreadInputs || !s.StartsWith("Platform")), levels.Select(l => l.Text));
            var gaps = levels.Skip(1).Select((l, i) => (l.Text, Gap: levels[i].Anchor.Y - l.Anchor.Y)).ToArray();
            Assert.All(gaps.Where(g => !g.Text.StartsWith("Toe")), g => Assert.Equal(30, g.Gap));
            Assert.True(gaps.Single(g => g.Text.StartsWith("Toe")).Gap >= 60);
            if (!ShowsUnreadInputs) Assert.DoesNotContain(body.Sections.SelectMany(s => s.Facts), f => f.Name.StartsWith("Platform"));
            Fits(body);
        }

        [Fact]
        public void Long_values_stay_whole_in_details()
        {
            string mark = new string('W', 40);
            var body = Pile(-2, -10, 1, 5123400.2, mark);
            foreach (string name in new[] { "Pile ", "Cap " })
                Assert.EndsWith("…", Labels(body).Single(l => l.Text.StartsWith(name)).Text);
            Assert.EndsWith(mark, body.Title);
            Assert.Contains(body.Sections[1].Facts, f => f.Value == mark);
            Assert.Contains(body.Sections[1].Facts, f => f.Value == "5123400.200 m");
            Fits(body);
        }

        [Fact]
        public void Grid_coordinates_stay_whole()
        {
            var row = Sheet.Row("A", "P1", 1234567.891, 9876543.219, -2, -10, 1, null, null).ToList();
            if (!ShowsUnreadInputs) row.RemoveAt(6);
            var body = Show(RebarXDetailsTests.Typed(null, null, (Piles, new[] { row.ToArray() })));
            var texts = Labels(body).Select(l => l.Text).ToArray();
            Assert.Contains("Easting 1234567.891 m", texts);
            Assert.Contains("9876543.219 m", texts);
            Fits(body);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void No_row(bool add)
        {
            var read = RebarXDetailsTests.Typed(null, null, (Piles, Array.Empty<object[]>()));
            var body = RebarXDetails.Of(read, "piles", add ? new PageSelection(Piles.TableId, "new") : null, NumberFormatInfo.InvariantInfo);
            Assert.Equal(2, body.Sections.Count);
            Assert.Equal(new[] { "Plan", "Section" }, body.Sections[0].Sketches.Select(s => s.Caption));
            Assert.Equal("Select a pile to see its numbers here.", body.Sections[0].Note);
            Assert.Equal("Every column", body.Sections[1].Title);
            foreach (var column in Piles.Columns.Where(c => c.Header != "On key plan"))
                Assert.Contains(Labels(body), l => l.Text == column.Header);
            Fits(body);
        }

        [Fact]
        public void Every_pile_in_the_case_workbooks_fits()
        {
            foreach (int number in Enumerable.Range(1, 21))
            {
                var read = RebarXDetailsTests.Case(number).Current;
                for (int i = 0; i < read.Reads[Piles].Snapshot.Rows.Count; i++) Fits(Show(read, i));
            }
        }

        private static void Fits(FactsBody body)
        {
            var width = SheetFont.Width(SheetFont.Read(out _));
            Assert.Equal(2, body.Sections[0].Sketches.Count);
            foreach (var sketch in body.Sections[0].Sketches)
            {
                var labels = sketch.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToList();
                foreach (var a in labels)
                {
                    Assert.Equal(SizeUnit.Device, a.Unit);
                    Assert.Equal(12 * Label.CapHeightPerEm, a.Size);
                    Assert.Equal(LabelAlignment.MiddleLeft, a.Alignment);
                    double end = a.Anchor.X + 12 * width(a.Text);
                    Assert.InRange(end, a.Anchor.X, sketch.Width);
                    Assert.InRange(a.Anchor.Y, 7, sketch.Height - 7);
                    Assert.DoesNotContain(labels, b => a != b && Math.Abs(b.Anchor.Y - a.Anchor.Y) < 14 &&
                        b.Anchor.X >= a.Anchor.X && b.Anchor.X <= end);
                }
            }
        }
    }
}
