using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using mbi.stationx.core;
using Xunit;

namespace StationX.Core.Tests
{
    /// <summary>
    /// Reading T2, the alignment's elements, into the model (design 4.2.6, 4.4.4; #126, piece 1b-2), through
    /// <see cref="ProjectReader.Read"/> beside a complete T1: rules T-01, T-02, T-04, C-01 to C-06, H-02, H-03, H-05
    /// and H-06 with their fixes, the elements read, and that the builder agrees with the reader on them. Headers,
    /// the table's name and the choices come from the layout and are never typed again, except a text a case gives a
    /// cell of its own. A case starts from a good T2 and changes one thing. Each checks the whole issue: its rule,
    /// severity, cells, blocks, data and each fix's kind, changes and data; that there is no other; and the elements.
    /// </summary>
    public class AlignmentReaderTests
    {
        /// <summary>An Excel error value, #REF!, as <c>Value2</c> gives it.</summary>
        private const int Ref = -2146826265;

        /// <summary>T2's layout.</summary>
        private static readonly LayoutTable T2 = StationXLayout.Tables(StationXLayout.CurrentVersion)
            .Single(table => table.Name == StationXLayout.AlignmentTable);

        /// <summary>
        /// T2's headers in the layout's order. A case gives a row's cells in this order, and the places below say
        /// where each column is in it.
        /// </summary>
        private static readonly string[] Headers = T2.Columns.Select(column => column.Header).ToArray();

        /// <summary>Where the layout puts the No. column among its columns.</summary>
        private const int No = 0;

        /// <summary>Where the layout puts the Type column among its columns.</summary>
        private const int Type = 1;

        /// <summary>Where the layout puts the Length column among its columns.</summary>
        private const int Length = 2;

        /// <summary>Where the layout puts the Start radius column among its columns.</summary>
        private const int Start = 3;

        /// <summary>Where the layout puts the End radius column among its columns.</summary>
        private const int End = 4;

        /// <summary>Where the layout puts the Turn column among its columns.</summary>
        private const int Turn = 5;

        /// <summary>The layout's choice for a straight.</summary>
        private static readonly string Straight = Choice(ElementKind.Straight);

        /// <summary>The layout's choice for an arc.</summary>
        private static readonly string Arc = Choice(ElementKind.Arc);

        /// <summary>The layout's choice for a clothoid.</summary>
        private static readonly string Clothoid = Choice(ElementKind.Clothoid);

        /// <summary>The layout's choice for a left turn.</summary>
        private static readonly string Left = Choice(Side.Left);

        /// <summary>The layout's choice for a right turn.</summary>
        private static readonly string Right = Choice(Side.Right);

        /// <summary>T1's layout.</summary>
        private static readonly LayoutTable T1 = StationXLayout.Tables(StationXLayout.CurrentVersion)
            .Single(table => table.Name == StationXLayout.ProjectTable);

        /// <summary>T1's headers in the layout's order.</summary>
        private static readonly string[] T1Headers = T1.Columns.Select(column => column.Header).ToArray();

        /// <summary>The header of T1's column whose cells take their type from their setting.</summary>
        private static readonly string T1ValueHeader =
            T1.Columns.Single(column => column.Type == LayoutColumnType.BySetting).Header;

        /// <summary>Where T1's layout puts that Value column among its columns.</summary>
        private static readonly int T1ValueAt = Array.IndexOf(T1Headers, T1ValueHeader);

        /// <summary>Where T1's layout puts the Setting column among its columns: its key.</summary>
        private static readonly int T1SettingAt = Array.IndexOf(T1Headers, T1.Key[0]);

        /// <summary>
        /// What a complete T1 gives the start, in the layout's order: the station, E, N and the azimuth.
        /// </summary>
        private static readonly double[] StartValues = { 250.0, 332510.25, 4125876.5, 45.5 };

        /// <summary>
        /// The setting whose value is the start azimuth: the last of the start's numbers in the layout's order.
        /// </summary>
        private static readonly LayoutSetting Azimuth =
            T1.Settings.Where(setting => setting.Type == LayoutColumnType.Number && setting.Required).Last();

        /// <summary>The row a complete T1 gives the azimuth's setting.</summary>
        private static readonly int AzimuthRow = T1.Settings.ToList().IndexOf(Azimuth);

        /// <summary>What T2 feeds: an Error blocks the road axis.</summary>
        private static readonly OutputKey[] RoadAxis = { new OutputKey(OutputKind.RoadAxis, null) };

        /// <summary>What a Warning or an Info blocks: nothing.</summary>
        private static readonly OutputKey[] Nothing = new OutputKey[0];

        /// <summary>
        /// The fix that only goes to a cell: it writes nothing and carries no data. A case expects a fix as its kind,
        /// the values it writes (null when it writes none), the cells it writes them to (null when there is one value
        /// and it goes to the cell the issue is about), and its data.
        /// </summary>
        private static readonly (SuggestionKind Kind, object[] Values, SourceRef[] Cells, string[] Data) GoTo =
            (SuggestionKind.GoToCell, null, null, null);

        [Fact]
        public void The_layout_orders_T2s_columns_as_the_cases_give_a_rows_cells()
        {
            // No., Type and Length are the three columns every row must give, and No. is the key.
            Assert.Equal(new[] { LayoutColumnType.Number, LayoutColumnType.Choice, LayoutColumnType.Number,
                                 LayoutColumnType.Number, LayoutColumnType.Number, LayoutColumnType.Choice },
                         T2.Columns.Select(column => column.Type).ToArray());
            Assert.Equal(new[] { true, true, true, false, false, false },
                         T2.Columns.Select(column => column.Required).ToArray());
            Assert.Equal(new[] { Headers[No] }, T2.Key);
        }

        [Fact]
        public void A_good_table_is_read_with_no_issue()
        {
            ReadOutcome outcome = ReadT2(
                Row(1.0, Straight, 100.0),
                Row(2.0, Clothoid, 50.0, null, 300.0, Left),
                Row(3.0, Arc, 80.0, 300.0, null, Left),
                Row(4.0, Clothoid, 40.0, 300.0, null, Left),
                Row(5.0, Arc, 60.0, 200.0, 200.0, Right));

            Assert.Empty(outcome.Issues);
            // A blank radius is an infinite one, with no curvature. A left turn is a positive curvature and a right
            // turn a negative one, and an arc takes its start radius at both ends.
            AssertElements(outcome,
                (0, ElementKind.Straight, 100.0, 0.0, 0.0),
                (1, ElementKind.Clothoid, 50.0, 0.0, 1.0 / 300.0),
                (2, ElementKind.Arc, 80.0, 1.0 / 300.0, 1.0 / 300.0),
                (3, ElementKind.Clothoid, 40.0, 1.0 / 300.0, 0.0),
                (4, ElementKind.Arc, 60.0, -1.0 / 200.0, -1.0 / 200.0));
        }

