using System;
using System.Collections.Generic;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using Xunit;

namespace Window.Pages.Tests
{
    public class TableMarksTests
    {
        private static readonly TableEditorWords Words = new TableEditorWords();
        private static readonly string[] Headers = { "Pile", "Type", "Length" };
        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Type", ColumnType.Text, false),
            new ColumnSpec("Length", ColumnType.Number, false)
        }, new TableSheetLayout("Piles"));

        private static TableEditorRow Row(string key, int sheet) =>
            new TableEditorRow(key, sheet, new Dictionary<string, CellValue>(StringComparer.OrdinalIgnoreCase));

        private readonly TableEditorRow a = Row("A-01", 5), b = Row("A-02", 6);
        private static readonly EntityRef Length = TableEntities.Cell("piles", "A-01", "Length");
        private static readonly EntityRef Whole = TableEntities.Row("piles", "A-01");

        private static Finding Find(Severity severity, string title, params EntityRef[] subjects) =>
            new Finding("test", severity, title, null, null, subjects, null, null);

        private TableMarks Findings(params Finding[] findings) =>
            TableMarks.Findings(Piles, new[] { a, b }, Headers, findings, Words);

        private TableMarks Problems(params TableProblem[] problems) =>
            TableMarks.Problems(new[] { a, b }, Headers, problems, Words);

        private static TableProblem Problem(string text, string header = "Length", int sheet = 5) =>
            new TableProblem(TableProblemKind.RuleFailed, "test", text, header, sheet == 0 ? null : "A-01", sheet);

        [Fact]
        public void Findings_keep_their_order_under_the_graver_prefix()
        {
            var marks = Findings(Find(Severity.Warning, "Short.", Length), Find(Severity.Error, "No toe.", Length));
            var mark = marks.Cells[(a, "Length")];
            Assert.Equal(Severity.Error, mark.Severity);
            Assert.Equal("Error: Short.\nNo toe.", mark.Text);
        }

        [Fact]
        public void The_same_words_from_read_and_finding_appear_once()
        {
            const string text = "'Length' needs a number, not the text 'x'.";
            var read = Problems(Problem(text)).Cells[(a, "Length")];
            var finding = Findings(Find(Severity.Error, text, Length)).Cells[(a, "Length")];
            Assert.Equal("Error: " + text, TableMarks.Cell(Words, read, finding).Text);
        }

        [Fact]
        public void A_finding_displaces_the_list_warning()
        {
            var finding = Findings(Find(Severity.Error, "Unknown type.", TableEntities.Cell("piles", "A-01", "Type")));
            var cell = TableMarks.Cell(Words, null, finding.Cells[(a, "Type")], offList: "P9 is not a type.");
            Assert.Equal("Error: Unknown type.", cell.Text);
        }

        [Fact]
        public void An_off_list_value_alone_warns()
        {
            Assert.Equal("Warning: P9 is not a type.", TableMarks.Cell(Words, null, null, offList: "P9 is not a type.").Text);
        }

        [Fact]
        public void Excel_refuses_the_cell_or_row_alone()
        {
            var finding = Findings(Find(Severity.Warning, "Short.", Length)).Cells[(a, "Length")];
            var refusal = new TableMark(Severity.Error, "Changed in Excel.", Words);
            Assert.Equal("Error: Changed in Excel.", TableMarks.Cell(Words, null, finding, refusal).Text);
            Assert.Same(refusal, TableMarks.Row(Words, finding, finding, refusal));
        }

        [Fact]
        public void Every_pair_of_marks_on_one_cell_keeps_its_order()
        {
            TableMark read = new TableMark(Severity.Error, "Read.", Words), finding = new TableMark(Severity.Warning, "Found.", Words),
                refusal = new TableMark(Severity.Error, "Refused.", Words);
            Assert.Equal("Error: Read.\nFound.", TableMarks.Cell(Words, read, finding, offList: "Off.").Text);
            Assert.Same(read, TableMarks.Cell(Words, read, null, offList: "Off."));
            Assert.Same(refusal, TableMarks.Cell(Words, read, null, refusal));
            Assert.Same(refusal, TableMarks.Cell(Words, null, null, refusal, "Off."));

            // On the first cell, the row's words stand first, also where the cell's own are graver.
            TableMark glyph = TableMarks.Glyph(Words, read, finding, true, true);
            Assert.Equal("Row warning: Found.\nError: Read.", glyph.Text);
            Assert.Equal(Severity.Error, glyph.Severity);
        }

        [Fact]
        public void The_first_cell_of_a_keyed_table_says_the_row_first_unless_typing_failed()
        {
            var marks = Findings(Find(Severity.Error, "No toe.", Whole),
                Find(Severity.Warning, "Check.", TableEntities.Cell("piles", "A-01", "Pile")));
            var cell = marks.Cells[(a, "Pile")];
            var row = marks.Rows[a];
            var glyph = TableMarks.Glyph(Words, cell, row, true, true);
            Assert.Equal("Row error: No toe.\nWarning: Check.", glyph.Text);
            Assert.Equal(Severity.Error, glyph.Severity);
            Assert.Same(cell, TableMarks.Glyph(Words, cell, row, false, true));
            Assert.Same(cell, TableMarks.Glyph(Words, cell, row, true, false));
            Assert.Equal("Error: Invalid.", TableMarks.Glyph(Words, cell, row, true, true, "Error: Invalid.").Text);
            Assert.Equal(Severity.Error, TableMarks.RowSeverity(cell, new[] { null, row }));
            Assert.Null(TableMarks.RowSeverity(null, new TableMark[0]));
        }

        [Fact]
        public void A_cell_displaces_its_row_only_if_seen()
        {
            var both = Find(Severity.Error, "Short.", Whole, Length);
            Assert.Empty(Findings(both).Rows);
            Assert.Single(Findings(both).Cells);
            var hidden = TableMarks.Findings(Piles, new[] { a }, new[] { "Pile" }, new[] { both }, Words);
            Assert.Empty(hidden.Cells);
            Assert.Equal("Short.", hidden.Rows[a].Message);
        }

        [Fact]
        public void A_hidden_worked_out_column_keeps_its_cell_without_displacing_the_row()
        {
            var both = Find(Severity.Error, "Check.", Whole, TableEntities.Cell("piles", "A-01", "Volume"));
            var marks = TableMarks.Findings(Piles, new[] { a }, new[] { "Pile", "Volume" },
                new[] { both }, Words, header => header != "Volume");
            Assert.Equal("Check.", marks.Cells[(a, "Volume")].Message);
            Assert.Equal("Check.", marks.Rows[a].Message);
        }

        [Fact]
        public void A_key_finds_every_copy_regardless_of_case()
        {
            var copy = Row("A-01", 7);
            var found = Find(Severity.Error, "Duplicate.", TableEntities.Row("piles", "a-01"));
            var marks = TableMarks.Findings(Piles, new[] { a, b, copy }, Headers, new[] { found }, Words);
            Assert.Equal(2, marks.Rows.Count);
            Assert.Same(marks.Rows[a], marks.Rows[copy]);
        }

        [Fact]
        public void A_blank_key_skips_the_added_row()
        {
            var blank = Row("", 8);
            var found = Find(Severity.Error, "Missing.", TableEntities.Row("piles", ""));
            var marks = TableMarks.Findings(Piles, new[] { blank, Row("", 0) }, Headers, new[] { found }, Words);
            Assert.Same(blank, Assert.Single(marks.Rows).Key);
        }

        [Fact]
        public void Other_tables_whole_tables_absent_rows_and_information_mark_nothing()
        {
            var marks = Findings(Find(Severity.Error, "Elsewhere.", TableEntities.Column("types", "Type"),
                TableEntities.Table("piles"), TableEntities.Row("piles", "A-03")), Find(Severity.Info, "Info.", Length));
            Assert.Empty(marks.Rows);
            Assert.Empty(marks.Cells);
            Assert.Empty(marks.Headers);
        }

        [Fact]
        public void Each_place_keeps_its_first_problem_and_headers_join_findings()
        {
            var marks = Problems(Problem("First."), Problem("Second."), Problem("Row.", null), Problem("Later.", null),
                Problem("Header.", "Type", 0), Problem("Later.", "Type", 0));
            Assert.Equal("First.", marks.Cells[(a, "Length")].Message);
            Assert.Equal("Row.", marks.Rows[a].Message);
            var found = Findings(Find(Severity.Warning, "Check.", TableEntities.Column("piles", "Type")));
            Assert.Equal("Error: Header.\nCheck.", TableMark.Joined(Words, marks.Headers["Type"], found.Headers["Type"]).Text);
        }

        [Fact]
        public void A_hidden_sheet_row_keeps_its_key_above_the_table()
        {
            var marks = TableMarks.Problems(new[] { b }, Headers, new[] { Problem("Short.") }, Words);
            Assert.Equal("A-01", Assert.Single(marks.Above).Key);
            Assert.Empty(marks.Cells);
            Assert.Empty(marks.Headers);
            Assert.Empty(marks.Rows);
        }
    }
}
