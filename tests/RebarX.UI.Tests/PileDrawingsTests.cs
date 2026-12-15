using System;
using System.Collections.Generic;
using System.Linq;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The project's drawings (plan #310, part R2f2): each pile type drawn whole, or left out with its reason (#310
    /// -7736065657). Every schedule is built through the core's public API, and each test's input stands beside it.
    /// </summary>
    public class PileDrawingsTests
    {
        [Fact]
        public void Each_type_is_drawn_with_its_elevation_and_a_section_at_each_cut()
        {
            // P1: one spiral zone, so one cut at mid-cage. P2: the spiral's pitch changes at 4800, so two cuts.
            PileSchedule schedule = Schedule(
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, 1), new PileTypeRow(1, "P2", 1000, 75, 12000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20), new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 20) },
                new[]
                {
                    new SpiralZoneRow(0, "P1", 0, 12000, 10, 150),
                    new SpiralZoneRow(1, "P2", 0, 4800, 10, 150), new SpiralZoneRow(2, "P2", 4800, 12000, 10, 100),
                },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500), new RingZoneRow(1, "P2", 0, 12000, 16, 2500) });
            Assert.Empty(schedule.Issues);

            PileDrawings drawings = PileDrawings.Draw(schedule, "v1");

            Assert.Empty(drawings.LeftOut);
            Assert.Equal(new[] { "P1", "P2" }, drawings.Types.Select(t => t.Mark));

            PileTypeDrawing p1 = drawings.Types[0];
            Assert.Equal("v1", p1.Elevation.Version);
            Assert.Equal(4 * 1000.0 / 12000, p1.Elevation.VerticalExaggeration, 12);
            PileSectionDrawing a = Assert.Single(p1.Sections);
            Assert.Equal(("A", 6000.0), (a.Cut.Letter, a.Cut.At));
            Assert.Equal("v1", a.Scene.Version);
            Assert.Equal(1.0, a.Scene.VerticalExaggeration);

            PileTypeDrawing p2 = drawings.Types[1];
            Assert.Equal("v1", p2.Elevation.Version);
            Assert.Equal(new[] { ("A", 2400.0), ("B", 8400.0) }, p2.Sections.Select(s => (s.Cut.Letter, s.Cut.At)));
            Assert.Equal(new[] { 150.0, 100.0 }, p2.Sections.Select(s => s.Cut.Spiral.Pitch));
            Assert.All(p2.Sections, s => Assert.Equal("v1", s.Scene.Version));
        }

        [Fact]
        public void A_type_an_Error_stopped_is_left_out_and_the_others_are_drawn()
        {
            // P1's ring zone has no size: V-01 stops its rings alone. P2 is whole.
            PileSchedule schedule = Schedule(
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, 1), new PileTypeRow(1, "P2", 1200, 75, 15000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20), new LongitudinalZoneRow(1, "P2", 0, 15000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150), new SpiralZoneRow(1, "P2", 0, 15000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 0, 2500), new RingZoneRow(1, "P2", 0, 15000, 16, 2500) });
            Assert.Equal(new[] { BarRole.Ring }, schedule.Types.Single(t => t.Mark == "P1").Blocked);

            PileDrawings drawings = PileDrawings.Draw(schedule, "v1");

            PileLeftOut left = Assert.Single(drawings.LeftOut);
            Assert.Equal(("P1", PileLeftOutReason.Error, (double?)12000.0), (left.Mark, left.Reason, left.CageLength));
            PileTypeDrawing drawn = Assert.Single(drawings.Types);
            Assert.Equal("P2", drawn.Mark);
            Assert.Equal(4 * 1200.0 / 15000, drawn.Elevation.VerticalExaggeration, 12);
            Assert.Single(drawn.Sections);
        }

        [Fact]
        public void A_cage_too_short_for_the_proportion_is_left_out_with_its_length()
        {
            // P1: 4 * 7812.5 / 0.03 is past 1e6, the most a scene takes; no Error stops it. P2: 4 * 7812.5 / 0.03125 is 1e6
            // exactly, which a scene takes.
            PileSchedule schedule = Schedule(
                new[] { new PileTypeRow(0, "P1", 7812.5, 75, 0.03, 1), new PileTypeRow(1, "P2", 7812.5, 75, 0.03125, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 0.03, 16, 20), new LongitudinalZoneRow(1, "P2", 0, 0.03125, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 0.03, 10, 150), new SpiralZoneRow(1, "P2", 0, 0.03125, 10, 150) },
                new RingZoneRow[0]);
            Assert.All(schedule.Types, t => Assert.Empty(t.Blocked));

            PileDrawings drawings = PileDrawings.Draw(schedule, "v1");

            PileLeftOut left = Assert.Single(drawings.LeftOut);
            Assert.Equal(("P1", PileLeftOutReason.Proportion, (double?)0.03), (left.Mark, left.Reason, left.CageLength));
            PileTypeDrawing drawn = Assert.Single(drawings.Types);
            Assert.Equal("P2", drawn.Mark);
            Assert.Equal(1e6, drawn.Elevation.VerticalExaggeration);
        }

        [Fact]
        public void An_Error_is_the_reason_given_before_the_proportion()
        {
            // A cage too short for the proportion whose ring zone has no size: V-01 stops its rings, so the reason is the Error.
            PileSchedule schedule = Schedule(
                new[] { new PileTypeRow(0, "P1", 7812.5, 75, 0.03, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 0.03, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 0.03, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 0.03, 0, 2500) });
            Assert.Equal(new[] { BarRole.Ring }, Assert.Single(schedule.Types).Blocked);

            PileDrawings drawings = PileDrawings.Draw(schedule, "v1");

            Assert.Empty(drawings.Types);
            PileLeftOut left = Assert.Single(drawings.LeftOut);
            Assert.Equal(("P1", PileLeftOutReason.Error, (double?)0.03), (left.Mark, left.Reason, left.CageLength));
        }

        [Fact]
        public void The_types_left_out_keep_the_schedule_s_order()
        {
            // P1 and P3 have ring zones of no size; P2 is whole.
            PileSchedule schedule = Schedule(
                new[]
                {
                    new PileTypeRow(0, "P1", 1000, 75, 12000, 1), new PileTypeRow(1, "P2", 1000, 75, 12000, 1),
                    new PileTypeRow(2, "P3", 1000, 75, 12000, 1),
                },
                new[]
                {
                    new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20), new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 20),
                    new LongitudinalZoneRow(2, "P3", 0, 12000, 16, 20),
                },
                new[]
                {
                    new SpiralZoneRow(0, "P1", 0, 12000, 10, 150), new SpiralZoneRow(1, "P2", 0, 12000, 10, 150),
                    new SpiralZoneRow(2, "P3", 0, 12000, 10, 150),
                },
                new[]
                {
                    new RingZoneRow(0, "P1", 0, 12000, 0, 2500), new RingZoneRow(1, "P2", 0, 12000, 16, 2500),
                    new RingZoneRow(2, "P3", 0, 12000, 0, 2500),
                });

            PileDrawings drawings = PileDrawings.Draw(schedule, "v1");

            Assert.Equal(new[] { "P1", "P3" }, drawings.LeftOut.Select(t => t.Mark));
            Assert.Equal(new[] { "P2" }, drawings.Types.Select(t => t.Mark));
        }

        [Fact]
        public void A_repeated_mark_the_core_drops_is_left_out_for_its_Error()
        {
            // P1 is typed twice: V-03 keeps no type under it. P3 is whole, and P2's ring zone has no size.
            PileSchedule schedule = Schedule(
                new[]
                {
                    new PileTypeRow(0, "P1", 1000, 75, 12000, 1), new PileTypeRow(1, "P1", 1000, 75, 15000, 1),
                    new PileTypeRow(2, "P2", 1000, 75, 12000, 1), new PileTypeRow(3, "P3", 1000, 75, 12000, 1),
                },
                new[]
                {
                    new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20), new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 20),
                    new LongitudinalZoneRow(2, "P3", 0, 12000, 16, 20),
                },
                new[]
                {
                    new SpiralZoneRow(0, "P1", 0, 12000, 10, 150), new SpiralZoneRow(1, "P2", 0, 12000, 10, 150),
                    new SpiralZoneRow(2, "P3", 0, 12000, 10, 150),
                },
                new[]
                {
                    new RingZoneRow(0, "P1", 0, 12000, 16, 2500), new RingZoneRow(1, "P2", 0, 12000, 0, 2500),
                    new RingZoneRow(2, "P3", 0, 12000, 16, 2500),
                });
            Assert.Equal(new[] { "P2", "P3" }, schedule.Types.Select(t => t.Mark));
            Assert.Single(schedule.Issues, i => i.RuleId == "V-03");

            PileDrawings drawings = PileDrawings.Draw(schedule, "v1");

            Assert.Equal(new[] { ("P2", PileLeftOutReason.Error, (double?)12000.0), ("P1", PileLeftOutReason.Error, (double?)null) },
                         drawings.LeftOut.Select(t => (t.Mark, t.Reason, t.CageLength)));
            Assert.Equal(new[] { "P3" }, drawings.Types.Select(t => t.Mark));
        }

        [Fact]
        public void A_null_schedule_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => PileDrawings.Draw(null, "v1"));
        }

        [Fact]
        public void A_version_no_scene_takes_is_refused_even_when_nothing_is_drawn()
        {
            // The one type has a ring zone of no size, so no scene would be begun.
            PileSchedule schedule = Schedule(
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 0, 2500) });

            Assert.Throws<ArgumentException>(() => PileDrawings.Draw(schedule, null));
            Assert.Throws<ArgumentException>(() => PileDrawings.Draw(schedule, ""));
            Assert.Throws<ArgumentException>(() => PileDrawings.Draw(schedule, " "));
        }

        /// <summary>The core's schedule of these types, with one pile of each type.</summary>
        private static PileSchedule Schedule(PileTypeRow[] types, LongitudinalZoneRow[] longitudinal, SpiralZoneRow[] spiral,
                                             RingZoneRow[] rings)
        {
            // One pile per type: as many rows as types, so this is linear in the types.
            var piles = new List<PileRow>();
            for (int i = 0; i < types.Length; i++)
                piles.Add(new PileRow(i, "A" + (i + 1), types[i].Mark, 1000.0 + 3.6 * i, 2000.0, -2.5, -14.5));
            var project = new PileProject(new PilePreferences(12000, 40, 60, 40, 100), types, longitudinal, spiral, rings, piles);
            return PileSchedule.Build(project);
        }
    }
}
