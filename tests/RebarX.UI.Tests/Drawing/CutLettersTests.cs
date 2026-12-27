using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>The cuts' letters beside sheet 2's elevation: on the left over their own marks or not at all, on the right each one (#1910).</summary>
    public class CutLettersTests
    {
        private static readonly TrueTypeFont Font =
            new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        private static double[] Even(double cage, int zones) => Enumerable.Range(1, zones - 1).Select(i => Math.Round(cage * i / zones)).ToArray();

        // A pile whose main bars and spirals change at these depths, mm.
        private static PileTypeSchedule Pile(double diameter, double cage, double[] bars, double[] spirals, double? cap = 1500)
        {
            double[] b = new[] { 0.0 }.Concat(bars).Concat(new[] { cage }).ToArray(), s = new[] { 0.0 }.Concat(spirals).Concat(new[] { cage }).ToArray();
            return RebarXSheet2Tests.Type(diameter, cage,
                Enumerable.Range(0, b.Length - 1).Select(i => new LongitudinalZoneRow(i, "P1", b[i], b[i + 1], 12 + 2 * (i % 3), i % 2 == 0 ? 25 : 20)).ToArray(),
                Enumerable.Range(0, s.Length - 1).Select(i => new SpiralZoneRow(i, "P1", s[i], s[i + 1], 12, 200 + 5 * i)).ToArray(), cap,
                new[] { new RingZoneRow(0, "P1", 0, cage, 20, 1500) });
        }

        private static Viewport Elevation(PileTypeSchedule type) => PileBottomTests.Sheet(type).Find(RebarXSheet2.ElevationId);

        private static IEnumerable<Label> Texts(Viewport view)
            => view.Scene.Layers.SelectMany(l => l.Primitives).SelectMany(p => p is Dimension line ? line.Parts(view.Transform.View) : new[] { p }).OfType<Label>();

        private static Label[] Letters(Viewport view, bool left)
            => Texts(view).Where(l => l.Text.Length == 1 && l.Text[0] >= 'A' && l.Text[0] <= 'Z' && l.Anchor.X < 0 == left).OrderByDescending(l => l.Anchor.Y).ToArray();

        private static string Names(IEnumerable<Label> letters) => string.Concat(letters.Select(l => l.Text));

        // Three cuts within 1 m of the toe of a 30 m cage.
        private static PileTypeSchedule Crowded() => Pile(1200, 30000, new[] { 29400.0 }, new[] { 29100.0, 29600.0 }, 700);

        [Fact]
        public void WhereCutsAreClose_TheLeftKeepsTheLettersOverTheirMarks_AndTheRightEveryOne()
        {
            Viewport view = Elevation(Crowded());
            Assert.Equal("A", Names(Letters(view, true)));
            Assert.Equal("ABCD", Names(Letters(view, false)));
        }

        [Fact]
        public void WhereCutsStandApart_BothSidesKeepEveryLetter()
        {
            foreach (PileTypeSchedule type in new[] { Pile(600, 1500, new double[0], new[] { 750.0 }), Pile(1200, 18000, new[] { 10000.0 }, new[] { 3000.0, 15000.0 }) })
            {
                string all = string.Concat(PileSections.CutsOf(type).Select(c => c.Letter));
                Viewport view = Elevation(type);
                Assert.Equal(all, Names(Letters(view, true)));
                Assert.Equal(all, Names(Letters(view, false)));
            }
        }

        [Fact]
        public void EachLeftLetterStandsOverItsMark_AndOneIsLeftOutOnlyWhereItCannot()
        {
            int written = 0, moved = 0, struck = 0;
            // Zones equal in length, and then three changes at steps of 150 mm to 2 m up from the toe.
            var piles = (from cage in new double[] { 1500, 3000, 6000, 30000 } from bars in new[] { 1, 2, 3, 4 } from spirals in new[] { 1, 2, 3 }
                         select (Cage: cage, Bars: Even(cage, bars), Spirals: Even(cage, spirals)))
                .Concat(from cage in new double[] { 12000, 30000 } from step in new double[] { 150, 300, 450, 600, 900, 1200, 1500, 2000 }
                        select (Cage: cage, Bars: new[] { cage - 2 * step }, Spirals: new[] { cage - 3 * step, cage - step }))
                // One short zone in the middle of a long cage, whose cut stands alone, close under the zone's line.
                .Concat(from zone in new double[] { 200, 300, 400, 500, 700, 1000 } select (Cage: 30000.0, Bars: new double[0], Spirals: new[] { 15000, 15000 + zone })).ToArray();
            foreach (var pile in piles)
            {
                PileTypeSchedule type = Pile(900, pile.Cage, pile.Bars, pile.Spirals);
                Viewport view = Elevation(type);
                Dictionary<string, Label> left = Letters(view, true).ToDictionary(l => l.Text), right = Letters(view, false).ToDictionary(l => l.Text);
                IReadOnlyList<SectionCut> cuts = PileSections.CutsOf(type);
                Assert.Equal(cuts.Select(c => c.Letter), right.Keys.OrderBy(k => k, StringComparer.Ordinal));
                double[] marks = cuts.Select(c => Paper(view, c)).ToArray(), lines = LevelLines(view);
                // Both marks of each cut are drawn at its depth, whatever happens to its letters.
                foreach (double mark in marks) Assert.Equal(2, Drawn(view, "section-cut").Count(l => Math.Abs(l.MinY - mark) < 1e-3));
                // The right letters stand apart, in the cuts' order.
                double[] down = cuts.Select(c => view.Transform.ToPaper(right[c.Letter].Anchor).Y).ToArray();
                for (int i = 1; i < down.Length; i++) Assert.True(down[i - 1] - down[i] > 5, pile.Cage + " mm, " + cuts[i].Letter);
                for (int i = 0; i < cuts.Count; i++)
                {
                    string at = pile.Cage + " mm, " + string.Join("/", pile.Bars) + " and " + string.Join("/", pile.Spirals) + ", " + cuts[i].Letter;
                    bool aside = Math.Abs(view.Transform.ToPaper(right[cuts[i].Letter].Anchor).Y - marks[i]) > 1e-3;
                    bool through = lines.Any(l => l > marks[i] + 1e-3 && l < marks[i] + 4.8 - 1e-3);
                    Assert.True(left.ContainsKey(cuts[i].Letter) == (!aside && !through), at);
                    if (aside) moved++;
                    else if (through) struck++;
                    if (!left.TryGetValue(cuts[i].Letter, out Label letter)) continue;
                    written++;
                    Bounds box = RebarXSheet2Tests.OnPaper(view, letter, Font);
                    Assert.True(Math.Abs(view.Transform.ToPaper(letter.Anchor).Y - marks[i]) < 1e-3, at + " is off its mark");
                    Assert.DoesNotContain(marks.Concat(lines), y => y > box.MinY + 1.25 && y < box.MaxY);
                }
            }
            Assert.True(written > 40 && moved > 5 && struck > 1, written + " written, " + moved + " moved, " + struck + " struck");
        }

        // The strokes of a layer on the sheet, mm.
        private static IEnumerable<Bounds> Drawn(Viewport view, string layer)
            => view.Scene.Layers.Single(l => l.Id == layer).Primitives.Where(p => !(p is Label)).Select(p => Bounds.Of(new[]
            {
                view.Transform.ToPaper(new Point2(p.Bounds.MinX, p.Bounds.MinY)), view.Transform.ToPaper(new Point2(p.Bounds.MaxX, p.Bounds.MaxY)),
            }));

        // The heights of the level lines that run through the left letters' place, 4.25 mm off the pile's face.
        private static double[] LevelLines(Viewport view)
        {
            double x = Drawn(view, "section-cut").Min(m => m.MinX) + 6.5 - 4.25;
            return Drawn(view, "annotation").Where(l => l.MaxY - l.MinY < 1e-3 && l.MinX < x && l.MaxX > x).Select(l => l.MinY).ToArray();
        }

        // The height of a cut's mark on the sheet, mm.
        private static double Paper(Viewport view, SectionCut cut) => view.Transform.ToPaper(new Point2(0, -cut.At / 1000)).Y;

        [Fact]
        public void NoCallout_StandsOnWhatIsUnderTheFoot()
        {
            var piles = new List<PileTypeSchedule> { Crowded(), Pile(600, 1500, new double[0], new[] { 750.0 }) };
            foreach (double cage in new double[] { 1500, 3000, 6000 })
                foreach (int bars in new[] { 1, 2, 4 })
                    foreach (int spirals in new[] { 1, 2, 3 }) piles.Add(Pile(900, cage, Even(cage, bars), Even(cage, spirals)));
            foreach (PileTypeSchedule type in piles)
            {
                Viewport view = Elevation(type);
                var texts = Texts(view).Where(l => l.Angle == 0).Select(l => (l.Text, Box: RebarXSheet2Tests.OnPaper(view, l, Font))).ToArray();
                bool Is(string text, params string[] starts) => starts.Any(s => text.StartsWith(s, StringComparison.Ordinal));
                var foot = texts.Where(t => Is(t.Text, "ELEVATION", "\u00D8", "DETAIL: PILE TOE", "TOE")).ToArray();
                Assert.True(foot.Length >= 3);
                foreach (var callout in texts.Where(t => Is(t.Text, "(", "COVER", "LAP")))
                    Assert.DoesNotContain(foot, f => f.Box.Intersects(callout.Box));
            }
        }
    }
}
