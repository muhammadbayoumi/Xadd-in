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
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>No word of a drawing stands on the frame's centring marks, top or bottom, on sheets 2 and 3 (#2082, #1875).</summary>
    public class CentringMarksTests
    {
        // A1 lies 841 by 594 mm: the marks stand at 420.5 and end 10 mm inside the frame, itself 10 mm inside the sheet.
        private const double Middle = 420.5, Top = 594 - 20, Bottom = 20;

        // The 1 mm asked for, less the drawings' rounding.
        private const double Clear = 0.99;

        private static readonly TrueTypeFont Font =
            new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        // A word's box at the bottom mark's height, from so far left of the mark to so far right of it.
        private static Bounds Word(double left, double right) => new Bounds(Middle - left, Bottom - 5, Middle + right, Bottom - 1);

        [Fact]
        public void NoMove_WhereNoWordStandsAtAMark()
        {
            Assert.Equal(0, CentringMarks.Move(SheetSize.A1, new Bounds[0], 50, 50));
            Assert.Equal(0, CentringMarks.Move(SheetSize.A1, new[] { Word(30, -1), Word(-1, 30) }, 50, 50));
            // Between the marks, 1 mm and more past their ends.
            Assert.Equal(0, CentringMarks.Move(SheetSize.A1, new[] { new Bounds(Middle - 20, Bottom + 1, Middle + 20, Top - 1) }, 50, 50));
        }

        [Theory]
        [InlineData(Bottom - 5, Bottom - 1)]
        [InlineData(Bottom + 0.5, Bottom + 4)]
        [InlineData(Top + 1, Top + 5)]
        [InlineData(Top - 4, Top - 0.5)]
        public void AWordAtEitherMark_MovesTheShorterWay_To1MmClear(double low, double high)
        {
            Assert.Equal(-5, CentringMarks.Move(SheetSize.A1, new[] { new Bounds(Middle - 20, low, Middle + 4, high) }, 50, 50), 6);
            Assert.Equal(5, CentringMarks.Move(SheetSize.A1, new[] { new Bounds(Middle - 4, low, Middle + 20, high) }, 50, 50), 6);
        }

        [Fact]
        public void TheOtherWay_WhereThereIsNoRoom_AndNotAtAll_WhereNeitherSideHasIt()
        {
            Assert.Equal(21, CentringMarks.Move(SheetSize.A1, new[] { Word(20, 4) }, 4.9, 50), 6);
            Assert.Equal(-5, CentringMarks.Move(SheetSize.A1, new[] { Word(20, 4) }, 5, 50), 6);
            Assert.Equal(0, CentringMarks.Move(SheetSize.A1, new[] { Word(20, 4) }, 4.9, 20.9));
        }

        [Fact]
        public void AMoveThatPutsAnotherWordOnTheMark_IsPassedOver()
        {
            // The first asks for 5 to the left, where the second, 3 to 12 mm right of the mark, would stand on it: 13 to the left clears both.
            Assert.Equal(-13, CentringMarks.Move(SheetSize.A1, new[] { Word(30, 4), Word(-3, 12) }, 50, 50), 6);
        }

        [Fact]
        public void OfAView_ItsLevelWordsCount_AndNoTurnedOne()
        {
            Viewport View(Primitive drawn) => Viewport.PaperSpace("v", new Scene(new Point2(0, 0), new[] { new Layer("l", "text", new[] { drawn }, 0) }, 1, "1"), SheetSize.A1);
            Label Words(double angle) => new Label(default(EntityRef), new Point2(Middle, Bottom - 4), "WORDS", 3.5, SizeUnit.Paper, LabelAlignment.Centre, angle, "text");
            Assert.NotEqual(0, CentringMarks.Move(SheetSize.A1, new[] { View(Words(0)) }, 50, 50));
            Assert.Equal(0, CentringMarks.Move(SheetSize.A1, new[] { View(Words(Math.PI / 2)) }, 50, 50));
        }

        // The main bars' runs and the spirals' zones equal in length, the spirals 5 mm further apart in each zone.
        private static PileTypeSchedule Pile(double diameter, double cage, int runs, int zones, int rings, double stock = 12000)
        {
            double At(int i, int n) => Math.Round(cage * i / n);
            return RebarXSheet2Tests.Type(diameter, cage,
                Enumerable.Range(0, runs).Select(i => new LongitudinalZoneRow(i, "P1", At(i, runs), At(i + 1, runs), 12 + 2 * (i % 3), i % 2 == 0 ? 25 : 20)).ToArray(),
                Enumerable.Range(0, zones).Select(i => new SpiralZoneRow(i, "P1", At(i, zones), At(i + 1, zones), 12, 200 + 5 * i)).ToArray(), 1500,
                Enumerable.Range(0, rings).Select(i => new RingZoneRow(i, "P1", cage * i / rings, cage * (i + 1) / rings, 20, 1500 + 250 * i)).ToArray(), stock: stock);
        }

        private static PlatformSheet Sheet3(PileTypeSchedule type, int page = 0)
            => RebarXSheet3.Of(SheetSize.A1, type, new TitleBlock("[Legal owner]", "[Project]", "[Client]", "[AB]", "[CD]", "[EF]", TitleBlock.DefaultStatus, "PRJ-RX", null),
                               new[] { "NOTE" }, new Party[0], new Revision[0], new Reference[0], null, RebarXSheet3.SheetsOf(SheetSize.A1, type), "v1", new List<string>().AddRange, page: page);

        // The level words of the sheet's drawings that stand on a mark, measured in the PDF's font.
        private static IEnumerable<string> OnAMark(PlatformSheet sheet)
            => from view in sheet.Viewports
               where view.Id != RebarXSheet2.PaperId
               from drawn in view.Scene.Layers.SelectMany(l => l.Primitives)
               from words in (drawn is Dimension line ? line.Parts(view.Transform.View) : drawn is ArcDimension arc ? arc.Parts(view.Transform.View) : new[] { drawn }).OfType<Label>()
               where words.Angle == 0
               let box = RebarXSheet2Tests.OnPaper(view, words, Font)
               where box.MinX < Middle + Clear && box.MaxX > Middle - Clear && (box.MinY < Bottom + Clear || box.MaxY > Top - Clear)
               select view.Id + " \u00AB" + words.Text + "\u00BB " + box;

        [Theory]
        [InlineData(850, 12000, 3, 3, 1)]
        [InlineData(850, 12000, 3, 3, 3)]
        [InlineData(1000, 9000, 3, 1, 3)]
        [InlineData(900, 9000, 3, 3, 1)]
        [InlineData(1200, 9000, 1, 3, 1)]
        public void Sheet2_NoWordStandsOnAMark(double diameter, double cage, int runs, int zones, int rings)
            => Assert.Empty(OnAMark(PileBottomTests.Sheet(Pile(diameter, cage, runs, zones, rings))));

        [Theory]
        [InlineData(1100, 9000, 2, 7, 1)]
        [InlineData(1100, 12000, 2, 7, 1)]
        [InlineData(1000, 9000, 1, 12, 3)]
        public void Sheet3_NoWordStandsOnAMark(double diameter, double cage, int runs, int zones, int rings)
            => Assert.Empty(OnAMark(Sheet3(Pile(diameter, cage, runs, zones, rings))));

        // A chain's words once pushed every letter down the pile and under its toe, and the sheet was refused (#3114).
        [Theory]
        [InlineData(6000, 13)]
        [InlineData(6000, 16)]
        [InlineData(9000, 14)]
        [InlineData(12000, 12)]
        [InlineData(20000, 16)]
        public void SectionLetters_StayBesideTheirLines_WithManySpiralZones(double cage, int zones)
        {
            // Keep all zones visible in the first pile and test internal splices in the second.
            CheckLetters(Pile(850, cage, 1, zones, 1, stock: 24000), cage, zones);
            CheckLetters(Pile(850, cage, 3, zones, 1), cage, 1);
        }

        private static void CheckLetters(PileTypeSchedule type, double cage, int minimum)
        {
            Viewport view = PileBottomTests.Sheet(type).Find(RebarXSheet2.ElevationId);
            Label[] texts = view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToArray();
            double Paper(double y) => view.Transform.ToPaper(new Point2(0, y)).Y;
            var cuts = PileSections.CutsOf(type);
            Assert.True(cuts.Count >= minimum, cuts.Count + " cuts");
            foreach (SectionCut cut in cuts)
            {
                Label[] letters = texts.Where(l => l.Text == cut.Letter).ToArray();
                Assert.Equal(2, letters.Length);
                Assert.All(letters, l => Assert.InRange(Math.Abs(Paper(l.Anchor.Y) - Paper(-cut.At / 1000)), 0, 6));
                Assert.All(letters, l => Assert.True(Paper(l.Anchor.Y) > Paper(-cage / 1000), cut.Letter + " under the foot"));
            }
            // The words of the column beside the letters keep clear of them.
            double beside = -(type.Row.Diameter / 2 + 11 * view.Transform.Ratio) / 1000;
            foreach (Label words in texts.Where(l => l.Angle != 0 && l.Anchor.X > beside))
                foreach (Label letter in texts.Where(l => l.Anchor.X < 0 && cuts.Any(c => c.Letter == l.Text)))
                    Assert.True(Math.Abs(Paper(words.Anchor.Y) - Paper(letter.Anchor.Y)) >= SheetFont.PrintedMm(words.Text) * words.Size / RebarXSheet2.TextMm / 2 + 2.9,
                                letter.Text + " on " + words.Text);
        }

        [Theory]
        [InlineData(850)]
        [InlineData(900)]
        [InlineData(1000)]
        [InlineData(1100)]
        public void NoWordStandsOnAMark_OverASweep(double diameter)
        {
            int third = 0;
            foreach (double cage in new double[] { 9000, 12000 })
                foreach (int runs in new[] { 1, 2, 3 })
                    foreach (int zones in new[] { 1, 3, 7, 12 })
                    {
                        PileTypeSchedule type = Pile(diameter, cage, runs, zones, 1 + 2 * (zones % 2));
                        Assert.Empty(OnAMark(PileBottomTests.Sheet(type)));
                        if (!RebarXSheet3.Needed(SheetSize.A1, type)) continue;
                        third++;
                        for (int page = 0; page < RebarXSheet3.Count(SheetSize.A1, type); page++) Assert.Empty(OnAMark(Sheet3(type, page)));
                    }
            Assert.InRange(third, 12, 24);
        }
    }
}
