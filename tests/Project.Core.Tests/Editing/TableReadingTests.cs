using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;
using static Platform.Tests.Editing.Sheet;

namespace Platform.Tests.Editing
{
    /// <summary>Design 3.6.3: headers, values, keys and the findings a read gives.</summary>
    public class TableReadingTests
    {
        private static TableProblem Only(TableSnapshot table, TableProblemKind kind) => Assert.Single(table.Problems, p => p.Kind == kind);

        /// <summary>Only an optional column can be absent quietly.</summary>
        [Fact]
        public void A_required_column_cannot_be_quiet_when_missing()
            => Assert.Throws<ArgumentException>(() => new ColumnSpec("Name", ColumnType.Text, true, quietWhenMissing: true));

        /// <summary>A quiet column leaves the other missing column's warning alone.</summary>
        [Fact]
        public void Only_the_quiet_optional_column_is_missing_without_a_warning()
        {
            var schema = new TableSchema("points", "StationX_Points", new[] { "Name" }, new[]
            {
                new ColumnSpec("Name", ColumnType.Text, true),
                new ColumnSpec("Description", ColumnType.Text, false),
                new ColumnSpec("Options", ColumnType.Text, false, quietWhenMissing: true),
            }, new TableSheetLayout("Points"));
            var table = TableReading.Read(schema, Table(new object[] { "Name" }, Row("A")), TextHasher.Instance);
            var warning = Assert.Single(table.Problems);
            Assert.Equal(TableProblemKind.MissingOptionalHeader, warning.Kind);
            Assert.Equal("Description", warning.Header);
            Assert.True(table.Rows.Single()["Options"].IsBlank);
        }

        [Fact]
        public void Headers_match_trimmed_and_ignoring_case_and_a_users_columns_are_kept()
        {
            TableSnapshot table = Piles.Read(Piles.Schema(), new object[] { " mark", "Notes", "LENGTH ", "Count", "Active", "Support" },
                                             Row("P1", "near the gate", 12.5, 3.0, true, "Pier"));

            Assert.Empty(table.Problems);
            Assert.Equal(new[] { "mark", "Notes", "LENGTH", "Count", "Active", "Support" }, table.Headers);
            RowSnapshot row = Assert.Single(table.Rows);
            Assert.Equal(12.5, row["Length"].Number);
            Assert.Equal(12.5, row[" length "].Number);
            Assert.Equal("near the gate", row["notes"].Text);
            Assert.Throws<KeyNotFoundException>(() => row["Diameter"]);
            Assert.Equal("piles", table.TableId);
            Assert.Equal("Piles", table.ExcelName);
        }

        [Fact]
        public void A_missing_column_is_an_error_when_required_and_a_warning_when_optional()
        {
            TableSnapshot table = Piles.Read(Piles.Schema(), new object[] { "Mark", "Count" }, Row("P1", 3.0));

            Assert.Equal("table.missing-optional-header", TableRuleIds.MissingOptionalHeader);
            Assert.Equal(new[]
            {
                TableProblemKind.MissingHeader,
                TableProblemKind.MissingOptionalHeader,
                TableProblemKind.MissingOptionalHeader,
            }, table.Problems.Select(p => p.Kind));
            Assert.Equal(new[]
            {
                TableRuleIds.MissingHeader,
                TableRuleIds.MissingOptionalHeader,
                TableRuleIds.MissingOptionalHeader,
            }, table.Problems.Select(p => p.RuleId));
            Assert.Equal(new[] { "Length", "Active", "Support" }, table.Problems.Select(p => p.Header));
            Assert.Equal(new[]
            {
                "The table has no column 'Length'.",
                "The table has no column 'Active', so its cells are read as empty. To add the column, enter a value in it.",
                "The table has no column 'Support', so its cells are read as empty. To add the column, enter a value in it.",
            }, table.Problems.Select(p => p.Message));
            Assert.All(table.Problems, p =>
            {
                Assert.Equal(0, p.SheetRow);
                Assert.Null(p.Key);
            });

            RowSnapshot row = Assert.Single(table.Rows);
            Assert.Equal(3.0, row["Count"].Number);
            Assert.Equal(CellKind.Empty, row["Active"].Kind);
            Assert.Equal(CellKind.Empty, row["Support"].Kind);
        }

