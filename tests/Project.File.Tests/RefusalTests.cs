using System;
using System.IO;
using System.Linq;
using System.Text;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.project.file;
using Xunit;

namespace Project.File.Tests
{
    /// <summary>A file that is not read says why, in words for the user, and never throws.</summary>
    public class RefusalTests
    {
        private static void Refused(ProjectFileRead read, FileOutcome outcome, string word)
        {
            Assert.Equal(outcome, read.Outcome);
            Assert.Contains(word, read.Reason);
            Assert.EndsWith(".", read.Reason);
            Assert.Empty(read.Tables);
        }

        private static ProjectFileRead Read(byte[] file) => ProjectFileReader.Read(new MemoryStream(file), Book.Format());

        [Fact]
        public void What_is_no_workbook_is_said_to_be_none()
        {
            Refused(Read(new byte[0]), FileOutcome.NotAWorkbook, "not an .xlsx");
            Refused(Read(Encoding.UTF8.GetBytes("Mark,Length\r\nP1,10\r\n")), FileOutcome.NotAWorkbook, "not an .xlsx");
            Refused(Read(new Book().Save().ToArray().Take(700).ToArray()), FileOutcome.NotAWorkbook, "only a part");
            Refused(Read(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0 }), FileOutcome.NotAWorkbook, "password");
            Refused(new Book().Without(Book.Links).Read(), FileOutcome.NotAWorkbook, "not an .xlsx");
            Refused(new Book().Change(Book.Links, "xl/workbook.xml", "xl/workbook.bin").Read(), FileOutcome.NotAWorkbook, ".xlsb");
            Refused(new Book().With(Book.Workbook, "<document/>").Read(), FileOutcome.NotAWorkbook, "not an .xlsx");
        }

        [Fact]
        public void A_workbook_of_another_product_holds_no_project()
            => Refused(new Book().Change(Book.Table, "displayName=\"Mbi_Piles\"", "displayName=\"Loads\"").Read(), FileOutcome.NoTables, "DuctX");

        [Theory]
        [InlineData(Book.Sheet, "</row>", "</rows>", "sheet1.xml")]
        [InlineData(Book.Table, "</table>", "", "table1.xml")]
        [InlineData(Book.Table, "ref=\"A4:C9\" totals", "ref=\"A4:D9\" totals", "Mbi_Piles")]
        [InlineData(Book.Table, "ref=\"A4:C9\" totals", "ref=\"C9:A4\" totals", "Mbi_Piles")]
        [InlineData(Book.Table, "ref=\"A4:C9\" totals", "ref=\"A4:C9999999\" totals", "Mbi_Piles")]
        [InlineData(Book.Table, "ref=\"A4:C9\" totals", "totals", "Mbi_Piles")]
        [InlineData(Book.Table, "totalsRowShown=\"0\"", "headerRowCount=\"many\"", "Mbi_Piles")]
        [InlineData(Book.Table, " name=\"Note\"", "", "Mbi_Piles")]
        [InlineData(Book.Sheet, "r=\"B5\"", "r=\"5B\"", "5B")]
        [InlineData(Book.Sheet, "<row r=\"5\"", "<row r=\"five\"", "five")]
        [InlineData(Book.Sheet, "<row r=\"5\"", "<row r=\"1048577\"", "1048577")]
        [InlineData(Book.WorkbookLinks, "sharedStrings.xml", "strings.xml", "xl/strings.xml")]
        [InlineData(Book.WorkbookLinks, "worksheets/sheet1.xml", "../../../sheet1.xml", "outside")]
        [InlineData(Book.Workbook, "r:id=\"rId1\"", "r:id=\"rId9\"", "Piles")]
        public void A_damaged_file_says_what_is_broken(string part, string from, string to, string word)
            => Refused(new Book().Change(part, from, to).Read(), FileOutcome.Damaged, word);

