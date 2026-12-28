using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.projects;
using mbi.project.file;
using Xunit;

namespace Project.File.Tests
{
    /// <summary>One small file for each odd form a workbook comes in (#1956, section 4.2 of its design), as Excel or another program writes it.</summary>
    public class FormsTests
    {
        private const string TwoPiles = "Text P1|Number 10.25|\n||\nText P2|Number 12|";

        private static string OneCell(string cell) => Book.Text(new Book().Length(cell).Read());

        [Fact]
        public void A_blank_row_between_two_keeps_its_place_and_those_after_the_last_are_no_data()
        {
            ProjectFileRead read = new Book().Read();

            Assert.Equal((FileOutcome.Read, null, null, null, false), (read.Outcome, read.Reason, read.ReadOnlyReason, read.OpenQuestions, read.Date1904));
            Assert.Equal(TwoPiles, Book.Text(read));
            Assert.Equal(("piles", "Mbi_Piles", 4), (read.Tables[0].TableId, read.Tables[0].ExcelName, read.Tables[0].HeaderRow));
            Assert.Equal(new[] { "Mark", "Length", "Note" }, read.Tables[0].Headers);
        }

        [Fact]
        public void A_strict_file_reads_as_a_transitional_one()
        {
            var book = new Book().Property("DuctX.FileFormat", "<vt:i4>2</vt:i4>");
            foreach (string part in book.Parts.Keys.ToList())
            {
                book.With(part, book.Parts[part].Replace("custom-properties", "customProperties").Replace("http://schemas.openxmlformats.org/officeDocument/2006/", "http://purl.oclc.org/ooxml/officeDocument/")
                                                .Replace("http://schemas.openxmlformats.org/spreadsheetml/2006/main", "http://purl.oclc.org/ooxml/spreadsheetml/main"));
            }

            Assert.Equal(TwoPiles, Book.Text(book.Read()));
            Assert.NotNull(book.Read().ReadOnlyReason);
        }

        // The texts are what Excel 16 wrote for these numbers in a Strict file, most of them typed as a user types them: 12:35, 8:20,
        // 2026-12-26 14:17, =NOW(), 30:00 under [h]:mm, and 10.2 under a date's format.
        [Theory]
        [InlineData("12:35:00.00000000000213225", "Number 0.52430555555555558")]
        [InlineData("08:19:59.99999999999893725", "Number 0.34722222222222221")]
        [InlineData("2026-12-26T14:16:59.99999976251274675", "Number 46382.595138888886")]
        [InlineData("2026-12-26T16:10:22.42999977897852525", "Number 46382.67387071759")]
        [InlineData("1900-01-09T04:47:59.99999999993860875", "Number 10.199999999999999")]
        [InlineData("PT30H0M0.000S", "Number 1.25")]
        [InlineData("-P1DT12H", "Number -1.5")]
        [InlineData("2023-03-15T12:00:00.000", "Number 45000.5")]
        [InlineData("2023-03-15T12:00:00Z", "Number 45000.5")]
        [InlineData("1900-02-27", "Number 59")]
        [InlineData("12:00:00", "Number 0.5")]
        public void A_date_written_as_a_date_is_its_number(string date, string expected)
            => Assert.Equal("Text P1|" + expected + "|", OneCell("<c r=\"B5\" t=\"d\"><v>" + date + "</v></c>"));

        [Theory]
        [InlineData("1")]
        [InlineData("true")]
        public void A_file_that_counts_from_1904_says_so_and_its_dates_are_its_own_numbers(string yes)
        {
            ProjectFileRead read = new Book().Change(Book.Workbook, "<workbookPr ", "<workbookPr date1904=\"" + yes + "\" ").Length("<c r=\"B5\" t=\"d\"><v>1904-01-02</v></c><c r=\"C5\" t=\"d\"><v>PT35093H15M0.000S</v></c>").Read();

            Assert.True(read.Date1904);
            // The second is 5:15 under [h]:mm, as Excel writes it there.
            Assert.Equal("Text P1|Number 1|Number 0.21875", Book.Text(read));
        }