        [Fact]
        public void A_renamed_optional_header_is_a_warning_under_the_schemas_name()
        {
            TableSnapshot table = Piles.Read(Piles.Schema(), new object[] { "MARK", " length ", "count", "Active", "Supports" },
                                             Row("P1", 12.0, 3.0, true, "Pier"));

            TableProblem warning = Assert.Single(table.Problems);
            Assert.Equal(TableProblemKind.MissingOptionalHeader, warning.Kind);
            Assert.Equal(TableRuleIds.MissingOptionalHeader, warning.RuleId);
            Assert.Equal("Support", warning.Header);
            Assert.Equal("The table has no column 'Support', so its cells are read as empty. To add the column, enter a value in it.", warning.Message);
            Assert.Equal(0, warning.SheetRow);
            Assert.Null(warning.Key);

            RowSnapshot row = Assert.Single(table.Rows);
            Assert.Equal(CellKind.Empty, row["Support"].Kind);
            Assert.Equal("Pier", row["Supports"].Text);
        }

        [Fact]
        public void A_missing_key_column_is_a_finding_even_when_optional_and_rows_have_no_key()
        {
            var schema = new TableSchema("points", "StationX_Points", new[] { "Name" }, new[]
            {
                new ColumnSpec("Name", ColumnType.Text, required: false),
                new ColumnSpec("Station", ColumnType.Number, required: true),
            }, new TableSheetLayout("Points"));

            TableSnapshot table = TableReading.Read(schema, Table(new object[] { "Station" }, Row(1.0), Row(2.0)), TextHasher.Instance);

            Assert.Equal("Name", Only(table, TableProblemKind.MissingHeader).Header);
            Assert.Single(table.Problems);                                   // no MissingKey or DuplicateKey per row
            Assert.All(table.Rows, row => Assert.Equal("", row.Key));
        }

        [Fact]
        public void A_repeated_header_of_the_schema_is_a_finding_and_its_first_column_is_read()
        {
            TableSnapshot table = Piles.Read(Piles.Schema(), new object[] { "Mark", "Length", "length ", "Notes", "notes" },
                                             Row("P1", 1.0, 2.0, "a", "b"));

            TableProblem repeated = Only(table, TableProblemKind.DuplicateHeader);
            Assert.Equal("Length", repeated.Header);
            Assert.Equal(1, repeated.SheetRow);
            Assert.Equal(1.0, table.Rows[0]["Length"].Number);
            Assert.Equal("a", table.Rows[0]["Notes"].Text);                  // a user's repeat is theirs: no finding
        }

        [Theory]
        [InlineData("12,5")]
        [InlineData("12.5")]
        [InlineData("1e3")]
        public void Text_in_a_number_column_is_a_finding_and_never_parsed(string text)
        {
            TableSnapshot table = Under.Culture("de-DE", () => Piles.Read(Row("P1", text)));

            TableProblem wrong = Only(table, TableProblemKind.WrongType);
            Assert.Equal("Length", wrong.Header);
            Assert.Equal(TableRuleIds.WrongType, wrong.RuleId);
            Assert.Contains("the text '" + text + "'", wrong.Message);
            Assert.Equal(CellKind.Text, table.Rows[0]["Length"].Kind);       // kept as Excel gave it
        }

        [Theory]
        [InlineData(7.0, true)]
        [InlineData(-2147483648.0, true)]
        [InlineData(2147483647.0, true)]
        [InlineData(2147483648.0, false)]
        [InlineData(-2147483649.0, false)]
        [InlineData(2.5, false)]
        [InlineData(3e9, false)]
        [InlineData(-3e9, false)]
        public void An_integer_column_takes_whole_numbers_that_fit_an_int(double value, bool fine)
        {
            TableSnapshot table = Piles.Read(Row("P1", 1.0, value));
            Assert.Equal(fine, !table.Problems.Any());
        }

