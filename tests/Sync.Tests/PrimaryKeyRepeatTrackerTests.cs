using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Linq;
using Xunit;
using mbiXaddin.Infrastructure.Services;

namespace Sync.Tests
{
    /// <summary>
    /// #951: a primary key that repeats inside one sync write is named, with its sheet rows and the row sync
    /// keeps, and the lost rows are counted as skipped (OR IGNORE) or replaced (OR REPLACE). The data is
    /// #947's case: CodeLibrary rows 3 and 4 (IDs 2 and 3) both had CodeKey EC0-GEN-2002.
    /// </summary>
    public class PrimaryKeyRepeatTrackerTests
    {
        private const string Table = "CodeLibrary";
        private const string Source = "SRC_CODES";

        private static Dictionary<string, object> Row(string codeKey, int id)
            => new Dictionary<string, object> { ["CodeKey"] = codeKey, ["ID"] = id };

        // A ReplaceAll write empties the table first; that is the CodeLibrary case.
        private static PrimaryKeyRepeatTracker Track(bool replace, params (string key, int sheetRow)[] rows)
            => TrackIn(replace, true, rows);

        private static PrimaryKeyRepeatTracker TrackIn(bool replace, bool emptiedFirst, params (string key, int sheetRow)[] rows)
        {
            var t = new PrimaryKeyRepeatTracker(Table, new[] { "CodeKey" }, replace, emptiedFirst);
            int id = 1;
            foreach (var (key, sheetRow) in rows)
                t.Observe(Row(key, id++), Source, sheetRow);
            return t;
        }

        [Fact]
        public void NoRepeats_NoWarningsAndNoCounts()
        {
            var t = Track(false, ("EC0-GEN-2003", 2), ("EC0-GEN-2002", 3), ("EC0-GEN-2002-JD", 4));

            Assert.Empty(t.Repeats);
            Assert.Empty(t.BuildWarnings());
            Assert.Equal(0, t.RowsSkipped);
            Assert.Equal(0, t.RowsReplaced);
        }

        [Fact]
        public void OneRepeat_OrIgnore_KeepsTheFirstRowAndCountsOneSkipped()
        {
            var t = Track(false, ("EC0-GEN-2003", 2), ("EC0-GEN-2002", 3), ("EC0-GEN-2002", 4));

            var r = Assert.Single(t.Repeats);
            Assert.Equal("EC0-GEN-2002", r.Key);
            Assert.Equal(new[] { 3, 4 }, r.Rows.Select(x => x.SheetRow));
            Assert.Equal(1, t.RowsSkipped);
            Assert.Equal(0, t.RowsReplaced);

            var w = t.BuildWarnings();
            Assert.Equal(2, w.Count);   // the key's line, then the summary
            Assert.Equal(
                "[CodeLibrary] Key 'EC0-GEN-2002' (CodeKey) is on 2 rows of source 'SRC_CODES': " +
                "sheet rows 3, 4. Sync keeps sheet row 3; sheet row 4 is not loaded. " +
                "Fix: give each row its own CodeKey in the sheet (ING_DUPLICATE_KEY)",
                w[0]);
            Assert.Equal(
                "[CodeLibrary] 1 key(s) repeat in this sync; " +
                "1 row(s) skipped because an earlier row has the same key (ING_DUPLICATE_KEY)",
                w[1]);
        }

        [Fact]
        public void OneRepeat_OrReplace_KeepsTheLastRowAndCountsOneReplaced()
        {
            var t = Track(true, ("EC0-GEN-2002", 3), ("EC0-GEN-2002", 4));

            Assert.Single(t.Repeats);
            Assert.Equal(0, t.RowsSkipped);
            Assert.Equal(1, t.RowsReplaced);

            var w = t.BuildWarnings();
            Assert.Contains("Sync keeps sheet row 4; sheet row 3 is overwritten by a later row.", w[0]);
            Assert.Equal(
                "[CodeLibrary] 1 key(s) repeat in this sync; " +
                "1 row(s) replaced by a later row of the same key (ING_DUPLICATE_KEY)",
                w[1]);
        }