        [Theory]
        [InlineData("<c r=\"B5\" t=\"inlineStr\"><is><t>typed here</t></is></c>", "Text typed here")]
        [InlineData("<c r=\"B5\" t=\"inlineStr\"><is><r><t>bold</t></r><r><rPr/><t xml:space=\"preserve\"> and plain</t></r><rPh sb=\"0\" eb=\"1\"><t>aid</t></rPh></is></c>", "Text bold and plain")]
        [InlineData("<c r=\"B5\" t=\"str\"><f>\"a\"</f><v>a_x000D_b _x005F_x0041_</v></c>", "Text a\rb _x0041_")]
        [InlineData("<c r=\"B5\" t=\"str\"><f>\"\"</f><v></v></c>", "Text ")]
        [InlineData("<c r=\"B5\" t=\"b\"><v>1</v></c>", "Boolean TRUE")]
        [InlineData("<c r=\"B5\" t=\"b\"><v>false</v></c>", "Boolean FALSE")]
        [InlineData("<c r=\"B5\" t=\"b\"><v>0</v></c>", "Boolean FALSE")]
        [InlineData("<c r=\"B5\" t=\"inlineStr\"><is><t>a_x000D_b</t></is></c>", "Text a\rb")]
        [InlineData("<c r=\"B5\" t=\"e\"><f>1/0</f><v>#DIV/0!</v></c>", "Error #DIV/0!")]
        [InlineData("<c r=\"B5\" t=\"e\"><v>#GETTING_DATA</v></c>", "Error #GETTING_DATA")]
        [InlineData("<c r=\"B5\"><f>A1*2</f><v>1.5E-3</v></c>", "Number 0.0015")]
        [InlineData("<c><v>7</v></c>", "Number 7")]
        [InlineData("<c r=\"B5\" s=\"4\"/>", "")]
        [InlineData("<c r=\"B5\"><v></v></c>", "")]
        [InlineData("<c r=\"D5\"><v>7</v></c>", "")]
        public void A_cell_is_read_in_each_of_its_forms(string cell, string expected)
        {
            ProjectFileRead read = new Book().Length(cell).Read();

            Assert.Equal("Text P1|" + expected + "|", Book.Text(read));
            Assert.Empty(read.Unread);
            Assert.Equal(cell.Contains("<f>") ? new[] { (read.Tables[0].TableId, 5, 1) } : new (string, int, int)[0], read.Formulas.Select(f => (f.TableId, f.SheetRow, f.Column)));
        }

        [Fact]
        public void Rows_and_cells_that_do_not_say_where_they_are_follow_one_another()
            => Assert.Equal("Text P1|Number 1|\nText P2|Number 2|", Book.Text(new Book().Rows("<row r=\"4\"/><row><c t=\"s\"><v>4</v></c><c><v>1</v></c></row><row><c t=\"s\"><v>5</v></c><c><v>2</v></c></row>").Read()));

        // openpyxl writes a formula so: it never calculates one.
        [Theory]
        [InlineData("<c r=\"B5\"><f>A1*2</f><v></v></c>", UnreadReason.NoSavedValue)]
        [InlineData("<c r=\"B5\"><f>A1*2</f></c>", UnreadReason.NoSavedValue)]
        [InlineData("<c r=\"B5\"><v>ten</v></c>", UnreadReason.NotAValue)]
        [InlineData("<c r=\"B5\"><v>1E999</v></c>", UnreadReason.NotAValue)]
        [InlineData("<c r=\"B5\" t=\"s\"><v>99</v></c>", UnreadReason.NotAValue)]
        [InlineData("<c r=\"B5\" t=\"b\"><v>maybe</v></c>", UnreadReason.NotAValue)]
        [InlineData("<c r=\"B5\" t=\"e\"><v>#OUCH!</v></c>", UnreadReason.NotAValue)]
        [InlineData("<c r=\"B5\" t=\"d\"><v>soon</v></c>", UnreadReason.NotAValue)]
        [InlineData("<c r=\"B5\" t=\"d\"><v>2026-02-30</v></c>", UnreadReason.NotAValue)]
        [InlineData("<c r=\"B5\" t=\"d\"><v>P</v></c>", UnreadReason.NotAValue)]
        [InlineData("<c r=\"B5\" t=\"d\"><v>T</v></c>", UnreadReason.NotAValue)]
        [InlineData("<c r=\"B5\" t=\"new\"><v>1</v></c>", UnreadReason.NotAValue)]
        public void A_value_that_cannot_be_read_is_named_and_never_a_blank(string cell, UnreadReason reason)
        {
            ProjectFileRead read = new Book().Length(cell).Read();

            Assert.Equal("Text P1|Error #N/A|", Book.Text(read));
            UnreadCell unread = Assert.Single(read.Unread);
            Assert.Equal(("piles", "Length", 5, reason), (unread.TableId, unread.Header, unread.SheetRow, unread.Reason));
        }