        [Fact]
        public void A_number_column_refuses_TRUE_and_a_whole_number_column_refuses_text_and_TRUE()
        {
            // A number stored as text and a TRUE from a formula reach these columns as typed; the module must never read
            // them as 0 (#314, tests T1).
            Assert.Equal("Length", Only(Piles.Read(Row("P1", true)), TableProblemKind.WrongType).Header);
            Assert.Equal("Count", Only(Piles.Read(Row("P1", 1.0, "3")), TableProblemKind.WrongType).Header);
            Assert.Equal("Count", Only(Piles.Read(Row("P1", 1.0, true)), TableProblemKind.WrongType).Header);
        }

        [Fact]
        public void A_boolean_column_takes_TRUE_or_FALSE_only()
        {
            Assert.Empty(Piles.Read(Row("P1", 1.0, null, false)).Problems);
            Assert.Equal("Active", Only(Piles.Read(Row("P1", 1.0, null, "TRUE")), TableProblemKind.WrongType).Header);
            Assert.Equal("Active", Only(Piles.Read(Row("P1", 1.0, null, 1.0)), TableProblemKind.WrongType).Header);
        }

        [Fact]
        public void A_choice_matches_trimmed_and_ignoring_case()
        {
            Assert.Empty(Piles.Read(Row("P1", 1.0, null, null, "  pier ")).Problems);
            TableProblem wrong = Only(Piles.Read(Row("P1", 1.0, null, null, "Piers")), TableProblemKind.NotAChoice);
            Assert.Equal(TableRuleIds.NotAChoice, wrong.RuleId);
            Assert.Contains("Abutment, Pier", wrong.Message);
        }

        [Fact]
        public void Only_an_optional_choice_with_a_declared_fallback_warns_on_invalid_input()
        {
            var choices = new[] { "First", "Second" };
            var schema = new TableSchema("settings", "Settings", Array.Empty<string>(), new[]
            {
                new ColumnSpec("Defaulted", ColumnType.Choice, false, choices: choices, warnOnInvalidChoice: true),
                new ColumnSpec("Ordinary", ColumnType.Choice, false, choices: choices),
            }, new TableSheetLayout("Settings"));
            foreach (object invalid in new object[] { "Third", Error(2042) })
            {
                RawTable raw = Table(new object[] { "Defaulted", "Ordinary" }, Row(invalid, invalid));
                var problems = TableReading.Read(schema, raw, TextHasher.Instance).Problems;
                Assert.True(Assert.Single(problems, p => p.Header == "Defaulted").IsWarning);
                Assert.False(Assert.Single(problems, p => p.Header == "Ordinary").IsWarning);
            }
            Assert.Throws<ArgumentException>(() => new ColumnSpec("Key", ColumnType.Choice, true, choices: choices, warnOnInvalidChoice: true));
            Assert.Throws<ArgumentException>(() => new ColumnSpec("Length", ColumnType.Number, false, warnOnInvalidChoice: true));
        }

        [Fact]
        public void An_error_cell_is_a_finding_in_any_column_and_the_row_is_kept()
        {
            TableSnapshot table = Piles.Read(Row("P1", Error(2007), Error(2042), Error(2015), Error(2023)), Row(Error(2042), 1.0));

            Assert.Equal(new[] { "Length", "Count", "Active", "Support", "Mark" },
                         table.Problems.Select(p => { Assert.Equal(TableProblemKind.ErrorValue, p.Kind); return p.Header; }));
            Assert.Contains("#DIV/0!", table.Problems[0].Message);
            Assert.Equal(2007, table.Rows[0]["Length"].ErrorCode);
            Assert.Equal(2042, table.Rows[1]["Mark"].ErrorCode);   // a Text column too, the type of every key here (#314, N1)
        }

        [Fact]
        public void A_blank_required_cell_is_a_finding_and_white_space_is_blank()
        {
            TableProblem missing = Only(Piles.Read(Row("P1", "  ")), TableProblemKind.MissingValue);
            Assert.Equal("Length", missing.Header);
            Assert.Equal("P1", missing.Key);
            Assert.Equal(2, missing.SheetRow);
            Assert.Empty(Piles.Read(Row("P1", 1.0, null, null, "")).Problems);   // optional and blank: nothing
        }

