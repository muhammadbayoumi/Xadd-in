using System.Globalization;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The pile caps (#788, the owner's «جدول Pile caps (مُوصى به)», issuecomment-7836615841): the piles table names each
    /// pile's cap, the pile caps table gives each cap its thickness, typed once, and Settings the embedment of the piles'
    /// heads in the cap. A type's cap is the thickness most of its piles stand under, with the embedment; piles under caps
    /// of different thickness are warned (C-04). No cap input stops a bar.
    /// </summary>
    public class CapTests
    {
        private static double Number(Issue issue, string key)
        {
            return double.Parse(issue.Data[key], CultureInfo.InvariantCulture);
        }

        /// <summary>The example's two piles, A1 and A2 of P1, each under the cap named, and the caps table given.</summary>
        private static Input Capped(string a1, string a2, double embedment = 75, params PileCapRow[] caps)
        {
            var input = new Input { Preferences = Input.With(embedment: embedment) };
            input.Piles[0] = new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -14.575, cap: a1);
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -14.575, cap: a2);
            input.Caps.AddRange(caps);
            return input;
        }

        [Fact]
        public void A_type_whose_piles_stand_under_no_cap_has_no_cap()
        {
            PileSchedule schedule = new Input().Build();

            Expect.Only(schedule);
            Assert.Null(Expect.Type(schedule, "P1").Cap);
        }

        [Fact]
        public void A_type_takes_the_thickness_of_its_piles_cap_and_the_embedment_in_settings()
        {
            PileSchedule schedule = Capped("PC1", " pc1 ", 75, new PileCapRow(0, "PC1", 1500)).Build();

            Expect.Only(schedule);
            PileTypeCap cap = Expect.Type(schedule, "P1").Cap;
            Assert.NotNull(cap);
            Assert.Equal(1500.0, cap.Thickness);
            Assert.Equal(75.0, cap.Embedment);
        }

        [Theory]
        [InlineData("PC1")]
        [InlineData(null)]                 // no cap: the type carries its piles' cut-off all the same (#1544)
        public void A_type_carries_the_cut_off_its_piles_share_with_a_cap_or_without(string cap)
        {
            PileSchedule schedule = Capped(cap, cap, 75, new PileCapRow(0, "PC1", 1500)).Build();

            Expect.Only(schedule);
            PileTypeSchedule type = Expect.Type(schedule, "P1");
            Assert.Equal(cap == null, type.Cap == null);
            Assert.Equal(-2.5, type.CutOff);
        }

        [Fact]
        public void A_type_whose_embedment_is_refused_keeps_its_cap_and_its_cut_off()
        {
            PileTypeSchedule type = Expect.Type(Capped("PC1", "PC1", -1, new PileCapRow(0, "PC1", 1500)).Build(), "P1");

            Assert.Equal(1500.0, type.Cap.Thickness);
            Assert.Equal(-2.5, type.CutOff);
        }

        [Fact]
        public void A_type_whose_piles_are_only_a_typed_number_has_no_cut_off()
        {
            var input = new Input();
            input.Piles.Clear();

            Assert.Null(Expect.Type(input.Build(), "P1").CutOff);
        }

        [Theory]
        [InlineData(-3.0, false, "PC1")]          // the piles' cut-offs differ
        [InlineData(-2.5000001, false, "PC1")]    // by a hair: no tolerance
        [InlineData(null, false, "PC1")]          // a blank cut-off
        [InlineData(-1500.0, true, "PC1")]        // refused (V-01, below -1000 m)
        [InlineData(double.NaN, true, "PC1")]     // both piles refused at one level, -1500: a refused level is no shared cut-off
        [InlineData(-3.0, false, null)]           // and the same without a cap (#1544)
        [InlineData(-2.5000001, false, null)]
        [InlineData(null, false, null)]
        [InlineData(-1500.0, true, null)]
        [InlineData(double.NaN, true, null)]
        public void A_type_whose_piles_do_not_share_one_known_cut_off_has_none(double? a2, bool refused, string cap)
        {
            // The owner's «Real levels» (#788 issuecomment-7864135860): a type whose piles differ is drawn with depths.
            Input input = Capped(cap, cap, 75, new PileCapRow(0, "PC1", 1500));
            if (double.IsNaN(a2 ?? 0)) input.Piles[0] = new PileRow(0, "A1", "P1", 1000.0, 2000.0, -1500.0, -14.5, cap: cap);
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, double.IsNaN(a2 ?? 0) ? -1500.0 : a2, -14.5, cap: cap);
            PileSchedule schedule = input.Build();

            Assert.Equal(refused, schedule.Issues.Any(issue => issue.RuleId == "V-01"));
            PileTypeSchedule type = Expect.Type(schedule, "P1");
            Assert.Equal(cap == null ? (double?)null : 1500.0, type.Cap?.Thickness);
            Assert.Null(type.CutOff);
        }

        [Fact]
        public void A_blank_embedment_is_none()
        {
            PileSchedule schedule = Capped("PC1", "PC1", double.NaN, new PileCapRow(0, "PC1", 1500)).Build();

            Expect.Only(schedule);
            Assert.Equal(0.0, Expect.Type(schedule, "P1").Cap.Embedment);
        }

        [Fact]
        public void The_embedment_a_new_project_starts_with_is_100_mm()
        {
            // The owner's «100 مم هو الافتراضي للمشروع الجديد» (#1635 -7967481323).
            Assert.Equal(100, PilePreferences.DefaultEmbedment);
            Assert.True(double.IsNaN(new PilePreferences(12000, 40, 60, 40, 100).Embedment));
        }

        [Fact]
        public void The_vector_case_of_a_new_project_s_caps_takes_the_default_embedment()
        {
            // So the model's case and the core's default cannot part (#1635; the gap #1621 found in the edition's default).
            PileProject project = PileVectorTheories.CaseInput("caps-new-project-embedment");

            Assert.Equal(PilePreferences.DefaultEmbedment, project.Preferences.Embedment);
            Assert.Equal(100.0, Expect.Type(PileSchedule.Build(project), "P1").Cap.Embedment);
        }

        [Theory]
        [InlineData(-1.0)]
        [InlineData(1000.5)]
        [InlineData(double.PositiveInfinity)]
        public void An_impossible_embedment_is_read_as_blank_and_the_cap_is_drawn_with_none(double embedment)
        {
            PileSchedule schedule = Capped("PC1", "PC1", embedment, new PileCapRow(0, "PC1", 1500)).Build();
            PileSchedule blank = Capped("PC1", "PC1", double.NaN, new PileCapRow(0, "PC1", 1500)).Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Only(schedule, PileRules.ValueImpossible);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, PileTables.Embedment);
            Assert.Empty(issue.Blocks);
            Assert.Equal("0", issue.Data["min"]);
            Assert.Equal("1000", issue.Data["max"]);
            Assert.Equal("blank", issue.Data["used"]);
            Assert.True(schedule.IsComplete);
            PileTypeCap cap = Expect.Type(schedule, "P1").Cap, asBlank = Expect.Type(blank, "P1").Cap;
            Assert.Equal((asBlank.Thickness, asBlank.Embedment), (cap.Thickness, cap.Embedment));
            Assert.Equal((1500.0, 0.0), (cap.Thickness, cap.Embedment));
            Expect.BuiltAs(blank, schedule);
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(-1500.0)]
        [InlineData(10000.5)]
        [InlineData(double.NaN)]
        public void An_impossible_thickness_is_refused_on_its_cell_and_its_cap_gives_none(double thickness)
        {
            PileSchedule schedule = Capped("PC1", "PC1", 75, new PileCapRow(0, "PC1", thickness)).Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Only(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Caps, 0, PileTables.Thickness);
            Assert.Empty(issue.Blocks);
            Assert.Equal("true", issue.Data["above"]);
            Assert.Equal("10000", issue.Data["max"]);
            Assert.Null(Expect.Type(schedule, "P1").Cap);
        }

        [Fact]
        public void A_thickness_of_10000_mm_is_taken()
        {
            PileSchedule schedule = Capped("PC1", "PC1", 1000, new PileCapRow(0, "PC1", 10000)).Build();

            Expect.Only(schedule);
            Assert.Equal(10000.0, Expect.Type(schedule, "P1").Cap.Thickness);
            Assert.Equal(1000.0, Expect.Type(schedule, "P1").Cap.Embedment);
        }

        [Fact]
        public void A_cap_row_with_no_name_is_warned_and_left_out_unchecked()
        {
            // Its thickness is impossible, but the row is left out, so V-01 does not read it.
            PileSchedule schedule = Capped("PC1", "PC1", 75, new PileCapRow(0, "  ", -1), new PileCapRow(1, "PC1", 1500)).Build();

            Issue issue = Expect.Single(schedule, PileRules.CapWithoutName);
            Expect.Only(schedule, PileRules.CapWithoutName);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Empty(issue.Data);
            Expect.Cell(issue.Cells.Single(), PileTables.Caps, 0, PileTables.Cap);
            Assert.Equal(1500.0, Expect.Type(schedule, "P1").Cap.Thickness);
        }

        [Fact]
        public void Cap_rows_that_share_a_name_are_warned_and_the_first_counts()
        {
            PileSchedule schedule = Capped("PC1", "PC1", 75, new PileCapRow(0, "PC1", 1500), new PileCapRow(1, "PC2", 1200),
                                           new PileCapRow(2, " pc1", 1800), new PileCapRow(3, "PC1 ", 2100)).Build();

            Issue issue = Expect.Single(schedule, PileRules.CapNameRepeated);
            Expect.Only(schedule, PileRules.CapNameRepeated);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal(2, issue.Data.Count);
            Assert.Equal("PC1", issue.Data["cap"]);
            Assert.Equal("3", issue.Data["count"]);
            Assert.Equal(new[] { 0, 2, 3 }, issue.Cells.Select(c => c.Row).ToArray());
            Assert.All(issue.Cells, c => Assert.Equal(PileTables.Caps, c.Table));
            Assert.All(issue.Cells, c => Assert.Equal(PileTables.Cap, c.Column));
            Assert.Equal(1500.0, Expect.Type(schedule, "P1").Cap.Thickness);
        }

        [Fact]
        public void A_repeated_cap_row_with_an_impossible_thickness_is_still_checked()
        {
            PileSchedule schedule = Capped("PC1", "PC1", 75, new PileCapRow(0, "PC1", 1500), new PileCapRow(1, "PC1", 0)).Build();

            Expect.Single(schedule, PileRules.CapNameRepeated);
            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Caps, 1, PileTables.Thickness);
            Assert.Equal(1500.0, Expect.Type(schedule, "P1").Cap.Thickness);
        }

        [Fact]
        public void A_pile_that_names_a_cap_the_table_lacks_is_warned_and_stands_under_none()
        {
            PileSchedule schedule = Capped("PC9", "PC1", 75, new PileCapRow(0, "PC1", 1500)).Build();

            Issue issue = Expect.Single(schedule, PileRules.UnknownCap);
            Expect.Only(schedule, PileRules.UnknownCap);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal(2, issue.Data.Count);
            Assert.Equal("A1", issue.Data["pile"]);
            Assert.Equal("PC9", issue.Data["cap"]);
            Expect.Cell(issue.Cells.Single(), PileTables.Piles, 0, PileTables.Cap);
            Assert.Equal(1500.0, Expect.Type(schedule, "P1").Cap.Thickness);
        }

        [Fact]
        public void A_pile_that_names_a_cap_whose_thickness_was_refused_is_not_warned_again()
        {
            PileSchedule schedule = Capped("PC1", "PC2", 75, new PileCapRow(0, "PC1", -5), new PileCapRow(1, "PC2", 1200)).Build();

            Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Only(schedule, PileRules.ValueImpossible);
            Assert.Equal(1200.0, Expect.Type(schedule, "P1").Cap.Thickness);
        }

        [Fact]
        public void A_pile_with_a_blank_cap_stands_under_none_and_is_not_warned()
        {
            PileSchedule schedule = Capped(null, "  ", 75, new PileCapRow(0, "PC1", 1500)).Build();

            Expect.Only(schedule);
            Assert.Null(Expect.Type(schedule, "P1").Cap);
        }

        [Fact]
        public void Piles_of_a_type_under_caps_of_one_thickness_are_not_warned()
        {
            PileSchedule schedule = Capped("PC1", "PC2", 75, new PileCapRow(0, "PC1", 1500),
                                           new PileCapRow(1, "PC2", 1500.0000000001)).Build();

            Expect.Only(schedule);
            Assert.Equal(1500.0, Expect.Type(schedule, "P1").Cap.Thickness);
        }

        [Fact]
        public void A_kind_is_held_to_its_thinnest_cap_not_to_the_last_it_took()
        {
            // 1500 mm, then 0.0000006 mm and 0.0000012 mm thicker, then 1800 mm, as P-07 holds lengths. The second is within
            // the 1e-6 mm tolerance of the first; the third of the second, not of the first, so it starts a kind of its own.
            var input = Capped("PC1", "PC2", 75, new PileCapRow(0, "PC1", 1500), new PileCapRow(1, "PC2", 1500.0000006),
                               new PileCapRow(2, "PC3", 1500.0000012), new PileCapRow(3, "PC4", 1800));
            input.Piles.Add(new PileRow(2, "A3", "P1", 1007.2, 2000.0, -2.5, -14.575, cap: "PC3"));
            input.Piles.Add(new PileRow(3, "A4", "P1", 1010.8, 2000.0, -2.5, -14.575, cap: "PC4"));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.CapThicknessesDiffer);
            Assert.Equal("3", issue.Data["thicknesses"]);
            Assert.Equal(1500.0, Number(issue, "thickness1"));     // the kind's thinnest, not PC2's
            Assert.Equal("2", issue.Data["piles1"]);
            Assert.Equal(1500.0000012, Number(issue, "thickness2"));
            Assert.Equal("1", issue.Data["piles2"]);
            Assert.Equal(1800.0, Number(issue, "thickness3"));
            Assert.Equal("1", issue.Data["piles3"]);
        }

        [Fact]
        public void A_type_under_caps_of_different_thickness_is_warned_and_takes_the_one_most_of_its_piles_have()
        {
            // A1 under PC1, 1800 mm; A2 and A3 under PC2, 1500 mm; A4 under no cap.
            var input = Capped("PC1", "PC2", 75, new PileCapRow(0, "PC1", 1800), new PileCapRow(1, "PC2", 1500));
            input.Piles.Add(new PileRow(2, "A3", "P1", 1007.2, 2000.0, -2.5, -14.575, cap: "pc2"));
            input.Piles.Add(new PileRow(3, "A4", "P1", 1010.8, 2000.0, -2.5, -14.575));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.CapThicknessesDiffer);
            Expect.Only(schedule, PileRules.CapThicknessesDiffer, PileRules.TypedCountDiffers);
            Assert.True(schedule.IsComplete);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Empty(issue.Blocks);
            Assert.Equal(7, issue.Data.Count);
            Assert.Equal(1500.0, Number(issue, "drawn"));
            Assert.Equal("P1", issue.Data["type"]);
            Assert.Equal("2", issue.Data["thicknesses"]);
            Assert.Equal(1500.0, Number(issue, "thickness1"));
            Assert.Equal("2", issue.Data["piles1"]);
            Assert.Equal(1800.0, Number(issue, "thickness2"));
            Assert.Equal("1", issue.Data["piles2"]);
            Assert.Equal(new[] { 1, 2, 0 }, issue.Cells.Select(c => c.Row).ToArray());
            Assert.All(issue.Cells, c => Assert.Equal(PileTables.Piles, c.Table));
            Assert.All(issue.Cells, c => Assert.Equal(PileTables.Cap, c.Column));
            Assert.Equal(1500.0, Expect.Type(schedule, "P1").Cap.Thickness);
        }

        [Fact]
        public void A_tie_takes_the_thickness_whose_first_pile_comes_first()
        {
            // A1 under PC2, 1800 mm, and A2 under PC1, 1500 mm: one pile each, so A1's cap, the first row, is drawn.
            PileSchedule schedule = Capped("PC2", "PC1", 75, new PileCapRow(0, "PC1", 1500), new PileCapRow(1, "PC2", 1800)).Build();

            Issue issue = Expect.Single(schedule, PileRules.CapThicknessesDiffer);
            Assert.Equal(1500.0, Number(issue, "thickness1"));
            Assert.Equal(1800.0, Number(issue, "drawn"));
            Assert.Equal(1800.0, Expect.Type(schedule, "P1").Cap.Thickness);
        }

        [Fact]
        public void Each_type_takes_its_own_piles_caps()
        {
            var input = Capped("PC1", "PC1", 50, new PileCapRow(0, "PC1", 1500), new PileCapRow(1, "PC2", 2000));
            input.Types.Add(new PileTypeRow(1, "P2", 1000, 75, 12000, null));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 20));
            input.Spiral.Add(new SpiralZoneRow(1, "P2", 0, 12000, 10, 150));
            input.Piles.Add(new PileRow(2, "B1", "P2", 1007.2, 2000.0, -2.5, -14.575, cap: "PC2"));
            input.Piles.Add(new PileRow(3, "B2", "P9", 1010.8, 2000.0, -2.5, -14.575, cap: "PC1"));

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.UnknownType);
            Assert.Equal(1500.0, Expect.Type(schedule, "P1").Cap.Thickness);
            Assert.Equal(2000.0, Expect.Type(schedule, "P2").Cap.Thickness);
            Assert.Equal(50.0, Expect.Type(schedule, "P2").Cap.Embedment);
        }

        [Fact]
        public void The_piles_carry_the_cap_they_name()
        {
            PileSchedule schedule = Capped("PC1", null, 75, new PileCapRow(0, "PC1", 1500)).Build();

            Assert.Equal(new[] { "PC1", null }, schedule.Piles.Select(p => p.Row.Cap).ToArray());
        }

        private static Issue[] Past(double thickness, double bar = 25, double projection = 40, double embedment = 75, ProjectionUnit unit = ProjectionUnit.BarDiameters,
                                    double? second = null)
        {
            var input = Capped("PC1", second.HasValue ? "PC2" : "PC1", embedment, new PileCapRow(0, "PC1", thickness), new PileCapRow(1, "PC2", second ?? 9000));
            input.Preferences = new PilePreferences(12000, 40, 60, 40, 100, projection: projection, embedment: embedment, projectionUnit: unit,
                                                    maxLiftedCageLength: Input.AnyCage);
            input.WithLongitudinal(0, 12000, 16, bar);
            PileSchedule schedule = input.Build();
            Assert.Empty(schedule.Types[0].Blocked);
            return schedule.Issues.Where(i => i.RuleId == PileRules.BarsPassCap).ToArray();
        }

        /// <summary>
        /// Case 14 (#1747): 40 x 25 = 1,000 above the cut-off, and 600 - 75 - 50 = 475 of room, 19 diameters. 1,000 + 75 + 50 =
        /// 1,125 takes them.
        /// </summary>
        [Fact]
        public void Bars_that_project_past_the_caps_room_are_warned()
        {
            Issue past = Assert.Single(Past(600));
            Assert.Equal(IssueSeverity.Warning, past.Severity);
            Assert.Empty(past.Blocks);
            Assert.Equal(new[] { ("Settings", 0, "Projection"), ("Piles", 0, "Cap"), ("Piles", 1, "Cap") }, past.Cells.Select(c => (c.Table, c.Row, c.Column)));
            Assert.Equal((25.0, 40.0, 1000.0, 600.0, 75.0, 50.0), (Number(past, "bar"), Number(past, "projection"), Number(past, "above"),
                                                                  Number(past, "thickness"), Number(past, "embedment"), Number(past, "cover")));
            Assert.Equal((475.0, 19.0, 1125.0, 2.0, 2.0), (Number(past, "room"), Number(past, "most"), Number(past, "least"), Number(past, "piles"), Number(past, "under")));
        }

        /// <summary>The edge, with the cover each bar size keeps, a blank embedment, and a projection in mm; and no room at all.</summary>
        [Theory]
        [InlineData(1125, 25, 40, 75, ProjectionUnit.BarDiameters, null)]
        [InlineData(1124, 25, 40, 75, ProjectionUnit.BarDiameters, 39.0)]
        [InlineData(755, 16, 40, 75, ProjectionUnit.BarDiameters, null)]        // 640 + 75 + 40
        [InlineData(754, 16, 40, 75, ProjectionUnit.BarDiameters, 39.0)]
        [InlineData(925, 20, 40, 75, ProjectionUnit.BarDiameters, null)]        // 800 + 75 + 50
        [InlineData(924, 20, 40, 75, ProjectionUnit.BarDiameters, 39.0)]
        [InlineData(1050, 25, 40, double.NaN, ProjectionUnit.BarDiameters, null)]
        [InlineData(1049, 25, 40, double.NaN, ProjectionUnit.BarDiameters, 39.0)]
        [InlineData(925, 25, 800, 75, ProjectionUnit.Millimetres, null)]
        [InlineData(900, 25, 800, 75, ProjectionUnit.Millimetres, 775.0)]
        [InlineData(125, 25, 40, 75, ProjectionUnit.BarDiameters, 0.0)]
        [InlineData(100, 25, 40, 75, ProjectionUnit.BarDiameters, 0.0)]
        [InlineData(100, 25, 0, 75, ProjectionUnit.BarDiameters, null)]         // no projection, under a cap with no room
        public void The_most_that_fits_is_given_only_where_the_bars_do_not(double thickness, double bar, double projection, double embedment, ProjectionUnit unit, double? most)
        {
            Issue[] past = Past(thickness, bar, projection, embedment, unit);
            Assert.Equal(most.HasValue ? new[] { most.Value } : new double[0], past.Select(i => Number(i, "most")));
        }

        [Fact]
        public void A_blank_projection_has_its_own_notice_and_a_type_without_a_cap_has_none()
        {
            Assert.Empty(Past(600, projection: double.NaN));
            Input input = Capped(null, null);
            input.Preferences = Input.With(projection: 40);
            Assert.DoesNotContain(input.Build().Issues, i => i.RuleId == PileRules.BarsPassCap);
        }

        /// <summary>The thinnest cap is reported, with only the piles under a cap too thin: one of 900, or both of 900 and 1,000.</summary>
        [Fact]
        public void The_thinnest_cap_is_the_one_reported()
        {
            Issue one = Assert.Single(Past(1500, second: 900));
            Assert.Equal((900.0, 1.0, 2.0), (Number(one, "thickness"), Number(one, "piles"), Number(one, "under")));
            Assert.Equal(new[] { 1 }, one.Cells.Skip(1).Select(c => c.Row));
            Issue both = Assert.Single(Past(1000, second: 900));
            Assert.Equal((900.0, 2.0), (Number(both, "thickness"), Number(both, "piles")));
        }

        /// <summary>
        /// H16 to 500 with H32 below that laps up past the cut-off, so both stand in a cap of 700: the H32's 1,280 fits 17 diameters of 575, the H16's 640
        /// fits 36 of 585, and the H32 is named. An H32 that starts below the cut-off is not.
        /// </summary>
        [Theory]
        [InlineData(500, 700, 32)]
        [InlineData(5000, 700, 16)]
        [InlineData(500, 100, 32)]      // no room for either: the larger, which needs the thicker cap
        public void Of_two_sizes_at_the_cut_off_the_one_that_allows_the_least_is_named(double change, double thickness, double named)
        {
            Input input = Capped("PC1", "PC1", 75, new PileCapRow(0, "PC1", thickness));
            input.Preferences = Input.With(projection: 40, embedment: 75);
            input.WithLongitudinal(0, change, 16, 16, change, 12000, 16, 32);
            Assert.Equal(named, Number(Expect.Single(input.Build(), PileRules.BarsPassCap), "bar"));
        }
    }
}