        [Fact]
        public void A_header_is_read_with_its_line_break_and_a_column_nobody_knows_is_kept()
        {
            ProjectFileRead read = new Book().Change(Book.Table, "name=\"Note\"", "name=\"Two_x000a_lines _x005f_x0041_\"").Length("<c r=\"C5\"><v>3</v></c>").Read();

            Assert.Equal(new[] { "Mark", "Length", "Two\nlines _x0041_" }, read.Tables[0].Headers);
            Assert.Equal("Text P1||Number 3", Book.Text(read));
        }

        [Fact]
        public void A_table_whose_header_row_the_user_hid_is_read_whole()
        {
            ProjectFileRead read = new Book().Change(Book.Table, "ref=\"A4:C9\" totalsRowShown", "ref=\"A5:C9\" headerRowCount=\"0\" totalsRowShown").Read();

            Assert.Equal(TwoPiles, Book.Text(read));
            Assert.Equal(4, read.Tables[0].HeaderRow);
        }

        [Fact]
        public void A_totals_row_is_no_data()
            => Assert.Equal("Text P1|Number 10.25|", Book.Text(new Book().Change(Book.Table, "ref=\"A4:C9\" totalsRowShown=\"0\"", "ref=\"A4:C7\" totalsRowCount=\"1\"").Read()));

        [Fact]
        public void A_table_with_only_the_row_Excel_leaves_in_an_empty_one_has_no_row()
        {
            ProjectFileRead read = new Book().Change(Book.Table, "ref=\"A4:C9\" totalsRowShown", "ref=\"A4:C5\" insertRow=\"1\" totalsRowShown").Rows("<row r=\"4\"/><row r=\"5\"><c r=\"A5\" s=\"1\"/></row>").Read();

            Assert.Empty(read.Tables[0].Rows);
            Assert.Equal(new[] { "settings" }, read.Missing);
        }

        [Fact]
        public void Links_from_the_root_and_names_other_programs_write_are_followed()
        {
            var book = new Book().With(Book.WorkbookLinks, Book.Relationships(("rId1", "worksheet", "/xl/worksheets/sheet1.xml"), ("rId4", "sharedStrings", "./sharedStrings.xml")))
                                 .With(Book.SheetLinks, Book.Relationships(("rId1", "table", "/xl/tables/Table%201.xml")));
            book.With("xl/tables/table 1.xml", book.Parts[Book.Table]).Without(Book.Table);

            using (Stream file = book.Save(name => name.ToUpperInvariant().Replace('/', '\\')))
                Assert.Equal(TwoPiles, Book.Text(ProjectFileReader.Read(file, Book.Format())));
        }

        // Made up, and saved by Excel 16 itself on 2026-12-26: a table in C6:K11 with its blank rows, and another beside it on the same sheet.
        [Theory]
        [InlineData("excel-16-transitional.xlsx")]
        [InlineData("excel-16-strict.xlsx")]
        public void A_workbook_Excel_saved_gives_the_values_typed_into_it(string name)
        {
            ProjectFileRead read;
            using (Stream file = typeof(FormsTests).Assembly.GetManifestResourceStream("Excel/" + name)) read = ProjectFileReader.Read(file, Book.Format());

            Assert.Equal((FileOutcome.Read, null, 0, 0), (read.Outcome, read.ReadOnlyReason, read.Missing.Count, read.Unread.Count));
            Assert.Equal(6, read.Tables[0].HeaderRow);
            Assert.Equal(new[] { "Mark", "Length", "Two\nlines", "Under_x0041_score", "When", "Time", "Sum", "Flag", "Bad" }, read.Tables[0].Headers);
            CellValue T(string text) => CellValue.FromText(text);
            CellValue N(double number) => CellValue.FromNumber(number);
            Assert.Equal(new[] { T("1-01"), N(10.25), T("a\r\nb"), T("x_x0041_y"), N(46382.595138888886), N(0.52430555555555558), N(20.5), CellValue.FromBoolean(true), CellValue.FromError(2042) }, read.Tables[0].Rows[0]);
            Assert.Equal(new CellValue[9], read.Tables[0].Rows[1]);
            Assert.Equal(new[] { T("  P 2  "), N(1025.2), default(CellValue), default(CellValue), N(59), N(1.25), T("t1025.2"), CellValue.FromBoolean(false), CellValue.FromError(2007) }, read.Tables[0].Rows[2]);
            Assert.Equal(3, read.Tables[0].Rows.Count);
            Assert.Equal(new[] { N(75), T("ACI") }, Assert.Single(read.Tables[1].Rows));
        }