        [Fact]
        public void A_modules_check_runs_on_good_values_only_and_its_rule_id_travels()
        {
            var seen = new List<CellValue>();
            TableSchema schema = Piles.Schema(value =>
            {
                seen.Add(value);
                return value.Number > 0 ? null : new ValueProblem("RX-L01", "A pile has a length.");
            });

            TableSnapshot table = Piles.Read(schema, Piles.Headers,
                Row("P1", 12.0), Row("P2", -1.0), Row("P3", "x"), Row("P4", null), Row("P5", Error(2036)));

            Assert.Equal(new[] { 12.0, -1.0 }, seen.Select(v => v.Number));
            TableProblem own = Only(table, TableProblemKind.RuleFailed);
            Assert.Equal("RX-L01", own.RuleId);
            Assert.Equal("A pile has a length.", own.Message);
            Assert.Equal("P2", own.Key);
            Assert.Equal("P4", Only(table, TableProblemKind.MissingValue).Key);
            Assert.Equal("P5", Only(table, TableProblemKind.ErrorValue).Key);
        }

        [Fact]
        public void A_check_on_a_text_column_never_sees_a_blank_or_an_error()
        {
            // A Text column takes any kind, so only the blank and error rules stand between a check and a null Text: the
            // check runs only on a value that is not blank and passed the type check (ColumnSpec.Check; #314, tests T3).
            var seen = new List<CellValue>();
            var schema = new TableSchema("piles", "RebarX_Piles", new[] { "Mark" }, new[]
            {
                new ColumnSpec("Mark", ColumnType.Text, required: true),
                new ColumnSpec("Note", ColumnType.Text, required: false, check: value => { seen.Add(value); return null; }),
            }, new TableSheetLayout("Piles"));

            TableSnapshot table = TableReading.Read(schema,
                Table(new object[] { "Mark", "Note" }, Row("P1", "fine"), Row("P2", null), Row("P3", Error(2042))), TextHasher.Instance);

            Assert.Equal(new[] { "fine" }, seen.Select(v => v.Text));
            Assert.Equal("P3", Only(table, TableProblemKind.ErrorValue).Key);
            Assert.Single(table.Problems);                                        // optional and blank: nothing
        }

        [Fact]
        public void An_exception_in_a_modules_check_reaches_the_caller()
        {
            TableSchema schema = Piles.Schema(value => throw new InvalidOperationException("module bug"));
            Assert.Throws<InvalidOperationException>(() => Piles.Read(schema, Piles.Headers, Row("P1", 1.0)));
        }

        [Fact]
        public void A_fully_blank_row_is_skipped_without_a_finding_and_later_rows_keep_their_sheet_row()
        {
            TableSnapshot table = TableReading.Read(Piles.Schema(), TableAt(4, Piles.Headers,
                Row("P1", 1.0), Row(null, null, null, null, null), Row(" ", "", null, null, "\t"), Row("P2", 2.0)),
                TextHasher.Instance);

            Assert.Empty(table.Problems);
            Assert.Equal(new[] { 5, 8 }, table.Rows.Select(r => r.SheetRow));
        }

        [Fact]
        public void A_row_with_something_only_in_a_users_column_is_kept_and_has_no_key()
        {
            TableSnapshot table = Piles.Read(Piles.Schema(), new object[] { "Mark", "Length", "Notes", "Count", "Active", "Support" }, Row(null, null, "to check"));

            RowSnapshot row = Assert.Single(table.Rows);
            Assert.Equal("", row.Key);
            Assert.Equal(new[] { TableProblemKind.MissingKey, TableProblemKind.MissingValue }, table.Problems.Select(p => p.Kind));
            Assert.Equal("Mark", table.Problems[0].Header);
            Assert.Equal("", table.Problems[0].Key);
        }

        [Fact]
        public void A_key_is_its_text_trimmed_or_its_number_in_G17()
        {
            TableSnapshot table = Under.Culture("de-DE", () => TableReading.Read(Piles.Schema(null, "Length"), Table(Piles.Headers,
                Row("a", 8.0), Row("b", 0.1), Row("c", -2.5)), TextHasher.Instance));

            Assert.Equal(new[] { "8", "0.10000000000000001", "-2.5" }, table.Rows.Select(r => r.Key));
            Assert.Equal("P1", Piles.Read(Row("  P1 ", 1.0)).Rows[0].Key);
        }

