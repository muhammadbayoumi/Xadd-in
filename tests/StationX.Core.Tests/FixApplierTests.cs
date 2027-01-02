using System;
using System.Collections.Generic;
using System.Linq;
using mbi.stationx.core;
using StationX.Core.Tests.Support;
using Xunit;
using static StationX.Core.Tests.Support.FixApplier;

namespace StationX.Core.Tests
{
    /// <summary>
    /// <see cref="FixApplier"/>, which does to tables what the shell will do to the workbook, on small tables made
    /// for each case: what every kind of fix writes, that no table given is changed, and that a table, a column or a
    /// row a fix names and is not there is thrown and named. The small tables take T2's headers from the layout.
    /// </summary>
    public class FixApplierTests
    {
        /// <summary>
        /// T2's layout: where the small tables' headers come from, and the table a RestoreTable puts back.
        /// </summary>
        private static readonly LayoutTable T2 = StationXLayout.Tables(StationXLayout.CurrentVersion)
            .Single(table => table.Name == StationXLayout.AlignmentTable);

        /// <summary>T2's headers in the layout's order.</summary>
        private static readonly string[] Headers = T2.Columns.Select(column => column.Header).ToArray();

        /// <summary>The first three of them, under which a small table is made.</summary>
        private static readonly string[] Small = Headers.Take(3).ToArray();

        /// <summary>Two rows for a small table, each a number, a text and a number.</summary>
        private static readonly object[][] Rows =
        {
            new object[] { 1.0, "red", 50.0 }, new object[] { 2.0, "blue", 80.0 },
        };

        [Fact]
        public void SetCells_writes_a_number_a_text_and_nothing_and_leaves_every_other_cell_and_the_tables_given()
        {
            // Row 1's Length holds a formula, and so does row 2's No., which no change writes.
            InputTable alpha = Table("Alpha", Small, Rows, (0, 2), (1, 0));
            InputTable beta = Table("Beta", Small, new[] { new object[] { 3.0, "red", 20.0 } });
            var fix = new FixSuggestion(SuggestionKind.SetCells, new[]
            {
                new CellChange(new SourceRef("Alpha", 0, Headers[2]), 7.0),
                new CellChange(new SourceRef("Alpha", 1, Headers[1]), "green"),
                new CellChange(new SourceRef("Alpha", 0, Headers[0]), null),
            }, null);

            IReadOnlyList<InputTable> after = Apply(new[] { alpha, beta }, fix);

            // The formula on row 1's Length is gone, the one on row 2's No. stays, and so does every other value.
            AssertTable(Table("Alpha", Small,
                              new[]
                              {
                                  new object[] { null, "red", 7.0 },
                                  new object[] { 2.0, "green", 80.0 },
                              },
                              (1, 0)),
                        after[0]);
            Assert.Same(beta, after[1]);
            // The tables given are as they were.
            Assert.Equal(50.0, alpha.Cell(0, 2));
            Assert.True(alpha.IsFormula(0, 2));
            Assert.Equal("blue", alpha.Cell(1, 1));
            Assert.Equal(1.0, alpha.Cell(0, 0));
        }

        [Fact]
        public void A_changes_column_is_found_trimmed_and_without_case_and_of_two_that_match_the_first_is_written()
        {
            // " Length" and "LENGTH" both equal Length once trimmed: the first of the two is the column.
            string[] sheet =
            {
                " " + Headers[0], Headers[1].ToUpperInvariant(), " " + Headers[2], Headers[2].ToUpperInvariant(),
            };
            var rows = new[]
            {
                new object[] { 1.0, "red", 50.0, 300.0 },
                new object[] { 2.0, "blue", 80.0, 400.0 },
            };
            var fix = new FixSuggestion(SuggestionKind.SetCells, new[]
            {
                new CellChange(new SourceRef("Alpha", 0, " " + Headers[1].ToLowerInvariant() + " "), "green"),
                new CellChange(new SourceRef("Alpha", 1, Headers[2]), 60.0),
            }, null);

            InputTable after = Assert.Single(Apply(new[] { Table("Alpha", sheet, rows) }, fix));

            // The headers stay as the sheet spells them, and the fourth cell of row 2 is not written.
            AssertTable(Table("Alpha", sheet,
                              new[]
                              {
                                  new object[] { 1.0, "green", 50.0, 300.0 },
                                  new object[] { 2.0, "blue", 60.0, 400.0 },
                              }),
                        after);
        }

