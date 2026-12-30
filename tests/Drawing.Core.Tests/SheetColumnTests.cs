using System;
using System.Linq;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>Column frames and available space in paper millimetres (#2912).</summary>
    public class SheetColumnTests
    {
        private static readonly Bounds Frame = new Bounds(10, 20, 160, 120);
        private static readonly SheetColumnBox Title = new SheetColumnBox("title", "Title", 60);
        private static readonly SheetColumnBox Notes = new SheetColumnBox("notes", "Remarks", 10);

        /// <summary>Eleven 40 mm boxes, 74 mm and 60 mm exactly fill 574 mm.</summary>
        [Fact]
        public void Joined()
        {
            var boxes = Enumerable.Range(1, 11).Select(i => new SheetColumnBox("b" + i, "Box", 40))
                .Append(new SheetColumnBox("plan", "Plan", 74)).Append(Title).ToArray();
            var frame = new Bounds(10, 10, 160, 584);
            var result = new SheetColumn(boxes).Stack(frame);
            Assert.Equal(frame, Assert.Single(result.Rectangles));
            Assert.Equal(boxes, result.Placed.Select(p => p.Box));
            Assert.Equal(new Bounds(10, 10, 160, 70), result.Placed[12].Frame);
            Assert.Equal(new Bounds(10, 544, 160, 584), result.Placed[0].Frame);
            int[] heights = { 544, 504, 464, 424, 384, 344, 304, 264, 224, 184, 144, 70 };
            Assert.Equal(12, result.Lines.Count);
            for (int i = 0; i < heights.Length; i++)
            {
                double y = heights[i];
                Assert.Equal((new Point2(10, y), new Point2(160, y)), result.Lines[i]);
                Assert.Equal(y, result.Placed[i].Frame.MinY);
                Assert.Equal(y, result.Placed[i + 1].Frame.MaxY);
            }
            Assert.True(result.Free.IsEmpty);
            Assert.Empty(result.LeftOut);
        }

        /// <summary>Three gaps leave 94 mm for two boxes. The filler gets 34 mm.</summary>
        [Fact]
        public void Separate()
        {
            var plan = new SheetColumnBox("plan", "Plan", 5, fills: true);
            var result = new SheetColumn(new[] { plan, Title }, separate: true).Stack(Frame);
            var top = new Bounds(12, 84, 158, 118);
            var bottom = new Bounds(12, 22, 158, 82);
            Assert.Equal(new[] { Frame, top, bottom }, result.Rectangles);
            Assert.Equal(top, result.Placed[0].Frame);
            Assert.Equal(bottom, result.Placed[1].Frame);
            Assert.Empty(result.Lines);
            Assert.True(result.Free.IsEmpty);
        }

        /// <summary>A 35 mm box would leave only 5 mm for the three gaps.</summary>
        [Fact]
        public void SeparateCountsMarginsBeforeFitting()
        {
            var plan = new SheetColumnBox("plan", "Plan", 35);
            var result = new SheetColumn(new[] { plan, Title }, separate: true).Stack(Frame);
            Assert.Equal("Plan", Assert.Single(result.LeftOut));
            Assert.Equal(new Bounds(12, 22, 158, 82), Assert.Single(result.Placed).Frame);
            Assert.Equal(new Bounds(12, 82, 158, 118), result.Free);
        }

        /// <summary>The filler takes the remaining 30 mm even with a recipient.</summary>
        [Fact]
        public void FillingWins()
        {
            var plan = new SheetColumnBox("plan", "Plan", 5, fills: true);
            var result = new SheetColumn(new[] { Notes, plan, Title }, growId: "notes").Stack(Frame);
            Assert.Equal(new Bounds(10, 110, 160, 120), result.Placed[0].Frame);
            Assert.Equal(new Bounds(10, 80, 160, 110), result.Placed[1].Frame);
            Assert.True(result.Free.IsEmpty);
        }

        /// <summary>Free space has one dividing line above the top box.</summary>
        [Theory]
        [InlineData(null)]
        [InlineData("missing")]
        public void FreeAtTop(string growId)
        {
            var result = new SheetColumn(new[] { Notes, Title }, growId: growId).Stack(Frame);
            Assert.Equal(new Bounds(10, 90, 160, 120), result.Free);
            Assert.Equal(new Bounds(10, 80, 160, 90), result.Placed[0].Frame);
            Assert.Equal(new[] { (new Point2(10, 90), new Point2(160, 90)),
                                 (new Point2(10, 80), new Point2(160, 80)) }, result.Lines);
            Assert.Equal(Frame, Assert.Single(result.Rectangles));
        }

        /// <summary>The recipient keeps its identity when renamed.</summary>
        [Fact]
        public void NotesGrows()
        {
            var result = new SheetColumn(new[] { Notes, Title }, growId: "notes").Stack(Frame);
            Assert.Equal(new Bounds(10, 80, 160, 120), result.Placed[0].Frame);
            Assert.Single(result.Lines);
            Assert.True(result.Free.IsEmpty);
        }

        /// <summary>Place the title first, skip a large filler and still try the smaller box above.</summary>
        [Fact]
        public void Overflow()
        {
            var map = new SheetColumnBox("map", "Map", 31);
            var plan = new SheetColumnBox("plan", "Plan", 41, fills: true);
            var result = new SheetColumn(new[] { map, Notes, plan, Title }, growId: "map").Stack(Frame);
            Assert.Equal(new[] { "Map", "Plan" }, result.LeftOut);
            Assert.Equal(new[] { Notes, Title }, result.Placed.Select(p => p.Box));
            Assert.Equal(new Bounds(10, 90, 160, 120), result.Free);
        }

        /// <summary>A box without a name is still reported, by its id.</summary>
        [Theory]
        [InlineData(null)]
        [InlineData(" ")]
        public void Unnamed(string name)
        {
            var result = new SheetColumn(new[] { new SheetColumnBox("map", name, 41), Title }).Stack(Frame);
            Assert.Equal("map", Assert.Single(result.LeftOut));
        }

        /// <summary>Only the perimeter remains.</summary>
        [Fact]
        public void Empty()
        {
            var result = new SheetColumn(Array.Empty<SheetColumnBox>()).Stack(Frame);
            Assert.Equal(Frame, Assert.Single(result.Rectangles));
            Assert.Empty(result.Placed);
            Assert.Empty(result.LeftOut);
            Assert.Empty(result.Lines);
            Assert.True(result.Free.IsEmpty);
        }

        /// <summary>Rounding within a billionth of a millimetre leaves no extra line.</summary>
        [Theory]
        [InlineData(40.0000000005)]
        [InlineData(39.9999999995)]
        public void Tolerance(double height)
        {
            var result = new SheetColumn(new[] { new SheetColumnBox("a", "A", height), Title }).Stack(Frame);
            Assert.Equal(new Bounds(10, 80, 160, 120), result.Placed[0].Frame);
            Assert.Single(result.Lines);
            Assert.True(result.Free.IsEmpty);
        }

        /// <summary>Bad heights identify their box.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void InvalidHeight(double height)
        {
            Assert.Contains("Plan", Assert.Throws<ArgumentException>(() => new SheetColumnBox("p", "Plan", height)).Message);
        }

        /// <summary>Conflicts are diagnosed before fitting.</summary>
        [Fact]
        public void Conflicts()
        {
            var a = new SheetColumnBox("notes", "First", 10, true);
            var b = new SheetColumnBox("other", "Second", 20, true);
            Assert.Contains("notes", Assert.Throws<ArgumentException>(() => new SheetColumn(new[] { a, Notes })).Message);
            string message = Assert.Throws<ArgumentException>(() => new SheetColumn(new[] { a, b })).Message;
            Assert.Contains("First", message);
            Assert.Contains("Second", message);
        }
    }
}