        [Fact]
        public void A_key_of_several_columns_joins_its_parts_and_shows_them_apart()
        {
            TableSnapshot table = TableReading.Read(Piles.Schema(null, "Mark", "Count"), Table(Piles.Headers,
                Row("P1", 1.0, 2.0), Row("P\\1", 1.0, 3.0), Row("P\u001F1", 1.0, 3.0)), TextHasher.Instance);

            Assert.Equal(new[] { "P1\u001F2", "P\\\\1\u001F3", "P\\x1F1\u001F3" }, table.Rows.Select(r => r.Key));
            Assert.Equal("P1 / 2", TableReading.DisplayKey(table.Rows[0].Key));
            Assert.Empty(table.Problems);
        }

        [Fact]
        public void A_key_with_a_blank_part_or_an_error_is_no_key()
        {
            TableSnapshot table = TableReading.Read(Piles.Schema(null, "Mark", "Count"), Table(Piles.Headers,
                Row("P1", 1.0, null), Row("P1", 1.0, Error(2042))), TextHasher.Instance);

            Assert.All(table.Rows, row => Assert.Equal("", row.Key));
            Assert.Equal(new[] { TableProblemKind.MissingKey, TableProblemKind.ErrorValue }, table.Problems.Select(p => p.Kind));
        }

        [Fact]
        public void Rows_that_share_a_key_ignoring_case_are_each_a_finding_and_kept_by_sheet_row()
        {
            TableSnapshot table = Piles.Read(Row("P1", 1.0), Row("P2", 1.0), Row("p1", 2.0), Row("P1 ", 3.0));

            Assert.Equal(4, table.Rows.Count);
            List<TableProblem> repeated = table.Problems.Where(p => p.Kind == TableProblemKind.DuplicateKey).ToList();
            Assert.Equal(new[] { 2, 4, 5 }, repeated.Select(p => p.SheetRow));
            Assert.Equal(new[] { "P1", "p1", "P1" }, repeated.Select(p => p.Key));
            Assert.Equal("The key 'P1' is also on rows 4, 5.", repeated[0].Message);
            Assert.Equal(TableRuleIds.DuplicateKey, repeated[0].RuleId);
        }

        [Fact]
        public void A_typed_8_and_the_text_8_are_the_same_key()
        {
            TableSnapshot table = TableReading.Read(Piles.Schema(null, "Mark"), Table(Piles.Headers, Row(8.0, 1.0), Row("8", 2.0)),
                                                    TextHasher.Instance);
            Assert.Equal(2, table.Problems.Count(p => p.Kind == TableProblemKind.DuplicateKey));
        }

        [Theory]
        [InlineData("0.1", "0.2", 0.1, "0.1")]
        [InlineData("8.0", "9.0", 8.0, "8.0")]
        [InlineData("1E3", "2E3", 1000.0, "1e3")]
        public void A_choice_key_is_the_choice_it_stands_for(string choice, string other, double typed, string text)
        {
            // A number matches a choice by value (P1a), so a key in a choice column is the choice: a typed 0.1, whose G17
            // text is "0.10000000000000001", and the text "0.1" are one key (#314, design 3.6.3 and 4.2.3).
            var schema = new TableSchema("grades", "RebarX_Grades", new[] { "Grade" }, new[]
            {
                new ColumnSpec("Grade", ColumnType.Choice, required: true, choices: new[] { choice, other }),
                new ColumnSpec("Length", ColumnType.Number, required: true),
            }, new TableSheetLayout("Grades"));
            TableSnapshot table = TableReading.Read(schema, Table(new object[] { "Grade", "Length" }, Row(typed, 1.0), Row(text, 2.0)),
                                                    TextHasher.Instance);

            Assert.Equal(new[] { choice, choice }, table.Rows.Select(row => row.Key));
            Assert.Equal(2, table.Problems.Count(p => p.Kind == TableProblemKind.DuplicateKey));
            Assert.Equal("The key '" + choice + "' is also on row 3.", table.Problems[0].Message);
        }

