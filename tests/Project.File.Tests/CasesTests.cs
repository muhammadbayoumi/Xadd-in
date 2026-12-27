using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.project.file;
using Xunit;

namespace Project.File.Tests
{
    /// <summary>RebarX's 21 pile cases, read with every value as openpyxl reads it, a reader that shares no code with ours (Cases/expected.py).</summary>
    public class CasesTests
    {
        private static readonly Dictionary<string, List<string>> Expected = ReadExpected();

        public static IEnumerable<object[]> Names() => Expected.Keys.Select(name => new object[] { name });

        private static Stream Open(string name) => typeof(CasesTests).Assembly.GetManifestResourceStream("Cases/" + name);

        private static Dictionary<string, List<string>> ReadExpected()
        {
            var cases = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            using (var reader = new StreamReader(Open("expected.txt")))
            {
                List<string> lines = null;
                for (string line = reader.ReadLine(); line != null; line = reader.ReadLine())
                {
                    if (line.StartsWith("# ", StringComparison.Ordinal)) cases.Add(line.Substring(2), lines = new List<string>());
                    else lines.Add(line);
                }
            }
            return cases;
        }

        private static string Text(CellValue value)
        {
            switch (value.Kind)
            {
                case CellKind.Number: return Number(value.Number);
                case CellKind.Boolean: return "b:" + (value.Boolean ? "TRUE" : "FALSE");
                case CellKind.Text: return Text(value.Text);
                case CellKind.Error: return "e:" + value;
                default: return "";
            }
        }

        // By its bits, with 15 digits to read it by: 32-bit .NET Framework prints a number such as 1025.2 wrong at 17 digits, though it
        // reads it right (measured, 2026-12-26).
        private static string Number(double number) =>
            "n:" + number.ToString("G15", CultureInfo.InvariantCulture) + "~" + BitConverter.DoubleToInt64Bits(number).ToString("x16", CultureInfo.InvariantCulture);

        // A line of expected.txt, its numbers put the same way.
        private static string Exact(string line) => string.Join("|", line.Split('|').Select(cell =>
            cell.StartsWith("n:", StringComparison.Ordinal) ? Number(double.Parse(cell.Substring(2), CultureInfo.InvariantCulture)) : cell));

        private static string Text(string text) => "s:" + text.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "\\r").Replace("|", "\\p");

        [Fact]
        public void There_are_21_cases() => Assert.Equal(21, Expected.Count);

        [Theory]
        [MemberData(nameof(Names))]
        public void Every_value_is_the_one_another_reader_finds(string name)
        {
            List<string> expected = Expected[name];
            // A format that asks for every table the file holds, in its order; what a column means is no matter here.
            TableSchema[] tables = expected.Where(l => l.StartsWith("= ", StringComparison.Ordinal)).Select(l => l.Substring(2).Split('|')[0])
                .Select(t => new TableSchema(t.ToLowerInvariant(), t, new string[0], new[] { new ColumnSpec("Type", ColumnType.Text, required: false) }, new TableSheetLayout(t))).ToArray();
            Assert.Equal(10, tables.Length);

            var format = new ProjectFormat("RebarX", 1, tables);
            ProjectFileRead read;
            using (Stream file = Open(name)) read = ProjectFileReader.Read(file, format);
            Same(expected, read);

            // Written by us and read again, twice over.
            byte[] written = ProjectFileWriter.Write(format, new ProjectFileContent(read.Tables));
            ProjectFileRead again = ProjectFileReader.Read(new MemoryStream(written), format);
            Same(expected, again);
            Assert.Equal(written, ProjectFileWriter.Write(format, new ProjectFileContent(again.Tables)));
        }

        private static void Same(List<string> expected, ProjectFileRead read)
        {
            Assert.Equal(FileOutcome.Read, read.Outcome);
            Assert.Null(read.ReadOnlyReason);
            Assert.Empty(read.Missing);
            Assert.Empty(read.Unread);
            Assert.Equal(expected.Select(Exact), read.Tables.SelectMany(t => new[] { "= " + t.ExcelName + "|" + t.HeaderRow, string.Join("|", t.Headers.Select(Text)) }
                .Concat(t.Rows.Select(r => string.Join("|", r.Select(Text))))));
        }
    }
}
