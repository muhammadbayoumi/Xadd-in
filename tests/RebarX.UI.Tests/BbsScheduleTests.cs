using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The BBS sheet's bar bending schedule (plan #310, part R3, task 2): each type written whole or left out, with the
    /// owner's columns (#310 issuecomment-7651189388). Every schedule is built through the core's public API, and each test's
    /// input stands beside it.
    /// </summary>
    public class BbsScheduleTests
    {
        [Fact]
        public void The_columns_are_the_owners_in_order_with_their_kinds_and_formats()
        {
            Assert.Equal(new[]
            {
                "Member Text @", "Bar mark Text @", "Type and size Text @", "No. of members Number 0", "No. in each Number 0",
                "Total no. Number 0", "Length Number 0", "Shape code Text @", "A Number 0", "B Number 0", "C Number 0.00",
                "Mass Number 0.0",
            }, BbsSchedule.Columns.Select(c => c.Header + " " + c.Kind + " " + c.NumberFormat));
        }

        [Fact]
        public void Each_complete_type_is_written_whole_type_by_type_in_mark_order()
        {
            // P1 and P2: one zone of each kind, so every role has a bar; two piles of each.
            PileSchedule schedule = Schedule(2,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null), new PileTypeRow(1, "P2", 1200, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20), new LongitudinalZoneRow(1, "P2", 0, 12000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150), new SpiralZoneRow(1, "P2", 0, 12000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500), new RingZoneRow(1, "P2", 0, 12000, 20, 2500) });
            Assert.Empty(schedule.Issues);
            // The rows expected, type by type: each bar's twelve cells, as the core gives them.
            List<(string Type, ScheduleBar Bar)> bars = schedule.Types.SelectMany(t => t.Bars.Select(b => (t.Mark, b))).ToList();

            BbsSchedule bbs = BbsSchedule.Of(schedule);

            Assert.Equal(new[] { "P1", "P2" }, bbs.Written.Select(t => t.Mark));
            Assert.Empty(bbs.LeftOut);
            Assert.Equal("RebarX_BBS", bbs.Table.Name);
            Assert.Same(schedule, bbs.Schedule);
            Assert.Equal(bars.Select(x => x.Type + " " + x.Bar.Mark), bbs.Table.Rows.Select(r => r[0].Text + " " + r[1].Text));
            for (int i = 0; i < bars.Count; i++)
            {
                ScheduleBar bar = bars[i].Bar;
                Assert.Equal(new[]
                {
                    CellValue.FromText(bars[i].Type), CellValue.FromText(bar.Mark), CellValue.FromText(BbsSchedule.Size(bar.Bar)),
                    CellValue.FromNumber(2), CellValue.FromNumber(bar.PerPile), CellValue.FromNumber(bar.Total),
                    CellValue.FromNumber(bar.Length), bar.ShapeCode == null ? CellValue.Empty : CellValue.FromText(bar.ShapeCode),
                    Cell(bar.A), Cell(bar.B), Cell(bar.C), CellValue.FromNumber(BbsSchedule.Kg(bar.KgTotal)),
                }, bbs.Table.Rows[i]);
            }
        }

        [Fact]
        public void A_longitudinal_bar_has_shape_code_00_as_text_and_its_length_as_A()
        {
            PileSchedule schedule = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) });
            ScheduleBar bar = schedule.Types.Single().Bars.First(b => b.Role == BarRole.Longitudinal);

            IReadOnlyList<CellValue> row = BbsSchedule.Of(schedule).Table.Rows.Single(r => r[1].Text == bar.Mark);

            Assert.Equal((CellKind.Text, "00"), (row[7].Kind, row[7].Text));
            Assert.Equal(bar.A, row[8].Number);
            Assert.Equal(new[] { CellKind.Empty, CellKind.Empty }, new[] { row[9].Kind, row[10].Kind });
        }

        [Fact]
        public void A_spiral_has_shape_code_77_with_its_diameter_pitch_and_turns()
        {
            PileSchedule schedule = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) });
            ScheduleBar bar = schedule.Types.Single().Bars.First(b => b.Role == BarRole.Spiral);

            IReadOnlyList<CellValue> row = BbsSchedule.Of(schedule).Table.Rows.Single(r => r[1].Text == bar.Mark);

            Assert.Equal("77", row[7].Text);
            Assert.Equal(new[] { bar.A.Value, bar.B.Value, bar.C.Value }, new[] { row[8].Number, row[9].Number, row[10].Number });
            Assert.Equal(150, row[9].Number);
        }

        [Fact]
        public void A_ring_is_shape_75_with_its_outside_diameter_and_lap()
        {
            PileSchedule schedule = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) });
            ScheduleBar ring = schedule.Types.Single().Bars.First(b => b.Role == BarRole.Ring);
            Assert.Equal("75", ring.ShapeCode);

            IReadOnlyList<CellValue> row = BbsSchedule.Of(schedule).Table.Rows.Single(r => r[1].Text == ring.Mark);

            // BS 8666:2005 Table 3, shape 75 (#669): A the outside diameter, 1000 - 2 * 75 - 2 * 10 - 2 * 20 - 16 + 16 = 790;
            // B the lap, 40 * 16 = 640; no C.
            Assert.Equal("75", row[7].Text);
            Assert.Equal(790, row[8].Number);
            Assert.Equal(640, row[9].Number);
            Assert.Equal(CellKind.Empty, row[10].Kind);
            Assert.Equal(BbsSchedule.Kg(ring.KgTotal), row[11].Number);
        }

        [Fact]
        public void A_type_an_Error_stops_in_part_is_left_out_with_its_rule_ids()
        {
            // P1's spiral and ring zones have no size: two V-01 stop its spiral and its rings, and its longitudinal bars are
            // whole. P2 is whole.
            PileSchedule schedule = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null), new PileTypeRow(1, "P2", 1200, 75, 15000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20), new LongitudinalZoneRow(1, "P2", 0, 15000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 0, 150), new SpiralZoneRow(1, "P2", 0, 15000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 0, 2500), new RingZoneRow(1, "P2", 0, 15000, 16, 2500) });
            Assert.Equal(2, schedule.Issues.Count(i => i.RuleId == PileRules.ValueImpossible));

            BbsSchedule bbs = BbsSchedule.Of(schedule);

            Assert.Equal(new[] { "P1 V-01" }, bbs.LeftOut.Select(l => l.Mark + " " + string.Join(" ", l.RuleIds)));
            Assert.Equal(new[] { "P2" }, bbs.Written.Select(t => t.Mark));
            Assert.All(bbs.Table.Rows, r => Assert.Equal("P2", r[0].Text));
            Assert.Equal(schedule.Types.Single(t => t.Mark == "P2").Bars.Count, bbs.Table.Rows.Count);
        }

        [Fact]
        public void An_Error_of_every_type_leaves_every_type_out_and_the_table_empty()
        {
            // A stock length of 0 is refused (V-01), and its Error blocks every role of every type: no subject.
            var project = new PileProject(new PilePreferences(0, 40, 60, 40, 100),
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null), new PileTypeRow(1, "P2", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20), new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150), new SpiralZoneRow(1, "P2", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500), new RingZoneRow(1, "P2", 0, 12000, 16, 2500) },
                new[] { new PileRow(0, "A1", "P1", 1000, 2000, -2.5, -14.5), new PileRow(1, "A2", "P2", 1003.6, 2000, -2.5, -14.5) });

            BbsSchedule bbs = BbsSchedule.Of(PileSchedule.Build(project));

            Assert.Equal(new[] { "P1 V-01", "P2 V-01" }, bbs.LeftOut.Select(l => l.Mark + " " + string.Join(" ", l.RuleIds)));
            Assert.Empty(bbs.Written);
            Assert.Empty(bbs.Table.Rows);
        }

        [Fact]
        public void A_type_whose_Error_blocks_nothing_is_written()
        {
            // P1 types 2.5 piles while its one pile counts it: the typed count is refused, and blocks nothing.
            PileSchedule schedule = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, 2.5) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) });
            Issue error = schedule.Issues.Single(i => i.Severity == IssueSeverity.Error);
            Assert.Empty(error.Blocks);

            BbsSchedule bbs = BbsSchedule.Of(schedule);

            Assert.Empty(bbs.LeftOut);
            Assert.Equal(new[] { "P1" }, bbs.Written.Select(t => t.Mark));
            Assert.Equal(schedule.Types.Single().Bars.Count, bbs.Table.Rows.Count);
        }

        [Fact]
        public void A_mark_typed_twice_is_left_out_after_the_stopped_types()
        {
            // P1 is typed twice, so the core builds no P1 (V-03). P2's ring zone has no size, so V-01 stops it. P3 is whole.
            PileSchedule schedule = Schedule(1,
                new[]
                {
                    new PileTypeRow(0, "P1", 1000, 75, 12000, null), new PileTypeRow(1, "P2", 1000, 75, 12000, null),
                    new PileTypeRow(2, "p1 ", 1000, 75, 12000, null), new PileTypeRow(3, "P3", 1000, 75, 12000, null),
                },
                new[] { new LongitudinalZoneRow(0, "P2", 0, 12000, 16, 20), new LongitudinalZoneRow(1, "P3", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P2", 0, 12000, 10, 150), new SpiralZoneRow(1, "P3", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P2", 0, 12000, 0, 2500), new RingZoneRow(1, "P3", 0, 12000, 16, 2500) });

            BbsSchedule bbs = BbsSchedule.Of(schedule);

            Assert.Equal(new[] { "P2 V-01", "P1 V-03" }, bbs.LeftOut.Select(l => l.Mark + " " + string.Join(" ", l.RuleIds)));
            Assert.Equal(new[] { "P3" }, bbs.Written.Select(t => t.Mark));
        }

        /// <summary>
        /// The size is the reference's steel letter and the diameter, the same in every culture: under one that writes a decimal
        /// comma, still "H12.5" (BS 8666:2005 Table 1: H, grade B500A, B500B or B500C; #669).
        /// </summary>
        [Fact]
        public void A_bar_size_is_H_and_its_diameter_in_any_culture()
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Assert.Equal(new[] { "H16", "H12.5" }, new[] { BbsSchedule.Size(16, BarShapeReference.Bs8666Of2005),
                                                                BbsSchedule.Size(12.5, BarShapeReference.Bs8666Of2005) });
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        [Fact]
        public void A_type_stopped_by_two_rules_lists_them_in_the_order_of_the_core_issues()
        {
            // P1's ring zone has no size (V-01), and its spiral zone stops at 6000 of a 12000 cage (Z-01). P2 is whole.
            PileSchedule schedule = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null), new PileTypeRow(1, "P2", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20), new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 6000, 10, 150), new SpiralZoneRow(1, "P2", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 0, 2500), new RingZoneRow(1, "P2", 0, 12000, 16, 2500) });
            string[] order = schedule.Issues.Where(i => i.Blocks.Count > 0).Select(i => i.RuleId).Distinct().ToArray();
            Assert.Equal(2, order.Length);

            BbsLeftOut left = Assert.Single(BbsSchedule.Of(schedule).LeftOut);

            Assert.Equal("P1", left.Mark);
            Assert.Equal(order, left.RuleIds);
        }

        [Fact]
        public void A_bbs_of_an_input_builds_its_schedule_and_keeps_the_input()
        {
            PileInput input = PileInput.Read(Example.Workbook());

            BbsSchedule bbs = BbsSchedule.Of(input);

            Assert.Same(input, bbs.Input);
            Assert.Equal(Show.Schedule(PileSchedule.Build(input.Project)), Show.Schedule(bbs.Schedule));
            Assert.False(bbs.HasError);
            Assert.Null(BbsSchedule.Of(bbs.Schedule).Input);
        }

        [Fact]
        public void An_Error_of_the_core_or_of_the_platform_stands_and_a_warning_does_not()
        {
            // A ring size of 0 (V-01, the core's); a pile mark typed twice (the platform's repeated key); no Pile count column
            // (the platform's missing optional column, a Warning).
            TableSnapshot rings = Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 18000, 0, 2000));
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.5),
                Sheet.Row("A1", "P1", 1003.6, 2000, -2.5, -20.5));
            TableSnapshot types = Sheet.ReadUnder(RebarXTables.PileTypes, new object[] { "Type", "Diameter", "Cover", "Cage length" },
                                                  Sheet.Row("P1", 1200, 75, 18000));

            Assert.Equal(new[] { true, true, false },
                         new[] { rings, piles, types }.Select(t => BbsSchedule.Of(PileInput.Read(Example.Workbook(t))).HasError));
        }

        /// <summary>Every kind the platform finds is an Error, except a missing optional column. Linear in the kinds.</summary>
        [Fact]
        public void Only_a_missing_optional_column_is_a_warning_of_the_platform()
        {
            IEnumerable<TableProblemKind> kinds = Enum.GetValues(typeof(TableProblemKind)).Cast<TableProblemKind>();

            Assert.Equal(new[] { TableProblemKind.MissingOptionalHeader },
                         kinds.Where(k => PileInput.IsWarning(new TableProblem(k, "rule", "message"))));
        }

        [Fact]
        public void A_null_input_is_refused()
        {
            Assert.Equal("problem", Assert.Throws<ArgumentNullException>(() => PileInput.IsWarning(null)).ParamName);
            Assert.Equal("input", Assert.Throws<ArgumentNullException>(() => BbsSchedule.Of((PileInput)null)).ParamName);
        }

        [Fact]
        public void A_null_schedule_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => BbsSchedule.Of((PileSchedule)null));
        }

        private static CellValue Cell(double? value) => value.HasValue ? CellValue.FromNumber(value.Value) : CellValue.Empty;

        /// <summary>
        /// A schedule of the types and zones given, with <paramref name="piles"/> piles of each type, under preferences the
        /// core takes. Linear in the types and piles.
        /// </summary>
        private static PileSchedule Schedule(int piles, PileTypeRow[] types, LongitudinalZoneRow[] longitudinal, SpiralZoneRow[] spiral,
                                             RingZoneRow[] rings)
        {
            var rows = new List<PileRow>();
            foreach (PileTypeRow type in types)
            {
                for (int i = 0; i < piles; i++)
                    rows.Add(new PileRow(rows.Count, "A" + (rows.Count + 1), type.Mark, 1000.0 + 3.6 * rows.Count, 2000.0, -2.5, -14.5));
            }
            return PileSchedule.Build(new PileProject(new PilePreferences(12000, 40, 60, 40, 100), types, longitudinal, spiral, rings, rows));
        }
    }
}