        [Fact]
        public void A_link_to_another_file_is_no_part_of_this_one()
            => Assert.Equal(TwoPiles, Book.Text(new Book().Change(Book.SheetLinks, "</Relationships>", "<Relationship Id=\"rId9\" Type=\"http://x/hyperlink\" Target=\"../../../../pile%20layout.pdf\" TargetMode=\"External\"/></Relationships>").Read()));

        [Fact]
        public void Other_sheets_and_tables_are_left_alone_even_where_they_are_broken()
        {
            var book = new Book().Change(Book.Workbook, "<sheets>", "<sheets><sheet name=\"Chart\" sheetId=\"7\" r:id=\"rId7\"/><sheet name=\"Theirs\" sheetId=\"8\" r:id=\"rId8\"/>")
                                 .With(Book.WorkbookLinks, Book.Relationships(("rId1", "worksheet", "worksheets/sheet1.xml"), ("rId4", "sharedStrings", "sharedStrings.xml"),
                                                                              ("rId7", "chartsheet", "chartsheets/sheet1.xml"), ("rId8", "worksheet", "worksheets/sheet8.xml")))
                                 .With("xl/worksheets/sheet8.xml", "<worksheet><sheetData><row r=\"no")
                                 .With("xl/worksheets/_rels/sheet8.xml.rels", Book.Relationships(("rId1", "table", "../tables/table8.xml")))
                                 .With("xl/tables/table8.xml", "<table name=\"Loads\" displayName=\"Loads\" ref=\"nowhere\"/>");

            Assert.Equal(TwoPiles, Book.Text(book.Read()));
        }

        // ---- the marks

        [Theory]
        [InlineData(null, 1, false)]
        [InlineData("<vt:i4>1</vt:i4>", 1, false)]
        [InlineData("<vt:lpwstr>1</vt:lpwstr>", 2, false)]
        [InlineData("<vt:i4>2</vt:i4>", 1, true)]
        [InlineData("<vt:lpwstr>next</vt:lpwstr>", 1, true)]
        [InlineData("<vt:i4>0</vt:i4>", 1, true)]
        public void A_file_of_a_newer_version_or_an_unknown_one_opens_to_read_only(string mark, int version, bool readOnly)
        {
            var book = new Book().Property("RebarX.FileFormat", "<vt:i4>9</vt:i4>");
            if (mark != null) book.Property("DuctX.FileFormat", mark);

            ProjectFileRead read = book.Read(version);

            Assert.Equal(TwoPiles, Book.Text(read));
            Assert.Equal(readOnly, read.ReadOnlyReason != null);
            if (readOnly) Assert.Contains("DuctX", read.ReadOnlyReason);
            if (mark == "<vt:i4>2</vt:i4>") Assert.Equal("A newer version of DuctX saved this file, so it is read-only here. Update DuctX to change it.", read.ReadOnlyReason);
        }

        [Fact]
        public void The_open_questions_come_as_they_were_written()
        {
            string text = string.Concat(Enumerable.Repeat("P1 → عمود\n", 900));
            Assert.Equal(text, new Book().Property("DuctX.OpenQuestions", "<vt:lpwstr>" + text + "</vt:lpwstr>").Read().OpenQuestions);
        }

        [Fact]
        public void A_table_the_file_lacks_starts_as_the_product_says_and_is_named()
        {
            ProjectFileRead read = new Book().Read();

            Assert.Equal(new[] { "settings" }, read.Missing);
            TableContent settings = read.Tables[1];
            Assert.Equal(("settings", "Mbi_Settings", 4), (settings.TableId, settings.ExcelName, settings.HeaderRow));
            Assert.Equal(new[] { "Cover", "Code" }, settings.Headers);
            Assert.Equal(new[] { CellValue.FromNumber(75), CellValue.Empty }, Assert.Single(settings.Rows));
        }

        // ---- into the project

        private sealed class Hasher : IContentHasher
        {
            public string Sha256Hex(string text) => text;
        }

        [Fact]
        public void What_was_read_is_a_project_that_can_be_edited()
        {
            var tables = new ProjectTables(new Hasher());
            tables.Put(new Book().Length("<c r=\"B5\"><f>A1*2</f></c>").Read().Tables.ToArray());
            var service = new EditService(Book.Format().Tables, tables, new Hasher());
            service.Reload();

            TableSnapshot piles = service.Current.Tables["piles"];
            Assert.Equal("Length", Assert.Single(piles.Problems).Header);
            Assert.Equal(EditStatus.Written, service.Submit(new EditBatch("Length").Set("piles", new RowRef("P1", 5), "Length", CellValue.FromNumber(9))).Status);
            Assert.Empty(service.Current.Tables["piles"].Problems);
        }
    }
}