        [Fact]
        public void Two_tables_of_one_name_are_not_chosen_between()
            => Refused(new Book().With(Book.SheetLinks, Book.Relationships(("rId1", "table", "../tables/table1.xml"), ("rId2", "table", "../tables/table1.xml"))).Read(), FileOutcome.Damaged, "Mbi_Piles");

        // A file can come from outside, so nothing in it may reach for another file or grow without end.
        [Fact]
        public void A_document_type_is_refused()
        {
            var book = new Book();
            book.With(Book.Strings, "<!DOCTYPE sst [<!ENTITY a \"aaaa\">]>" + book.Parts[Book.Strings].Replace("P1", "&a;"));
            Refused(book.Read(), FileOutcome.Damaged, "sharedStrings.xml");
        }

        [Fact]
        public void A_part_that_unpacks_past_its_limit_is_refused_whatever_size_the_file_states()
        {
            Refused(new Book().Change(Book.Workbook, "<sheets>", new string(' ', (int)WorkbookPackage.WholePartLimit) + "<sheets>").Read(), FileOutcome.TooLarge, "workbook.xml");

            var book = new Book();
            int sheet = book.Parts[Book.Sheet].Length + 100;
            using (var package = new WorkbookPackage(book.Save().ToArray(), streamedLimit: sheet)) Assert.Single(WorkbookReader.Read(package, name => true).Tables);
            using (var package = new WorkbookPackage(book.Save().ToArray(), streamedLimit: sheet - 200))
                Assert.Equal(FileOutcome.TooLarge, Assert.Throws<FileRefusedException>(() => WorkbookReader.Read(package, name => true)).Outcome);
        }

        [Fact]
        public void A_table_that_goes_down_the_whole_sheet_is_read_by_what_it_holds()
        {
            var book = new Book().Change(Book.Table, "ref=\"A4:C9\" totals", "ref=\"A4:C1048576\" totals");
            Assert.Equal(3, book.Read().Tables[0].Rows.Count);

            book.Change(Book.Sheet, "</sheetData>", "<row r=\"1048576\"><c r=\"B1048576\"><v>1</v></c></row></sheetData>");
            Refused(book.Read(), FileOutcome.TooLarge, "row 1048576");
        }

        [Fact]
        public void A_part_whose_name_is_damaged_is_not_taken_for_one_that_is_missing()
        {
            byte[] file = new Book().Save().ToArray();
            int last = Encoding.ASCII.GetString(file).LastIndexOf(Book.SheetLinks, StringComparison.Ordinal);
            file[last] = (byte)'y';

            Refused(Read(file), FileOutcome.Damaged, "name of one of its parts");
        }

        // Everything a file was read as, so that what a damaged one gives is what the sound one gives, or it is refused.
        private static string Whole(ProjectFileRead read) => string.Join("\n", read.Tables.Select(t => t.ExcelName + "|" + t.HeaderRow + "|" + string.Join("|", t.Headers) + "\n" +
            string.Join("\n", t.Rows.Select(r => string.Join("|", r.Select(c => c.Kind + " " + c)))))) + "\n" + string.Join(",", read.Missing) + "|" + read.Unread.Count + "|" + read.ReadOnlyReason;

        [Theory]
        [InlineData(0)]
        [InlineData(200000)]   // and where much follows the rows, which is read for the checksum alone
        public void A_part_with_one_byte_changed_is_not_read_as_another_number(int after)
        {
            // The parts are not packed here, so a byte of the file is a character of a part: 10.25 becomes 10.35.
            byte[] file = new Book().Change(Book.Sheet, "</worksheet>", new string(' ', after) + "</worksheet>").Save(packed: false).ToArray();
            int at = Encoding.ASCII.GetString(file).IndexOf("10.25", StringComparison.Ordinal);
            Assert.Equal(FileOutcome.Read, Read(file).Outcome);
            file[at + 3] = (byte)'3';

            Refused(Read(file), FileOutcome.Damaged, "sheet1.xml");
        }