        [Fact]
        public void A_choice_key_is_written_in_the_choices_own_spelling()
        {
            TableSnapshot table = Piles.Read(Piles.Schema(null, "Support"), Piles.Headers,
                                             Row("P1", 1.0, null, null, " pier "), Row("P2", 2.0, null, null, "ABUTMENT"));
            Assert.Equal(new[] { "Pier", "Abutment" }, table.Rows.Select(row => row.Key));
        }

        [Fact]
        public void A_key_repeated_on_many_rows_names_five_and_counts_the_rest()
        {
            object[][] rows = Enumerable.Range(0, 8).Select(i => Row("P1", 1.0)).ToArray();
            Assert.Equal("The key 'P1' is also on rows 3, 4, 5, 6, 7 and 2 more.", Piles.Read(rows).Problems[0].Message);
        }

        [Fact]
        public void A_table_without_key_columns_holds_exactly_one_row()
        {
            var schema = new TableSchema("settings", "RebarX_Settings", new string[0],
                new[] { new ColumnSpec("Cover", ColumnType.Number, true) }, new TableSheetLayout("Settings"));
            RawTable Settings(params object[][] rows) => Table(new object[] { "Cover" }, rows);

            Assert.Empty(TableReading.Read(schema, Settings(Row(75.0)), TextHasher.Instance).Problems);
            Assert.Equal("The table holds no row; it must hold exactly one.",
                         Assert.Single(TableReading.Read(schema, Settings(Row((object)null)), TextHasher.Instance).Problems).Message);
            Assert.Equal("The table holds 2 rows; it must hold exactly one.",
                         Assert.Single(TableReading.Read(schema, Settings(Row(75.0), Row(50.0)), TextHasher.Instance).Problems).Message);
        }

        [Fact]
        public void The_tables_problems_come_first_then_each_rows_in_sheet_order()
        {
            TableSnapshot table = Piles.Read(Piles.Schema(), new object[] { "Mark", "Length", "Count", "Count" },
                Row("P1", "x", 1.5, null), Row(null, 2.0, null, null), Row("P1", Error(2007), null, null));

            Assert.Equal(new[] { TableProblemKind.DuplicateHeader, TableProblemKind.MissingOptionalHeader,
                                 TableProblemKind.MissingOptionalHeader, TableProblemKind.DuplicateKey,
                                 TableProblemKind.WrongType, TableProblemKind.WrongType, TableProblemKind.MissingKey,
                                 TableProblemKind.DuplicateKey, TableProblemKind.ErrorValue },
                         table.Problems.Select(p => p.Kind));
            Assert.Equal(new[] { 1, 0, 0, 2, 2, 2, 3, 4, 4 }, table.Problems.Select(p => p.SheetRow));
        }

        [Fact]
        public void An_empty_table_has_no_rows_and_no_formulas()
        {
            TableSnapshot table = TableReading.Read(Piles.Schema(), new RawTable("Piles", 1, 5, Block(Piles.Headers), 0, null, null),
                                                    TextHasher.Instance);
            Assert.Empty(table.Rows);
            Assert.Empty(table.Problems);
            Assert.False(table.HasFormulas);
        }

        [Fact]
        public void A_body_with_some_formulas_has_formulas()
        {
            var raw = new RawTable("Piles", 1, 2, Block(new object[] { "Mark", "Length" }), 1, Block(Row("P1", 1.0)), DBNull.Value);
            Assert.True(TableReading.Read(Piles.Schema(), raw, TextHasher.Instance).HasFormulas);
        }

        [Fact]
        public void A_table_of_one_cell_reads_from_scalars()
        {
            var schema = new TableSchema("marks", "Marks", new[] { "Mark" }, new[] { new ColumnSpec("Mark", ColumnType.Text, true) },
                                         new TableSheetLayout("Marks"));
            TableSnapshot table = TableReading.Read(schema, new RawTable("Marks", 3, 1, "Mark", 1, "P1", false), TextHasher.Instance);
            Assert.Equal("P1", Assert.Single(table.Rows).Key);
            Assert.Equal(4, table.Rows[0].SheetRow);
        }

