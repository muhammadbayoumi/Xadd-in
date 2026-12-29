using System;
using System.Collections.Generic;
using System.Linq;
using mbi.stationx.core;
using Xunit;

namespace StationX.Core.Tests
{
    /// <summary>
    /// Finding a layout's table among the workbook's tables and matching its headers to the layout's columns (design
    /// 4.2.6, 4.4.4): rules T-01, T-02, T-04 and T-08 with their fixes. A case is for T2 unless it says otherwise,
    /// and each checks the whole issue: its rule, severity, cells, blocks, data and each fix's kind and data.
    /// </summary>
    public class TableLocatorTests
    {
        private static readonly LayoutTable T1 = StationXLayout.Tables(1)[0];
        private static readonly LayoutTable T2 = StationXLayout.Tables(1)[1];

        /// <summary>What the table feeds: an Error blocks the road axis and nothing else.</summary>
        private static readonly OutputKey RoadAxis = new OutputKey(OutputKind.RoadAxis, null);

        /// <summary>The fix that only goes to a cell: it carries no data.</summary>
        private static readonly (SuggestionKind Kind, string[] Data) GoTo = (SuggestionKind.GoToCell, null);

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void A_complete_table_is_found_with_no_issue_and_every_column_in_its_place(int table)
        {
            LayoutTable layout = StationXLayout.Tables(1)[table];
            InputTable given = Input(layout.Name, Headers(layout));

            LocatedTable located = Locate(layout, given);

            Assert.Same(given, located.Table);
            Assert.Empty(located.Issues);
            AssertIndexes(layout, located, i => i);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void Reversed_headers_give_no_issue_and_each_index_follows_the_sheet(int table)
        {
            LayoutTable layout = StationXLayout.Tables(1)[table];
            string[] sheet = Headers(layout);
            Array.Reverse(sheet);

            LocatedTable located = Locate(layout, Input(layout.Name, sheet));

            Assert.Empty(located.Issues);
            AssertIndexes(layout, located, i => sheet.Length - 1 - i);
        }

        [Fact]
        public void Headers_in_another_case_with_spaces_at_both_ends_are_found()
        {
            string[] sheet = Headers(T2).Select(header => " " + header.ToUpperInvariant() + " ").ToArray();

            LocatedTable located = Locate(T2, Input(T2.Name, sheet));

            Assert.Equal(sheet, located.Table.Headers);
            Assert.Empty(located.Issues);
            AssertIndexes(T2, located, i => i);
        }

        [Fact]
        public void A_table_whose_name_is_in_upper_case_is_found()
        {
            string upper = T2.Name.ToUpperInvariant();
            InputTable table = Input(upper, Headers(T2).Append("Notes").ToArray());

            LocatedTable located = Locate(T2, table);

            Assert.Same(table, located.Table);
            // The cells name the table as the sheet spells it, and the data as the layout does.
            AssertIssue(Assert.Single(located.Issues), "T-04", IssueSeverity.Info,
                        new[] { new SourceRef(upper, -1, "Notes") }, new[] { "table", T2.Name, "column", "Notes" });
        }

        [Fact]
        public void A_table_is_found_by_its_own_name_never_by_the_key_it_is_stored_under()
        {
            InputTable table = Input(T2.Name, Headers(T2));
            var workbook = new Dictionary<string, InputTable> { { "Table3", table } };

            LocatedTable located = TableLocator.Locate(T2, workbook, new[] { RoadAxis });

            Assert.Same(table, located.Table);
            Assert.Empty(located.Issues);
        }

        [Fact]
        public void The_layout_s_name_as_a_key_does_not_find_a_table_named_otherwise()
        {
            var workbook = new Dictionary<string, InputTable> { { T2.Name, Input("Table3", Headers(T2)) } };

            Issue issue = Assert.Single(TableLocator.Locate(T2, workbook, new[] { RoadAxis }).Issues);

            AssertIssue(issue, "T-01", IssueSeverity.Error, Whole(T2.Name), new[] { "table", T2.Name },
                        RenameTable("Table3", T2.Name));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void A_missing_table_is_T01_and_offers_to_restore_it(int table)
        {
            LayoutTable layout = StationXLayout.Tables(1)[table];

            LocatedTable located = Locate(layout);

            Assert.Null(located.Table);
            AssertIssue(Assert.Single(located.Issues), "T-01", IssueSeverity.Error, Whole(layout.Name),
                        new[] { "table", layout.Name }, RestoreTable(layout.Name));
            AssertIndexes(layout, located, i => -1);
        }

        [Fact]
        public void A_missing_table_with_one_candidate_offers_to_rename_it()
        {
            Issue issue = Assert.Single(Locate(T2, Input("Table3", Headers(T2))).Issues);

            AssertIssue(issue, "T-01", IssueSeverity.Error, Whole(T2.Name), new[] { "table", T2.Name },
                        RenameTable("Table3", T2.Name));
        }

        [Fact]
        public void A_missing_table_with_two_candidates_offers_to_rename_each_by_name()
        {
            Issue issue = Assert.Single(Locate(T2, Input("Zeta", Headers(T2)), Input("Alpha", Headers(T2))).Issues);

            AssertIssue(issue, "T-01", IssueSeverity.Error, Whole(T2.Name), new[] { "table", T2.Name },
                        RenameTable("Alpha", T2.Name), RenameTable("Zeta", T2.Name));
        }

        [Theory]
        [InlineData(0, "Value")]             // T1 with its setting and its unit
        [InlineData(1, "No.")]
        [InlineData(1, "Type")]
        [InlineData(1, "Length")]
        public void A_table_lacking_a_needed_column_is_no_candidate(int table, string needed)
        {
            LayoutTable layout = StationXLayout.Tables(1)[table];
            string[] lacking = Headers(layout).Where(header => header != needed).ToArray();

            Issue issue = Assert.Single(Locate(layout, Input("Table3", lacking)).Issues);

            AssertIssue(issue, "T-01", IssueSeverity.Error, Whole(layout.Name), new[] { "table", layout.Name },
                        RestoreTable(layout.Name));
        }

        [Fact]
        public void A_table_lacking_only_the_columns_that_are_not_needed_is_a_candidate()
        {
            string[] allBut = Headers(T2).Where(h => h != "Start radius" && h != "End radius" && h != "Turn").ToArray();

            Issue issue = Assert.Single(Locate(T2, Input("Table3", allBut)).Issues);

            AssertIssue(issue, "T-01", IssueSeverity.Error, Whole(T2.Name), new[] { "table", T2.Name },
                        RenameTable("Table3", T2.Name));
        }

        [Fact]
        public void A_stationx_table_is_no_candidate_for_another_layout()
        {
            LayoutTable other = OtherLayout(T2.Columns);

            Issue issue = Assert.Single(Locate(other, Input(T2.Name, Headers(T2))).Issues);

            AssertIssue(issue, "T-01", IssueSeverity.Error, Whole(other.Name), new[] { "table", other.Name },
                        RestoreTable(other.Name));
        }

        [Theory]
        [InlineData(0, "Setting", IssueSeverity.Error)]
        [InlineData(0, "Value", IssueSeverity.Error)]
        [InlineData(1, "No.", IssueSeverity.Error)]
        [InlineData(1, "Type", IssueSeverity.Error)]
        [InlineData(1, "Length", IssueSeverity.Error)]
        [InlineData(1, "Start radius", IssueSeverity.Warning)]
        [InlineData(1, "End radius", IssueSeverity.Warning)]
        [InlineData(1, "Turn", IssueSeverity.Warning)]
        public void A_missing_column_is_an_Error_when_the_table_cannot_be_read_without_it_and_a_Warning_otherwise(
            int table, string header, IssueSeverity severity)
        {
            LayoutTable layout = StationXLayout.Tables(1)[table];
            // The table is named in upper case: its cells take the name as the sheet spells it, its data the layout's.
            InputTable sheet = Input(layout.Name.ToUpperInvariant(), Headers(layout).Where(h => h != header).ToArray());

            LocatedTable located = Locate(layout, sheet);

            Assert.Same(sheet, located.Table);
            AssertIssue(Assert.Single(located.Issues), "T-02", severity, Whole(sheet.Name),
                        new[] { "table", layout.Name, "column", header }, AddColumn(layout.Name, header));
            Assert.Equal(-1, located.ColumnIndex(header));
        }

        [Fact]
        public void The_project_table_without_its_unit_gives_no_issue()
        {
            LocatedTable located = Locate(T1, Input(T1.Name, Headers(T1).Where(h => h != "Unit").ToArray()));

            Assert.Empty(located.Issues);
            Assert.Equal(-1, located.ColumnIndex("Unit"));
        }

        [Theory]
        [InlineData("Length", "Length (m)")]
        [InlineData("Length", "Length(m)")]
        [InlineData("Length", "LENGTH_")]
        [InlineData("Length", "Len gth")]
        [InlineData("Length", "Len(gth) (m)")]      // only the last bracket is cut
        [InlineData("No.", "No")]
        public void A_header_near_a_missing_column_is_offered_for_a_rename_and_gets_no_T04(string header, string near)
        {
            // Padded, as a sheet may hold it: the fix names the header exactly as the table holds it.
            string written = " " + near + " ";

            LocatedTable located = Locate(T2, Input(T2.Name, Written(header, written)));

            AssertIssue(Assert.Single(located.Issues), "T-02", IssueSeverity.Error, Whole(T2.Name),
                        new[] { "table", T2.Name, "column", header }, RenameHeader(T2.Name, written, header));
            Assert.Equal(-1, located.ColumnIndex(header));
        }

        [Fact]
        public void A_header_whose_loose_form_is_empty_is_near_no_column()
        {
            // A layout column with an empty loose form, beside a header with an empty one.
            LayoutColumn dash = new LayoutColumn("-", LayoutColumnType.Text, null, false, null, null, true);

            LocatedTable located = Locate(OtherLayout(T2.Columns.Append(dash).ToArray()),
                                          Input("MyTable", Headers(T2).Append("---").ToArray()));

            Assert.Collection(located.Issues,
                issue => AssertIssue(issue, "T-02", IssueSeverity.Warning, Whole("MyTable"),
                                     new[] { "table", "MyTable", "column", "-" }, AddColumn("MyTable", "-")),
                issue => AssertIssue(issue, "T-04", IssueSeverity.Info, new[] { new SourceRef("MyTable", -1, "---") },
                                     new[] { "table", "MyTable", "column", "---" }));
        }

        [Fact]
        public void A_key_column_is_needed_though_its_value_is_not_required()
        {
            // No. is the layout's key, and nothing else about it makes it needed.
            LayoutColumn number = new LayoutColumn("No.", LayoutColumnType.Number, null, false, null, null, true);

            LocatedTable located = Locate(OtherLayout(new[] { number }, new[] { "No." }), Input("MyTable"));

            AssertIssue(Assert.Single(located.Issues), "T-02", IssueSeverity.Error, Whole("MyTable"),
                        new[] { "table", "MyTable", "column", "No." }, AddColumn("MyTable", "No."));
        }

        [Theory]
        [InlineData("Lenght")]
        [InlineData("---")]
        [InlineData("Length 2")]
        public void A_header_that_is_not_near_leaves_the_add_fix_and_is_T04(string written)
        {
            LocatedTable located = Locate(T2, Input(T2.Name, Written("Length", written)));

            Assert.Collection(located.Issues,
                issue => AssertIssue(issue, "T-02", IssueSeverity.Error, Whole(T2.Name),
                                     new[] { "table", T2.Name, "column", "Length" }, AddColumn(T2.Name, "Length")),
                issue => AssertIssue(issue, "T-04", IssueSeverity.Info, new[] { new SourceRef(T2.Name, -1, written) },
                                     new[] { "table", T2.Name, "column", written }));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Two_headers_near_a_missing_column_offer_a_rename_each_in_the_sheets_order(bool unitLast)
        {
            string first = unitLast ? "Length_" : "Length (m)";
            string second = unitLast ? "Length (m)" : "Length_";

            LocatedTable located = Locate(T2, Input(T2.Name, Written("Length", first).Append(second).ToArray()));

            AssertIssue(Assert.Single(located.Issues), "T-02", IssueSeverity.Error, Whole(T2.Name),
                        new[] { "table", T2.Name, "column", "Length" },
                        RenameHeader(T2.Name, first, "Length"), RenameHeader(T2.Name, second, "Length"));
        }

        [Fact]
        public void Renaming_a_header_as_its_fix_says_clears_the_issue()
        {
            string[] sheet = Written("Length", "Length (m)");
            FixSuggestion fix = Assert.Single(Assert.Single(Locate(T2, Input(T2.Name, sheet)).Issues).Fixes);

            sheet[Array.IndexOf(sheet, fix.Data["from"])] = fix.Data["to"];

            Assert.Empty(Locate(T2, Input(fix.Data["table"], sheet)).Issues);
        }

        [Fact]
        public void Renaming_a_table_as_its_fix_says_clears_the_issue()
        {
            FixSuggestion fix = Assert.Single(Assert.Single(Locate(T2, Input("Table3", Headers(T2))).Issues).Fixes);

            Assert.Empty(Locate(T2, Input(fix.Data["to"], Headers(T2))).Issues);
        }

        [Fact]
        public void An_unknown_column_is_T04_with_no_fix()
        {
            LocatedTable located = Locate(T2, Input(T2.Name, Headers(T2).Append("Notes").ToArray()));

            AssertIssue(Assert.Single(located.Issues), "T-04", IssueSeverity.Info,
                        new[] { new SourceRef(T2.Name, -1, "Notes") }, new[] { "table", T2.Name, "column", "Notes" });
            Assert.Equal(-1, located.ColumnIndex("Notes"));
        }

        [Fact]
        public void A_header_near_a_column_that_is_there_is_only_T04()
        {
            LocatedTable located = Locate(T2, Input(T2.Name, Headers(T2).Append("Length (m)").ToArray()));

            AssertIssue(Assert.Single(located.Issues), "T-04", IssueSeverity.Info,
                        new[] { new SourceRef(T2.Name, -1, "Length (m)") },
                        new[] { "table", T2.Name, "column", "Length (m)" });
            Assert.Equal(Array.IndexOf(Headers(T2), "Length"), located.ColumnIndex("Length"));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Of_two_headers_that_match_one_column_the_first_is_the_column_and_the_other_is_T04(bool spacedFirst)
        {
            string spaced = "length" + new string(' ', 1);
            string[] sheet = Written("Length", spacedFirst ? spaced : "Length")
                                 .Append(spacedFirst ? "Length" : spaced).ToArray();
            string second = spacedFirst ? "Length" : spaced;
            int place = Array.IndexOf(Headers(T2), "Length");

            LocatedTable located = Locate(T2, Input(T2.Name, sheet));

            Assert.Equal(place, located.ColumnIndex("Length"));
            AssertIssue(Assert.Single(located.Issues), "T-04", IssueSeverity.Info,
                        new[] { new SourceRef(T2.Name, -1, second) }, new[] { "table", T2.Name, "column", second });
        }

        [Fact]
        public void An_empty_header_and_one_of_one_space_give_no_issue()
        {
            string[] sheet = Headers(T2).Append(string.Empty).Append(new string(' ', 1)).ToArray();

            Assert.Empty(Locate(T2, Input(T2.Name, sheet)).Issues);
        }

        [Fact]
        public void A_full_copy_beside_the_table_is_T08_and_goes_to_the_copy()
        {
            LocatedTable located = Locate(T2, Input(T2.Name, Headers(T2)), Input("StationX_Alignment2", Headers(T2)));

            AssertIssue(Assert.Single(located.Issues), "T-08", IssueSeverity.Info, Whole("StationX_Alignment2"),
                        new[] { "copy", "StationX_Alignment2", "table", T2.Name }, GoTo);
        }

        [Fact]
        public void Two_copies_are_T08_each_by_name()
        {
            InputTable[] workbook =
            {
                Input(T2.Name, Headers(T2)), Input("Zeta", Headers(T2)), Input("Alpha", Headers(T2)),
            };

            LocatedTable located = Locate(T2, workbook);

            Assert.Collection(located.Issues,
                issue => AssertIssue(issue, "T-08", IssueSeverity.Info, Whole("Alpha"),
                                     new[] { "copy", "Alpha", "table", T2.Name }, GoTo),
                issue => AssertIssue(issue, "T-08", IssueSeverity.Info, Whole("Zeta"),
                                     new[] { "copy", "Zeta", "table", T2.Name }, GoTo));
        }

        [Fact]
        public void A_table_beside_the_project_table_without_its_unit_is_no_copy()
        {
            InputTable[] workbook =
            {
                Input(T1.Name, Headers(T1)), Input("Table3", Headers(T1).Where(h => h != "Unit").ToArray()),
            };

            Assert.Empty(Locate(T1, workbook).Issues);
        }

        [Fact]
        public void A_stationx_table_is_no_copy_of_another_layouts_table()
        {
            InputTable[] workbook = { Input("MyTable", Headers(T2)), Input(T2.Name, Headers(T2)) };

            LocatedTable located = Locate(OtherLayout(T2.Columns), workbook);

            Assert.Empty(located.Issues);
        }

        [Fact]
        public void The_issues_come_in_the_order_T02_T04_and_T08()
        {
            string[] sheet = Headers(T2).Where(h => h != "Turn").Append("Zeta").Append("Alpha").ToArray();

            LocatedTable located = Locate(T2, Input(T2.Name, sheet), Input("StationX_Alignment2", Headers(T2)));

            Assert.Collection(located.Issues,
                issue => AssertIssue(issue, "T-02", IssueSeverity.Warning, Whole(T2.Name),
                                     new[] { "table", T2.Name, "column", "Turn" }, AddColumn(T2.Name, "Turn")),
                // The unknown columns come in the sheet's order, not in the order of their names.
                issue => AssertIssue(issue, "T-04", IssueSeverity.Info, new[] { new SourceRef(T2.Name, -1, "Zeta") },
                                     new[] { "table", T2.Name, "column", "Zeta" }),
                issue => AssertIssue(issue, "T-04", IssueSeverity.Info, new[] { new SourceRef(T2.Name, -1, "Alpha") },
                                     new[] { "table", T2.Name, "column", "Alpha" }),
                issue => AssertIssue(issue, "T-08", IssueSeverity.Info, Whole("StationX_Alignment2"),
                                     new[] { "copy", "StationX_Alignment2", "table", T2.Name }, GoTo));
        }

        [Fact]
        public void An_error_blocks_nothing_when_no_blocks_are_given()
        {
            Issue issue = Assert.Single(TableLocator.Locate(T2, new Dictionary<string, InputTable>(), null).Issues);

            Assert.Equal("T-01", issue.RuleId);
            Assert.Equal(IssueSeverity.Error, issue.Severity);
            Assert.Empty(issue.Blocks);
        }

        [Fact]
        public void The_blocks_are_read_once_however_many_errors_carry_them()
        {
            string[] sheet = Headers(T2).Where(h => h != "No." && h != "Length").ToArray();
            bool read = false;

            LocatedTable located = TableLocator.Locate(T2, ByName(Input(T2.Name, sheet)), Read());

            // Both carry them, in the layout's order.
            Assert.Collection(located.Issues,
                issue => AssertIssue(issue, "T-02", IssueSeverity.Error, Whole(T2.Name),
                                     new[] { "table", T2.Name, "column", "No." }, AddColumn(T2.Name, "No.")),
                issue => AssertIssue(issue, "T-02", IssueSeverity.Error, Whole(T2.Name),
                                     new[] { "table", T2.Name, "column", "Length" }, AddColumn(T2.Name, "Length")));

            IEnumerable<OutputKey> Read()
            {
                Assert.False(read, "The blocks were read a second time.");
                read = true;
                yield return RoadAxis;
            }
        }

        [Fact]
        public void Programming_errors_throw()
        {
            var withNull = new Dictionary<string, InputTable> { { "Table3", null } };

            ArgumentNullException noLayout = Assert.Throws<ArgumentNullException>(
                () => TableLocator.Locate(null, new Dictionary<string, InputTable>(), new[] { RoadAxis }));
            ArgumentNullException noTables = Assert.Throws<ArgumentNullException>(
                () => TableLocator.Locate(T2, null, new[] { RoadAxis }));
            ArgumentException aNullTable = Assert.Throws<ArgumentException>(
                () => TableLocator.Locate(T2, withNull, new[] { RoadAxis }));

            Assert.Equal(new[] { "layout", "tables", "tables" },
                         new[] { noLayout.ParamName, noTables.ParamName, aNullTable.ParamName });
        }

        [Fact]
        public void The_index_is_found_for_a_header_in_another_case_with_spaces_at_both_ends()
        {
            LocatedTable located = Locate(T2, Input(T2.Name, Headers(T2)));

            Assert.Equal(Array.IndexOf(Headers(T2), "Length"), located.ColumnIndex(" length "));
        }

        [Fact]
        public void The_index_of_null_and_of_a_header_the_layout_does_not_have_is_minus_one()
        {
            LocatedTable located = Locate(T2, Input(T2.Name, Headers(T2).Append("Notes").ToArray()));

            Assert.Equal(-1, located.ColumnIndex(null));
            Assert.Equal(-1, located.ColumnIndex("Notes"));
        }

        /// <summary>The layout's headers in the layout's order: the full header list of its table.</summary>
        private static string[] Headers(LayoutTable layout)
        {
            return layout.Columns.Select(column => column.Header).ToArray();
        }

        /// <summary>T2's headers with one of them written as the sheet writes it, not as the layout does.</summary>
        private static string[] Written(string header, string written)
        {
            return Headers(T2).Select(h => h == header ? written : h).ToArray();
        }

        /// <summary>An input table with these headers and no rows: no cell's value is read here.</summary>
        private static InputTable Input(string name, params string[] headers)
        {
            return new InputTable(name, headers, new object[0, headers.Length], false);
        }

        /// <summary>
        /// A layout with another name than any of StationX's tables, keyed as T2 is unless a key is given.
        /// </summary>
        private static LayoutTable OtherLayout(IReadOnlyList<LayoutColumn> columns, string[] key = null)
        {
            return new LayoutTable("MyTable", "My table", null, key ?? T2.Key, columns, null);
        }

        /// <summary>
        /// The layout's table located among these tables, each keyed by its own name, feeding the road axis.
        /// </summary>
        private static LocatedTable Locate(LayoutTable layout, params InputTable[] workbook)
        {
            return TableLocator.Locate(layout, ByName(workbook), new[] { RoadAxis });
        }

        private static Dictionary<string, InputTable> ByName(params InputTable[] workbook)
        {
            return workbook.ToDictionary(table => table.Name, table => table, StringComparer.Ordinal);
        }

        /// <summary>The cells of an issue about a whole table.</summary>
        private static SourceRef[] Whole(string table)
        {
            return new[] { new SourceRef(table, -1, null) };
        }

        private static (SuggestionKind Kind, string[] Data) AddColumn(string table, string column)
        {
            return (SuggestionKind.AddColumn, new[] { "table", table, "column", column });
        }

        private static (SuggestionKind Kind, string[] Data) RenameHeader(string table, string from, string to)
        {
            return (SuggestionKind.RenameHeader, new[] { "table", table, "from", from, "to", to });
        }

        private static (SuggestionKind Kind, string[] Data) RenameTable(string from, string to)
        {
            return (SuggestionKind.RenameTable, new[] { "from", from, "to", to });
        }

        private static (SuggestionKind Kind, string[] Data) RestoreTable(string table)
        {
            return (SuggestionKind.RestoreTable, new[] { "table", table });
        }

        /// <summary>
        /// The whole of one issue: its rule, severity, cells, data and each fix's kind and data. An Error blocks
        /// the road axis and nothing else; a Warning or an Info blocks nothing.
        /// </summary>
        private static void AssertIssue(Issue issue, string rule, IssueSeverity severity, SourceRef[] cells,
                                        string[] data, params (SuggestionKind Kind, string[] Data)[] fixes)
        {
            Assert.Equal(rule, issue.RuleId);
            Assert.Equal(severity, issue.Severity);
            Assert.Equal(cells, issue.Cells);
            if (severity == IssueSeverity.Error)
                Assert.Equal(new[] { RoadAxis }, issue.Blocks);
            else
                Assert.Empty(issue.Blocks);
            AssertPairs(issue.Data, data);
            Assert.Equal(fixes.Select(fix => fix.Kind), issue.Fixes.Select(fix => fix.Kind));
            for (int i = 0; i < fixes.Length; i++)
                AssertPairs(issue.Fixes[i].Data, fixes[i].Data);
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

        /// <summary>That each layout column's index is the one <paramref name="at"/> gives for its place.</summary>
        private static void AssertIndexes(LayoutTable layout, LocatedTable located, Func<int, int> at)
        {
            for (int i = 0; i < layout.Columns.Count; i++)
                Assert.Equal(at(i), located.ColumnIndex(layout.Columns[i].Header));
        }
    }
}