        [Fact]
        public void SeveralKeysRepeated_EachNamedInOrderOfFirstRepeat_CountsEveryLostRow()
        {
            var t = Track(false,
                ("A", 2), ("B", 3), ("A", 4), ("C", 5), ("B", 6), ("A", 7), ("D", 8));

            Assert.Equal(new[] { "A", "B" }, t.Repeats.Select(r => r.Key));
            Assert.Equal(new[] { 2, 4, 7 }, t.Repeats[0].Rows.Select(x => x.SheetRow));
            Assert.Equal(new[] { 3, 6 }, t.Repeats[1].Rows.Select(x => x.SheetRow));
            Assert.Equal(3, t.RowsSkipped);   // A twice, B once

            var w = t.BuildWarnings();
            Assert.Equal(3, w.Count);
            Assert.Contains("Key 'A' (CodeKey) is on 3 rows", w[0]);
            Assert.Contains("Sync keeps sheet row 2; sheet rows 4, 7 are not loaded.", w[0]);
            Assert.Contains("Key 'B' (CodeKey) is on 2 rows", w[1]);
            Assert.Contains("2 key(s) repeat in this sync; 3 row(s) skipped", w[2]);
        }

        [Fact]
        public void ManyRepeatedKeys_NamesOnlyTheCapAndCountsTheRest()
        {
            var rows = new List<(string, int)>();
            int sheetRow = 2;
            for (int k = 0; k < PrimaryKeyRepeatTracker.MaxKeysNamed + 5; k++)
            {
                rows.Add(("K" + k, sheetRow++));
                rows.Add(("K" + k, sheetRow++));
            }
            var t = Track(false, rows.ToArray());

            var w = t.BuildWarnings();
            Assert.Equal(PrimaryKeyRepeatTracker.MaxKeysNamed + 1, w.Count);
            Assert.EndsWith("; 5 more key(s) not named above (ING_DUPLICATE_KEY)", w[w.Count - 1]);
        }

        [Fact]
        public void KeyComparedAsSqliteDoes_CaseMatters_NullIsNotTracked()
        {
            var t = new PrimaryKeyRepeatTracker(Table, new[] { "CodeKey" }, false, true);
            t.Observe(Row("ec0-gen-2002", 1), Source, 2);
            t.Observe(Row("EC0-GEN-2002", 2), Source, 3);   // the PK has no COLLATE: two keys
            t.Observe(new Dictionary<string, object> { ["CodeKey"] = null }, Source, 4);
            t.Observe(new Dictionary<string, object> { ["CodeKey"] = null }, Source, 5);

            Assert.Empty(t.Repeats);
        }

        [Fact]
        public void CompositeKeyAndTwoSources_NamesTheKeyPartsAndEachRowsSource()
        {
            var t = new PrimaryKeyRepeatTracker("T_RATES", new[] { "Country", "Item" }, false, true);
            t.Observe(new Dictionary<string, object> { ["Country"] = "EG", ["Item"] = 7 }, "SRC_A", 2);
            t.Observe(new Dictionary<string, object> { ["Country"] = "EG", ["Item"] = 8 }, "SRC_A", 3);
            t.Observe(new Dictionary<string, object> { ["Country"] = "EG", ["Item"] = 7 }, "SRC_B", 2);

            var r = Assert.Single(t.Repeats);
            Assert.Equal("EG|7", r.Key);
            var w = t.BuildWarnings();
            Assert.Contains("Key 'EG|7' (Country + Item) is on 2 rows: sheet row 2 of 'SRC_A', sheet row 2 of 'SRC_B'.", w[0]);
            Assert.Contains("Sync keeps sheet row 2 of 'SRC_A'; sheet row 2 of 'SRC_B' is not loaded.", w[0]);
        }

        [Fact]
        public void TableWithoutPrimaryKey_TracksNothing()
        {
            var t = new PrimaryKeyRepeatTracker(Table, new string[0], false, true);
            t.Observe(Row("A", 1), Source, 2);
            t.Observe(Row("A", 2), Source, 3);

            Assert.False(t.IsTracking);
            Assert.Empty(t.BuildWarnings());
        }

        [Fact]
        public void AppendWrite_SaysAnEarlierSyncsRowWins()
        {
            // Append: OR IGNORE with no truncate, so a row an earlier sync wrote beats every sheet row.
            var t = TrackIn(false, false, ("EC0-GEN-2002", 3), ("EC0-GEN-2002", 4));

            Assert.Contains(
                "Sync keeps sheet row 3, unless an earlier sync already loaded this key: " +
                "then it keeps that row and loads none of these; sheet row 4 is not loaded.",
                t.BuildWarnings()[0]);
        }

        [Fact]
        public void OneKeyOnManyRows_ListsTheFirstRowsAndTheLast_NotEveryRow()
        {
            var rows = Enumerable.Range(2, 500).Select(r => ("SAME", r)).ToArray();

            var ignore = Track(false, rows).BuildWarnings()[0];
            Assert.Contains(
                "is on 500 rows of source 'SRC_CODES': sheet rows 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 ... sheet row 501 (500 in all). " +
                "Sync keeps sheet row 2; the other 499 rows are not loaded.", ignore);
            Assert.True(ignore.Length < 400, $"one line is {ignore.Length} characters");

            var replace = Track(true, rows).BuildWarnings()[0];
            Assert.Contains("Sync keeps sheet row 501; the other 499 rows are overwritten by a later row.", replace);
        }

