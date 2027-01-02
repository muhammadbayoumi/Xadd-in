using System;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>Legend entries are drawn from the labels of this sheet alone.</summary>
    public class SheetLegendTests
    {
        private static readonly PileTypeSchedule Type = RebarXSheet2Tests.Schedule().Types.Single();
        private static Scene View(params string[] texts)
        {
            var labels = texts.Select(s => new Label(default(EntityRef), new Point2(0, 0), s, 1, SizeUnit.Paper,
                LabelAlignment.BottomLeft, 0, SheetRoles.Text)).ToArray();
            return new Scene(new Point2(0, 0), new[] { new Layer("view", SheetRoles.Text, labels, 0) }, 1, "v");
        }

        /// <summary>Each optional row disappears with its source label.</summary>
        [Theory]
        [InlineData("12 H25", "12 H25", "BARS: NUMBER, STEEL, SIZE mm")]
        [InlineData("13\u00D72H32", "13\u00D72H32", "BUNDLES \u00D7 BARS IN EACH, STEEL, SIZE mm")]
        [InlineData("@150", "@", "SPACING OR PITCH, CENTRES, mm")]
        [InlineData("48d", "48d", "48 \u00D7 NOMINAL BAR SIZE d (BS 8666)")]
        [InlineData("L = 500", "L", "CUT LENGTH, mm")]
        [InlineData("B = 5 A = 6 B = 7", "A, B", "SHAPE DIMENSIONS (BS 8666), mm")]
        [InlineData("(01) 12 H25", "(01)", "BAR MARK")]
        [InlineData("CAP TOP 0.425", "0.425", "LEVEL, m")]
        [InlineData("TOE \u221221.500", "\u221221.500", "LEVEL, m")]
        public void FromView(string text, string symbol, string meaning)
        {
            var none = Array.Empty<string>();
            var entry = Assert.Single(SheetLegend.Of(Type, new[] { View(text) }, none), e => e.Symbol == symbol);
            Assert.Equal(meaning, entry.Meaning);
            Assert.Equal(meaning == "LEVEL, m", entry.Level);
            Assert.DoesNotContain(SheetLegend.Of(Type, new[] { View("OTHER") }, none), e => e.Symbol == symbol);
        }

        /// <summary>The end of a decimal is not a number of bars, and brackets inside a text are not a bar mark.</summary>
        [Theory]
        [InlineData("1.25 H25")]
        [InlineData("SECTION (2)")]
        public void NotASymbol(string text)
        {
            var entries = SheetLegend.Of(Type, new[] { View(text) }, Array.Empty<string>());
            Assert.Equal(new[] { "NTS", "REV", "CHK", "APP", "NO." }, entries.Select(e => e.Symbol));
        }

        [Theory]
        [InlineData("N-01", " (NOTE 2)")]
        [InlineData("N-02", " (NOTE 2)")]
        [InlineData("N-03", "")]
        public void BarAndBundlePointersFollowSteel(string off, string pointer)
        {
            var schedule = RebarXSheet2Tests.Schedule();
            var type = schedule.Types.Single();
            var notes = SheetNotes.Lines(type, schedule.Preferences, new[] { "H: STEEL" }, print: id => id != off);
            var entries = SheetLegend.Of(type, new[] { View("12 H25", "13\u00D72H32") }, notes);
            Assert.Equal("BARS: NUMBER, STEEL" + pointer + ", SIZE mm", entries[0].Meaning);
            Assert.Equal("BUNDLES \u00D7 BARS IN EACH, STEEL" + pointer + ", SIZE mm", entries[1].Meaning);
        }

        /// <summary>Continuation lines do not count toward the steel note number.</summary>
        [Fact]
        public void Steel()
        {
            var entries = SheetLegend.Of(Type, new[] { View("12 H25", "13\u00D72H32"), View("4 R12") },
                new[] { "ONE", " CONTINUED", "TWO", "H: STEEL" });
            Assert.Equal("BARS: NUMBER, STEEL (NOTE 3), SIZE mm", entries[0].Meaning);
            Assert.Equal("BUNDLES \u00D7 BARS IN EACH, STEEL (NOTE 3), SIZE mm", entries[1].Meaning);
        }

        /// <summary>Different cut-offs give levels, but not where the user chose depths (#1739).</summary>
        [Theory]
        [InlineData(VaryingLevels.HighestToLowest, "0.425", true)]
        [InlineData(VaryingLevels.CutOffAndToe, "0.425", false)]
        [InlineData(VaryingLevels.FromCutOff, "+0.425", true)]
        [InlineData(VaryingLevels.FromCutOff, "\u00B10.000", true)]
        public void Different_cut_offs(VaryingLevels way, string text, bool level)
        {
            var type = RebarXSheet2Tests.Schedule(new[] { new PileRow(0, "A", "P1", 0, 0, -2, -20),
                new PileRow(1, "B", "P1", 3, 0, -3, -21) }).Types.Single().WithLevels(way);
            Assert.Null(type.CutOff);
            Assert.Equal(level ? new[] { text } : new string[0],
                SheetLegend.Of(type, new[] { View(text) }, Array.Empty<string>()).Where(e => e.Level).Select(e => e.Symbol));
        }

        /// <summary>The schedule and lists explain only the notes and common blocks.</summary>
        [Fact]
        public void NoViews()
        {
            var entries = SheetLegend.Of(Type, Array.Empty<Scene>(), new[] { "LAP 43.75d" });
            Assert.Equal(new[] { "43.75d", "NTS", "REV", "CHK", "APP", "NO." }, entries.Select(e => e.Symbol));
            Assert.Equal(new[] { "43.75 \u00D7 NOMINAL BAR SIZE d (BS 8666)", "NOT TO SCALE", "REVISION", "CHECKED",
                "APPROVED", "NUMBER" }, entries.Select(e => e.Meaning));
        }

        /// <summary>Both columns clear their right edges with the longest entries.</summary>
        [Fact]
        public void Room()
        {
            var view = View("99 H40", "99\u00D74H40", "@", "43.75d", "L = 1", "E = 1 D = 1 C = 1 B = 1 A = 1", "(999)", "\u2212127.500");
            var entries = SheetLegend.Of(Type, new[] { view }, Enumerable.Repeat("NOTE", 11).Append("H: STEEL").ToArray());
            Assert.Equal(13, SheetLegend.Most);
            Assert.Equal(SheetLegend.Most, entries.Count);
            Assert.All(entries.Take(2), e => Assert.Contains("(NOTE 12)", e.Meaning));
            Assert.Equal("A, B, C, D, E", entries[5].Symbol);
            var box = new Bounds(0, 0, SheetSize.A1.TitleColumnWidth, SheetBlockContent.LegendHeightMm(entries.Count));
            var labels = SheetBlockContent.Legend(box, entries).OfType<Label>().ToArray();
            var width = SheetFont.Width(SheetFont.Read(out _));
            for (int i = 0; i < labels.Length; i++)
            {
                var label = labels[i];
                double edge = i % 2 == 0 ? labels[i + 1].Anchor.X - 1 : box.MaxX - 1.5;
                Assert.True(label.Anchor.X + width(label.Text) * label.Em <= edge, label.Text);
            }
        }
    }
}
