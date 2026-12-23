using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>The spiral's flat turns at its ends (#1892), its words for them (#1374) and its splice in its detail (#1777).</summary>
    public sealed class SpiralWindingTests
    {
        // A 1,200 mm pile whose spiral is given, H12 where the rows say no other bar.
        private static PileTypeSchedule Type(double cage, SpiralEndTurns ends, params (double From, double To, double Bar, double Pitch)[] spiral)
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, double.NaN, 30, 100, cover: 75, projection: 40, embedment: 75, bottomCover: 100, spiralEndTurns: ends),
                new[] { new PileTypeRow(0, "P1", 1200, 75, cage, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 12, 25) },
                spiral.Select((z, i) => new SpiralZoneRow(i, "P1", z.From, z.To, z.Bar, z.Pitch)).ToArray(),
                new[] { new RingZoneRow(0, "P1", 0, cage, 20, 2000) }, new PileRow[0]);
            return PileSchedule.Build(project).Types.Single();
        }

        private static CageZone[] Zones(PileTypeSchedule type) => type.Zones.Where(z => z.Table == PileTables.Spiral).ToArray();

        private static Primitive[] Details(PileTypeSchedule type, int zone, string layer)
            => DetailsScene.Draw(type, new[] { new DetailItem(DetailKind.Spiral, type.SpiralZones[zone], 1000) }, 10, "v1").Layers.Single(l => l.Id == layer).Primitives.ToArray();

        [Theory]
        [InlineData(9000.0, 150.0, 12.0, 48.0)]
        [InlineData(9000.0, 100.0, 12.0, 48.0)]
        [InlineData(9000.0, 75.0, 12.0, 37.5)]           // no further apart than half the pitch
        [InlineData(9000.0, 135.0, 16.0, 64.0)]
        [InlineData(6040.0, 300.0, 10.0, 40.0)]
        public void TheFlatTurns_StandAtTheSpiralsEnds_AndTheRestKeepsThePitch(double cage, double pitch, double bar, double apart)
        {
            PileTypeSchedule type = Type(cage, SpiralEndTurns.OneAndAHalf, (0, cage, bar, pitch));
            IReadOnlyList<SpiralHalf> halves = SpiralWinding.Of(type, Zones(type).Single());

            // One bar from 75 mm under the head to the cage's end: each half turn starts where the one before it ends, front and back in turn.
            Assert.Equal(75, halves[0].From, 6);
            Assert.Equal(cage, halves[halves.Count - 1].To, 6);
            for (int i = 1; i < halves.Count; i++)
            {
                Assert.Equal(halves[i - 1].To, halves[i].From, 6);
                Assert.Equal(halves[i - 1].Points[halves[i - 1].Points.Count - 1].X, halves[i].Points[0].X, 6);
            }
            Assert.All(halves.Select((h, i) => (h, i)), t => Assert.Equal(t.i % 2 == 0, t.h.Front));
            Assert.All(halves, h => Assert.Equal((-h.From, -h.To), (Math.Round(h.Points[0].Y, 6), Math.Round(h.Points[h.Points.Count - 1].Y, 6)), new Close()));

            double Drop(SpiralHalf h) => Math.Round(h.To - h.From, 6);
            SpiralHalf[] top = halves.Take(3).ToArray(), toe = halves.Skip(halves.Count - 3).ToArray(), rest = halves.Skip(3).Take(halves.Count - 6).ToArray();
            Assert.All(top.Concat(toe), h => Assert.Equal((apart / 2, false), (Drop(h), h.AtPitch)));
            // The turn under the top's flat ones takes what the pitch leaves, from half of it to one and a half; every other keeps it.
            Assert.All(rest.Take(2), h => Assert.InRange(Drop(h), pitch / 4 - 1e-6, 3 * pitch / 4 + 1e-6));
            Assert.All(rest.Skip(2), h => Assert.Equal((pitch / 2, true), (Drop(h), h.AtPitch)));
        }

        private sealed class Close : IEqualityComparer<(double, double)>
        {
            public bool Equals((double, double) a, (double, double) b) => Math.Abs(a.Item1 - b.Item1) < 1e-5 && Math.Abs(a.Item2 - b.Item2) < 1e-5;
            public int GetHashCode((double, double) p) => 0;
        }

        [Fact]
        public void OnlyTheSpiralsOwnEnds_HaveFlatTurns_AndNoneInSettingsDrawsNone()
        {
            var zones = new[] { (0.0, 3000.0, 12.0, 100.0), (3000.0, 6000.0, 12.0, 150.0), (6000.0, 9000.0, 12.0, 100.0) };
            PileTypeSchedule type = Type(9000, SpiralEndTurns.OneAndAHalf, zones);
            int[] Flat(CageZone z) { var h = SpiralWinding.Of(type, z); return new[] { h.Take(3).Count(x => !x.AtPitch), h.Skip(h.Count - 3).Count(x => !x.AtPitch) }; }
            Assert.Equal(new[] { 3, 0 }, Flat(Zones(type)[0]));
            Assert.Equal(new[] { 0, 0 }, Flat(Zones(type)[1]));
            Assert.Equal(3, Flat(Zones(type)[2])[1]);
            Assert.Equal(new[] { "+1.5 TURNS AT TOP", null, "+1.5 TURNS AT TOE" }, Zones(type).Select(SpiralWinding.Words));

            type = Type(9000, SpiralEndTurns.None, zones);
            Assert.All(Zones(type).SelectMany(z => SpiralWinding.Of(type, z)), h => Assert.True(h.AtPitch));
            Assert.All(Zones(type), z => Assert.Null(SpiralWinding.Words(z)));
        }

        [Theory]
        [InlineData(SpiralEndTurns.OneAndAHalf, "+1.5 TURNS AT TOP AND TOE")]
        [InlineData(SpiralEndTurns.None, null)]
        public void ASpiralsDetail_SaysItsExtraTurns_UnderItsMarks(SpiralEndTurns ends, string words)
        {
            PileTypeSchedule type = Type(9000, ends, (0, 9000, 12, 150));
            Label[] texts = Details(type, 0, "details.texts").Cast<Label>().ToArray();
            Assert.Equal(words, texts.SingleOrDefault(l => l.Text.StartsWith("+", StringComparison.Ordinal))?.Text);
            if (words != null) Assert.Equal(texts.Min(l => l.Anchor.Y), texts.Single(l => l.Text == words).Anchor.Y);
        }

        [Fact]
        public void ASpiralsDetail_DrawsOneSplice_AsLongAsTheSchedulesLap()
        {
            PileTypeSchedule type = Type(9000, SpiralEndTurns.OneAndAHalf, (0, 9000, 12, 150));
            CageZone zone = Zones(type).Single();
            double lap = zone.SpiralLap.Value, radius = type.Bars.First(b => b.Mark == zone.Marks[0]).A.Value / 2;
            Polyline[] lines = Details(type, 0, "details").Cast<Polyline>().ToArray();
            Assert.Equal(7, lines.Length);
            Polyline splice = lines[6];
            // Seen from the side, a lap round the front covers less than its length: twice r sin(lap / 2r).
            Assert.Equal(2 * radius * Math.Sin(lap / (2 * radius)) / 1000, splice.Bounds.Width, 6);
            Assert.Equal((LineKind.Solid, 1.2), (splice.Stroke.Kind, Math.Round(splice.Stroke.Width, 9)));
            // It runs beside the first front half, two bars over it: a bar's width between them.
            Point2 middle = splice.Points[6], under = lines[0].Points[6];
            Assert.Equal(under.X, middle.X, 6);
            Assert.Equal(0.024, middle.Y - under.Y, 6);
            Label words = Details(type, 0, "details.texts").Cast<Label>().Single(l => l.Text.StartsWith("LAP", StringComparison.Ordinal));
            Assert.Equal($"LAP {lap:0} mm ({lap / 12:0.##}d)", words.Text);
            Assert.True(words.Anchor.Y > lines[0].Points[0].Y);
        }

        [Fact]
        public void ALapAtItsLeast_GoesWithoutDiameters_AndAZoneOfOnePieceHasNoSplice()
        {
            // The note writes an H6's blank lap by its rule and the minimum, so the detail writes the length alone.
            PileTypeSchedule thin = Type(9000, SpiralEndTurns.OneAndAHalf, (0, 9000, 6, 150));
            Assert.Equal(300, Zones(thin).Single().SpiralLap);
            Assert.Contains("LAP 300 mm", Details(thin, 0, "details.texts").Cast<Label>().Select(l => l.Text));

            PileTypeSchedule one = Type(9000, SpiralEndTurns.OneAndAHalf, (0, 300, 12, 150), (300, 9000, 12, 100));
            Assert.Null(Zones(one)[0].SpiralLap);
            Assert.DoesNotContain(Details(one, 0, "details.texts").Cast<Label>(), l => l.Text.StartsWith("LAP", StringComparison.Ordinal));
            Assert.Equal(6, Details(one, 0, "details").Length);
        }

        [Fact]
        public void AZoneTooShortForItsTurns_ClosesThemUp()
        {
            PileTypeSchedule type = Type(3000, SpiralEndTurns.OneAndAHalf, (0, 2950, 12, 100), (2950, 3000, 12, 150));
            IReadOnlyList<SpiralHalf> halves = SpiralWinding.Of(type, Zones(type)[1]);
            Assert.Equal(5, halves.Count);
            Assert.Equal((2950.0, 3000.0), (halves[0].From, Math.Round(halves[4].To, 6)));
            Assert.All(halves, h => Assert.Equal(10, h.To - h.From, 6));
        }

        [Fact]
        public void AShortColumn_DrawsTheSpiralsInFewerTurns_BeforeItLeavesAnyDetailOut()
        {
            // A 1,500 mm pile with two spiral zones and a ring: at three turns the details pass the column.
            var project = new PileProject(new PilePreferences(12000, 60, 60, 30, 100, cover: 75, projection: 40, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", 1500, 75, 6000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 300), new SpiralZoneRow(1, "P1", 3000, 6000, 12, 350) },
                new[] { new RingZoneRow(0, "P1", 0, 6000, 20, 2000) }, new PileRow[0]);
            PileTypeSchedule type = PileSchedule.Build(project).Types.Single();
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            int[] drawn = PileBottomTests.Sheet(type).Viewports.Where(v => v.Id.StartsWith("details-", StringComparison.Ordinal))
                .SelectMany(v => v.Scene.Layers.Single(l => l.Id == "details").Primitives.OfType<Polyline>().GroupBy(l => l.Entity)).Select(g => g.Count()).ToArray();
            Assert.Equal(2, drawn.Length);
            Assert.All(drawn, n => Assert.InRange(n, 4, 5));      // three or four half turns, and the splice
        }
    }
}
