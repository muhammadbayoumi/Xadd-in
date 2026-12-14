using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests
{
    public class PileSectionsTests
    {
        [Fact]
        public void The_study_example_is_cut_three_times()
        {
            var l0 = Long(0, 0, 10000, 20, 25);
            var l1 = Long(1, 10000, 18000, 10, 25);
            var s0 = Spiral(0, 0, 3000, 12, 100);
            var s1 = Spiral(1, 3000, 18000, 12, 150);
            var r0 = Ring(0, 0, 18000, 20, 2000);

            IReadOnlyList<SectionCut> cuts = PileSections.Cuts(18000, new[] { l0, l1 }, new[] { s0, s1 }, new[] { r0 });

            Assert.IsType<ReadOnlyCollection<SectionCut>>(cuts);
            Assert.Equal(3, cuts.Count);
            AssertCut(cuts[0], "A", 1500, l0, s0, r0);
            AssertCut(cuts[1], "B", 6500, l0, s1, r0);
            AssertCut(cuts[2], "C", 14000, l1, s1, r0);
        }

        [Fact]
        public void One_zone_each_is_cut_once_at_the_middle()
        {
            var l0 = Long(0, 0, 12000, 16, 20);
            var s0 = Spiral(0, 0, 12000, 10, 150);
            var r0 = Ring(0, 0, 12000, 16, 2500);

            IReadOnlyList<SectionCut> cuts = PileSections.Cuts(12000, new[] { l0 }, new[] { s0 }, new[] { r0 });

            Assert.Single(cuts);
            AssertCut(cuts[0], "A", 6000, l0, s0, r0);
        }

        [Fact]
        public void A_change_of_ring_size_is_cut()
        {
            var l0 = Long(0, 0, 12000, 16, 20);
            var s0 = Spiral(0, 0, 12000, 10, 150);
            var r0 = Ring(0, 0, 6000, 16, 2500);
            var r1 = Ring(1, 6000, 12000, 20, 2500);

            IReadOnlyList<SectionCut> cuts = PileSections.Cuts(12000, new[] { l0 }, new[] { s0 }, new[] { r0, r1 });

            Assert.Equal(2, cuts.Count);
            AssertCut(cuts[0], "A", 3000, l0, s0, r0);
            AssertCut(cuts[1], "B", 9000, l0, s0, r1);
        }

        [Fact]
        public void A_change_of_ring_spacing_alone_is_not_cut()
        {
            var l0 = Long(0, 0, 12000, 16, 20);
            var s0 = Spiral(0, 0, 12000, 10, 150);
            var r0 = Ring(0, 0, 6000, 16, 2500);
            var r1 = Ring(1, 6000, 12000, 16, 1500);

            IReadOnlyList<SectionCut> cuts = PileSections.Cuts(12000, new[] { l0 }, new[] { s0 }, new[] { r0, r1 });

            Assert.Single(cuts);
            AssertCut(cuts[0], "A", 3000, l0, s0, r0);
        }

        [Fact]
        public void A_key_that_comes_back_takes_a_new_letter()
        {
            var l0 = Long(0, 0, 4000, 16, 20);
            var l1 = Long(1, 4000, 8000, 16, 25);
            var l2 = Long(2, 8000, 12000, 16, 20);
            var s0 = Spiral(0, 0, 12000, 10, 150);
            var r0 = Ring(0, 0, 12000, 16, 2500);

            IReadOnlyList<SectionCut> cuts = PileSections.Cuts(12000, new[] { l0, l1, l2 }, new[] { s0 }, new[] { r0 });

            Assert.Equal(3, cuts.Count);
            AssertCut(cuts[0], "A", 2000, l0, s0, r0);
            AssertCut(cuts[1], "B", 6000, l1, s0, r0);
            AssertCut(cuts[2], "C", 10000, l2, s0, r0);
        }

        [Fact]
        public void Levels_at_the_cage_bottom_or_within_the_tolerance_are_one()
        {
            var l0 = Long(0, 0, 12000, 16, 20);
            var s0 = Spiral(0, 0, 6000, 10, 150);
            var s1 = Spiral(1, 6000, 12000, 10, 100);
            var r0 = Ring(0, 0, 6000.0000005, 16, 2500);
            var r1 = Ring(1, 6000.0000005, 12000.0000005, 20, 2500);

            IReadOnlyList<SectionCut> cuts = PileSections.Cuts(12000, new[] { l0 }, new[] { s0, s1 }, new[] { r0, r1 });

            Assert.Equal(2, cuts.Count);
            AssertCut(cuts[0], "A", 3000, l0, s0, r0);
            AssertCut(cuts[1], "B", 9000, l0, s1, r1);
        }

        [Fact]
        public void Past_Z_the_letters_go_on_as_spreadsheet_columns()
        {
            LongitudinalZoneRow[] longitudinal = Enumerable.Range(0, 28)
                .Select(i => Long(i, 1000 * i, 1000 * (i + 1), 16, i % 2 == 0 ? 20 : 25))
                .ToArray();
            var s0 = Spiral(0, 0, 28000, 10, 150);
            var r0 = Ring(0, 0, 28000, 16, 2500);

            IReadOnlyList<SectionCut> cuts = PileSections.Cuts(28000, longitudinal, new[] { s0 }, new[] { r0 });

            Assert.Equal(28, cuts.Count);
            AssertCut(cuts[0], "A", 500, longitudinal[0], s0, r0);
            AssertCut(cuts[25], "Z", 25500, longitudinal[25], s0, r0);
            AssertCut(cuts[26], "AA", 26500, longitudinal[26], s0, r0);
            AssertCut(cuts[27], "AB", 27500, longitudinal[27], s0, r0);
        }

        [Fact]
        public void A_list_with_no_rows_gives_null_zones()
        {
            var l0 = Long(0, 0, 12000, 16, 20);
            var s0 = Spiral(0, 0, 12000, 10, 150);

            IReadOnlyList<SectionCut> cuts = PileSections.Cuts(12000, new[] { l0 }, new[] { s0 }, System.Array.Empty<RingZoneRow>());

            Assert.Single(cuts);
            AssertCut(cuts[0], "A", 6000, l0, s0, null);
        }

        [Fact]
        public void A_cage_of_no_length_has_no_cut()
        {
            var l0 = Long(0, 0, 12000, 16, 20);
            var s0 = Spiral(0, 0, 12000, 10, 150);
            var r0 = Ring(0, 0, 12000, 16, 2500);

            IReadOnlyList<SectionCut> cuts = PileSections.Cuts(0, new[] { l0 }, new[] { s0 }, new[] { r0 });

            Assert.IsType<ReadOnlyCollection<SectionCut>>(cuts);
            Assert.Empty(cuts);
        }

        [Fact]
        public void A_null_list_is_refused()
        {
            var l0 = Long(0, 0, 12000, 16, 20);
            var s0 = Spiral(0, 0, 12000, 10, 150);
            var r0 = Ring(0, 0, 12000, 16, 2500);

            ArgumentNullException longEx = Assert.Throws<ArgumentNullException>(() => PileSections.Cuts(12000, null, new[] { s0 }, new[] { r0 }));
            Assert.Equal("longitudinal", longEx.ParamName);

            ArgumentNullException spiralEx = Assert.Throws<ArgumentNullException>(() => PileSections.Cuts(12000, new[] { l0 }, null, new[] { r0 }));
            Assert.Equal("spiral", spiralEx.ParamName);

            ArgumentNullException ringsEx = Assert.Throws<ArgumentNullException>(() => PileSections.Cuts(12000, new[] { l0 }, new[] { s0 }, null));
            Assert.Equal("rings", ringsEx.ParamName);
        }

        [Fact]
        public void A_null_row_is_refused()
        {
            var l0 = Long(0, 0, 12000, 16, 20);
            var s0 = Spiral(0, 0, 12000, 10, 150);
            var r0 = Ring(0, 0, 12000, 16, 2500);

            ArgumentException longEx = Assert.Throws<ArgumentException>(() => PileSections.Cuts(12000, new LongitudinalZoneRow[] { l0, null }, new[] { s0 }, new[] { r0 }));
            Assert.Equal("longitudinal", longEx.ParamName);

            ArgumentException spiralEx = Assert.Throws<ArgumentException>(() => PileSections.Cuts(12000, new[] { l0 }, new SpiralZoneRow[] { s0, null }, new[] { r0 }));
            Assert.Equal("spiral", spiralEx.ParamName);

            ArgumentException ringsEx = Assert.Throws<ArgumentException>(() => PileSections.Cuts(12000, new[] { l0 }, new[] { s0 }, new RingZoneRow[] { r0, null }));
            Assert.Equal("rings", ringsEx.ParamName);
        }

        private static LongitudinalZoneRow Long(int row, double from, double to, double count, double bar)
            => new LongitudinalZoneRow(row, "P1", from, to, count, bar);

        private static SpiralZoneRow Spiral(int row, double from, double to, double bar, double pitch)
            => new SpiralZoneRow(row, "P1", from, to, bar, pitch);

        private static RingZoneRow Ring(int row, double from, double to, double bar, double spacing)
            => new RingZoneRow(row, "P1", from, to, bar, spacing);

        private static void AssertCut(SectionCut cut, string letter, double at, LongitudinalZoneRow longitudinal,
                                      SpiralZoneRow spiral, RingZoneRow ring)
        {
            Assert.Equal(letter, cut.Letter);
            Assert.Equal(at, cut.At, 6);
            Assert.Same(longitudinal, cut.Longitudinal);
            Assert.Same(spiral, cut.Spiral);
            Assert.Same(ring, cut.Ring);
        }
    }
}