        [Fact]
        public void A_file_damaged_anywhere_is_answered_and_never_throws()
        {
            var random = new Random(1956);
            byte[] sound = new Book().Save().ToArray();
            string whole = Whole(Read(sound));
            var outcomes = new System.Collections.Generic.HashSet<FileOutcome>();
            for (int i = 0; i < 600; i++)
            {
                // Bytes of the zip file itself: three of them another value, or the rest gone.
                byte[] file = (byte[])sound.Clone();
                for (int n = 0; n < 3; n++) file[random.Next(file.Length)] = (byte)random.Next(256);
                ProjectFileRead read = Read(i % 6 == 0 ? file.Take(random.Next(file.Length)).ToArray() : file);
                outcomes.Add(read.Outcome);
                if (read.Outcome == FileOutcome.Read) Assert.Equal(whole, Whole(read));

                // Text of one part: a piece of it gone, or there twice.
                var book = new Book();
                string part = book.Parts.Keys.ElementAt(random.Next(book.Parts.Count)), text = book.Parts[part];
                int from = random.Next(text.Length), length = Math.Min(random.Next(1, 12), text.Length - from);
                outcomes.Add(book.With(part, i % 2 == 0 ? text.Remove(from, length) : text.Insert(from, text.Substring(from, length))).Read().Outcome);
            }
            Assert.Superset(new System.Collections.Generic.HashSet<FileOutcome> { FileOutcome.Read, FileOutcome.NotAWorkbook, FileOutcome.Damaged, FileOutcome.NoTables }, outcomes);
        }

        // As long as a stream says it is, and holding nothing: no test writes 128 MB.
        private sealed class LongStream : MemoryStream
        {
            public override long Length => ProjectFileReader.MostBytes + 1L;
        }

        [Fact]
        public void A_file_too_large_for_a_project_is_not_read() => Refused(ProjectFileReader.Read(new LongStream(), Book.Format()), FileOutcome.TooLarge, "too large");

        private sealed class BrokenStream : MemoryStream
        {
            internal BrokenStream(byte[] file) : base(file) { }

            // A little at a time, as a network gives it, and then nothing more.
            public override int Read(byte[] buffer, int offset, int count) =>
                Position >= 1000 ? throw new IOException("The network name is no longer available.") : base.Read(buffer, offset, Math.Min(count, 100));
        }

        [Fact]
        public void What_goes_wrong_in_the_stream_is_the_callers_to_say()
            => Assert.Throws<IOException>(() => ProjectFileReader.Read(new BrokenStream(new Book().Save().ToArray()), Book.Format()));

        [Fact]
        public void The_file_is_left_open_and_a_missing_one_is_the_callers_mistake()
        {
            using (MemoryStream file = new Book().Save())
            {
                Assert.Equal(FileOutcome.Read, ProjectFileReader.Read(file, Book.Format()).Outcome);
                Assert.True(file.CanRead);
                Assert.Throws<ArgumentNullException>(() => ProjectFileReader.Read(file, null));
                file.Dispose();
                Assert.Throws<ArgumentException>(() => ProjectFileReader.Read(file, Book.Format()));
            }
            Assert.Throws<ArgumentNullException>(() => ProjectFileReader.Read(null, Book.Format()));
        }

        [Fact]
        public void A_format_needs_a_product_a_version_and_its_tables()
        {
            TableSchema[] tables = Book.Format().Tables.ToArray();
            Assert.Throws<ArgumentException>(() => new ProjectFormat(" ", 1, tables));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ProjectFormat("DuctX", 0, tables));
            Assert.Throws<ArgumentException>(() => new ProjectFormat("DuctX", 1, new TableSchema[0]));
            Assert.Throws<ArgumentException>(() => new ProjectFormat("DuctX", 1, new[] { tables[0], tables[0] }));
        }
    }
}