        [Fact]
        public void OverTheCap_ARowOfAnotherSourcePastTheListedRows_DropsTheOneSourceWording()
        {
            // Round 2 of the gate: rows 2-11 of A, then row 2 of B (not listed), then row 12 of A (the last).
            var t = new PrimaryKeyRepeatTracker(Table, new[] { "CodeKey" }, false, true);
            int id = 1;
            foreach (int r in Enumerable.Range(2, 10)) t.Observe(Row("K", id++), "SRC_A", r);
            t.Observe(Row("K", id++), "SRC_B", 2);
            t.Observe(Row("K", id++), "SRC_A", 12);

            var line = t.BuildWarnings()[0];
            Assert.DoesNotContain("of source 'SRC_A'", line);
            Assert.Contains("is on 12 rows: sheet row 2 of 'SRC_A',", line);
        }

        [Fact]
        public void TenRowsListsAll_ElevenRowsCuts()
        {
            var ten = Track(false, Enumerable.Range(2, 10).Select(r => ("K", r)).ToArray()).BuildWarnings()[0];
            Assert.Contains("sheet rows 2, 3, 4, 5, 6, 7, 8, 9, 10, 11. Sync keeps sheet row 2; sheet rows 3, 4, 5, 6, 7, 8, 9, 10, 11 are not loaded.", ten);

            var eleven = Track(false, Enumerable.Range(2, 11).Select(r => ("K", r)).ToArray()).BuildWarnings()[0];
            Assert.Contains("... sheet row 12 (11 in all). Sync keeps sheet row 2; the other 10 rows are not loaded.", eleven);
        }

        [Fact]
        public void DecimalKeys_ComparedByValue_AsSqliteNumericDoes()
        {
            // The mapper's decimal keeps its scale: 2m prints "2", 2.0m prints "2.0". A NUMERIC key column
            // stores both as INTEGER 2, so SQLite drops one: the tracker must see one key.
            var t = new PrimaryKeyRepeatTracker("T_RATES", new[] { "Rate" }, false, true);
            t.Observe(new Dictionary<string, object> { ["Rate"] = 2m }, Source, 2);
            t.Observe(new Dictionary<string, object> { ["Rate"] = 2.0m }, Source, 3);
            t.Observe(new Dictionary<string, object> { ["Rate"] = 1200.00m }, Source, 4);
            t.Observe(new Dictionary<string, object> { ["Rate"] = 1200m }, Source, 5);
            t.Observe(new Dictionary<string, object> { ["Rate"] = 2.5 }, Source, 6);
            t.Observe(new Dictionary<string, object> { ["Rate"] = 2.50 }, Source, 7);

            Assert.Equal(new[] { "2", "1200", "2.5" }, t.Repeats.Select(r => r.Key));
            Assert.Equal(3, t.RowsSkipped);
        }

        [Fact]
        public void KeyText_DoesNotDependOnTheMachinesCulture()
        {
            var before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");   // decimal comma
                var t = new PrimaryKeyRepeatTracker("T_RATES", new[] { "Rate" }, false, true);
                t.Observe(new Dictionary<string, object> { ["Rate"] = 2.5m }, Source, 2);
                t.Observe(new Dictionary<string, object> { ["Rate"] = 2.5m }, Source, 3);
                t.Observe(new Dictionary<string, object> { ["Rate"] = 7.25 }, Source, 4);   // a double
                t.Observe(new Dictionary<string, object> { ["Rate"] = 7.25 }, Source, 5);
                Assert.Equal(new[] { "2.5", "7.25" }, t.Repeats.Select(r => r.Key));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }

        [Fact]
        public void CompositeKeyWithAnEmptyPart_IsNotTracked()
        {
            // Every key column is NOT NULL, so such a row fails its own insert and meets no other row.
            var t = new PrimaryKeyRepeatTracker("T_RATES", new[] { "Country", "Item" }, false, true);
            t.Observe(new Dictionary<string, object> { ["Country"] = "EG", ["Item"] = null }, Source, 2);
            t.Observe(new Dictionary<string, object> { ["Country"] = "EG", ["Item"] = null }, Source, 3);
            t.Observe(new Dictionary<string, object> { ["Country"] = "EG" }, Source, 4);
            t.Observe(new Dictionary<string, object> { ["Country"] = "EG" }, Source, 5);

            Assert.Empty(t.Repeats);
        }
    }
}
