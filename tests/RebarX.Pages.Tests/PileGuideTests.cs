using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.pages;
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
        // Help's body for a pile of the read: its sketches are Help's alone (#2959), and they take the thread's
        // separators.
        private static FactsBody Show(RebarXRead read, int index = 0)
        {
            var table = read.Reads[Piles].Snapshot;
            return RebarXHelp.Of(new TablePart(Piles), null, table, index < 0 ? null : table.Rows[index]);
        }

        // The first pile's Properties.
        private static FactsBody Properties(RebarXRead read)
        {
            var row = read.Reads[Piles].Snapshot.Rows[0];
            return RebarXProperties.Of(read, "piles", new PageSelection(Piles.TableId, row.Key, row.SheetRow), NumberFormatInfo.InvariantInfo);
        }

        internal static IEnumerable<Label> Labels(FactsBody body) => body.Sections.Last().Sketches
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

        // The simple pile's tables read anew with one pile of these levels.
        private static RebarXRead PileRead(object cut, object toe, object platform, object east = null, string mark = "A")
        {
            var cells = Sheet.Row(mark, "P1", east, 2000, cut, toe, platform, null, mark).ToList();
            if (!ShowsUnreadInputs) cells.RemoveAt(6);
            return RebarXPropertiesTests.Typed(null, null, (Piles, new[] { cells.ToArray() }));
        }

        private static FactsBody Pile(object cut, object toe, object platform, object east = null, string mark = "A") =>
            Show(PileRead(cut, toe, platform, east, mark));

        [Fact]
        public void Simple_pile()
        {
            var read = RebarXPropertiesTests.Case(1).Current;
            var body = Show(read);
            Assert.Equal(new[] { "Plan · P-01", "Section · P-01" }, body.Sections.Last().Sketches.Select(s => s.Caption));
            var texts = Labels(body).Select(l => l.Text).ToArray();
            foreach (string text in new[] { "N", "E", "Pile P-01", "Type P1", "Easting 1000.000 m", "Northing", "2000.000 m",
                "Cut-off -2.00 m", "Toe -11.10 m", "±0.00 datum", "Cap PC1" }) Assert.Contains(text, texts);
            Assert.Equal(ShowsUnreadInputs, texts.Contains("Platform"));
            // The sketch takes the separators of the user.
            var before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                var local = Labels(Show(read)).ToArray();
                Assert.Contains(local, l => l.Text == "Toe -11,10 m");
                Assert.Contains(local, l => l.Text == "Easting 1000,000 m");
            }
            finally { CultureInfo.CurrentCulture = before; }
        }

        [Theory]
        [InlineData(-2, -11)]
        [InlineData(1, -8)]
        public void The_pile_stands_upright_under_the_dashed_cap(double cut, double toe)
        {
            var sketches = Pile(cut, toe, 2).Sections.Last().Sketches;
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
            IEnumerable<Point2> Lines(FactsBody b) => b.Sections.Last().Sketches.SelectMany(s => s.Scene.Layers)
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
        public void Long_values_are_cut_in_the_sketch_and_whole_in_properties()
        {
            string mark = new string('W', 40);
            var read = PileRead(-2, -10, 1, 5123400.2, mark);
            var body = Show(read);
            foreach (string name in new[] { "Pile ", "Cap " })
                Assert.EndsWith("…", Labels(body).Single(l => l.Text.StartsWith(name)).Text);
            Fits(body);
            var properties = Properties(read);
            Assert.EndsWith(mark, properties.Title);
            Assert.Contains(properties.Sections.Single().Facts, f => f.Value == mark);
            Assert.Contains(properties.Sections.Single().Facts, f => f.Value == "5123400.200 m");
        }

        [Fact]
        public void Grid_coordinates_stay_whole()
        {
            var row = Sheet.Row("A", "P1", 1234567.891, 9876543.219, -2, -10, 1, null, null).ToList();
            if (!ShowsUnreadInputs) row.RemoveAt(6);
            var body = Show(RebarXPropertiesTests.Typed(null, null, (Piles, new[] { row.ToArray() })));
            var texts = Labels(body).Select(l => l.Text).ToArray();
            Assert.Contains("Easting 1234567.891 m", texts);
            Assert.Contains("9876543.219 m", texts);
            Fits(body);
        }

        // Help on Piles shows its sketches and the words of every column, with a row and without, as it did in Details.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Help_keeps_the_sketches_and_the_words_with_no_row_and_with_one(bool row)
        {
            object[][] piles = row ? new[] { Sheet.Row("A", "P1", 10, 20, -2, -10, null, null, null) } : Array.Empty<object[]>();
            var read = RebarXPropertiesTests.Typed(null, null, (Piles, piles));
            var help = Show(read, row ? 0 : -1);
            Assert.Equal(2, help.Sections.Count);
            var words = help.Sections.Last();
            Assert.Equal(("Every column", true), (words.Title, words.Look == FactsLook.Words));
            Assert.NotEmpty(words.Facts);
            Assert.Equal(row ? new[] { "Plan · A", "Section · A" } : new[] { "Plan", "Section" }, words.Sketches.Select(s => s.Caption));
            // A label is a column's words alone where the cell is blank, and its value where it is typed.
            foreach (string text in row ? new[] { "Pile A", "Type P1" }
                : Piles.Columns.Where(c => c.Header != "On key plan").Select(c => c.Header))
                Assert.Contains(Labels(help), l => l.Text == text);
            Fits(help);
            // Properties, with a row and without, holds nothing of them: the row's values alone, or the words for no row.
            var properties = row ? Properties(read)
                : RebarXProperties.Of(read, "piles", new PageSelection(Piles.TableId, "new"), NumberFormatInfo.InvariantInfo);
            Assert.Equal(FactsLook.Values, properties.Look);
            Assert.Empty(properties.Sections.SelectMany(s => s.Sketches));
            Assert.All(properties.Sections, s => Assert.Null(s.Title));
            if (row) Assert.Equal("Pile A", properties.Title);
            else Assert.Equal(("Properties", "Select a pile to see its properties."), (properties.Title, properties.None));
        }

        [Fact]
        public void Every_pile_in_the_case_workbooks_fits()
        {
            foreach (int number in Enumerable.Range(1, 21))
            {
                var read = RebarXPropertiesTests.Case(number).Current;
                for (int i = 0; i < read.Reads[Piles].Snapshot.Rows.Count; i++) Fits(Show(read, i));
            }
        }

        private static void Fits(FactsBody body)
        {
            var width = SheetFont.Width(SheetFont.Read(out _));
            Assert.Equal(2, body.Sections.Last().Sketches.Count);
            foreach (var sketch in body.Sections.Last().Sketches)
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