        [Theory]
        [InlineData(SuggestionKind.Renumber)]
        [InlineData(SuggestionKind.ConvertToValues)]
        public void Renumber_and_ConvertToValues_write_their_changes_and_leave_no_formula(SuggestionKind kind)
        {
            // Formulas in row 1's No., in row 2's Type and in row 2's Length: the first and the last are written.
            InputTable alpha = Table("Alpha", Small,
                                     new[]
                                     {
                                         new object[] { 5.0, "red", 50.0 },
                                         new object[] { 6.0, "blue", 80.0 },
                                     },
                                     (0, 0), (1, 1), (1, 2));
            // A conversion writes each cell's own value over its formula, and a renumbering writes the numbers.
            var fix = new FixSuggestion(kind, new[]
            {
                new CellChange(new SourceRef("Alpha", 0, Headers[0]), 1.0),
                new CellChange(new SourceRef("Alpha", 1, Headers[2]), 80.0),
            }, null);

            InputTable after = Assert.Single(Apply(new[] { alpha }, fix));

            AssertTable(Table("Alpha", Small,
                              new[]
                              {
                                  new object[] { 1.0, "red", 50.0 },
                                  new object[] { 6.0, "blue", 80.0 },
                              },
                              (1, 1)),
                        after);
        }

        [Fact]
        public void RenameTable_names_the_table_by_its_name_in_another_letter_case()
        {
            InputTable alpha = Table("Alpha", Small, Rows, (1, 2));
            InputTable beta = Table("Beta", Small, Rows);
            var fix = new FixSuggestion(SuggestionKind.RenameTable, null,
                                        new[] { Pair("from", "aLPHa"), Pair("to", "Gamma") });

            IReadOnlyList<InputTable> after = Apply(new[] { alpha, beta }, fix);

            // It is the same table under another name, in the same place; the other is given back.
            AssertTable(Table("Gamma", Small, Rows, (1, 2)), after[0]);
            Assert.Same(beta, after[1]);
        }

        [Fact]
        public void RenameHeader_renames_the_header_that_equals_from_exactly_and_not_one_with_a_space_before_it()
        {
            // The sheet spells the header with a space before it too, and that one comes first.
            string[] sheet = { " " + Headers[0], Headers[0], Headers[1], Headers[2] };
            var rows = new[] { new object[] { 1.0, 2.0, "red", 50.0 } };
            var fix = new FixSuggestion(SuggestionKind.RenameHeader, null,
                                        new[]
                                        {
                                            Pair("table", "alpha"), Pair("from", Headers[0]), Pair("to", "Number"),
                                        });

            InputTable after = Assert.Single(Apply(new[] { Table("Alpha", sheet, rows, (0, 3)) }, fix));

            string[] renamed = { " " + Headers[0], "Number", Headers[1], Headers[2] };
            AssertTable(Table("Alpha", renamed, rows, (0, 3)), after);
        }

        [Fact]
        public void RestoreTable_puts_back_T2_with_the_layouts_name_and_headers_no_rows_at_the_end()
        {
            InputTable alpha = Table("Alpha", Small, Rows);
            InputTable beta = Table("Beta", Small, Rows);
            var fix = new FixSuggestion(SuggestionKind.RestoreTable, null, new[] { Pair("table", T2.Name) });

            IReadOnlyList<InputTable> after = Apply(new[] { alpha, beta }, fix);

            Assert.Equal(new[] { "Alpha", "Beta", T2.Name }, after.Select(table => table.Name).ToArray());
            Assert.Same(alpha, after[0]);
            Assert.Same(beta, after[1]);
            InputTable restored = after[2];
            Assert.Equal(Headers, restored.Headers);
            Assert.Equal(0, restored.RowCount);
            Assert.False(restored.HasFormulas);
            // A table the layout has not is not there either.
            var unknown = new FixSuggestion(SuggestionKind.RestoreTable, null, new[] { Pair("table", "Alpha") });
            Assert.Contains("Alpha", MessageOf(after, unknown));
        }

        [Fact]
        public void AddColumn_adds_the_header_last_with_blank_cells_and_the_formulas_of_the_other_cells_stay()
        {
            InputTable alpha = Table("Alpha", Small, Rows, (0, 2), (1, 0));
            var fix = new FixSuggestion(SuggestionKind.AddColumn, null,
                                        new[] { Pair("table", "Alpha"), Pair("column", Headers[3]) });

            InputTable after = Assert.Single(Apply(new[] { alpha }, fix));

            AssertTable(Table("Alpha", Small.Concat(new[] { Headers[3] }).ToArray(),
                              new[]
                              {
                                  new object[] { 1.0, "red", 50.0, null },
                                  new object[] { 2.0, "blue", 80.0, null },
                              },
                              (0, 2), (1, 0)),
                        after);
        }

