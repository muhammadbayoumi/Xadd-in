using System;
using System.Collections.Generic;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The elevation sheet's notes block (#1450): the notes RebarX writes from the model's inputs, as #610 step 6 settled them (Q1 A, Q2
    /// A) and the agreed blocks page lists them (docs/rebarx/pages/2026-12-21-a1-sheet-blocks/build.py:95-107), with H for
    /// the steel (#1386), then the user's PROJECT NOTES. A line that starts with a space takes no number on the sheet.
    /// </summary>
    public class SheetNotesTests
    {
        [Fact]
        public void ChoicesKeepContinuationsWithTheirNote()
        {
            var input = ExampleP1();
            var type = Expect.Type(input.Build(), "P1");
            var all = Notes(input);
            var laps = Laps(all);
            Assert.Equal(2, laps.Length);
            foreach (string size in new[] { "H25", "H12", "H20" }) Assert.Contains(size, string.Join(" ", laps));
            var without = SheetNotes.Lines(type, input.Preferences, None, print: id => id != "N-05");
            Assert.Contains("BARS ARE CUT FROM 12000 mm STOCK LENGTHS; LONGER RUNS ARE LAPPED.", without);
            Assert.Equal(all.Except(laps).Select(s => s.Replace("LAPPED AS ABOVE.", "LAPPED.")), without);
            input.Spiral.Clear();
            type = Expect.Type(input.Build(), "P1");
            Assert.Equal(Notes(input), SheetNotes.Lines(type, input.Preferences, None, print: id => id != "N-08"));
            Assert.Contains(Notes(input), line => line.StartsWith("COVER TO THE MAIN BARS"));
        }

        private const double Blank = double.NaN;

        private static readonly string[] None = Array.Empty<string>();

        /// <summary>
        /// The model's example P1 (tools/rebarx/pile_model.py, example-p1): a 1200 mm pile, cover 75, an 18 m cage of H25 bars,
        /// an H12 spiral at 100 then 150, H20 rings at 2 m; laps 60, 60 and 60 bar diameters; 12 m stock bars.
        /// </summary>
        private static Input ExampleP1(PilePreferences preferences = null)
        {
            var input = new Input
            {
                Preferences = preferences ?? Input.With(lapLong: 60, lapSpiral: 60, lapRing: 60),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1200, 75, 18000, 2) },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150) },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 18000, 20, 2000) },
            };
            return input.WithLongitudinal(0, 10000, 20, 25, 10000, 18000, 10, 25);
        }

        private static IReadOnlyList<string> Notes(Input input, IReadOnlyList<string> projectNotes = null)
        {
            PileSchedule schedule = input.Build();
            return SheetNotes.Lines(Expect.Type(schedule, "P1"), input.Preferences, projectNotes ?? None);
        }

        /// <summary>Levels from the cut-off (#1739) are said to be so under the units, where the piles' cut-offs differ and nowhere else.</summary>
        [Theory]
        [InlineData(VaryingLevels.FromCutOff, -3.0, true)]
        [InlineData(VaryingLevels.FromCutOff, -2.5, false)]
        [InlineData(VaryingLevels.CutOffAndToe, -3.0, false)]
        [InlineData(VaryingLevels.HighestToLowest, -3.0, false)]
        public void Levels_from_the_cut_off_are_noted(VaryingLevels way, double second, bool noted)
        {
            Input input = ExampleP1();
            input.Piles = new List<PileRow> { new PileRow(0, "Q1", "P1", 0, 0, -2.5, -21), new PileRow(1, "Q2", "P1", 4, 0, second, -21.5) };
            PileTypeSchedule type = Expect.Type(input.Build(), "P1").WithLevels(way);
            IReadOnlyList<string> lines = SheetNotes.Lines(type, input.Preferences, None);
            const string note = " LEVELS ARE FROM EACH PILE'S CUT-OFF, \u00B10.000: + ABOVE IT, \u2212 BELOW IT.";
            Assert.Equal(noted, lines[1] == note);
            Assert.Equal(noted ? 1 : 0, lines.Count(line => line == note));
            Assert.Equal(lines.Skip(noted ? 2 : 1), SheetNotes.Lines(type, input.Preferences, None, print: id => id != "N-01"));
        }

        /// <summary>The schedule is the last numbered note, ahead of the user's lines.</summary>
        [Theory]
        [InlineData(3)]
        [InlineData(4)]
        public void ScheduleFollowsRounding(int number)
        {
            var input = ShortPile();
            var original = Notes(input);
            Assert.StartsWith("CUT LENGTHS ARE ROUNDED", original.Last());
            var lines = SheetNotes.Lines(Expect.Type(input.Build(), "P1"), input.Preferences, new[] { "Check levels." }, number);
            Assert.Equal(original.Concat(new[] { $"BAR SCHEDULE: SEE SHEET {number}.", " PROJECT NOTES:", " Check levels." }), lines);
        }

        // The LAPS note's lines: the one that starts with "LAPS:" and all its continuation lines.
        private static string[] Laps(IReadOnlyList<string> notes)
        {
            int at = notes.ToList().FindIndex(l => l.StartsWith("LAPS:", StringComparison.Ordinal));
            Assert.True(at >= 0, "No LAPS note in: " + string.Join(" | ", notes));
            return notes.Skip(at).TakeWhile((line, i) => i == 0 || line.StartsWith(" ", StringComparison.Ordinal)).ToArray();
        }

        private const string LargerBar = " WHERE THE MAIN BARS CHANGE SIZE, THE LAP IS THE LARGER BAR'S.";

        // The 9 m cage in cases 01, 04 and 17.
        private static Input ShortPile()
        {
            return new Input
            {
                Preferences = Input.With(lapLong: Blank, lapSpiral: Blank, lapRing: Blank, projection: 40),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1200, 100, 9000, 4) },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) },
            }.WithLongitudinal(0, 9000, 12, 25);
        }

        /// <summary>The site instruction names only the steel placed above the cut-off.</summary>
        [Theory]
        [InlineData(true, true, "THE SPIRAL AND RINGS IN THE PILE CAP ARE")]
        [InlineData(true, false, "THE SPIRAL IN THE PILE CAP IS")]
        [InlineData(false, true, "THE RINGS IN THE PILE CAP ARE")]
        [InlineData(false, false, null)]
        public void Cap_steel_is_fixed_on_site(bool spiral, bool rings, string subject)
        {
            Input input = ShortPile();
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, projection: 40, spiralIntoCap: spiral || rings);
            if (!spiral && rings) input.Spiral.Clear();
            if (!rings && spiral) input.Rings.Clear();
            var notes = Notes(input).ToList();
            if (subject == null) Assert.DoesNotContain(notes, line => line.Contains("FIXED ON SITE"));
            else
            {
                int turns = notes.FindLastIndex(line => line.Contains(spiral ? "EXTRA TURNS" : "STOCK LENGTHS"));
                Assert.Equal(subject + " FIXED ON SITE, AFTER THE PILE HEAD IS CUT DOWN.", notes[turns + 1]);
            }
        }

        [Fact]
        public void Without_a_main_bar_lap_the_note_starts_with_the_spiral_or_the_rings()
        {
            Input input = ShortPile();
            Assert.Equal(new[] { "LAPS: SPIRAL 48d = 576 mm (H12),", " RINGS 48d = 960 mm (H20)." }, Laps(Notes(input)));

            input.Spiral.Clear();
            PileSchedule schedule = PileSchedule.Build(new PileProject(input.Preferences, input.Types, input.Longitudinal, input.Spiral,
                                                                       input.Rings, input.Piles, input.Caps));
            Assert.Equal(new[] { "LAPS: RINGS 48d = 960 mm (H20)." }, Laps(SheetNotes.Lines(schedule.Types.Single(), schedule.Preferences, None)));
        }

        [Fact]
        public void A_size_that_laps_itself_prints_once_without_a_size_change()
        {
            Assert.Equal(new[] { "LAPS: LONGITUDINAL 60d = 1500 mm (H25), SPIRAL 60d = 720 mm (H12),", " RINGS 60d = 1200 mm (H20)." },
                         Laps(Notes(ExampleP1())));
        }

        [Theory]
        [InlineData(25, 20)]
        [InlineData(20, 25)]
        public void Where_two_sizes_lap_only_each_other_only_the_larger_prints(double above, double below)
        {
            Input input = ShortPile().WithLongitudinal(0, 5000, 12, above, 5000, 9000, 12, below);
            Assert.Equal(new[]
            {
                "LAPS: LONGITUDINAL 60d = 1500 mm (H25), SPIRAL 48d = 576 mm (H12),",
                " RINGS 48d = 960 mm (H20).",
                LargerBar,
            }, Laps(Notes(input)));
        }

        /// <summary>
        /// Beside a bundle of three a blank lap is 1.2 times as long, though the larger bar that sizes it stands in pairs or alone:
        /// the note gives the length the bars are lapped by, and not the shorter one.
        /// </summary>
        [Theory]
        [InlineData(24, 25, 3, 16, 32, 2)]
        [InlineData(16, 32, 2, 24, 25, 3)]
        [InlineData(24, 25, 3, 8, 32, 1)]
        [InlineData(24, 32, 3, 16, 25, 2)]
        public void A_size_change_beside_a_bundle_of_three_prints_the_lap_that_is_drawn(int count, double bar, int bundle, int countBelow, double barBelow, int bundleBelow)
        {
            var input = new Input
            {
                Preferences = Input.With(stock: 12000, lapLong: Blank),
                Longitudinal = new List<LongitudinalZoneRow>
                {
                    new LongitudinalZoneRow(0, "P1", 0, 6000, count, bar, bundle), new LongitudinalZoneRow(1, "P1", 6000, 12000, countBelow, barBelow, bundleBelow),
                },
            };
            PileTypeSchedule type = input.Build().Types.Single();
            double[] drawn = type.Lines.SelectMany(l => l.Laps).Where(l => !double.IsNaN(l.Bar)).Select(l => Math.Round(l.Length)).Distinct().ToArray();
            string note = string.Join("", Laps(Notes(input))).Split(new[] { "SPIRAL" }, StringSplitOptions.None)[0];
            double[] given = System.Text.RegularExpressions.Regex.Matches(note, "= ([0-9,]+) mm").Cast<System.Text.RegularExpressions.Match>()
                                   .Select(m => double.Parse(m.Groups[1].Value, System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            Assert.NotEmpty(drawn);
            Assert.Equal(drawn.OrderBy(l => l), given.OrderBy(l => l));
        }

        [Theory]
        [InlineData(12000, "LAPS: SPIRAL 60d = 600 mm (H10),")]
        [InlineData(9000, "LAPS: LONGITUDINAL IN BUNDLES OF THREE 72d = 1800 mm (H25), SPIRAL 60d = 600 mm (H10),")]
        public void A_bundle_of_three_prints_its_longer_lap_only_when_it_laps(double stock, string first)
        {
            var input = new Input
            {
                Preferences = Input.With(stock: stock, lapLong: Blank),
                Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 12000, 24, 25, 3) },
            };
            Assert.Equal(new[] { first, " RINGS 40d = 640 mm (H16)." }, Laps(Notes(input)));
        }

        [Fact]
        public void An_unsized_overlap_adds_neither_a_size_nor_the_size_change_line()
        {
            // The cage ends only 600 mm past the change, short of the 1,000 mm lap.
            Input input = new Input().WithLongitudinal(0, 11400, 16, 25, 11400, 12000, 16, 20);
            PileTypeSchedule type = Expect.Type(input.Build(), "P1");
            Assert.NotEmpty(type.Lines);
            Assert.All(type.Lines, line => Assert.True(double.IsNaN(Assert.Single(line.Laps).Bar)));
            Assert.Equal(new[] { "LAPS: SPIRAL 60d = 600 mm (H10),", " RINGS 40d = 640 mm (H16)." },
                         Laps(SheetNotes.Lines(type, input.Preferences, None)));
        }

        [Fact]
        public void The_example_s_P1_prints_the_blocks_page_s_notes_with_H_and_the_user_s_lines_under_PROJECT_NOTES()
        {
            IReadOnlyList<string> notes = Notes(ExampleP1(), new[] { "Concrete C40/50.", "Piles to be tested per spec section 31" });

            Assert.Equal(new[]
            {
                "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE.",
                "SHAPE CODES AND STEEL NOTATION TO BS 8666:2005.",
                "H: STEEL GRADE B500A, B500B OR B500C TO BS 4449.",
                "COVER TO THE SPIRAL: 75 mm.",
                "LAPS: LONGITUDINAL 60d = 1500 mm (H25), SPIRAL 60d = 720 mm (H12),",
                " RINGS 60d = 1200 mm (H20).",
                "BARS ARE CUT FROM 12000 mm STOCK LENGTHS; LONGER RUNS ARE LAPPED AS ABOVE.",
                "THE SPIRAL TAKES 1.5 EXTRA TURNS AT ITS TOP AND AT ITS BOTTOM; A CHANGE OF PITCH IS NOT AN END.",
                " THE EXTRA TURNS TOUCH EACH OTHER; SHEET 1 DRAWS THEM APART FOR CLARITY.",
                "WHERE THE SPIRAL CHANGES PITCH OR SIZE INSIDE A CAGE, ONE SPIRAL LAPS THE OTHER.",
                "RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS.",
                "CUT LENGTHS ARE ROUNDED UP TO A MULTIPLE OF 25 mm.",
                " PROJECT NOTES:",
                " Concrete C40/50.",
                " Piles to be tested per spec section 31",
            }, notes);
        }

        [Fact]
        public void Under_BS_8666_2020_note_2_names_it_and_the_H_note_narrows_H_above_12_mm_on_a_line_of_its_own()
        {
            // The owner's answers on #1555 (-7963549076, -7963703376): note 2 names the project's edition, and the H note
            // follows 2020's Table 1, where H is B500A, B500B or B500C up to 12 mm and only B500B or B500C above it. Its second
            // line continues the first, so it takes no number, as the page the owner answered printed it (#1555's runs).
            IReadOnlyList<string> notes = Notes(ExampleP1(Input.With(lapLong: 60, lapSpiral: 60, lapRing: 60,
                                                                     shapes: BarShapeReference.Bs8666Of2020)));

            Assert.Equal(new[]
            {
                "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE.",
                "SHAPE CODES AND STEEL NOTATION TO BS 8666:2020.",
                "H: STEEL GRADE B500A, B500B OR B500C TO BS 4449 UP TO 12 mm,",
                " B500B OR B500C ABOVE 12 mm.",
                "COVER TO THE SPIRAL: 75 mm.",
                "LAPS: LONGITUDINAL 60d = 1500 mm (H25), SPIRAL 60d = 720 mm (H12),",
                " RINGS 60d = 1200 mm (H20).",
                "BARS ARE CUT FROM 12000 mm STOCK LENGTHS; LONGER RUNS ARE LAPPED AS ABOVE.",
                "THE SPIRAL TAKES 1.5 EXTRA TURNS AT ITS TOP AND AT ITS BOTTOM; A CHANGE OF PITCH IS NOT AN END.",
                " THE EXTRA TURNS TOUCH EACH OTHER; SHEET 1 DRAWS THEM APART FOR CLARITY.",
                "WHERE THE SPIRAL CHANGES PITCH OR SIZE INSIDE A CAGE, ONE SPIRAL LAPS THE OTHER.",
                "RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS.",
                "CUT LENGTHS ARE ROUNDED UP TO A MULTIPLE OF 25 mm.",
            }, notes);
        }

        [Fact]
        public void Without_the_user_s_lines_there_is_no_PROJECT_NOTES_heading()
        {
            IReadOnlyList<string> notes = Notes(ExampleP1());

            Assert.Equal(12, notes.Count);
            Assert.Equal("CUT LENGTHS ARE ROUNDED UP TO A MULTIPLE OF 25 mm.", notes.Last());
            Assert.DoesNotContain(notes, l => l.Contains("PROJECT NOTES"));
        }

        [Fact]
        public void The_user_s_lines_print_as_given_in_their_order_each_continuing_the_heading()
        {
            IReadOnlyList<string> notes = Notes(ExampleP1(), new[] { "b", "A note, lower case.", "3. NUMBERED BY HAND" });

            Assert.Equal(new[] { " PROJECT NOTES:", " b", " A note, lower case.", " 3. NUMBERED BY HAND" }, notes.Skip(12));
        }

        [Fact]
        public void Blank_laps_print_the_code_s_lap_in_bar_diameters_and_in_mm()
        {
            // #1368: 48d for a longitudinal bar to 19 mm, 60d from 20 mm, 48d for a spiral and for a ring.
            Input input = ExampleP1(Input.With(stock: 7000, lapLong: Blank, lapSpiral: Blank, lapRing: Blank))
                .WithLongitudinal(0, 10000, 20, 25, 10000, 18000, 10, 16);

            Assert.Equal(new[]
            {
                "LAPS: LONGITUDINAL 60d = 1500 mm (H25), 48d = 768 mm (H16), SPIRAL 48d = 576 mm (H12),",
                " RINGS 48d = 960 mm (H20).",
                LargerBar,
            }, Laps(Notes(input)));
        }

        [Fact]
        public void A_blank_lap_raised_to_the_300_mm_minimum_prints_its_rule_and_the_minimum_and_a_ring_s_is_not_raised()
        {
            // A 6 mm spiral: 48d = 288 mm, raised to 300 (K-03's minimum, #1368). The note keeps the rule and names the
            // minimum, as ACI 318-19 writes a lap (#1481, the owner's «48d, MIN. 300 mm (H6)»). A 6 mm ring keeps
            // 48d = 288 mm (no minimum).
            Input input = ExampleP1(Input.With(lapLong: 60, lapSpiral: Blank, lapRing: Blank));
            input.Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 18000, 6, 100) };
            input.Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 18000, 6, 2000) };

            Assert.Equal(new[]
            {
                "LAPS: LONGITUDINAL 60d = 1500 mm (H25), SPIRAL 48d, MIN. 300 mm (H6),",
                " RINGS 48d = 288 mm (H6).",
            }, Laps(Notes(input)));
        }

        [Fact]
        public void A_typed_lap_of_300_mm_prints_as_typed_and_not_as_a_raised_one()
        {
            // A typed 50 on an H6 spiral is 300 mm, which K-03 accepts. It is the user's rule, not one raised to the minimum,
            // so it prints as typed; a blank cell on the same bar prints 48d, MIN. 300 mm (#1481 -7952951132).
            Input input = ExampleP1(Input.With(lapLong: 60, lapSpiral: 50, lapRing: 60));
            input.Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 18000, 6, 100) };

            Assert.Equal("LAPS: LONGITUDINAL 60d = 1500 mm (H25), SPIRAL 50d = 300 mm (H6),", Laps(Notes(input))[0]);
        }

        [Fact]
        public void A_bar_s_size_prints_in_full_as_its_labels_write_it()
        {
            // A 5/8 in spiral, 15.875 mm, which V-01 accepts: its labels read H15.875 (BarShapes.TypeAndSize), and so does the
            // laps note, never H15.88 (#1457 gate). 60 x 15.875 = 952.5 mm, half away from zero to 953.
            Input input = ExampleP1();
            input.Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 18000, 15.875, 150) };

            Assert.Equal("LAPS: LONGITUDINAL 60d = 1500 mm (H25), SPIRAL 60d = 953 mm (H15.875),", Laps(Notes(input))[0]);
            Assert.Equal("H15.875", BarShapes.TypeAndSize(15.875, BarShapeReference.Bs8666Of2005));
        }

        [Fact]
        public void A_typed_fraction_of_a_lap_prints_as_typed_and_its_mm_rounds_half_away_from_zero()
        {
            // 40.5 x 25 = 1012.5 mm, printed 1,013; 60 x 12.5 = 750 mm.
            Input input = ExampleP1(Input.With(lapLong: 40.5, lapSpiral: 60, lapRing: 60));
            input.Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 18000, 12.5, 150) };

            Assert.Equal("LAPS: LONGITUDINAL 40.5d = 1013 mm (H25), SPIRAL 60d = 750 mm (H12.5),", Laps(Notes(input))[0]);
        }

        [Fact]
        public void Each_size_of_a_bar_type_prints_once_in_the_schedule_s_mark_order()
        {
            // H32 at the top, H25 below it, H32 again at the bottom: two sizes, the top's first.
            Input input = ExampleP1(Input.With(stock: 5500, lapLong: 60)).WithLongitudinal(0, 6000, 12, 32, 6000, 12000, 12, 25, 12000, 18000, 12, 32);
            PileSchedule schedule = input.Build();
            PileTypeSchedule type = Expect.Type(schedule, "P1");
            double[] sizes = Expect.Bars(type, BarRole.Longitudinal).Select(b => b.Bar).Distinct().ToArray();

            string first = Laps(SheetNotes.Lines(type, input.Preferences, None))[0];

            Assert.Equal(new[] { 32.0, 25.0 }, sizes);
            Assert.StartsWith("LAPS: LONGITUDINAL 60d = 1920 mm (H32), 60d = 1500 mm (H25), SPIRAL", first);
        }

        [Fact]
        public void A_type_without_rings_ends_its_laps_after_the_spiral_and_says_nothing_of_rings()
        {
            Input input = ExampleP1();
            input.Rings.Clear();

            IReadOnlyList<string> notes = Notes(input);

            Assert.Equal(new[] { "LAPS: LONGITUDINAL 60d = 1500 mm (H25), SPIRAL 60d = 720 mm (H12)." }, Laps(notes));
            Assert.DoesNotContain(notes, l => l.Contains("RING"));
            Assert.Equal(10, notes.Count);
        }

        /// <summary>Note 2 names the shape and steel reference for either rounding setting.</summary>
        [Theory]
        [InlineData(BarShapeReference.Bs8666Of2005, true, "BS 8666:2005")]
        [InlineData(BarShapeReference.Bs8666Of2005, false, "BS 8666:2005")]
        [InlineData(BarShapeReference.Bs8666Of2020, true, "BS 8666:2020")]
        [InlineData(BarShapeReference.Bs8666Of2020, false, "BS 8666:2020")]
        public void Note_two_names_the_reference_without_claiming_compliance(BarShapeReference shapes, bool roundAsCode, string edition)
        {
            IReadOnlyList<string> notes = Notes(ExampleP1(Input.With(shapes: shapes, roundAsCode: roundAsCode)));

            Assert.Equal("SHAPE CODES AND STEEL NOTATION TO " + edition + ".", notes[1]);
            Assert.DoesNotContain(notes, line => line.Contains("COMPLIES"));
        }

        [Fact]
        public void No_extra_spiral_turns_and_whole_mm_rounding_say_so_and_claim_no_compliance()
        {
            // The box not ticked: the schedule does not round as BS 8666 says, so note 2 names it for the shape codes and the
            // steel's notation alone (#1556, the owner's answer issuecomment-7964322326: «A · لا تدّعي المطابقة»).
            IReadOnlyList<string> notes = Notes(ExampleP1(Input.With(lapLong: 60, lapSpiral: 60, lapRing: 60,
                                                                     endTurns: SpiralEndTurns.None, roundAsCode: false)));

            Assert.Equal("SHAPE CODES AND STEEL NOTATION TO BS 8666:2005.", notes[1]);
            Assert.DoesNotContain(notes, l => l.Contains("COMPLIES"));
            Assert.Contains("THE SPIRAL TAKES NO EXTRA TURNS AT ITS TOP OR AT ITS BOTTOM.", notes);
            Assert.Equal("CUT LENGTHS ARE ROUNDED UP TO A MULTIPLE OF 1 mm.", notes.Last());
            Assert.DoesNotContain(notes, l => l.Contains("1.5 EXTRA"));
        }

        [Fact]
        public void The_end_turns_note_and_the_schedule_read_one_number_of_turns()
        {
            // The schedule winds PilePreferences.SpiralExtraTurns onto its top and bottom spiral zones, and the note prints it.
            Assert.Equal(1.5, Input.With(endTurns: SpiralEndTurns.OneAndAHalf).SpiralExtraTurns);
            Assert.Equal(0, Input.With(endTurns: SpiralEndTurns.None).SpiralExtraTurns);
            Assert.Equal(0, Input.With(endTurns: (SpiralEndTurns)7).SpiralExtraTurns);

            Input input = ExampleP1();
            PileTypeSchedule type = Expect.Type(input.Build(), "P1");
            CageZone top = type.Zones.Single(z => z.Table == PileTables.Spiral && z.From == 0);
            CageZone bottom = type.Zones.Single(z => z.Table == PileTables.Spiral && z.To == 18000);
            Assert.Equal((3000 - 75) / 100.0 + 1.5, top.Turns.Value, 9);
            Assert.Equal(15000 / 150.0 + 1.5 + 720 / BarCutting.HelixTurn(1038, 150), bottom.Turns.Value, 9);     // its lap too (#1214)
            Assert.Contains("THE SPIRAL TAKES 1.5 EXTRA TURNS AT ITS TOP AND AT ITS BOTTOM; A CHANGE OF PITCH IS NOT AN END.",
                            SheetNotes.Lines(type, input.Preferences, None));
        }

        /// <summary>
        /// How a bundle's laps stand (#1809, #1981): level at a joint between two cages (the owner on #1222, «الوصلات هتبقى
        /// فى نفس مكان مع تحذير») and where the bars change size, staggered elsewhere (#1494). A 1000 mm pile, cover 100, H32
        /// unless the zone says so; the main lap is 43.75 bar diameters, 1,400 mm for H32, so 1.3 laps are 1,820 mm, which the
        /// core rounds up to 1,825. <paramref name="zones"/> is (from, to, count, bar, bars in a bundle) for each zone.
        /// </summary>
        [Theory]
        [InlineData(24900, Blank, new double[] { 0, 20900, 26, 32, 2, 20900, 24900, 13, 32, 1 },
            "THE LAPS OF ONE BUNDLE'S BARS ARE LEVEL AT A JOINT BETWEEN TWO CAGES.")]
        [InlineData(30000, 60000, new double[] { 0, 30000, 26, 32, 2 },
            "THE LAPS OF ONE BUNDLE'S BARS ARE STAGGERED BY AT LEAST 1825 mm (H32).")]
        [InlineData(30000, -60000, new double[] { 0, 30000, 26, 32, 2 },        // minus: staggered by one lap
            "THE LAPS OF ONE BUNDLE'S BARS ARE STAGGERED BY AT LEAST 1400 mm (H32).")]
        [InlineData(40000, 24000, new double[] { 0, 40000, 26, 32, 2 },
            "THE LAPS OF ONE BUNDLE'S BARS ARE LEVEL AT A JOINT BETWEEN TWO CAGES,",
            " AND STAGGERED BY AT LEAST 1825 mm (H32) INSIDE A CAGE.")]
        [InlineData(30000, 60000, new double[] { 0, 30000, 30, 25, 3 },
            "THE LAPS OF ONE BUNDLE'S BARS ARE STAGGERED BY AT LEAST 1425 mm (H25).")]
        [InlineData(14000, 60000, new double[] { 0, 8000, 26, 32, 2, 8000, 14000, 26, 25, 2 },
            "THE LAPS OF ONE BUNDLE'S BARS ARE LEVEL WHERE THE BARS CHANGE SIZE.")]
        [InlineData(30000, 60000, new double[] { 0, 15000, 26, 32, 2, 15000, 30000, 26, 25, 2 },
            "THE LAPS OF ONE BUNDLE'S BARS ARE LEVEL WHERE THE BARS CHANGE SIZE,",
            " AND STAGGERED BY AT LEAST 1825 mm (H32), 1425 mm (H25) ELSEWHERE.")]
        [InlineData(40000, 24000, new double[] { 0, 8000, 26, 32, 2, 8000, 40000, 26, 25, 2 },
            "THE LAPS OF ONE BUNDLE'S BARS ARE LEVEL AT A JOINT BETWEEN TWO CAGES",
            " AND WHERE THE BARS CHANGE SIZE,",
            " AND STAGGERED BY AT LEAST 1425 mm (H25) ELSEWHERE.")]
        [InlineData(14000, Blank, new double[] { 0, 8000, 26, 32, 2, 8000, 14000, 26, 25, 2 },     // the joint is at the change
            "THE LAPS OF ONE BUNDLE'S BARS ARE LEVEL AT A JOINT BETWEEN TWO CAGES.")]
        [InlineData(9000, Blank, new double[] { 0, 9000, 26, 32, 2 })]                             // no lap
        [InlineData(30000, Blank, new double[] { 0, 30000, 26, 32, 1 })]                           // not bundled
        [InlineData(14000, 60000, new double[] { 0, 8000, 26, 32, 1, 8000, 14000, 26, 25, 1 })]    // not bundled
        public void How_a_bundle_s_laps_stand_prints_before_the_stock_length(double cage, double lift, double[] zones, params string[] expected)
        {
            BundleNoteIs(expected, cage, lift, zones, 0);
        }

        [Fact]
        public void The_pairs_in_case_21_lap_by_the_H32_alone()
        {
            var input = new Input
            {
                Preferences = Input.With(lapLong: 43.75, lapSpiral: 50, lapRing: 48, minimum: 80, lifted: Blank, projection: 53.125),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1000, 100, 24900, 4) },
                Longitudinal = new List<LongitudinalZoneRow>
                {
                    new LongitudinalZoneRow(0, "P1", 0, 20900, 26, 32, 2),
                    new LongitudinalZoneRow(1, "P1", 20900, 24900, 26, 25, 2),
                },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 20900, 16, 150), new SpiralZoneRow(1, "P1", 20900, 24900, 12, 150) },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 24900, 20, 2000) },
            };
            Assert.Equal(new[]
            {
                "LAPS: LONGITUDINAL 43.75d = 1400 mm (H32), SPIRAL 50d = 800 mm (H16), 50d = 600 mm (H12),",
                " RINGS 48d = 960 mm (H20).",
                LargerBar,
            }, Laps(Notes(input)));
        }

        [Fact]
        public void A_bundle_s_laps_level_at_a_joint_and_at_a_change_of_size_say_both()
        {
            // docs/rebarx/cases/21: with the bars 53.125 bar diameters above the pile head, the joints end at 10,300 and
            // 20,900 mm and the change of size laps by itself, from 20,900 to 22,300. No bundle's lap is staggered.
            BundleNoteIs(new[] { "THE LAPS OF ONE BUNDLE'S BARS ARE LEVEL AT A JOINT BETWEEN TWO CAGES", " AND WHERE THE BARS CHANGE SIZE." },
                         24900, Blank, new double[] { 0, 20900, 26, 32, 2, 20900, 24900, 26, 25, 2 }, 53.125);
        }

        [Fact]
        public void The_bundle_laps_note_goes_on_under_itself_for_many_bar_sizes()
        {
            // The notes block holds about 100 characters on a line and does not wrap.
            double[] sizes = { 40, 32, 25, 20, 16 };
            double[] zones = sizes.SelectMany((bar, i) => new[] { i * 13000.0, (i + 1) * 13000, 20, bar, 2 }).ToArray();
            BundleNoteIs(new[]
            {
                "THE LAPS OF ONE BUNDLE'S BARS ARE LEVEL AT A JOINT BETWEEN TWO CAGES", " AND WHERE THE BARS CHANGE SIZE,",
                " AND STAGGERED BY AT LEAST 2275 mm (H40), 1825 mm (H32), 1425 mm (H25), 1150 mm (H20),", " 925 mm (H16) ELSEWHERE.",
            }, 65000, 60000, zones, 40);
        }

        [Fact]
        public void The_stagger_list_of_a_bundle_with_many_sizes_breaks_between_sizes()
        {
            double[] sizes = { 8, 10, 12, 16, 20, 25, 32, 40 };
            double[] zones = sizes.SelectMany((size, i) => new double[] { i * 20000, (i + 1) * 20000, 12, size, 2 }).ToArray();
            BundleNoteIs(new[]
            {
                "THE LAPS OF ONE BUNDLE'S BARS ARE LEVEL WHERE THE BARS CHANGE SIZE,",
                " AND STAGGERED BY AT LEAST 475 mm (H8), 575 mm (H10), 700 mm (H12), 925 mm (H16),",
                " 1150 mm (H20), 1425 mm (H25), 3475 mm (H32), 2275 mm (H40) ELSEWHERE.",
            }, 160000, 200000, zones, 0);
        }

        private static void BundleNoteIs(string[] expected, double cage, double lift, double[] zones, double projection)
        {
            var input = new Input
            {
                Preferences = Input.With(lapLong: 43.75, lapSpiral: 50, lapRing: 48, minimum: 80, lifted: Math.Abs(lift), projection: projection,
                                         stagger: lift < 0 ? BundleLapStagger.OneLap : BundleLapStagger.OnePointThreeLaps),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1000, 100, cage, 2) },
                Longitudinal = Enumerable.Range(0, zones.Length / 5).Select(i => new LongitudinalZoneRow(
                    i, "P1", zones[5 * i], zones[5 * i + 1], zones[5 * i + 2], zones[5 * i + 3], zones[5 * i + 4])).ToList(),
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, cage, 16, 150) },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, cage, 20, 2000) },
            };

            List<string> notes = Notes(input).ToList();

            int stock = notes.FindIndex(l => l.StartsWith("BARS ARE CUT FROM", StringComparison.Ordinal));
            int laps = notes.FindIndex(l => l.StartsWith("LAPS:", StringComparison.Ordinal));
            Assert.Equal(" RINGS 48d = 960 mm (H20).", notes[laps + 1]);
            int start = laps + 2;
            if (zones.Where((_, i) => i % 5 == 3).Distinct().Count() > 1)
                Assert.Equal(LargerBar, notes[start++]);
            Assert.Equal(expected, notes.Skip(start).Take(stock - start));
            Assert.Equal(notes.Take(start).Concat(notes.Skip(stock)),
                SheetNotes.Lines(Expect.Type(input.Build(), "P1"), input.Preferences, None, print: id => id != "N-06"));
            Assert.Equal(expected.Length == 0 ? 0 : 1, notes.Count(l => l.Contains("BUNDLE'S")));
        }

        [Fact]
        public void The_stock_length_prints_from_Settings()
        {
            // A stock off the cut-length step stops every bar (PileScheduleBuilder.CheckStockOnStep), so the notes, which take
            // no stopped type, print a whole number of mm.
            IReadOnlyList<string> notes = Notes(ExampleP1(Input.With(stock: 9500, lapLong: 60, lapSpiral: 60, lapRing: 60)));

            Assert.Contains("BARS ARE CUT FROM 9500 mm STOCK LENGTHS; LONGER RUNS ARE LAPPED AS ABOVE.", notes);
        }

        [Fact]
        public void The_cover_is_the_type_s_own_or_where_it_gives_none_the_project_s()
        {
            Input own = ExampleP1(new PilePreferences(12000, 60, 60, 60, 100, cover: 50));
            own.Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1200, 62.5, 18000, 2) };
            Input inherited = ExampleP1(new PilePreferences(12000, 60, 60, 60, 100, cover: 50));
            inherited.Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1200, null, 18000, 2) };

            Assert.Contains("COVER TO THE SPIRAL: 62.5 mm.", Notes(own));
            Assert.Contains("COVER TO THE SPIRAL: 50 mm.", Notes(inherited));
            // The note prints the cover the schedule placed the bars with, which it carries (one rule, in the builder).
            Assert.Equal(62.5, Expect.Type(own.Build(), "P1").Cover);
            Assert.Equal(50, Expect.Type(inherited.Build(), "P1").Cover);
        }

        [Fact]
        public void A_type_an_Error_stopped_has_no_notes()
        {
            // The elevation sheet draws no such type (PileScenes.Drawable), and its notes would mislead (#1457 gate). No cover on the type
            // and none in Settings, or one over the maximum: V-01 stops every bar type, and the cover would still print.
            Input unknown = ExampleP1();
            unknown.Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1200, null, 18000, 2) };
            Assert.True(double.IsNaN(Refused(unknown).Cover));

            Input deep = ExampleP1();
            deep.Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1200, 600, 18000, 2) };
            Assert.Equal(600, Refused(deep).Cover);

            // A spiral pitched under its bar stops the spiral alone; the type is still refused. So is a type with no spiral.
            Input underPitched = ExampleP1();
            underPitched.Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 18000, 12, 10) };
            Assert.True(Refused(underPitched).BarsCollide);

            Input noSpiral = ExampleP1();
            noSpiral.Spiral.Clear();
            PileSchedule warned = PileSchedule.Build(new PileProject(noSpiral.Preferences, noSpiral.Types, noSpiral.Longitudinal, noSpiral.Spiral,
                                                                     noSpiral.Rings, noSpiral.Piles, noSpiral.Caps));
            IReadOnlyList<string> lines = SheetNotes.Lines(Expect.Type(warned, "P1"), warned.Preferences, None);
            Assert.DoesNotContain(lines, line => line.Contains("SPIRAL TAKES") || line.Contains("SPIRAL 60d"));     // drawn without it (#1839)
        }

        // A typed lap or stock length that cannot be used is not what the bars were cut to, so the notes print what was (#1839).
        [Fact]
        public void The_notes_print_the_settings_the_bars_were_cut_with()
        {
            Input input = ExampleP1();
            input.Preferences = Input.With(stock: 0, lapLong: 480, lapSpiral: 60, lapRing: 60);
            PileSchedule schedule = PileSchedule.Build(new PileProject(input.Preferences, input.Types, input.Longitudinal, input.Spiral,
                                                                       input.Rings, input.Piles, input.Caps));
            IReadOnlyList<string> lines = SheetNotes.Lines(Expect.Type(schedule, "P1"), schedule.Preferences, None);
            Assert.Contains(lines, line => line.StartsWith("BARS ARE CUT FROM 12000 mm"));
            Assert.Contains(lines, line => line.StartsWith("LAPS: LONGITUDINAL 60d = 1500 mm (H25)"));
        }

        // The type as the schedule builds it, Errors and all, after showing that an Error stopped a bar type of it and that
        // the notes refuse it by name.
        private static PileTypeSchedule Refused(Input input)
        {
            PileSchedule schedule = PileSchedule.Build(new PileProject(input.Preferences, input.Types, input.Longitudinal, input.Spiral,
                                                                       input.Rings, input.Piles, input.Caps));
            PileTypeSchedule type = Expect.Type(schedule, "P1");
            Assert.True(type.DrawingStops);
            Assert.Equal("type", Assert.Throws<ArgumentException>(() => SheetNotes.Lines(type, input.Preferences, None)).ParamName);
            return type;
        }

        [Fact]
        public void Nulls_are_refused_by_name()
        {
            Input input = ExampleP1();
            PileTypeSchedule type = Expect.Type(input.Build(), "P1");

            Assert.Equal("type", Assert.Throws<ArgumentNullException>(() => SheetNotes.Lines(null, input.Preferences, None)).ParamName);
            Assert.Equal("preferences", Assert.Throws<ArgumentNullException>(() => SheetNotes.Lines(type, null, None)).ParamName);
            Assert.Equal("projectNotes", Assert.Throws<ArgumentNullException>(() => SheetNotes.Lines(type, input.Preferences, null)).ParamName);
            Assert.Equal("projectNotes", Assert.Throws<ArgumentException>(() => SheetNotes.Lines(type, input.Preferences, new string[] { null })).ParamName);
        }

        [Fact]
        public void The_lines_are_not_the_caller_s_to_change()
        {
            IReadOnlyList<string> notes = Notes(ExampleP1(), new[] { "A" });

            Assert.False(notes is string[], "A string[] could be cast back and written.");
            Assert.Throws<NotSupportedException>(() => ((IList<string>)notes)[0] = "changed");
        }
    }
}