        [Fact]
        public void Another_order_gaps_a_decimal_in_No_and_reversed_columns_give_the_same_elements_in_ascending_No()
        {
            string[] sheet = Enumerable.Reverse(Headers).ToArray();
            // Type and Turn in capitals, with one U+0020 at each end; each row is as the sheet now orders its columns.
            object[][] rows =
            {
                Reversed(Row(10.0, Arc, 60.0, 200.0, 200.0, Padded(Right))),
                Reversed(Row(1.0, Padded(Straight), 100.0)),
                Reversed(Row(2.5, Arc, 80.0, 300.0, null, Padded(Left))),
                Reversed(Row(7.0, Padded(Clothoid), 40.0, 300.0, null, Padded(Left))),
                Reversed(Row(2.0, Clothoid, 50.0, null, 300.0, Padded(Left))),
            };

            ReadOutcome outcome = ReadSheet(Sheet(sheet, rows));

            Assert.Empty(outcome.Issues);
            // In ascending No., 1, 2, 2.5, 7 and 10, and each element's source is its own row in the sheet.
            AssertElements(outcome,
                (1, ElementKind.Straight, 100.0, 0.0, 0.0),
                (4, ElementKind.Clothoid, 50.0, 0.0, 1.0 / 300.0),
                (2, ElementKind.Arc, 80.0, 1.0 / 300.0, 1.0 / 300.0),
                (3, ElementKind.Clothoid, 40.0, 1.0 / 300.0, 0.0),
                (0, ElementKind.Arc, 60.0, -1.0 / 200.0, -1.0 / 200.0));
        }

        [Fact]
        public void A_missing_table_is_only_T01()
        {
            ReadOutcome outcome = ReadWorkbook(Project());

            Only(outcome, "T-01", IssueSeverity.Error, Whole(), RoadAxis, new[] { "table", T2.Name }, Restore());
            Assert.Empty(outcome.Input.Elements);
        }

        [Theory]
        [InlineData(No)]
        [InlineData(Type)]
        [InlineData(Length)]
        public void A_table_without_No_Type_or_Length_is_only_T02_and_nothing_is_read_not_even_beside_a_formula(
            int column)
        {
            string[] sheet = Headers.Where((header, c) => c != column).ToArray();
            object[][] rows = { Without(Row(1.0, Straight, 100.0), column) };
            // A formula in a cell that is left. Nothing can be read, so no formula is looked for.
            string left = Headers[column == Length ? Type : Length];

            ReadOutcome outcome = ReadSheet(Sheet(sheet, rows, null, (0, left)));

            MissingColumn(Assert.Single(outcome.Issues), Headers[column], true);
            Assert.Empty(outcome.Input.Elements);
        }

        [Theory]
        [InlineData(Start)]
        [InlineData(End)]
        [InlineData(Turn)]
        public void A_table_without_a_radius_column_or_Turn_is_only_a_T02_Warning_and_the_straights_are_read(int column)
        {
            string[] sheet = Headers.Where((header, c) => c != column).ToArray();
            object[][] rows =
            {
                Without(Row(1.0, Straight, 100.0), column), Without(Row(2.0, Straight, 50.0), column),
            };

            ReadOutcome outcome = ReadSheet(Sheet(sheet, rows));

            // A cell of a column the sheet has not reads as blank, and nothing is wrong with a blank straight.
            MissingColumn(Assert.Single(outcome.Issues), Headers[column], false);
            AssertElements(outcome, (0, ElementKind.Straight, 100.0, 0.0, 0.0),
                           (1, ElementKind.Straight, 50.0, 0.0, 0.0));
        }

        [Fact]
        public void Turn_missing_with_an_arc_is_the_T02_Warning_then_arc_without_turn_about_the_whole_row()
        {
            string[] sheet = Headers.Where((header, c) => c != Turn).ToArray();
            object[][] rows = { Without(Row(1.0, Arc, 80.0, 300.0, null, Left), Turn) };

            ReadOutcome outcome = ReadSheet(Sheet(sheet, rows));

            // A column the sheet has not is the whole row.
            Assert.Collection(outcome.Issues,
                issue => MissingColumn(issue, Headers[Turn], false),
                issue => AssertIssue(issue, "H-02", IssueSeverity.Error, new[] { WholeRow(0) }, RoadAxis,
                                     new[] { "reason", "arc-without-turn" }, GoTo));
            Assert.Empty(outcome.Input.Elements);
        }