        [Fact]
        public void A_value_Excel_never_gives_is_a_finding_and_the_row_is_kept()
        {
            TableSnapshot table = Piles.Read(Row(null, 1.5m));
            TableProblem odd = Only(table, TableProblemKind.UnsupportedValue);
            Assert.Equal("Length", odd.Header);
            Assert.Contains("Decimal", odd.Message);
            Assert.Equal(CellKind.Empty, Assert.Single(table.Rows)["Length"].Kind);
        }

        // CheckCell and KeyOf (#513): the edit model checks a typed value and builds a key with the read path's own rules.

        private static TableSchema LengthChecked() =>
            Piles.Schema(value => value.Number > 0 ? null : new ValueProblem("RX-L01", "A pile has a length."));

        public static IEnumerable<object[]> EveryProblemKind()
        {
            yield return new object[] { "Length", Error(2007), TableProblemKind.ErrorValue };
            yield return new object[] { "Length", null, TableProblemKind.MissingValue };
            yield return new object[] { "Length", "x", TableProblemKind.WrongType };
            yield return new object[] { "Count", 1.5, TableProblemKind.WrongType };
            yield return new object[] { "Active", "yes", TableProblemKind.WrongType };
            yield return new object[] { "Support", "Wall", TableProblemKind.NotAChoice };
            yield return new object[] { "Length", -2.0, TableProblemKind.RuleFailed };
        }

        [Theory]
        [MemberData(nameof(EveryProblemKind))]
        public void CheckCell_matches_read_for_every_kind(string header, object element, TableProblemKind kind)
        {
            object[] row = { "P1", 10.0, null, null, null };
            row[Array.IndexOf(Piles.Headers, header)] = element;
            TableSnapshot table = Piles.Read(LengthChecked(), Piles.Headers, row);
            TableProblem read = Only(table, kind);
            CellValue cell;
            Assert.True(ExcelValues.TryRead(element, out cell));

            TableProblem typed = TableReading.CheckCell(LengthChecked(), header, cell, read.Key, read.SheetRow);

            Assert.Equal(read.Kind, typed.Kind);
            Assert.Equal(read.RuleId, typed.RuleId);
            Assert.Equal(read.Message, typed.Message);
            Assert.Equal(read.Header, typed.Header);
            Assert.Equal("P1", typed.Key);
            Assert.Equal(2, typed.SheetRow);
        }

        [Fact]
        public void CheckCell_key_column_blank_is_missing_key_and_matches_read()
        {
            TableSnapshot table = Piles.Read(Piles.Schema(), Piles.Headers, Row(null, 1.0));
            TableProblem read = Only(table, TableProblemKind.MissingKey);

            TableProblem typed = TableReading.CheckCell(Piles.Schema(), "Mark", CellValue.Empty, read.Key, read.SheetRow);

            Assert.Equal(TableProblemKind.MissingKey, typed.Kind);
            Assert.Equal(read.RuleId, typed.RuleId);
            Assert.Equal(read.Message, typed.Message);
        }

        [Fact]
        public void CheckCell_an_optional_key_column_blank_is_missing_key()
        {
            TableProblem typed = TableReading.CheckCell(Piles.Schema(null, "Count"), "Count", CellValue.Empty, null, 5);

            Assert.Equal(TableProblemKind.MissingKey, typed.Kind);
            Assert.Null(typed.Key);
            Assert.Equal(5, typed.SheetRow);
        }

        [Fact]
        public void CheckCell_a_fine_value_and_an_optional_blank_are_null()
        {
            Assert.Null(TableReading.CheckCell(LengthChecked(), "Length", CellValue.FromNumber(12.5), "P1", 2));
            Assert.Null(TableReading.CheckCell(LengthChecked(), "Count", CellValue.Empty, "P1", 2));
        }

        [Fact]
        public void CheckCell_a_header_the_schema_does_not_know_is_null()
        {
            Assert.Null(TableReading.CheckCell(Piles.Schema(), "Notes", CellValue.FromError(2007), "P1", 2));
        }

