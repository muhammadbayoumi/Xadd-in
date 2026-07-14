using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using mbiXaddin.Infrastructure.Services;

namespace Sync.Tests
{
    /// <summary>
    /// Exhaustive verification of the lazy TSV reader behind end-to-end streaming (defect #7). Two things
    /// are pinned: (1) PARITY with the old DataIngestionService.ParseTsv for every realistic input (the
    /// LegacyParse oracle below reproduces its exact logic), and (2) the deliberate BOM fix — a UTF-8 BOM is
    /// stripped from the first header cell, which the old Encoding.UTF8.GetString path left in place.
    /// </summary>
    public class StreamingTsvReaderTests
    {
        // Reproduces the EXACT logic of the removed DataIngestionService.ParseTsv, used as the parity oracle.
        private static (string[] headers, List<string[]> rows) LegacyParse(string tsv, int skipRows)
        {
            var lines = tsv.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            if (lines.Length == 0)
                return (Array.Empty<string>(), new List<string[]>());

            string[] headers = lines[0].Split('\t');
            int dataStart = 1 + skipRows;
            var rows = new List<string[]>();
            for (int i = dataStart; i < lines.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(lines[i]))
                    rows.Add(lines[i].Split('\t'));
            }
            return (headers, rows);
        }

        private static (string[] headers, List<string[]> rows) Stream(string tsv, int skipRows)
        {
            using (var r = new StreamingTsvReader(new StringReader(tsv)))
                return (r.Headers, r.ReadDataRows(skipRows).ToList());
        }

        private static void AssertRowsEqual(List<string[]> expected, List<string[]> actual)
        {
            Assert.Equal(expected.Count, actual.Count);
            for (int i = 0; i < expected.Count; i++)
                Assert.Equal(expected[i], actual[i]);
        }

        // ── Parity with the legacy ParseTsv across realistic fixtures ────────────────────────────────────

        public static IEnumerable<object[]> ParityFixtures()
        {
            yield return new object[] { "ID\tName\n1\tAlpha\n2\tBeta", 0 };                 // simple, no trailing NL
            yield return new object[] { "ID\tName\n1\tAlpha\n2\tBeta\n", 0 };               // trailing newline
            yield return new object[] { "ID\tName\r\n1\tAlpha\r\n2\tBeta\r\n", 0 };          // CRLF endings
            yield return new object[] { "ID\tName\n1\tAlpha\n\n2\tBeta\n   \n3\tGamma", 0 }; // blank/whitespace lines interspersed
            yield return new object[] { "ID\tName\nskip1\nskip2\n1\tAlpha", 2 };            // skipRows drops post-header lines
            yield return new object[] { "A\tB\tC\n1\t2\n9\t8\t7\t6", 0 };                    // ragged rows (missing/extra cols)
            yield return new object[] { "OnlyHeader\tX", 0 };                                // header only, no data
            yield return new object[] { "H1\tH2\n1\t2", 5 };                                 // skipRows > available data
            yield return new object[] { "H\n\n\n\n", 0 };                                    // header then only blank lines
        }

        [Theory]
        [MemberData(nameof(ParityFixtures))]
        public void MatchesLegacyParseTsv(string tsv, int skipRows)
        {
            var (expH, expR) = LegacyParse(tsv, skipRows);
            var (actH, actR) = Stream(tsv, skipRows);

            Assert.Equal(expH, actH);
            AssertRowsEqual(expR, actR);
        }

        // ── Focused semantics ────────────────────────────────────────────────────────────────────────────

        [Fact]
        public void Header_SplitOnTab()
        {
            var (h, _) = Stream("ID\tName\tRegion\n1\tA\tX", 0);
            Assert.Equal(new[] { "ID", "Name", "Region" }, h);
        }

        [Fact]
        public void SkipRows_DropsExactlyThatManyLinesAfterHeader()
        {
            var (_, rows) = Stream("H\ndrop-a\ndrop-b\nkeep-1\nkeep-2", skipRows: 2);
            Assert.Equal(2, rows.Count);
            Assert.Equal(new[] { "keep-1" }, rows[0]);
            Assert.Equal(new[] { "keep-2" }, rows[1]);
        }