        [Theory]
        [InlineData(SuggestionKind.GoToCell)]
        [InlineData(SuggestionKind.UpgradeLayout)]
        [InlineData(SuggestionKind.FinishCreating)]
        public void GoToCell_UpgradeLayout_and_FinishCreating_have_nothing_to_apply(SuggestionKind kind)
        {
            ArgumentException error = Assert.Throws<ArgumentException>(
                () => Apply(new[] { Table("Alpha", Small, Rows) }, new FixSuggestion(kind, null, null)));

            Assert.Contains(kind.ToString(), error.Message);
        }

        [Theory]
        [InlineData("Nowhere", 0, 0, "table")]      // no table is named Nowhere
        [InlineData("Alpha", 0, 3, "column")]       // the small table has no fourth column
        [InlineData("Alpha", 5, 0, "row")]          // the table has two rows
        public void A_change_to_a_table_a_column_or_a_row_that_is_not_there_throws_and_names_it(
            string table, int row, int column, string gone)
        {
            string wanted = gone == "table" ? table : gone == "row" ? "row " + row : Headers[column];
            var change = new CellChange(new SourceRef(table, row, Headers[column]), 1.0);
            var fix = new FixSuggestion(SuggestionKind.SetCells, new[] { change }, null);

            string message = MessageOf(new[] { Table("Alpha", Small, Rows) }, fix);

            Assert.Contains(wanted, message);
        }

        [Theory]
        [InlineData(SuggestionKind.RenameTable)]
        [InlineData(SuggestionKind.RenameHeader)]
        [InlineData(SuggestionKind.AddColumn)]
        public void A_rename_or_an_added_column_to_a_table_that_is_not_there_throws_and_names_it(SuggestionKind kind)
        {
            var data = new List<KeyValuePair<string, string>> { Pair("from", "Nowhere"), Pair("to", "Gamma") };
            if (kind != SuggestionKind.RenameTable) data.Add(Pair("table", "Nowhere"));
            if (kind == SuggestionKind.AddColumn) data.Add(Pair("column", Headers[3]));

            string message = MessageOf(new[] { Table("Alpha", Small, Rows) }, new FixSuggestion(kind, null, data));

            Assert.Contains("Nowhere", message);
        }

        [Fact]
        public void RenameHeader_to_a_header_that_is_not_there_throws_and_names_it()
        {
            // The header with a space before it is not the one the fix names, exactly.
            var data = new[]
            {
                Pair("table", "Alpha"), Pair("from", " " + Headers[0]), Pair("to", "Number"),
            };
            var fix = new FixSuggestion(SuggestionKind.RenameHeader, null, data);

            string message = MessageOf(new[] { Table("Alpha", Small, Rows) }, fix);

            Assert.Contains(" " + Headers[0], message);
        }

        /// <summary>
        /// A table with these headers and rows, where the cells at these row and column places hold formulas. With no
        /// formula to mark, the table is told of none.
        /// </summary>
        private static InputTable Table(string name, string[] headers, object[][] rows,
                                        params (int Row, int Column)[] formulas)
        {
            var body = new object[rows.Length, headers.Length];
            var marks = new bool[rows.Length, headers.Length];
            for (int r = 0; r < rows.Length; r++)
            {
                for (int c = 0; c < headers.Length; c++)
                    body[r, c] = rows[r][c];
            }
            foreach ((int row, int column) in formulas)
                marks[row, column] = true;
            return new InputTable(name, headers, body, formulas.Length == 0 ? null : marks);
        }

        /// <summary>That the two tables hold the same name, headers, cells and formulas.</summary>
        private static void AssertTable(InputTable expected, InputTable actual)
        {
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.Headers, actual.Headers);
            Assert.Equal(expected.RowCount, actual.RowCount);
            for (int r = 0; r < expected.RowCount; r++)
            {
                for (int c = 0; c < expected.Headers.Count; c++)
                {
                    Assert.Equal(expected.Cell(r, c), actual.Cell(r, c));
                    Assert.Equal(expected.IsFormula(r, c), actual.IsFormula(r, c));
                }
            }
        }

        /// <summary>Applies the fix to these tables: the message of the exception it throws.</summary>
        private static string MessageOf(IReadOnlyList<InputTable> tables, FixSuggestion fix)
        {
            return Assert.Throws<InvalidOperationException>(() => Apply(tables, fix)).Message;
        }

        private static KeyValuePair<string, string> Pair(string key, string value)
        {
            return new KeyValuePair<string, string>(key, value);
        }
    }
}