        [Fact]
        public void CheckCell_matches_the_header_trimmed_and_ignoring_case()
        {
            TableProblem typed = TableReading.CheckCell(Piles.Schema(), "  lENGTH ", CellValue.FromText("x"), "P1", 2);

            Assert.Equal(TableProblemKind.WrongType, typed.Kind);
            Assert.Equal("Length", typed.Header);
        }

        [Fact]
        public void CheckCell_refuses_null_arguments()
        {
            Assert.Throws<ArgumentNullException>(() => TableReading.CheckCell(null, "Length", CellValue.Empty, null, 2));
            Assert.Throws<ArgumentNullException>(() => TableReading.CheckCell(Piles.Schema(), null, CellValue.Empty, null, 2));
        }

        private static Dictionary<string, CellValue> Values(params (string Header, CellValue Value)[] cells) =>
            cells.ToDictionary(cell => cell.Header, cell => cell.Value);

        [Fact]
        public void KeyOf_matches_read_for_one_key_column()
        {
            TableSnapshot table = Piles.Read(Row("  P1 ", 1.0));

            Assert.Equal(table.Rows[0].Key, TableReading.KeyOf(Piles.Schema(), Values(("Mark", CellValue.FromText("  P1 ")))));
        }

        [Fact]
        public void KeyOf_matches_read_for_two_key_columns_with_escapes()
        {
            TableSchema schema = Piles.Schema(null, "Mark", "Count");
            string mark = "A\\B\u001FC";
            TableSnapshot table = Piles.Read(schema, Piles.Headers, Row(mark, 1.0, 3.0));

            string key = TableReading.KeyOf(schema, Values(("Mark", CellValue.FromText(mark)), ("Count", CellValue.FromNumber(3.0))));

            Assert.Equal(table.Rows[0].Key, key);
            Assert.Equal("A\\\\B\\x1FC\u001F3", key);
        }

        [Fact]
        public void KeyOf_matches_read_for_a_choice_typed_as_a_number()
        {
            var schema = new TableSchema("grades", "Grades", new[] { "Grade" }, new[]
            {
                new ColumnSpec("Grade", ColumnType.Choice, required: true, choices: new[] { "0.1", "0.2" }),
            }, new TableSheetLayout("Grades"));
            TableSnapshot table = TableReading.Read(schema, Table(new object[] { "Grade" }, Row(0.1)), TextHasher.Instance);

            string key = TableReading.KeyOf(schema, Values(("Grade", CellValue.FromNumber(0.1))));

            Assert.Equal(table.Rows[0].Key, key);
            Assert.Equal("0.1", key);
        }

        [Fact]
        public void KeyOf_a_blank_or_error_part_is_empty()
        {
            TableSchema schema = Piles.Schema(null, "Mark", "Count");
            Assert.Equal("", TableReading.KeyOf(schema, Values(("Mark", CellValue.FromText(" ")), ("Count", CellValue.FromNumber(1)))));
            Assert.Equal("", TableReading.KeyOf(schema, Values(("Mark", CellValue.FromText("P1")), ("Count", CellValue.FromError(2042)))));
        }

        [Fact]
        public void KeyOf_a_key_header_with_no_value_is_empty()
        {
            Assert.Equal("", TableReading.KeyOf(Piles.Schema(), Values(("Length", CellValue.FromNumber(1)))));
        }

        [Fact]
        public void KeyOf_a_table_without_key_headers_is_empty()
        {
            var schema = new TableSchema("settings", "Settings", new string[0],
                new[] { new ColumnSpec("Cover", ColumnType.Number, true) }, new TableSheetLayout("Settings"));

            Assert.Equal("", TableReading.KeyOf(schema, Values(("Cover", CellValue.FromNumber(0.075)))));
        }

        [Fact]
        public void KeyOf_finds_values_by_header_trimmed_and_ignoring_case()
        {
            Assert.Equal("P1", TableReading.KeyOf(Piles.Schema(), Values((" mark ", CellValue.FromText("P1")))));
        }

        [Fact]
        public void KeyOf_refuses_null_arguments()
        {
            Assert.Throws<ArgumentNullException>(() => TableReading.KeyOf(null, Values()));
            Assert.Throws<ArgumentNullException>(() => TableReading.KeyOf(Piles.Schema(), null));
        }
    }
}