        [Fact]
        public void Both_radius_columns_missing_with_a_clothoid_are_two_T02_then_one_clothoid_without_radius()
        {
            string[] sheet = Headers.Where((header, c) => c != Start && c != End).ToArray();
            object[][] rows = { new object[] { 1.0, Clothoid, 50.0, Left } };

            ReadOutcome outcome = ReadSheet(Sheet(sheet, rows));

            // In the layout's order of columns, then the row's issue, whose two cells are the same whole row.
            Assert.Collection(outcome.Issues,
                issue => MissingColumn(issue, Headers[Start], false),
                issue => MissingColumn(issue, Headers[End], false),
                issue => AssertIssue(issue, "H-02", IssueSeverity.Error, new[] { WholeRow(0) }, RoadAxis,
                                     new[] { "reason", "clothoid-without-radius" }, GoTo));
            Assert.Empty(outcome.Input.Elements);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        public void A_row_whose_six_cells_are_all_blank_is_skipped_whatever_a_users_column_holds(string blank)
        {
            string[] sheet = new[] { "Notes" }.Concat(Headers).ToArray();
            object[][] rows =
            {
                new object[] { null, 1.0, Straight, 100.0, null, null, null },
                new object[] { "a spare row", blank, blank, blank, blank, blank, blank },
            };

            ReadOutcome outcome = ReadSheet(Sheet(sheet, rows));

            // It is no element row: no C-02 for its blank Type and Length, and no H-05 for its blank No.
            Only(outcome, "T-04", IssueSeverity.Info, new[] { new SourceRef(T2.Name, -1, "Notes") }, Nothing,
                 new[] { "table", T2.Name, "column", "Notes" });
            AssertElements(outcome, (0, ElementKind.Straight, 100.0, 0.0, 0.0));
        }

        // What ValueRules says of a cell reaches the row: each is an Error about the cell that blocks the road axis,
        // and its row gives no element while the other rows do.

        [Fact]
        public void Text_in_Length_is_C01_on_the_cell()
        {
            BadCell(Length, "50,5", "C-01", new[] { "text", "50,5" }, Set(50.5, "50.5"), GoTo);
        }

        [Fact]
        public void A_blank_type_is_C02_on_the_cell()
        {
            BadCell(Type, null, "C-02", new string[0], GoTo);
        }

        [Fact]
        public void A_blank_length_is_C02_on_the_cell()
        {
            BadCell(Length, "  ", "C-02", new string[0], GoTo);
        }

        [Fact]
        public void An_error_value_in_the_start_radius_of_a_straight_is_C03_and_no_H02_beside_it()
        {
            BadCell(Start, Ref, "C-03", new[] { "code", "-2146826265" }, GoTo);
        }

        [Fact]
        public void An_unknown_type_is_C06_whose_fix_offers_the_choice_one_letter_away()
        {
            BadCell(Type, "Straigt", "C-06", new[] { "text", "Straigt", "choices", string.Join(", ", TypeChoices) },
                    Set(Straight, Straight), GoTo);
        }

        [Fact]
        public void Text_in_No_is_C01_and_gives_no_H05()
        {
            BadCell(No, "2,5", "C-01", new[] { "text", "2,5" }, Set(2.5, "2.5"), GoTo);
        }

        [Theory]
        [InlineData(0.0, "0")]
        [InlineData(-5.0, "-5")]
        public void A_length_of_0_or_less_is_H03_and_the_row_gives_no_element(double length, string written)
        {
            object[][] rows =
            {
                Row(1.0, Straight, 100.0), Row(2.0, Arc, length, 300.0, null, Left), Row(3.0, Straight, 50.0),
            };

            ReadOutcome outcome = ReadT2(rows);

            Only(outcome, "H-03", IssueSeverity.Error, new[] { Cell(1, Length) }, RoadAxis,
                 new[] { "length", written }, GoTo);
            AssertElements(outcome, (0, ElementKind.Straight, 100.0, 0.0, 0.0),
                           (2, ElementKind.Straight, 50.0, 0.0, 0.0));
        }

        [Theory]
        [InlineData(Start, 0.0)]
        [InlineData(Start, -300.0)]
        [InlineData(End, -300.0)]
        [InlineData(Start, 1E-310)]          // so small that its curvature is infinite
        public void A_radius_of_0_or_less_or_too_small_for_a_curvature_is_C04(int column, double radius)
        {
            object[][] rows =
            {
                Row(1.0, Straight, 100.0), Row(2.0, Clothoid, 50.0, 300.0, 300.0, Left), Row(3.0, Straight, 50.0),
            };
            rows[1][column] = radius;

            ReadOutcome outcome = ReadT2(rows);

            // The radius has an issue of its cell, so there is no H-02 beside it.
            Only(outcome, "C-04", IssueSeverity.Error, new[] { Cell(1, column) }, RoadAxis,
                 new[] { "field", "radius", "value", Number(radius) }, GoTo);
            AssertElements(outcome, (0, ElementKind.Straight, 100.0, 0.0, 0.0),
                           (2, ElementKind.Straight, 50.0, 0.0, 0.0));
        }

        [Fact]
        public void A_negative_radius_of_a_straight_is_no_C04_only_straight_with_radius()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Straight, 100.0, -300.0));