        [Fact]
        public void WhitespaceOnlyLines_AreSkipped_NotYielded()
        {
            var (_, rows) = Stream("H\nreal\n \n\t\n   \nreal2", 0);
            Assert.Equal(2, rows.Count);
            Assert.Equal(new[] { "real" }, rows[0]);
            Assert.Equal(new[] { "real2" }, rows[1]);
        }

        [Fact]
        public void RaggedRows_PreservedAsIs()
        {
            var (_, rows) = Stream("A\tB\tC\n1\t2\n9\t8\t7\t6", 0);
            Assert.Equal(new[] { "1", "2" }, rows[0]);
            Assert.Equal(new[] { "9", "8", "7", "6" }, rows[1]);
        }

        [Fact]
        public void LastLineWithoutTrailingNewline_IsYielded()
        {
            var (_, rows) = Stream("H\nlast-no-nl", 0);
            Assert.Single(rows);
            Assert.Equal(new[] { "last-no-nl" }, rows[0]);
        }

        [Fact]
        public void HeaderOnly_NoDataRows()
        {
            var (h, rows) = Stream("H1\tH2", 0);
            Assert.Equal(new[] { "H1", "H2" }, h);
            Assert.Empty(rows);
        }

        [Fact]
        public void EmptyStream_EmptyHeaders_NoRows()
        {
            // Divergence from LegacyParse (which returns headers=[""]) is intentional and benign: an empty
            // download is rejected upstream before parsing. [] is the more accurate "no header" signal.
            var (h, rows) = Stream("", 0);
            Assert.Empty(h);
            Assert.Empty(rows);
        }

        [Fact]
        public void SkipRowsBeyondEnd_NoThrow_NoRows()
        {
            var (_, rows) = Stream("H\nonly", skipRows: 10);
            Assert.Empty(rows);
        }

        // ── BOM handling (the deliberate fix) ─────────────────────────────────────────────────────────────

        [Fact]
        public void FromStream_StripsUtf8Bom_FromFirstHeaderCell()
        {
            byte[] bom = { 0xEF, 0xBB, 0xBF };
            byte[] body = Encoding.UTF8.GetBytes("ID\tName\n1\tAlpha");
            using (var ms = new MemoryStream(bom.Concat(body).ToArray()))
            using (var r = StreamingTsvReader.FromStream(ms))
            {
                Assert.Equal(new[] { "ID", "Name" }, r.Headers); // NOT "﻿ID"
                var rows = r.ReadDataRows(0).ToList();
                Assert.Equal(new[] { "1", "Alpha" }, rows.Single());
            }
        }

        [Fact]
        public void FromStream_NoBom_Unaffected()
        {
            byte[] body = Encoding.UTF8.GetBytes("ID\tName\n1\tAlpha");
            using (var ms = new MemoryStream(body))
            using (var r = StreamingTsvReader.FromStream(ms))
            {
                Assert.Equal(new[] { "ID", "Name" }, r.Headers);
            }
        }

        [Fact]
        public void FromStream_LeaveOpenTrue_DoesNotDisposeStream()
        {
            byte[] body = Encoding.UTF8.GetBytes("H\n1");
            using (var ms = new MemoryStream(body))
            {
                using (var r = StreamingTsvReader.FromStream(ms, leaveOpen: true))
                    r.ReadDataRows(0).ToList();

                // Stream still usable after the reader is disposed.
                Assert.True(ms.CanRead);
                ms.Position = 0;
                Assert.Equal((int)'H', ms.ReadByte());
            }
        }

        // ── Resource / argument contract ─────────────────────────────────────────────────────────────────

        [Fact]
        public void Dispose_IsIdempotent()
        {
            var r = new StreamingTsvReader(new StringReader("H\n1"));
            r.Dispose();
            r.Dispose(); // no throw
        }

        [Fact]
        public void NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new StreamingTsvReader(null));
            Assert.Throws<ArgumentNullException>(() => StreamingTsvReader.FromStream(null));
        }
    }
}
