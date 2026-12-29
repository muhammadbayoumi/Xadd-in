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
            => Type(cage, ends, 1200, 75, spiral);

        private static PileTypeSchedule Type(double cage, SpiralEndTurns ends, double diameter, double cover, params (double From, double To, double Bar, double Pitch)[] spiral)
            => AtJoints(cage, ends, diameter, cover, SpiralAtCageJoint.Lap, spiral);

        private static PileTypeSchedule AtJoints(double cage, SpiralEndTurns ends, double diameter, double cover, SpiralAtCageJoint joint,
                                                params (double From, double To, double Bar, double Pitch)[] spiral)
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, double.NaN, 30, 100, cover: cover, projection: 40, embedment: 75, bottomCover: 100, spiralEndTurns: ends, spiralAtCageJoint: joint),
                new[] { new PileTypeRow(0, "P1", diameter, cover, cage, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 6, 16) },
                spiral.Select((z, i) => new SpiralZoneRow(i, "P1", z.From, z.To, z.Bar, z.Pitch)).ToArray(),
                new[] { new RingZoneRow(0, "P1", 0, cage, 20, 2000) }, new PileRow[0]);
            return PileSchedule.Build(project).Types.Single();
        }

        private static BarPlacement Bar(CageZone zone) => zone.Placements[0];

        private static CageZone[] Zones(PileTypeSchedule type) => type.Zones.Where(z => z.Table == PileTables.Spiral).ToArray();

        private static Primitive[] Details(PileTypeSchedule type, int zone, string layer)
            => DetailsScene.Draw(type, new[] { new DetailItem(DetailKind.Spiral, type.SpiralZones[zone], 1000) }, 10, "v1").Layers.Single(l => l.Id == layer).Primitives.ToArray();

        [Theory]
        [InlineData(1000, 100, 16, 150)]
        [InlineData(1200, 75, 12, 100)]
        [InlineData(600, 100, 16, 200)]
        public void FullPieceAndLap_FollowTheScheduledLengthsAlongTheHelix(double diameter, double cover, double size, double pitch)
        {
            PileTypeSchedule type = Type(9000, SpiralEndTurns.OneAndAHalf, diameter, cover, (0, 9000, size, pitch));
            CageZone zone = Zones(type).Single();
            ScheduleBar bar = zone.Placements.First().Bar;
            double turn = Math.Sqrt(Math.Pow(Math.PI * (bar.A.Value - size), 2) + pitch * pitch);
            double lap = zone.SpiralLap.Value;
            Polyline[] lines = Details(type, 0, "details").Cast<Polyline>().ToArray();
            // A discontinuity in axial level separates the full bar from the following piece in contact.
            int split = Enumerable.Range(1, lines.Length - 1)
                .First(i => Math.Abs(lines[i - 1].Points.Last().Y - lines[i].Points[0].Y) > 1e-8);
            double Drop(int first, int last) => (lines[first].Points[0].Y - lines[last].Points.Last().Y) * 1000;
            Assert.Equal(12000, bar.Length);
            Assert.Equal(bar.Length, Drop(0, split - 1) * turn / pitch, 6);
            Assert.Equal(lap, Drop(split, lines.Length - 1) * turn / pitch, 6);
            Assert.Equal((bar.A.Value - size) / 1000, lines.Take(split).Max(l => l.Bounds.MaxX) - lines.Take(split).Min(l => l.Bounds.MinX), 6);
            Assert.Contains(lines.Take(split), l => l.Stroke.Kind == LineKind.Dashed);
            if (lap > turn / 2)
                Assert.Contains(lines.Skip(split), l => l.Stroke.Kind == LineKind.Dashed);
        }

        [Theory]
        [InlineData(9000.0, 150.0, 12.0, 48.0)]
        [InlineData(9000.0, 100.0, 12.0, 48.0)]
        [InlineData(9000.0, 75.0, 12.0, 37.5)]           // no further apart than half the pitch
        [InlineData(9000.0, 135.0, 16.0, 64.0)]
        [InlineData(6040.0, 300.0, 10.0, 40.0)]
        public void TheFlatTurns_StandAtTheSpiralsEnds_AndTheRestKeepsThePitch(double cage, double pitch, double bar, double apart)
        {
            PileTypeSchedule type = Type(cage, SpiralEndTurns.OneAndAHalf, (0, cage, bar, pitch));
            IReadOnlyList<SpiralHalf> halves = SpiralWinding.Of(type, Bar(Zones(type).Single()));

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

        /// <summary>The last arc reaches the scheduled depth and angle in each side view.</summary>
        [Theory]
        [InlineData("spiral", 9000)]
        [InlineData("toe.spiral", 9000)]
        [InlineData("spiral", 8925)]
        [InlineData("toe.spiral", 8925)]
        [InlineData("head.spiral", 300)]
        public void Side_view_finishes_the_last_half_turn(string layer, double end)
        {
            PileTypeSchedule type = layer == "head.spiral"
                ? Type(9000, SpiralEndTurns.None, (0, end, 12, 200), (end, 9000, 12, 150))
                : Type(9000, SpiralEndTurns.None, (0, end, 12, 200));
            BarPlacement bar = PileScenes.SpiralStretches(type).First().Bar;
            Assert.Equal((75.0, end), (bar.From, bar.To));
            Polyline[] lines = PileBottomTests.Sheet(type).Viewports.Where(v => layer != "spiral" || v.Id == "elevation")
                .SelectMany(v => v.Scene.Layers)
                .Single(l => l.Id == layer).Primitives.OfType<Polyline>().Where(l => l.Entity.Key == bar.Mark).ToArray();
            Polyline last = lines.Last();
            Assert.Equal(-end / 1000, last.Points.Last().Y, 9);
            Assert.Equal(lines[lines.Length - 2].Points.Last(), last.Points.First());
            double halves = (end - bar.From) / 100;
            Assert.Equal((int)halves % 2 == 0 ? LineKind.Solid : LineKind.Dashed, last.Stroke.Kind);
            Assert.Equal(-PileScenes.SpiralRadius(type, bar) * Math.Cos(Math.PI * halves) / 1000, last.Points.Last().X, 9);
        }

        /// <summary>Both stretches meet the scheduled lap joint on the elevation.</summary>
        [Fact]
        public void Spiral_reaches_the_lap_joint()
        {
            PileTypeSchedule type = Type(18000, SpiralEndTurns.None, (0, 18000, 12, 200));
            var bars = PileScenes.SpiralStretches(type).Select(s => s.Bar).ToArray();
            var lines = PileBottomTests.Sheet(type).Viewports.Single(v => v.Id == "elevation").Scene
                .Layers.Single(l => l.Id == "spiral").Primitives.OfType<Polyline>().ToArray();
            int split = SpiralWinding.Of(type, bars[0], 1 / RebarXSheet2.ElevationExaggeration(type)).Count;
            Assert.Equal(-bars[0].To / 1000, lines.Take(split).Last(l => l.Entity.Key == bars[0].Mark).Points.Last().Y, 9);
            Assert.Equal(-bars[1].From / 1000, lines.Skip(split).First(l => l.Entity.Key == bars[1].Mark).Points.First().Y, 9);
        }

        /// <summary>Compare every point with the original full halves at 150 mm pitch.</summary>
        [Theory]
        [InlineData(SpiralEndTurns.None)]
        [InlineData(SpiralEndTurns.OneAndAHalf)]
        public void Whole_halves_and_closed_ends_keep_their_geometry(SpiralEndTurns ends)
        {
            PileTypeSchedule type = Type(9000, ends, (0, 9000, 12, 150));
            BarPlacement bar = Bar(Zones(type).Single());
            var halves = SpiralWinding.Of(type, bar);
            double radius = PileScenes.SpiralRadius(type, bar);
            // Original closed winding has three flat halves at each end and two adjusted halves.
            double[] drops = ends == SpiralEndTurns.None ? Enumerable.Repeat(75d, 119).ToArray()
                : new[] { 24d, 24, 24, 78, 78 }.Concat(Enumerable.Repeat(75d, 115)).Concat(new[] { 24d, 24, 24 }).ToArray();
            Assert.Equal(drops.Length, halves.Count);
            double at = 75;
            for (int i = 0; i < drops.Length; i++)
            {
                bool front = i % 2 == 0;
                double drop = drops[i];
                var turn = Helix.Of(-radius, radius, front ? -at : -at + drop, 2 * drop, 1);
                Assert.Equal((front, at, at + drop, drop == 75), (halves[i].Front, halves[i].From, halves[i].To, halves[i].AtPitch));
                Assert.Equal(front ? turn.Front[0] : turn.Back[0], halves[i].Points);
                at += drop;
            }
        }

        [Fact]
        public void ACageJoint_TakesNoFlatTurns()
        {
            // #1222: an 18 m pile is lifted in two cages, and its one zone is wound in two stretches. The end turns stand at the pile's
            // own head and foot only, and each stretch says the ones it holds.
            PileTypeSchedule type = Type(18000, SpiralEndTurns.OneAndAHalf, (0, 18000, 12, 150));
            Assert.Equal(2, type.Cages.Count);
            BarPlacement[] stretches = PileScenes.SpiralStretches(type).Select(s => s.Bar).ToArray();
            Assert.Equal(2, stretches.Length);
            int[][] flat = stretches.Select(b => SpiralWinding.Of(type, b)).Select(FlatEnds).ToArray();
            Assert.Equal((3, 0, 3), (flat[0][0], flat[0][1], flat[1][1]));
            Assert.Equal(stretches[0].To, SpiralWinding.Of(type, stretches[0]).Last().To, 6);
            Assert.True(SpiralWinding.Of(type, stretches[1])[2].AtPitch);     // the lower one starts at its pitch, after the turn that takes the leftover
            Assert.Equal(new[] { "+1.5 TURNS AT TOP", "+1.5 TURNS AT TOE" }, stretches.Select(b => SpiralWinding.Words(type, b)));
            Assert.Equal("+1.5 TURNS AT TOP AND TOE", SpiralWinding.Words(Zones(type).Single()));

            // On the printed elevation each stretch names only the end that belongs to it.
            Scene elevation = PileBottomTests.Sheet(type).Viewports.Single(v => v.Id == "elevation").Scene;
            var labels = elevation.Layers.SelectMany(l => l.Primitives).OfType<Label>()
                .Where(l => l.Text.Contains(" TURNS")).OrderByDescending(l => l.Anchor.Y);
            Assert.Equal(new[] { (stretches[0].Mark, "+1.5 TURNS AT TOP"), (stretches[1].Mark, "+1.5 TURNS AT TOE") },
                labels.Select(l => (l.Entity.Key, l.Text)));
        }

        [Theory]
        [InlineData(SpiralAtCageJoint.ClosingTurns, SpiralEndTurns.None)]
        [InlineData(SpiralAtCageJoint.LapAndClosingTurns, SpiralEndTurns.None)]
        [InlineData(SpiralAtCageJoint.ClosingTurns, SpiralEndTurns.OneAndAHalf)]
        [InlineData(SpiralAtCageJoint.LapAndClosingTurns, SpiralEndTurns.OneAndAHalf)]
        public void Both_spirals_close_at_the_same_joint_on_the_printed_elevation(SpiralAtCageJoint joint, SpiralEndTurns ends)
        {
            PileTypeSchedule type = AtJoints(18000, ends, 1200, 75, joint, (0, 18000, 12, 150));
            BarPlacement[] bars = PileScenes.SpiralStretches(type).Select(s => s.Bar).ToArray();
            Assert.Equal(2, bars.Length);
            double at = type.Cages[0].To / 1000;
            Viewport elevation = PileBottomTests.Sheet(type).Viewports.Single(v => v.Id == "elevation");
            Polyline[] lines = elevation.Scene.Layers.Single(l => l.Id == "spiral").Primitives.OfType<Polyline>().ToArray();
            int split = SpiralWinding.Of(type, bars[0], 1 / RebarXSheet2.ElevationExaggeration(type)).Count;
            var above = lines.Take(split).Where(l => l.Entity.Key == bars[0].Mark).Reverse().Take(4).ToArray();
            var below = lines.Skip(split).Where(l => l.Entity.Key == bars[1].Mark).Take(4).ToArray();
            Assert.Equal(-at, above[0].Points.Last().Y, 6);
            Assert.Equal(-at, below[0].Points.First().Y, 6);
            // Three short half turns on both sides, followed by a longer half turn.
            double Drop(Polyline l) => l.Points.First().Y - l.Points.Last().Y;
            foreach (var group in new[] { above, below })
            {
                Assert.Equal(4, group.Length);
                Assert.All(group.Take(3), half => Assert.InRange(Drop(half), 0.001, 0.037501));
                Assert.True(Drop(group[3]) > 0.0375);
            }

            Label[] words = elevation.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Where(l => l.Text.Contains("JOINT")).ToArray();
            bool outside = ends != SpiralEndTurns.None;
            Assert.Contains(words, l => l.Entity.Key == bars[0].Mark && l.Text.EndsWith(outside ? "AT TOP & JOINT" : "AT JOINT", StringComparison.Ordinal));
            Assert.Contains(words, l => l.Entity.Key == bars[1].Mark && l.Text.EndsWith(outside ? "AT JOINT & TOE" : "AT JOINT", StringComparison.Ordinal));
            Assert.EndsWith(outside ? "+1.5 TURNS AT TOP & JOINT" : "+1.5 TURNS AT JOINT", DetailText(type, 0, bars[0].From + 100));
            Assert.EndsWith(outside ? "+1.5 TURNS AT JOINT & TOE" : "+1.5 TURNS AT JOINT", DetailText(type, 0, bars[1].From + 100));
        }

        // Read through a wrapped line break, keeping the printed count with its location.
        private static string DetailText(PileTypeSchedule type, int zone, double at)
        {
            var item = new DetailItem(DetailKind.Spiral, type.SpiralZones[zone], at);
            var scene = DetailsScene.Draw(type, new[] { item }, 10, "v1");
            return string.Join(" ", scene.Layers.Single(l => l.Id == "details.texts").Primitives.Cast<Label>().Select(l => l.Text));
        }

        [Theory]
        [InlineData(SpiralAtCageJoint.ClosingTurns)]
        [InlineData(SpiralAtCageJoint.LapAndClosingTurns)]
        public void A_short_spiral_labels_unequal_counts_at_the_upper_and_lower_joints(SpiralAtCageJoint joint)
        {
            // Z-01 still draws. At the lower joint the short spiral also takes its own toe turns.
            PileTypeSchedule WithSpiralTo(double end) => AtJoints(30000, SpiralEndTurns.OneAndAHalf, 1200, 75, joint, (0, end, 12, 150));
            double secondJoint = WithSpiralTo(30000).Cages[1].To;
            PileTypeSchedule type = WithSpiralTo(secondJoint);
            BarPlacement middle = PileScenes.SpiralStretches(type).Last().Bar;
            Viewport view = PileBottomTests.Sheet(type).Viewports.Single(v => v.Id == "elevation");
            Label[] labels = view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>()
                .Where(l => l.Entity.Key == middle.Mark).OrderByDescending(l => l.Anchor.Y).ToArray();
            Assert.EndsWith("+1.5 TURNS AT UPPER JOINT +3 TURNS AT LOWER JOINT", string.Join(" ", labels.Select(l => l.Text)));
            Assert.All(labels, l => Assert.True(view.Transform.ToPaper(l.Anchor).X + DetailParts.Width(l.Text) <= view.Paper.MaxX));
        }

        [Fact]
        public void Middle_cage_closes_at_both_joints_and_pitch_change_is_plain()
        {
            PileTypeSchedule type = AtJoints(30000, SpiralEndTurns.None, 1200, 75, SpiralAtCageJoint.ClosingTurns,
                                             (0, 2500, 12, 100), (2500, 30000, 12, 150));
            BarPlacement[] bars = PileScenes.SpiralStretches(type).Select(s => s.Bar).ToArray();
            Assert.Equal(new string[] { null, "+1.5 TURNS AT JOINT", "+1.5 TURNS AT BOTH JOINTS", "+1.5 TURNS AT JOINT" },
                         bars.Select(b => SpiralWinding.Words(type, b)));
            AssertPlainWinding(type, bars[0]);
            var middle = SpiralWinding.Of(type, bars[2]);
            Assert.All(middle.Take(3).Concat(middle.Skip(middle.Count - 3)), h => Assert.Equal(24, h.To - h.From, 6));
            Assert.Null(SpiralWinding.Within(type, bars[2], bars[2].From + 500, bars[2].To - 500));
            Assert.EndsWith("+1.5 TURNS AT JOINT", DetailText(type, 1, bars[1].From + 100));
            Assert.EndsWith("+1.5 TURNS AT BOTH JOINTS", DetailText(type, 1, bars[2].From + 100));
            Assert.EndsWith("+1.5 TURNS AT JOINT", DetailText(type, 1, bars[3].From + 100));
        }

        [Theory]
        [InlineData(600, 18000)]
        [InlineData(1200, 30000)]
        [InlineData(1400, 18000)]
        [InlineData(2000, 18000)]
        public void Closing_turn_labels_fit_the_printed_views(double diameter, double length)
        {
            PileTypeSchedule type = AtJoints(length, SpiralEndTurns.OneAndAHalf, diameter, 75, SpiralAtCageJoint.LapAndClosingTurns,
                                            (0, length, 12, 150));
            int seen = 0;
            foreach (Viewport view in PileBottomTests.Sheet(type).Viewports.Where(v => v.Id == "elevation" || v.Id.StartsWith("details-", StringComparison.Ordinal)))
            foreach (Label line in view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Where(l => l.Text.Contains("JOINT") && l.Text != "CAGE JOINT"))
            {
                double right = view.Transform.ToPaper(line.Anchor).X + DetailParts.Width(line.Text);
                Assert.True(right <= view.Paper.MaxX, $"{line.Text} in {view.Id} reaches {right}, past {view.Paper.MaxX}");
                if (view.Id == "elevation") seen++;
            }
            Assert.Equal(type.Cages.Count, seen);
        }

        [Theory]
        [InlineData(9120)]
        [InlineData(9160)]
        public void Without_end_turns_the_last_partial_turn_beyond_the_cage_still_reaches_its_end(double end)
        {
            PileTypeSchedule type = AtJoints(9000, SpiralEndTurns.None, 1200, 75, SpiralAtCageJoint.ClosingTurns, (0, end, 12, 150));
            BarPlacement bar = PileScenes.SpiralStretches(type).Single().Bar;
            Assert.Null(SpiralWinding.Words(type, bar));
            SpiralHalf last = SpiralWinding.Of(type, bar).Last();
            Assert.False(last.AtPitch);
            Assert.Equal(-end, last.Points.Last().Y, 6);
        }

        private sealed class Close : IEqualityComparer<(double, double)>
        {
            public bool Equals((double, double) a, (double, double) b) => Math.Abs(a.Item1 - b.Item1) < 1e-5 && Math.Abs(a.Item2 - b.Item2) < 1e-5;
            public int GetHashCode((double, double) p) => 0;
        }

        // A partial arc also drops less than half a pitch, but never crosses the full diameter.
        private static int[] FlatEnds(IReadOnlyList<SpiralHalf> halves)
        {
            bool Flat(SpiralHalf h) => !h.AtPitch && h.Points.First().X == -h.Points.Last().X;
            return new[] { halves.Take(3).Count(Flat), halves.Skip(halves.Count - 3).Count(Flat) };
        }

        private static void AssertPlainWinding(PileTypeSchedule type, BarPlacement bar)
        {
            var halves = SpiralWinding.Of(type, bar);
            double step = bar.Bar.B.Value / 2;
            int whole = (int)((bar.To - bar.From) / step);
            double rest = bar.To - bar.From - whole * step;
            Assert.Equal(whole + (rest > 0 ? 1 : 0), halves.Count);
            Assert.All(halves.Take(whole), h => Assert.True(h.AtPitch));
            Assert.Equal(bar.To, halves.Last().To, 6);
            if (rest > 0)
            {
                Assert.False(halves.Last().AtPitch);
                Assert.Equal(rest, halves.Last().To - halves.Last().From, 6);
            }
        }

        [Fact]
        public void OnlyTheSpiralsOwnEnds_HaveFlatTurns_AndNoneInSettingsDrawsNone()
        {
            var zones = new[] { (0.0, 3000.0, 12.0, 100.0), (3000.0, 6000.0, 12.0, 150.0), (6000.0, 9000.0, 12.0, 100.0) };
            PileTypeSchedule type = Type(9000, SpiralEndTurns.OneAndAHalf, zones);
            int[] Flat(CageZone z) => FlatEnds(SpiralWinding.Of(type, Bar(z)));
            Assert.Equal(new[] { 3, 0 }, Flat(Zones(type)[0]));
            Assert.Equal(new[] { 0, 0 }, Flat(Zones(type)[1]));
            Assert.Equal(3, Flat(Zones(type)[2])[1]);
            Assert.Equal(new[] { "+1.5 TURNS AT TOP", null, "+1.5 TURNS AT TOE" }, Zones(type).Select(SpiralWinding.Words));

            type = Type(9000, SpiralEndTurns.None, zones);
            Assert.All(Zones(type), z => AssertPlainWinding(type, Bar(z)));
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
            if (words != null)
            {
                double turns = texts.Single(l => l.Text == words).Anchor.Y;
                Assert.All(texts.Where(l => l.Text.StartsWith("(", StringComparison.Ordinal)), mark => Assert.True(mark.Anchor.Y > turns));
                Assert.True(turns > texts.Single(l => l.Text.StartsWith("SPIRAL ", StringComparison.Ordinal)).Anchor.Y);
            }
        }

        [Fact]
        public void ASpiralsDetail_DrawsOneSplice_AsLongAsTheSchedulesLap()
        {
            PileTypeSchedule type = Type(9000, SpiralEndTurns.OneAndAHalf, (0, 9000, 12, 150));
            CageZone zone = Zones(type).Single();
            var bar = zone.Placements.First().Bar;
            double lap = zone.SpiralLap.Value, radius = (bar.A.Value - bar.Bar) / 2;
            double turn = Math.Sqrt(Math.Pow(2 * Math.PI * radius, 2) + Math.Pow(bar.B.Value, 2));
            Polyline[] lines = Details(type, 0, "details").Cast<Polyline>().ToArray();
            Polyline splice = lines.Last();
            Assert.Equal(2 * radius * Math.Sin(Math.PI * lap / turn) / 1000, splice.Bounds.Width, 6);
            // A lighter pen keeps the following piece visible in monochrome at the true contact offset.
            Assert.Equal((LineKind.Solid, 0.66), (splice.Stroke.Kind, Math.Round(splice.Stroke.Width, 9)));
            // Closest points are very slightly staggered along the bar. A purely vertical 12 mm
            // offset would leave the pieces intersecting. Recover the true offset from the drawing.
            double offset = (lines[lines.Length - 2].Points.Last().Y - splice.Points.Last().Y) * 1000;
            double distance = Enumerable.Range(0, 10000).Select(i =>
            {
                double angle = i * 1e-6;
                return Math.Sqrt(Math.Pow(2 * radius * Math.Sin(angle / 2), 2) + Math.Pow(offset - angle * bar.B.Value / (2 * Math.PI), 2));
            }).Min();
            Assert.Equal(bar.Bar, distance, 6);
            Label words = Details(type, 0, "details.texts").Cast<Label>().Single(l => l.Text.StartsWith("LAP", StringComparison.Ordinal));
            Assert.Equal($"LAP {lap:0} mm ({lap / 12:0.##}d)", words.Text);
            Assert.True(words.Anchor.Y < splice.Bounds.MinY);
        }

        [Theory]
        [InlineData(20.0, 75.0)]
        [InlineData(25.0, 100.0)]
        [InlineData(16.0, 100.0)]
        [InlineData(12.0, 100.0)]
        public void TheSplicesWords_StandClearOfAThickBar(double bar, double pitch)
        {
            PileTypeSchedule type = Type(9000, SpiralEndTurns.OneAndAHalf, (0, 9000, bar, pitch));
            Polyline splice = Details(type, 0, "details").Cast<Polyline>().Last();
            Label words = Details(type, 0, "details.texts").Cast<Label>().Single(l => l.Text.StartsWith("LAP", StringComparison.Ordinal));
            double below = splice.Bounds.MinY - bar / 2000;
            Assert.True(below - words.Anchor.Y >= 0.055, "the lap text clears the lower edge of the bar");
            Polyline leader = Details(type, 0, "details.dims").OfType<Polyline>().Single(l => l.Stroke.Kind == LineKind.Solid);
            Assert.True(leader.Points[0].Y > leader.Points[1].Y);
            Assert.True(leader.Points[1].Y > words.Anchor.Y + 0.04);
        }

        // The PDF cuts a view at its box (#1892's user review): on every pile the turns' words end inside it, on two lines where one is too long.
        [Fact]
        public void TheTurnsWords_EndInsideTheirBox_OnEveryPile()
        {
            int whole = 0, split = 0;
            foreach (double diameter in Enumerable.Range(0, 20).Select(i => 600.0 + 100 * i))
                foreach (double cover in new[] { 75.0, 100.0 })
                    foreach (double cage in new[] { 2500.0, 9000.0 })
                    {
                        PileTypeSchedule type = Type(cage, SpiralEndTurns.OneAndAHalf, diameter, cover, (0, cage, 10, 150));
                        if (type.DrawingStops) continue;
                        foreach (Viewport view in PileBottomTests.Sheet(type).Viewports.Where(v => v.Id == "elevation" || v.Id.StartsWith("details-", StringComparison.Ordinal)))
                            foreach (Label words in view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Where(l => l.Text.Contains(" TURNS") || l.Text.StartsWith("AT ", StringComparison.Ordinal)))
                            {
                                double right = view.Transform.ToPaper(words.Anchor).X
                                    + DetailParts.Width(words.Text) * (words.Alignment == LabelAlignment.BottomCentre ? 0.5 : 1);
                                Assert.True(right <= view.Paper.MaxX, $"{words.Text} on {diameter} mm, cover {cover}, {view.Id}: {right} past {view.Paper.MaxX}");
                                if (words.Text == "+1.5 TURNS AT TOP AND TOE") whole++;
                                if (words.Text == "AT TOP AND TOE") split++;
                            }
                    }
            Assert.True(whole > 0 && split > 0, $"{whole} whole, {split} split");
        }

        // A fixer looks at the details: the head's and the toe's spiral callouts name the extra turns they draw, where there is room.
        [Theory]
        [InlineData(9000, SpiralEndTurns.OneAndAHalf, true)]
        [InlineData(18000, SpiralEndTurns.OneAndAHalf, true)]
        [InlineData(9000, SpiralEndTurns.None, false)]
        public void TheHeadAndToeDetails_NameTheTurnsTheyDraw(double cage, SpiralEndTurns ends, bool named)
        {
            var sheet = PileBottomTests.Sheet(Type(cage, ends, (0, cage, 12, 150)));
            foreach (string id in new[] { "head", "toe" })
            {
                Label[] texts = sheet.Viewports.SelectMany(v => v.Scene.Layers).Single(l => l.Id == id + ".texts").Primitives.OfType<Label>().ToArray();
                Label words = texts.SingleOrDefault(l => l.Text == "+1.5 TURNS"), spiral = texts.Single(l => l.Text.Contains("H12 @150"));
                Assert.Equal(named, words != null);
                if (named) Assert.Equal((spiral.Anchor.X, spiral.Entity), (words.Anchor.X, words.Entity));
                if (named) Assert.True(words.Anchor.Y < spiral.Anchor.Y);
            }
        }

        [Theory]
        [InlineData(10, 1200)]
        [InlineData(20, 1200)]
        [InlineData(25, 600)]
        public void ChangingPaperScale_KeepsTheEntireScheduledCut(int ratio, double diameter)
        {
            PileTypeSchedule type = Type(9000, SpiralEndTurns.OneAndAHalf, diameter, 75, (0, 9000, 12, 150));
            DetailItem[] items = { new DetailItem(DetailKind.Spiral, type.SpiralZones[0], 1000) };
            Scene scene = DetailsScene.Draw(type, items, ratio, "v1");
            Polyline[] lines = scene.Layers.Single(l => l.Id == "details").Primitives.Cast<Polyline>().ToArray();
            ScheduleBar bar = Zones(type)[0].Placements[0].Bar;
            double rise = bar.C.Value * bar.B.Value;
            double top = lines[0].Points[0].Y, foot = lines[lines.Length - 2].Points.Last().Y;
            Assert.Equal(rise, (top - foot) * 1000, 6);
            Label[] labels = scene.Layers.Single(l => l.Id == "details.texts").Primitives.OfType<Label>().ToArray();
            double last = labels.Min(l => l.Anchor.Y);
            Assert.EndsWith("AT TOP AND TOE", labels.Last().Text);
            Assert.Equal(SectionUnits.Scale(ratio), labels.Single(l => l.Anchor.Y == last).Text);
            Assert.Equal(DetailsScene.Height(type, items, ratio), -last * 1000 / ratio, 6);
        }

        // The bottom's own words stand under the cage's foot whatever the callouts do, so they are not callouts pushed there.
        [Theory]
        [InlineData(100.0)]
        [InlineData(499.0)]
        [InlineData(4000.0)]
        public void TheElevation_SaysTheTurns_OverAnyBottom(double shaft)
        {
            PileTypeSchedule type = PileBottomTests.Type(new double?[] { shaft });
            Scene elevation = PileBottomTests.Sheet(type).Viewports.Single(v => v.Id == "elevation").Scene;
            Assert.Contains(elevation.Layers.SelectMany(l => l.Primitives).OfType<Label>(), l => l.Text.StartsWith("+1.5 TURNS", StringComparison.Ordinal));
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
            var labels = Details(one, 0, "details.texts").Cast<Label>().ToArray();
            Assert.DoesNotContain(labels, l => l.Text.StartsWith("LAP", StringComparison.Ordinal) || l.Text.StartsWith("ANGLE ", StringComparison.Ordinal));
            Assert.Contains(labels, l => l.Text.Contains(" TURNS PER "));
            Polyline[] piece = Details(one, 0, "details").Cast<Polyline>().ToArray();
            var shortBar = Zones(one)[0].Placements.Single().Bar;
            Assert.True(shortBar.Length < 12000);
            Assert.Equal(shortBar.C.Value * shortBar.B.Value, (piece.First().Points[0].Y - piece.Last().Points.Last().Y) * 1000, 6);
        }

        [Fact]
        public void AZoneTooShortForItsTurns_ClosesThemUp()
        {
            PileTypeSchedule type = Type(3000, SpiralEndTurns.OneAndAHalf, (0, 2950, 12, 100), (2950, 3000, 12, 150));
            IReadOnlyList<SpiralHalf> halves = SpiralWinding.Of(type, Bar(Zones(type)[1]));
            Assert.Equal(5, halves.Count);
            Assert.Equal((2950.0, 3000.0), (halves[0].From, Math.Round(halves[4].To, 6)));
            Assert.All(halves, h => Assert.Equal(10, h.To - h.From, 6));
        }

        [Fact]
        public void AShortColumn_DrawsBothFullSpirals_AtTheChosenScale()
        {
            // A 1,500 mm pile with two spiral zones and a ring: at three turns the details pass the column.
            var project = new PileProject(new PilePreferences(12000, 60, 60, 30, 100, cover: 75, projection: 40, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", 1500, 75, 6000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 300), new SpiralZoneRow(1, "P1", 3000, 6000, 12, 350) },
                new[] { new RingZoneRow(0, "P1", 0, 6000, 20, 2000) }, new PileRow[0]);
            PileTypeSchedule type = PileSchedule.Build(project).Types.Single();
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            var views = PileBottomTests.Sheet(type).Viewports.Where(v => v.Id.StartsWith("details-", StringComparison.Ordinal)).ToArray();
            Assert.Equal(2, views.Length);
            foreach (var view in views)
            {
                var piece = view.Scene.Layers.Single(l => l.Id == "details").Primitives.OfType<Polyline>().ToArray();
                var mark = Zones(type).Select(z => z.Placements[0].Bar).Single(b => piece[0].Entity.Equals(new mbi.platform.EntityRef(PileEntities.Bar, b.Mark)));
                Assert.Equal(mark.C.Value * mark.B.Value, (piece[0].Points[0].Y - piece[piece.Length - 2].Points.Last().Y) * 1000, 6);
            }
        }
    }
}