            Misfit(outcome, "straight-with-radius", IssueSeverity.Warning, new[] { Cell(0, Start) }, GoTo);
            AssertElements(outcome, (0, ElementKind.Straight, 100.0, 0.0, 0.0));
        }

        [Fact]
        public void A_blank_type_and_a_negative_radius_are_C02_then_C04_in_the_layouts_order_of_columns()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Straight, 100.0), Row(2.0, null, 80.0, -300.0, 300.0, Left),
                                         Row(3.0, Straight, 50.0));

            // The type is not good, so the radius is not ignored as a straight's is; and there is no H-02 either.
            Assert.Collection(outcome.Issues,
                issue => AssertIssue(issue, "C-02", IssueSeverity.Error, new[] { Cell(1, Type) }, RoadAxis,
                                     new string[0], GoTo),
                issue => AssertIssue(issue, "C-04", IssueSeverity.Error, new[] { Cell(1, Start) }, RoadAxis,
                                     new[] { "field", "radius", "value", "-300" }, GoTo));
            AssertElements(outcome, (0, ElementKind.Straight, 100.0, 0.0, 0.0),
                           (2, ElementKind.Straight, 50.0, 0.0, 0.0));
        }

        // H-02: one case for each row of its table.

        [Theory]
        [InlineData(Start)]
        [InlineData(End)]
        public void A_straight_with_a_radius_is_an_H02_Warning_about_it_and_stays_a_straight(int column)
        {
            object[][] rows = { Row(1.0, Straight, 100.0), Row(2.0, Straight, 80.0), Row(3.0, Straight, 60.0) };
            rows[1][column] = 300.0;

            ReadOutcome outcome = ReadT2(rows);

            Misfit(outcome, "straight-with-radius", IssueSeverity.Warning, new[] { Cell(1, column) }, GoTo);
            AssertElements(outcome, (0, ElementKind.Straight, 100.0, 0.0, 0.0),
                           (1, ElementKind.Straight, 80.0, 0.0, 0.0),
                           (2, ElementKind.Straight, 60.0, 0.0, 0.0));
        }

        [Fact]
        public void A_straight_with_both_radii_and_a_turn_is_one_H02_Warning_with_three_cells()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Straight, 100.0, 300.0, 200.0, Left));

            // Every cell that is given, in the layout's order of columns.
            Misfit(outcome, "straight-with-radius", IssueSeverity.Warning,
                   new[] { Cell(0, Start), Cell(0, End), Cell(0, Turn) }, GoTo);
            AssertElements(outcome, (0, ElementKind.Straight, 100.0, 0.0, 0.0));
        }

        [Fact]
        public void A_straight_with_only_a_turn_is_an_H02_Warning_about_the_turn_and_stays_a_straight()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Straight, 100.0, null, null, Left));

            Misfit(outcome, "straight-with-turn", IssueSeverity.Warning, new[] { Cell(0, Turn) }, GoTo);
            AssertElements(outcome, (0, ElementKind.Straight, 100.0, 0.0, 0.0));
        }

        [Fact]
        public void An_arc_without_a_start_radius_is_an_H02_Error_about_it()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Arc, 80.0, null, null, Left));

            Misfit(outcome, "arc-without-radius", IssueSeverity.Error, new[] { Cell(0, Start) }, GoTo);
            Assert.Empty(outcome.Input.Elements);
        }

        [Fact]
        public void An_arc_without_a_turn_is_an_H02_Error_about_the_turn()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Arc, 80.0, 300.0, null, null));

            Misfit(outcome, "arc-without-turn", IssueSeverity.Error, new[] { Cell(0, Turn) }, GoTo);
            Assert.Empty(outcome.Input.Elements);
        }

        [Fact]
        public void An_arc_whose_radii_differ_is_an_H02_Error_whose_fix_clears_the_end_radius()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Arc, 80.0, 300.0, 200.0, Left));

            // The first fix writes one value, none, to the cell the issue is about; the second only goes there.
            Misfit(outcome, "arc-radii-differ", IssueSeverity.Error, new[] { Cell(0, End) },
                   Set(new object[] { null }, null, null), GoTo);
            Assert.Empty(outcome.Input.Elements);
        }

        [Fact]
        public void A_clothoid_with_both_radii_blank_is_an_H02_Error_about_both()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Clothoid, 50.0, null, null, Left));

            Misfit(outcome, "clothoid-without-radius", IssueSeverity.Error,
                   new[] { Cell(0, Start), Cell(0, End) }, GoTo);
            Assert.Empty(outcome.Input.Elements);
        }

        [Fact]
        public void A_clothoid_with_equal_radii_is_an_H02_Error_whose_fix_writes_the_layouts_Arc_to_Type()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Clothoid, 50.0, 300.0, 300.0, Left));

            // The fix's cell is the Type cell, though the issue is about the two radii.
            Misfit(outcome, "clothoid-radii-equal", IssueSeverity.Error, new[] { Cell(0, Start), Cell(0, End) },
                   Set(new object[] { Arc }, new[] { Cell(0, Type) }, new[] { "value", Arc }), GoTo);
            Assert.Empty(outcome.Input.Elements);
        }

        [Fact]
        public void Two_radii_with_one_curvature_are_equal_though_their_last_digit_differs()
        {
            // Two neighbouring numbers whose 1 / R is the same double, which is what the builder compares.
            const double radius = 362.365;
            const double next = 362.36500000000007;
            Assert.True(radius != next && 1.0 / radius == 1.0 / next);

            ReadOutcome clothoid = ReadT2(Row(1.0, Clothoid, 50.0, radius, next, Left));
            ReadOutcome arc = ReadT2(Row(1.0, Arc, 50.0, radius, next, Left));

            Misfit(clothoid, "clothoid-radii-equal", IssueSeverity.Error, new[] { Cell(0, Start), Cell(0, End) },
                   Set(new object[] { Arc }, new[] { Cell(0, Type) }, new[] { "value", Arc }), GoTo);
            Assert.Empty(arc.Issues);
            AssertElements(arc, (0, ElementKind.Arc, 50.0, 1.0 / radius, 1.0 / radius));
        }

        [Fact]
        public void A_clothoid_without_a_turn_is_an_H02_Error_about_the_turn()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Clothoid, 50.0, 300.0, null, null));

            Misfit(outcome, "clothoid-without-turn", IssueSeverity.Error, new[] { Cell(0, Turn) }, GoTo);
            Assert.Empty(outcome.Input.Elements);
        }

        [Fact]
        public void An_arc_with_neither_a_start_radius_nor_a_turn_is_two_H02_in_the_tables_order()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Arc, 80.0, null, null, null));

            Assert.Collection(outcome.Issues,
                issue => AssertIssue(issue, "H-02", IssueSeverity.Error, new[] { Cell(0, Start) }, RoadAxis,
                                     new[] { "reason", "arc-without-radius" }, GoTo),
                issue => AssertIssue(issue, "H-02", IssueSeverity.Error, new[] { Cell(0, Turn) }, RoadAxis,
                                     new[] { "reason", "arc-without-turn" }, GoTo));
            Assert.Empty(outcome.Input.Elements);
        }

        [Fact]
        public void An_arc_whose_radii_differ_and_that_has_no_turn_is_arc_without_turn_then_arc_radii_differ()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Arc, 80.0, 300.0, 200.0, null));

            Assert.Collection(outcome.Issues,
                issue => AssertIssue(issue, "H-02", IssueSeverity.Error, new[] { Cell(0, Turn) }, RoadAxis,
                                     new[] { "reason", "arc-without-turn" }, GoTo),
                issue => AssertIssue(issue, "H-02", IssueSeverity.Error, new[] { Cell(0, End) }, RoadAxis,
                                     new[] { "reason", "arc-radii-differ" },
                                     Set(new object[] { null }, null, null), GoTo));
            Assert.Empty(outcome.Input.Elements);
        }

        [Fact]
        public void An_arc_with_a_blank_start_radius_and_an_end_radius_is_only_arc_without_radius()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Arc, 80.0, null, 300.0, Left));

            Misfit(outcome, "arc-without-radius", IssueSeverity.Error, new[] { Cell(0, Start) }, GoTo);
            Assert.Empty(outcome.Input.Elements);
        }

        [Fact]
        public void No_H02_beside_a_cell_issue_an_arc_with_text_in_its_start_radius_and_a_blank_turn_is_only_C01()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Arc, 80.0, "300", null, null));

            Only(outcome, "C-01", IssueSeverity.Error, new[] { Cell(0, Start) }, RoadAxis, new[] { "text", "300" },
                 Set(300.0, "300"), GoTo);
            Assert.Empty(outcome.Input.Elements);
        }

        [Fact]
        public void A_row_with_no_length_and_a_blank_turn_on_an_arc_is_H03_then_H02()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Arc, 0.0, 300.0, null, null));

            // The cells' issues come first, then the row's H-02.
            Assert.Collection(outcome.Issues,
                issue => AssertIssue(issue, "H-03", IssueSeverity.Error, new[] { Cell(0, Length) }, RoadAxis,
                                     new[] { "length", "0" }, GoTo),
                issue => AssertIssue(issue, "H-02", IssueSeverity.Error, new[] { Cell(0, Turn) }, RoadAxis,
                                     new[] { "reason", "arc-without-turn" }, GoTo));
            Assert.Empty(outcome.Input.Elements);
        }

        // H-05: the No. cells that are blank or shared.

        [Fact]
        public void Two_blank_No_cells_are_one_H05_whose_fix_numbers_every_element_row_again()
        {
            object[][] rows =
            {
                Row(1.0, Straight, 100.0), Row(null, Straight, 100.0), Row(null, Arc, 60.0, 300.0, null, Left),
            };

            ReadOutcome outcome = ReadT2(rows);

            Only(outcome, "H-05", IssueSeverity.Error, new[] { Cell(1, No), Cell(2, No) }, RoadAxis,
                 new[] { "reason", "blank" }, Renumber(0, 1, 2));
            AssertElements(outcome, (0, ElementKind.Straight, 100.0, 0.0, 0.0));
        }

        [Fact]
        public void Two_rows_that_share_a_number_are_one_H05_that_says_the_number()
        {
            object[][] rows =
            {
                Row(1.0, Straight, 100.0), Row(3.0, Arc, 60.0, 300.0, null, Left), Row(3.0, Straight, 50.0),
            };

            ReadOutcome outcome = ReadT2(rows);

            Only(outcome, "H-05", IssueSeverity.Error, new[] { Cell(1, No), Cell(2, No) }, RoadAxis,
                 new[] { "reason", "shared", "number", "3" }, Renumber(0, 1, 2));
            AssertElements(outcome, (0, ElementKind.Straight, 100.0, 0.0, 0.0));
        }

        [Fact]
        public void A_bad_No_a_blank_No_and_two_shared_numbers_are_C01_then_H05_in_the_order_blank_5_2()
        {
            object[][] rows =
            {
                Row(5.0, Straight, 100.0),
                Row(5.0, Straight, 100.0),
                Row(null, Straight, 100.0),
                new object[] { null, null, null, null, null, null },        // skipped, and left out of the changes
                Row(2.0, Arc, 60.0, 300.0, null, Left),
                Row(2.0, Straight, 50.0),
                Row("six", Straight, 100.0),
            };

            ReadOutcome outcome = ReadT2(rows);

            // Each H-05 offers the same fix: every element row in the sheet's order, the one with text in No.
            // included, numbered from 1. The 5s come before the 2s in the sheet, so their issue does too.
            Assert.Collection(outcome.Issues,
                issue => AssertIssue(issue, "C-01", IssueSeverity.Error, new[] { Cell(6, No) }, RoadAxis,
                                     new[] { "text", "six" }, GoTo),
                issue => AssertIssue(issue, "H-05", IssueSeverity.Error, new[] { Cell(2, No) }, RoadAxis,
                                     new[] { "reason", "blank" }, Renumber(0, 1, 2, 4, 5, 6)),
                issue => AssertIssue(issue, "H-05", IssueSeverity.Error, new[] { Cell(0, No), Cell(1, No) }, RoadAxis,
                                     new[] { "reason", "shared", "number", "5" }, Renumber(0, 1, 2, 4, 5, 6)),
                issue => AssertIssue(issue, "H-05", IssueSeverity.Error, new[] { Cell(4, No), Cell(5, No) }, RoadAxis,
                                     new[] { "reason", "shared", "number", "2" }, Renumber(0, 1, 2, 4, 5, 6)));
            // No row has a good No. that is not shared.
            Assert.Empty(outcome.Input.Elements);
        }

        // H-06: no element row.

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void No_rows_or_only_blank_rows_is_H06_about_the_whole_table(int blankRows)
        {
            object[][] rows = Enumerable.Range(0, blankRows)
                                         .Select(_ => new object[] { null, "", " ", null, "", " " }).ToArray();

            ReadOutcome outcome = ReadT2(rows);

            Only(outcome, "H-06", IssueSeverity.Error, Whole(), RoadAxis, new string[0], GoTo);
            Assert.Empty(outcome.Input.Elements);
        }

        [Fact]
        public void A_table_whose_only_row_has_an_error_gives_no_H06()
        {
            ReadOutcome outcome = ReadT2(Row(1.0, Arc, 0.0, 300.0, null, Left));

            // An element row that gives no element is still an element row.
            Only(outcome, "H-03", IssueSeverity.Error, new[] { Cell(0, Length) }, RoadAxis,
                 new[] { "length", "0" }, GoTo);
            Assert.Empty(outcome.Input.Elements);
        }

        // C-05 and the order of everything.

        [Fact]
        public void A_formula_in_Length_and_one_in_a_users_column_are_one_C05_that_comes_before_the_rows_issues()
        {
            string[] sheet = new[] { "Notes" }.Concat(Headers).ToArray();
            object[][] rows =
            {
                new object[] { null, 1.0, Straight, 100.0, null, null, null },
                new object[] { "short", 2.0, Arc, 0.0, 300.0, null, Left },
            };

            ReadOutcome outcome = ReadSheet(Sheet(sheet, rows, null, (0, Headers[Length]), (0, "Notes")));

            // A formula in a column of the user's is not reported. The formula's element is read, through its value.
            Assert.Collection(outcome.Issues,
                issue => AssertIssue(issue, "T-04", IssueSeverity.Info, new[] { new SourceRef(T2.Name, -1, "Notes") },
                                     Nothing, new[] { "table", T2.Name, "column", "Notes" }),
                issue => AssertIssue(issue, "C-05", IssueSeverity.Warning, new[] { Cell(0, Length) }, Nothing,
                                     new[] { "table", T2.Name }, Convert((Cell(0, Length), 100.0))),
                issue => AssertIssue(issue, "H-03", IssueSeverity.Error, new[] { Cell(1, Length) }, RoadAxis,
                                     new[] { "length", "0" }, GoTo));
            AssertElements(outcome, (0, ElementKind.Straight, 100.0, 0.0, 0.0));
        }

        [Fact]
        public void A_formula_whose_value_is_not_stale_is_no_C05_and_its_element_is_read()
        {
            InputTable sheet = Sheet(Headers, new[] { Row(1.0, Straight, 100.0) }, null, (0, Headers[Length]));

            ReadOutcome outcome = ReadWorkbook(false, Project(), sheet);

            Assert.Empty(outcome.Issues);
            AssertElements(outcome, (0, ElementKind.Straight, 100.0, 0.0, 0.0));
        }

        [Fact]
        public void A_T1_issue_a_users_column_a_formula_a_rows_H03_and_a_shared_No_come_in_that_order()
        {
            object[,] t1 = ProjectBody();
            t1[AzimuthRow, T1ValueAt] = null;
            string[] sheet = new[] { "Notes" }.Concat(Headers).ToArray();
            object[][] rows =
            {
                new object[] { null, 1.0, Straight, 100.0, null, null, null },
                new object[] { "short", 1.0, Arc, 0.0, 300.0, null, Left },
            };

            ReadOutcome outcome = ReadWorkbook(Project(t1), Sheet(sheet, rows, null, (0, Headers[Length])));

            // T1's issues, then T2's: the locator's, C-05, the rows' in the sheet's order, H-05.
            Assert.Collection(outcome.Issues,
                issue => AssertIssue(issue, "H-01", IssueSeverity.Error,
                                     new[] { new SourceRef(T1.Name, AzimuthRow, T1ValueHeader) }, RoadAxis,
                                     new[] { "setting", Azimuth.Name }, GoTo),
                issue => AssertIssue(issue, "T-04", IssueSeverity.Info, new[] { new SourceRef(T2.Name, -1, "Notes") },
                                     Nothing, new[] { "table", T2.Name, "column", "Notes" }),
                issue => AssertIssue(issue, "C-05", IssueSeverity.Warning, new[] { Cell(0, Length) }, Nothing,
                                     new[] { "table", T2.Name }, Convert((Cell(0, Length), 100.0))),
                issue => AssertIssue(issue, "H-03", IssueSeverity.Error, new[] { Cell(1, Length) }, RoadAxis,
                                     new[] { "length", "0" }, GoTo),
                issue => AssertIssue(issue, "H-05", IssueSeverity.Error, new[] { Cell(0, No), Cell(1, No) }, RoadAxis,
                                     new[] { "reason", "shared", "number", "1" }, Renumber(0, 1)));
            // The first row's No. is shared and the second's has an Error, so neither gives an element.
            Assert.Empty(outcome.Input.Elements);

            // With values that are not stale only C-05 is gone, though other issues come before it and after it.
            ReadOutcome current = ReadWorkbook(false, Project(t1), Sheet(sheet, rows, null, (0, Headers[Length])));
            Assert.Equal(new[] { "H-01", "T-04", "H-03", "H-05" }, current.Issues.Select(issue => issue.RuleId));
        }

        [Fact]
        public void The_cells_and_the_sources_name_the_table_as_the_workbook_spells_it()
        {
            string upper = T2.Name.ToUpperInvariant();
            object[][] rows = { Row(1.0, Straight, 100.0), Row(2.0, Arc, 0.0, 300.0, null, Left) };

            ReadOutcome outcome = ReadSheet(Sheet(Headers, rows, upper));

            Only(outcome, "H-03", IssueSeverity.Error, new[] { new SourceRef(upper, 1, Headers[Length]) }, RoadAxis,
                 new[] { "length", "0" }, GoTo);
            HorizontalElement element = Assert.Single(outcome.Input.Elements);
            Assert.Equal(new SourceRef(upper, 0, null), element.Source);
        }

        // The fixes clear their issue: what the first fix writes goes into the rows, and a second read finds nothing.

        [Fact]
        public void The_fix_of_arc_radii_differ_clears_its_issue_and_the_elements_are_all_read()
        {
            object[][] rows =
            {
                Row(1.0, Straight, 100.0), Row(2.0, Arc, 80.0, 300.0, 200.0, Left), Row(3.0, Straight, 50.0),
            };

            ReadOutcome after = AfterTheFirstFix(rows);

            Assert.Empty(after.Issues);
            AssertElements(after, (0, ElementKind.Straight, 100.0, 0.0, 0.0),
                           (1, ElementKind.Arc, 80.0, 1.0 / 300.0, 1.0 / 300.0),
                           (2, ElementKind.Straight, 50.0, 0.0, 0.0));
        }

        [Fact]
        public void The_fix_of_clothoid_radii_equal_clears_its_issue_and_the_elements_are_all_read()
        {
            object[][] rows = { Row(1.0, Clothoid, 50.0, 300.0, 300.0, Left), Row(2.0, Straight, 100.0) };

            ReadOutcome after = AfterTheFirstFix(rows);

            Assert.Empty(after.Issues);
            // The clothoid is an arc now.
            AssertElements(after, (0, ElementKind.Arc, 50.0, 1.0 / 300.0, 1.0 / 300.0),
                           (1, ElementKind.Straight, 100.0, 0.0, 0.0));
        }

        [Fact]
        public void The_fix_of_H05_numbers_the_rows_again_clears_every_H05_and_the_elements_are_all_read()
        {
            object[][] rows =
            {
                Row(null, Straight, 100.0), Row(2.0, Arc, 60.0, 300.0, null, Left), Row(2.0, Straight, 50.0),
            };

            // A blank No. and a shared one: two issues, and one numbering clears both.
            ReadOutcome before = ReadT2(rows);
            Assert.Equal(new[] { "H-05", "H-05" }, before.Issues.Select(issue => issue.RuleId).ToArray());
            ReadOutcome after = AfterTheFirstFix(rows);

            Assert.Empty(after.Issues);
            AssertElements(after, (0, ElementKind.Straight, 100.0, 0.0, 0.0),
                           (1, ElementKind.Arc, 60.0, 1.0 / 300.0, 1.0 / 300.0),
                           (2, ElementKind.Straight, 50.0, 0.0, 0.0));
        }

        [Theory]
        [InlineData("de-DE")]
        [InlineData("ar-EG")]
        public void The_length_an_H03_reports_is_written_invariant_under_a_decimal_comma(string culture)
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);

                ReadOutcome outcome = ReadT2(Row(1.0, Straight, -0.5));

                Only(outcome, "H-03", IssueSeverity.Error, new[] { Cell(0, Length) }, RoadAxis,
                     new[] { "length", "-0.5" }, GoTo);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }

        /// <summary>The layout's choice of the Type column that names the kind of element.</summary>
        private static string Choice(ElementKind kind)
        {
            return TypeChoices.Single(choice => (ElementKind)Enum.Parse(typeof(ElementKind), choice) == kind);
        }

        /// <summary>The layout's choice of the Turn column that names the side.</summary>
        private static string Choice(Side side)
        {
            return T2.Columns[Turn].Choices.Single(choice => (Side)Enum.Parse(typeof(Side), choice) == side);
        }

        /// <summary>The choices of the Type column, in the layout's order.</summary>
        private static IReadOnlyList<string> TypeChoices => T2.Columns[Type].Choices;

        /// <summary>
        /// The cells of a complete T1, which gives no issue and a start: a row for each setting of the layout, in the
        /// layout's order, with a value of its kind. A text setting gets a text, a number that must have one gets the
        /// next of the start's four numbers, the tolerance gets its default and the version is the current one.
        /// </summary>
        private static object[,] ProjectBody()
        {
            var body = new object[T1.Settings.Count, T1Headers.Length];
            int number = 0;
            for (int r = 0; r < T1.Settings.Count; r++)
            {
                LayoutSetting setting = T1.Settings[r];
                object given;
                if (setting.Type == LayoutColumnType.Text)
                    given = "Text " + r;
                else if (setting.Type == LayoutColumnType.Integer)
                    given = (double)StationXLayout.CurrentVersion;
                else if (setting.DefaultValue.HasValue)
                    given = setting.DefaultValue.Value;
                else
                    given = StartValues[number++];
                body[r, T1SettingAt] = setting.Name;
                body[r, T1ValueAt] = given;
            }
            return body;
        }

        /// <summary>A complete T1 under the layout's headers, or the one whose cells are given.</summary>
        private static InputTable Project(object[,] body = null)
        {
            return new InputTable(T1.Name, T1Headers, body ?? ProjectBody(), null);
        }

        /// <summary>
        /// A row of T2 as the layout orders its columns: the No., the type, the length, the start radius, the end
        /// radius and the turn. A value left out is a blank cell.
        /// </summary>
        private static object[] Row(object number, object type, object length, object start = null, object end = null,
                                    object turn = null)
        {
            return new[] { number, type, length, start, end, turn };
        }

        /// <summary>The row without the cell of the column at this place among the layout's columns.</summary>
        private static object[] Without(object[] row, int column)
        {
            return row.Where((value, c) => c != column).ToArray();
        }

        /// <summary>The row back to front, for a sheet whose columns are reversed.</summary>
        private static object[] Reversed(object[] row)
        {
            return Enumerable.Reverse(row).ToArray();
        }

        /// <summary>The text in capitals, with one U+0020 at each end.</summary>
        private static string Padded(string text)
        {
            return new string(' ', 1) + text.ToUpperInvariant() + new string(' ', 1);
        }

        /// <summary>
        /// T2 with these headers and rows, a row being as the sheet orders its columns, where the cells at these
        /// places hold formulas. It is named as the layout names it unless the case says otherwise.
        /// </summary>
        private static InputTable Sheet(string[] sheet, object[][] rows, string name = null,
                                        params (int Row, string Header)[] formulas)
        {
            var body = new object[rows.Length, sheet.Length];
            var marks = new bool[rows.Length, sheet.Length];
            for (int r = 0; r < rows.Length; r++)
            {
                Assert.True(rows[r].Length == sheet.Length, "Row " + r + " has " + rows[r].Length + " cells for "
                            + sheet.Length + " columns.");
                for (int c = 0; c < sheet.Length; c++)
                    body[r, c] = rows[r][c];
            }
            foreach ((int row, string header) in formulas)
            {
                int at = Array.IndexOf(sheet, header);
                Assert.True(at >= 0, "The sheet has no column '" + header + "'.");
                marks[row, at] = true;
            }
            // With no formula to mark, the table is told of none, as a workbook without any leaves it.
            return new InputTable(name ?? T2.Name, sheet, body, formulas.Length == 0 ? null : marks);
        }

        /// <summary>
        /// Reads T2 with these rows, each as the layout orders its columns under the layout's headers, beside a
        /// complete T1, in the default frame.
        /// </summary>
        private static ReadOutcome ReadT2(params object[][] rows)
        {
            return ReadSheet(Sheet(Headers, rows));
        }

        /// <summary>Reads T2 as the sheet holds it, beside a complete T1, in the default frame.</summary>
        private static ReadOutcome ReadSheet(InputTable sheet)
        {
            return ReadWorkbook(Project(), sheet);
        }

        /// <summary>
        /// Reads the workbook whose tables are these, each keyed by its own name, in the default frame.
        /// </summary>
        private static ReadOutcome ReadWorkbook(params InputTable[] workbook)
        {
            return ReadWorkbook(true, workbook);
        }

        /// <summary>
        /// The same, saying whether formula values may be stale: true is Excel in manual calculation, where a formula is
        /// C-05, and every case but one reads so.
        /// </summary>
        private static ReadOutcome ReadWorkbook(bool formulaValuesMayBeStale, params InputTable[] workbook)
        {
            var tables = workbook.ToDictionary(table => table.Name, table => table, StringComparer.Ordinal);
            return ProjectReader.Read(tables, TableFrame.Default, formulaValuesMayBeStale);
        }

        /// <summary>
        /// What a second read gives once the first fix of the first issue is written into the rows, as the shell
        /// would write it into the sheet. The rows are under the layout's headers, so each change's column is found
        /// among them.
        /// </summary>
        private static ReadOutcome AfterTheFirstFix(object[][] rows)
        {
            Issue issue = ReadT2(rows).Issues[0];
            foreach (CellChange change in issue.Fixes[0].Changes)
                rows[change.Cell.Row][Array.IndexOf(Headers, change.Cell.Column)] = change.Value;
            return ReadT2(rows);
        }

        /// <summary>
        /// That a bad cell in the middle row, a straight of 80 m among two other good rows, gives exactly this one
        /// issue, an Error about the cell that blocks the road axis, and that its row gives no element while the
        /// other two do.
        /// </summary>
        private static void BadCell(int column, object raw, string rule, string[] data,
                                    params (SuggestionKind Kind, object[] Values, SourceRef[] Cells,
                                            string[] Data)[] fixes)
        {
            object[][] rows =
            {
                Row(1.0, Straight, 100.0), Row(2.0, Straight, 80.0), Row(3.0, Arc, 60.0, 300.0, null, Left),
            };
            rows[1][column] = raw;

            ReadOutcome outcome = ReadT2(rows);

            Only(outcome, rule, IssueSeverity.Error, new[] { Cell(1, column) }, RoadAxis, data, fixes);
            AssertElements(outcome, (0, ElementKind.Straight, 100.0, 0.0, 0.0),
                           (2, ElementKind.Arc, 60.0, 1.0 / 300.0, 1.0 / 300.0));
        }

        /// <summary>
        /// That the only issue is this H-02, about these cells and with these fixes: a Warning blocks nothing, and
        /// an Error blocks the road axis.
        /// </summary>
        private static Issue Misfit(ReadOutcome outcome, string reason, IssueSeverity severity, SourceRef[] cells,
                                    params (SuggestionKind Kind, object[] Values, SourceRef[] Cells,
                                            string[] Data)[] fixes)
        {
            return Only(outcome, "H-02", severity, cells, severity == IssueSeverity.Error ? RoadAxis : Nothing,
                        new[] { "reason", reason }, fixes);
        }

        /// <summary>
        /// T-02 for a column the sheet has not: about the whole table, with a fix that adds the column. An Error that
        /// blocks the road axis for a column every row must give, and a Warning that blocks nothing for any other.
        /// </summary>
        private static void MissingColumn(Issue issue, string header, bool needed)
        {
            AssertIssue(issue, "T-02", needed ? IssueSeverity.Error : IssueSeverity.Warning, Whole(),
                        needed ? RoadAxis : Nothing, new[] { "table", T2.Name, "column", header }, Add(header));
        }

        /// <summary>
        /// That these are the elements, in order: for each, the sheet's row it came from, its kind, its length and
        /// both curvatures, and that its source is its whole row. Every case here that gives elements has a complete
        /// T1, so the start is the read's own.
        /// </summary>
        private static void AssertElements(ReadOutcome outcome,
                                           params (int Row, ElementKind Kind, double Length, double Start,
                                                   double End)[] expected)
        {
            IReadOnlyList<HorizontalElement> elements = outcome.Input.Elements;
            Assert.Equal(expected.Length, elements.Count);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.Equal(expected[i].Kind, elements[i].Kind);
                Assert.Equal(expected[i].Length, elements[i].Length);
                Assert.Equal(expected[i].Start, elements[i].StartCurvature);
                Assert.Equal(expected[i].End, elements[i].EndCurvature);
                Assert.Equal(new SourceRef(T2.Name, expected[i].Row, null), elements[i].Source);
            }
            // The reader and the builder agree: the road axis built from these elements raises no H-02 and no H-03,
            // which would say the reader let through an element whose fields do not fit its kind or whose length is
            // not greater than 0.
            Built<HorizontalAlignment> built = HorizontalAlignment.Build(outcome.Input.RoadStart, elements);
            Assert.DoesNotContain(built.Issues, issue => issue.RuleId == "H-02" || issue.RuleId == "H-03");
        }

        /// <summary>One cell of T2: its row, and the column at this place among the layout's columns.</summary>
        private static SourceRef Cell(int row, int column)
        {
            return new SourceRef(T2.Name, row, Headers[column]);
        }

        /// <summary>
        /// The whole of one row of T2: the source of the element it gives, and the cell of a column the sheet has
        /// not.
        /// </summary>
        private static SourceRef WholeRow(int row)
        {
            return new SourceRef(T2.Name, row, null);
        }

        /// <summary>The cells of an issue about the whole of T2.</summary>
        private static SourceRef[] Whole()
        {
            return new[] { new SourceRef(T2.Name, -1, null) };
        }

        /// <summary>A number as the issue data writes it: every digit kept, in the invariant culture.</summary>
        private static string Number(double value)
        {
            return value.ToString("G17", CultureInfo.InvariantCulture);
        }

        /// <summary>The fix that writes one value to the issue's cell, and says what it writes.</summary>
        private static (SuggestionKind Kind, object[] Values, SourceRef[] Cells, string[] Data) Set(object value,
                                                                                                  string written)
        {
            return (SuggestionKind.SetCells, new[] { value }, null, new[] { "value", written });
        }

        /// <summary>
        /// The fix that writes each value to its cell, when the case names both and what the fix says of them.
        /// </summary>
        private static (SuggestionKind Kind, object[] Values, SourceRef[] Cells, string[] Data) Set(object[] values,
                                                                                                  SourceRef[] cells,
                                                                                                  string[] data)
        {
            return (SuggestionKind.SetCells, values, cells, data);
        }

        /// <summary>
        /// The fix that replaces each formula by the value its cell holds: a change to each cell given, and no data.
        /// </summary>
        private static (SuggestionKind Kind, object[] Values, SourceRef[] Cells, string[] Data) Convert(
            params (SourceRef Cell, object Value)[] changes)
        {
            return (SuggestionKind.ConvertToValues, changes.Select(change => change.Value).ToArray(),
                    changes.Select(change => change.Cell).ToArray(), null);
        }

        /// <summary>
        /// The fix that numbers the rows again: 1, 2, 3 and so on into the No. cell of each, in the order given, and
        /// no data.
        /// </summary>
        private static (SuggestionKind Kind, object[] Values, SourceRef[] Cells, string[] Data) Renumber(
            params int[] rows)
        {
            return (SuggestionKind.Renumber, rows.Select((row, i) => (object)(i + 1.0)).ToArray(),
                    rows.Select(row => Cell(row, No)).ToArray(), null);
        }

        /// <summary>The fix that adds the missing column to T2.</summary>
        private static (SuggestionKind Kind, object[] Values, SourceRef[] Cells, string[] Data) Add(string column)
        {
            return (SuggestionKind.AddColumn, null, null, new[] { "table", T2.Name, "column", column });
        }

        /// <summary>The fix that puts the missing T2 back: its headers and no rows.</summary>
        private static (SuggestionKind Kind, object[] Values, SourceRef[] Cells, string[] Data) Restore()
        {
            return (SuggestionKind.RestoreTable, null, null, new[] { "table", T2.Name });
        }

        /// <summary>That the read gave exactly one issue, and the whole of it.</summary>
        private static Issue Only(ReadOutcome outcome, string rule, IssueSeverity severity, SourceRef[] cells,
                                  OutputKey[] blocks, string[] data,
                                  params (SuggestionKind Kind, object[] Values, SourceRef[] Cells,
                                          string[] Data)[] fixes)
        {
            return AssertIssue(Assert.Single(outcome.Issues), rule, severity, cells, blocks, data, fixes);
        }

        /// <summary>
        /// The whole of one issue: its rule, severity, cells, blocks, data and each fix's kind, changes and data. A
        /// fix that writes writes one value, to the cell the issue is about, unless the case names a cell for each
        /// value it writes.
        /// </summary>
        private static Issue AssertIssue(Issue issue, string rule, IssueSeverity severity, SourceRef[] cells,
                                         OutputKey[] blocks, string[] data,
                                         params (SuggestionKind Kind, object[] Values, SourceRef[] Cells,
                                                 string[] Data)[] fixes)
        {
            Assert.Equal(rule, issue.RuleId);
            Assert.Equal(severity, issue.Severity);
            Assert.Equal(cells, issue.Cells);
            Assert.Equal(blocks, issue.Blocks);
            AssertPairs(issue.Data, data);
            Assert.Equal(fixes.Select(fix => fix.Kind), issue.Fixes.Select(fix => fix.Kind));
            for (int i = 0; i < fixes.Length; i++)
            {
                if (fixes[i].Values == null)
                    Assert.Empty(issue.Fixes[i].Changes);
                else
                {
                    Assert.Equal(fixes[i].Values.Length, issue.Fixes[i].Changes.Count);
                    for (int j = 0; j < fixes[i].Values.Length; j++)
                    {
                        Assert.Equal(fixes[i].Cells == null ? cells[0] : fixes[i].Cells[j],
                                     issue.Fixes[i].Changes[j].Cell);
                        Assert.Equal(fixes[i].Values[j], issue.Fixes[i].Changes[j].Value);
                    }
                }
                AssertPairs(issue.Fixes[i].Data, fixes[i].Data);
            }
            return issue;
        }

        /// <summary>That the data holds these pairs, each read by its key, and no more.</summary>
        private static void AssertPairs(IReadOnlyDictionary<string, string> data, string[] pairs)
        {
            pairs = pairs ?? new string[0];
            Assert.Equal(pairs.Length / 2, data.Count);
            for (int i = 0; i < pairs.Length; i += 2)
            {
                Assert.True(data.TryGetValue(pairs[i], out string value), "The data has no '" + pairs[i] + "'.");
                Assert.Equal(pairs[i + 1], value);
            }
        }
    }
}