using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using mbi.platform.editing;

namespace mbi.excelrun
{
    internal sealed partial class Steps
    {
        private const int XlFilterValues = 7;

        // ---- 0: what only Excel can make in the copies that the steps on the screen use

        private void Variants()
        {
            void Change(string name, string what, Action<dynamic> act, Func<dynamic, string> wrong)
            {
                Settle();
                string file = Path.Combine(_copies, name + ".xlsx");
                _hashes.Remove(file);
                _own.Add(file);
                dynamic book = Open(file);
                act(book);
                book.Save();
                book.Close(false);
                book = Open(file);
                string seen = wrong(book);
                book.Close(false);
                _hashes[file] = Report.HashOf(file);
                MustBeUntouched();
                Home.Write(_copies, file);
                Check(name + ": " + what, "it is so in the saved file", seen ?? "it is", seen == null);
            }
            TableSchema settings = With("Stock length"), piles = Schema(Piles);
            Change("D", "the structure is protected", b => b.Protect(Type.Missing, true), b => (bool)b.ProtectStructure ? null : "it is not");
            Change("E", "a last column Warning choices in Settings, with nothing under it", b =>
            {
                dynamic table = Table((object)b, settings);
                if (!Cells((object)table)[0].Contains("Warning choices")) table.ListColumns.Add().Name = "Warning choices";
            }, b =>
            {
                List<string[]> cells = Cells(Table((object)b, settings));
                return cells[0].Last() == "Warning choices" && cells.Skip(1).All(r => r.Last().Length == 0) ? null : "the last column is " + cells[0].Last();
            });
            Change("F", "six piles, and a filter that hides the rows 2 and 4", b => Filter(Table((object)b, piles)), b => FilterIsWrong(Table((object)b, piles)));
        }

        private static void ShowAll(object of)
        {
            dynamic table = of;
            if ((bool)table.ShowAutoFilter && (bool)table.AutoFilter.FilterMode) table.AutoFilter.ShowAllData();
        }

        private static readonly int[] SecondAndFourth = { 2, 4 };

        // Every pile but those of some rows, the second and the fourth as a rule.
        private static void Filter(object of, int[] hidden = null)
        {
            dynamic table = of;
            object[] keep = Cells((object)table).Skip(1).Select(r => r[0]).Where((_, i) => !(hidden ?? SecondAndFourth).Contains(i + 1)).Cast<object>().ToArray();
            table.Range.AutoFilter(1, keep, XlFilterValues);
        }

        // The hidden rows of a table, each asked for itself.
        private static string HiddenOf(object of, int first = int.MaxValue)
        {
            dynamic table = of;
            return string.Join(", ", Enumerable.Range(1, Math.Min(first, (int)table.ListRows.Count)).Where(r => (bool)table.DataBodyRange.Rows[r].EntireRow.Hidden));
        }

        // What has to be for the step to say anything: six rows, of which these are hidden.
        private static string FilterIsWrong(object of, int[] due = null)
        {
            int rows = (int)((dynamic)of).ListRows.Count;
            string hidden = HiddenOf(of);
            return rows == 6 && hidden == string.Join(", ", due ?? SecondAndFourth) ? null : rows + " rows, and hidden are: " + (hidden.Length == 0 ? "none" : hidden);
        }

        // A table as it stands: its place, its cells, and whether its own filter is on. Compared before and after what must not change it.
        private static string Standing(object of)
        {
            dynamic table = of;
            return (string)table.Range.Address + (((bool)table.ShowAutoFilter && (bool)table.AutoFilter.FilterMode) ? " filtered " : " ") + string.Join("|", Cells(of).Select(r => string.Join(",", r)));
        }

        // The cells of the number columns that hold a text, which reads the same and is not the same.
        private static string TextsIn(object of, params string[] headers)
        {
            dynamic table = of;
            var texts = new List<string>();
            foreach (string header in headers)
                for (int r = 1; r <= (int)table.ListRows.Count; r++)
                    if ((object)table.ListColumns[header].DataBodyRange.Cells[r, 1].Value2 is string text && text.Length > 0) texts.Add(header + " " + r);
            return texts.Count == 0 ? null : "texts in place of numbers: " + string.Join(", ", texts);
        }

        // One case on a copy of its own. Where the step's own calls fail, that is told, and the cases after it are tried all the same.
        private void Alone(string name, string letter, string what, Action<dynamic> act)
        {
            object book = null;
            try
            {
                book = Open(Copy(letter, what));
                act(book);
            }
            catch (Exception e) when (!(e is StopException))
            {
                int line = new StackTrace(e, true).GetFrames()?.Select(f => f.GetFileLineNumber()).FirstOrDefault(n => n > 0) ?? 0;
                Check(name, "the step's own calls go through", e.GetType().Name + " 0x" + e.HResult.ToString("X8") + " at line " + line + " of the program: this case is not answered", false);
            }
            finally
            {
                try { if (book != null) ((dynamic)book).Close(false); }
                catch (Exception e) when (!(e is StopException)) { Seen(name, "whether its copy closes after it", "NOT CLOSED, " + e.GetType().Name + " 0x" + e.HResult.ToString("X8")); }
            }
        }

        // ---- 1: a table with hidden rows (#2697)

        // What the add-in says where it refuses while a filter is on: in the user's words, with what to do, and the same whichever filter it is.
        private static string HiddenWords(object of) =>
            "The sheet '" + (string)((dynamic)of).Parent.Name + "' is filtered in Excel, so this could go into the wrong rows. Clear the filters on that sheet, then try again.";

        // What hides rows of the six.
        private enum By { Filter, Hand, Folded, FilterBeside }

        private enum Goes { In, Refused, NotKnown }

        private sealed class Cover
        {
            /// <summary>Shows the rows again.</summary>
            internal Action Show;

            /// <summary>The table beside, whose filter hides them; null where it is not that.</summary>
            internal object Beside;
        }

        // Six cells under a header, one column off the table's right side, in its own rows.
        private static object Beside(object of)
        {
            dynamic table = of, sheet = table.Parent;
            int row = (int)table.Range.Row, column = (int)table.Range.Column + (int)table.ListColumns.Count + 1;
            sheet.Cells[row, column].Value2 = "Side";
            for (int r = 1; r <= 6; r++) sheet.Cells[row + r, column].Value2 = "s" + r;
            return sheet.ListObjects.Add(1, sheet.Range[sheet.Cells[row, column], sheet.Cells[row + 6, column]], Type.Missing, 1);
        }

        private static Cover Hide(object of, By by, int[] hidden)
        {
            dynamic table = of, sheet = table.Parent;
            ShowAll(of);
            switch (by)
            {
                case By.Filter:
                    Filter(of, hidden);
                    return new Cover { Show = () => ShowAll(of) };
                case By.Hand:
                    foreach (int row in hidden) table.DataBodyRange.Rows[row].EntireRow.Hidden = true;
                    return new Cover { Show = () => table.DataBodyRange.EntireRow.Hidden = false };
                case By.Folded:
                    foreach (int row in hidden) table.DataBodyRange.Rows[row].EntireRow.Group();
                    sheet.Outline.ShowLevels(1);
                    return new Cover { Show = () => sheet.Outline.ShowLevels(2) };
                default:
                    object beside = Beside(of);
                    ((dynamic)beside).Range.AutoFilter(1, Enumerable.Range(1, 6).Where(r => !hidden.Contains(r)).Select(r => (object)("s" + r)).ToArray(), XlFilterValues);
                    return new Cover { Show = () => ShowAll(beside), Beside = beside };
            }
        }

        // While any filter is on, Excel gives an array over shown and hidden rows to other rows, and shows no row that a filter hides (seen on 2026-12-29, #1956). That is
        // refused whole, and goes in once the rows show. What Excel puts right goes in: one row, rows at the end, and rows that are hidden with no filter on.
        private void Filtered()
        {
            TableSchema schema = Schema(Piles);
            void Case(string name, By by, Goes goes, Action<dynamic> before, Func<ITableStore, TableSnapshot, WriteResult> write, Action<List<string[]>> expected, int[] rows = null)
            {
                rows = rows ?? SecondAndFourth;
                name += (by == By.Filter ? "; a filter" : by == By.Hand ? "; hidden by hand" : by == By.Folded ? "; folded groups" : "; a filter of another table beside it") + ", rows " + string.Join(", ", rows) + " hidden";
                Alone(name, "F", "1", book =>
                {
                    dynamic table = Table((object)book, schema), sheet = table.Parent;
                    ShowAll((object)table);
                    before(table);
                    Cover cover = Hide((object)table, by, rows);
                    List<string[]> was = Cells((object)table), want = Cells((object)table);
                    string sideWas = cover.Beside == null ? null : Standing(cover.Beside), textsWas = TextsIn((object)table, "Easting", "Northing");
                    expected(want);
                    TableSnapshot read = Read(schema);
                    string not = FilterIsWrong((object)table, rows) ?? (read.Rows.Count == 6 && read.BodyRowCount == 6 ? null : "the add-in reads " + read.Rows.Count + " rows of " + read.BodyRowCount);
                    if (not != null)
                    {
                        Check(name, "six rows, with these hidden", not, false);
                        return;
                    }
                    bool wasOn = sheet.FilterMode;
                    WriteResult result = write(_addin.CellsOfActive(), read);

                    // Before anything is shown again: the user's filter is as it was, and of the first six the same rows are hidden, but where one of them went or another came between.
                    bool isOn = sheet.FilterMode, isSix = (int)table.ListRows.Count == 6, isAppended = (int)table.ListRows.Count > 6 && Cells((object)table).Take(7).Select(r => r[0]).SequenceEqual(was.Select(r => r[0]));
                    string hidden = HiddenOf((object)table, 6);
                    string kept = isOn != wasOn ? "the filter is " + (isOn ? "on" : "off") + " now" : (isSix || isAppended) && hidden != string.Join(", ", rows) ? "hidden now are: " + (hidden.Length == 0 ? "none" : hidden) : null;
                    if (cover.Beside != null && Standing(cover.Beside) != sideWas) kept = (kept == null ? "" : kept + "; ") + "THE TABLE BESIDE CHANGED";
                    string texts = TextsIn((object)table, "Easting", "Northing");
                    if (texts != null && texts != textsWas) kept = (kept == null ? "" : kept + "; ") + texts;
                    string shows = Answer(() => { cover.Show(); return HiddenOf((object)table); });
                    if (shows != "String ")
                    {
                        Check(name, "the rows show again after the case", Of(result) + "; " + (Differ(want, Cells((object)table)) ?? "every row as it should be") + "; " + (kept ?? "the filter as it was") + "; showing them again: " + shows, false);
                        return;
                    }

                    string keeps = "; " + (kept ?? "the filter and the hidden rows as they were");
                    if (goes != Goes.Refused)
                    {
                        string differ = Differ(want, Cells((object)table)), seen = Of(result) + (differ == null ? "; every row as it should be" : "; " + differ) + keeps;
                        if (goes == Goes.In) Check(name, "written: every value in its own row, nothing else changed, the filter neither", seen, result.Outcome == WriteOutcome.Written && differ == null && kept == null);
                        else Seen(name, "whether the add-in gets it in, and whether every value is in its own row then", seen + (Differ(was, Cells((object)table)) == null ? "; nothing changed" : ""));
                        return;
                    }
                    string sentence = HiddenWords((object)table), changed = Differ(was, Cells((object)table));
                    WriteResult again = write(_addin.CellsOfActive(), Read(schema));
                    string after = Differ(want, Cells((object)table)) ?? (textsWas == null ? TextsIn((object)table, "Easting", "Northing") : null);
                    Check(name, "refused: \"" + sentence + "\", with nothing changed; and once the rows show, the same goes in right",
                          Of(result) + "; " + (changed ?? "nothing changed") + keeps + "; once they show: " + Of(again) + (after == null ? "; every row as it should be" : "; " + after),
                          result.Outcome == WriteOutcome.RowsHidden && result.Detail == sentence && changed == null && kept == null && again.Outcome == WriteOutcome.Written && after == null);
                });
            }
            void Nothing(dynamic table) { }
            int At(List<string[]> rows, string header) => Array.IndexOf(rows[0], header);
            CellWrite Cell(TableSnapshot read, int row, string header, double value) => new CellWrite(Ref(read.Rows[row]), header, read.Rows[row][header], CellValue.FromNumber(value));
            List<IReadOnlyDictionary<string, CellValue>> Two() => new[] { "N1", "N2" }.Select(k => NewRow(new Dictionary<string, CellValue>
                { ["Pile"] = CellValue.FromText(k), ["Type"] = CellValue.FromText("P1"), ["Easting"] = CellValue.FromNumber(5) })).ToList();
            void WithTwo(List<string[]> want, int at)
            {
                foreach (string key in new[] { "N2", "N1" })
                {
                    var row = Enumerable.Repeat("", want[0].Length).ToArray();
                    row[At(want, "Pile")] = key;
                    row[At(want, "Type")] = "P1";
                    row[At(want, "Easting")] = "5";
                    want.Insert(at, row);
                }
            }
            // A block over some rows, counted from 0.
            Func<ITableStore, TableSnapshot, WriteResult> Block(int first, int rows) => (store, read) =>
                store.Write(schema, Enumerable.Range(first, rows).SelectMany(r => new[] { Cell(read, r, "Easting", 101 + r), Cell(read, r, "Northing", 201 + r) }).ToList());
            Action<List<string[]>> WithBlock(int first, int rows) => want =>
            {
                for (int r = first; r < first + rows; r++) { want[r + 1][At(want, "Easting")] = Plain(101d + r); want[r + 1][At(want, "Northing")] = Plain(201d + r); }
            };
            WriteResult AddAt(ITableStore store, int at) => store.InsertRows(schema, at, Two());
            WriteResult Delete(ITableStore store, TableSnapshot read) => store.DeleteRows(schema, new[] { Ref(read.Rows[1]), Ref(read.Rows[2]) });

            const string block = "a block of 2 columns over the rows 1 to 3, by the write that a paste comes to; no clipboard was used";
            Case(block, By.Filter, Goes.Refused, Nothing, Block(0, 3), WithBlock(0, 3));
            Case("the same block", By.FilterBeside, Goes.Refused, Nothing, Block(0, 3), WithBlock(0, 3));
            // The first two rows alike and the last another one: a look at the first rows alone would miss it.
            foreach (By by in new[] { By.Filter, By.FilterBeside }) Case("the same block", by, Goes.Refused, Nothing, Block(0, 3), WithBlock(0, 3), new[] { 3 });
            Case("the same block", By.Filter, Goes.Refused, Nothing, Block(0, 3), WithBlock(0, 3), new[] { 1, 2 });
            Case("the same block, all of it hidden", By.Filter, Goes.In, Nothing, Block(0, 3), WithBlock(0, 3), new[] { 1, 2, 3 });
            Case("the same block", By.Hand, Goes.In, Nothing, Block(0, 3), WithBlock(0, 3));
            Case("the same block", By.Folded, Goes.In, Nothing, Block(0, 3), WithBlock(0, 3));
            Case("a block over the rows 5 and 6, which both show, one of them higher", By.Filter, Goes.In, table => table.DataBodyRange.Rows[6].RowHeight = 40, Block(4, 2), WithBlock(4, 2));
            Case("a block over the rows 4 to 6, one of them higher", By.Filter, Goes.Refused, table => table.DataBodyRange.Rows[6].RowHeight = 40, Block(3, 3), WithBlock(3, 3));
            Case("two blocks: a cell of row 1, which could go in, and then rows 3 to 5 of another column", By.Filter, Goes.Refused, Nothing,
                 (store, read) => store.Write(schema, new[] { Cell(read, 0, "Easting", 301) }.Concat(new[] { 2, 3, 4 }.Select(r => Cell(read, r, "Northing", 400 + r))).ToList()),
                 want => { want[1][At(want, "Easting")] = "301"; foreach (int r in new[] { 2, 3, 4 }) want[r + 1][At(want, "Northing")] = Plain(400d + r); });
            Case("two blocks of several rows: rows 1 and 2, which could go in, and then rows 3 to 5 of another column", By.Filter, Goes.Refused, Nothing,
                 (store, read) => store.Write(schema, new[] { 0, 1 }.Select(r => Cell(read, r, "Easting", 301 + r)).Concat(new[] { 2, 3, 4 }.Select(r => Cell(read, r, "Northing", 400 + r))).ToList()),
                 want => { foreach (int r in new[] { 0, 1 }) want[r + 1][At(want, "Easting")] = Plain(301d + r); foreach (int r in new[] { 2, 3, 4 }) want[r + 1][At(want, "Northing")] = Plain(400d + r); }, new[] { 4 });
            foreach (By by in new[] { By.Filter, By.FilterBeside })
                Case("one hidden row, two cells", by, Goes.In, Nothing, (store, read) => store.Write(schema, new[] { Cell(read, 1, "Easting", 777), Cell(read, 1, "Northing", 778) }),
                     want => { want[2][At(want, "Easting")] = "777"; want[2][At(want, "Northing")] = "778"; });
            Case("two rows added at the end", By.Filter, Goes.In, Nothing, (store, read) => AddAt(store, 6), want => WithTwo(want, 7));
            Case("two rows added in the middle", By.Filter, Goes.Refused, Nothing, (store, read) => AddAt(store, 3), want => WithTwo(want, 4));
            Case("two rows added in the middle", By.Hand, Goes.In, Nothing, (store, read) => AddAt(store, 3), want => WithTwo(want, 4));
            Case("rows 2 and 3 deleted", By.Filter, Goes.Refused, Nothing, Delete, want => want.RemoveRange(2, 2));
            // What Excel does with rows while only another table's filter is on is not known yet: asked here, and not judged.
            Case("two rows added at the end", By.FilterBeside, Goes.NotKnown, Nothing, (store, read) => AddAt(store, 6), want => WithTwo(want, 7));
            Case("two rows added in the middle", By.FilterBeside, Goes.NotKnown, Nothing, (store, read) => AddAt(store, 3), want => WithTwo(want, 4));
            Case("rows 2 and 3 deleted", By.FilterBeside, Goes.NotKnown, Nothing, Delete, want => want.RemoveRange(2, 2));
            Case("a column added: Cap, taken out before", By.Filter, Goes.In, table => table.ListColumns["Cap"].Delete(),
                 (store, read) => store.Write(schema, new[] { new CellWrite(Ref(read.Rows[2]), "Cap", CellValue.Empty, CellValue.FromText("PC9")) }), want =>
            {
                for (int r = 0; r < want.Count; r++) want[r] = want[r].Concat(new[] { r == 0 ? "Cap" : r == 3 ? "PC9" : "" }).ToArray();
            });
            Case("three rows of a column that is not there: Cap, taken out before", By.Filter, Goes.Refused, table => table.ListColumns["Cap"].Delete(),
                 (store, read) => store.Write(schema, Enumerable.Range(0, 3).Select(r => new CellWrite(Ref(read.Rows[r]), "Cap", CellValue.Empty, CellValue.FromText("PC" + r))).ToList()), want =>
            {
                for (int r = 0; r < want.Count; r++) want[r] = want[r].Concat(new[] { r == 0 ? "Cap" : r <= 3 ? "PC" + (r - 1) : "" }).ToArray();
            });
            Asked(schema);
        }

        // What the add-in is asked before an edit of several calls: it goes in whole or not at all. The question itself changes nothing.
        private void Asked(TableSchema schema)
        {
            const string name = "whether the table takes rows now";
            Alone(name, "F", "1g", book =>
            {
                dynamic table = Table((object)book, schema);
                ShowAll((object)table);
                object beside = Beside((object)table);
                string words = WriteOutcome.RowsHidden + ": " + HiddenWords((object)table), taken = WriteOutcome.Written.ToString();
                string All() => Standing((object)table) + Standing(beside) + HiddenOf((object)table);
                bool isSame = true;
                string Answers()
                {
                    if (!(_addin.CellsOfActive() is IRowGate gate)) return "it cannot be asked";
                    string One(bool isAtEnd)
                    {
                        string was = All(), answer = Of(gate.CanChangeRows(schema, isAtEnd));
                        isSame = isSame && All() == was;
                        return answer;
                    }
                    return "anywhere " + One(false) + " | at the end " + One(true);
                }
                Filter((object)table);
                string filtered = Answers();
                ShowAll((object)table);
                ((dynamic)beside).Range.AutoFilter(1, new object[] { "s1", "s3" }, XlFilterValues);
                string other = Answers();
                ShowAll(beside);
                string cleared = Answers(), due = "anywhere " + words + " | at the end " + taken, free = "anywhere " + taken + " | at the end " + taken;
                Check(name, "with a filter, its own or another table's: " + due + "; without: " + free + "; and nothing changed by asking",
                      "with its own: " + filtered + "; with another's: " + other + "; without: " + cleared + "; " + (isSame ? "nothing changed" : "SOMETHING CHANGED"), filtered == due && other == due && cleared == free && isSame);
            });
        }

        // ---- 2: many rows (#2617)

        private void ManyRows()
        {
            TableSchema schema = Schema(Piles);
            dynamic book = Open(Copy("G", "2"));
            dynamic table = Table((object)book, schema);
            dynamic column = table.ListColumns.Add();
            column.Name = "Twice";
            // Excel gives a new column the format of the one beside it. In a column of texts a formula would stay a text.
            column.DataBodyRange.NumberFormat = "General";
            column.DataBodyRange.Formula = "=[@Easting]*2";
            var times = new List<string>();
            for (int turn = 0; turn < 5; turn++)
            {
                int have = Read(schema).BodyRowCount;
                var rows = Enumerable.Range(0, 300).Select(i => NewRow(new Dictionary<string, CellValue>
                {
                    ["Pile"] = CellValue.FromText("R" + turn + "-" + i), ["Type"] = CellValue.FromText("P1"), ["Easting"] = CellValue.FromNumber(i + 0.5), ["Northing"] = CellValue.FromNumber(turn),
                })).ToList();
                var clock = Stopwatch.StartNew();
                WriteResult result = _addin.CellsOfActive().InsertRows(schema, have, rows);
                clock.Stop();
                times.Add(clock.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s");
                int now = (int)table.ListRows.Count;
                if (!Check("300 rows, turn " + (turn + 1), "written; " + (have + 300) + " rows", Of(result) + "; " + now + " rows", result.Outcome == WriteOutcome.Written && now == have + 300)) return;
            }
            Seen("the time", "how long each 300 rows took, on #2617", string.Join(", ", times) + ". Timed from outside Excel, where every call goes between two processes: inside the add-in it is shorter");
            object formulas = table.ListColumns["Twice"].DataBodyRange.HasFormula;
            Check("the calculated column", "a formula in every row", formulas is bool all && all ? "in every row" : "not in every row", formulas is bool yes && yes);
            List<string[]> cells = Cells((object)table);
            int easting = Array.IndexOf(cells[0], "Easting"), twice = Array.IndexOf(cells[0], "Twice"), pile = Array.IndexOf(cells[0], "Pile");
            int wrong = cells.Skip(1).Count(r => !double.TryParse(r[easting], NumberStyles.Any, CultureInfo.InvariantCulture, out double e) || r[twice] != Plain(e * 2));
            Check("its values", "twice the Easting in every row, and an Easting in every row", wrong == 0 ? "in every row" : wrong + " rows are wrong", wrong == 0);
            var added = cells.Skip(3001).Select(r => r[pile] + "=" + r[easting]).ToList();
            var asked = Enumerable.Range(0, 5).SelectMany(t => Enumerable.Range(0, 300).Select(i => "R" + t + "-" + i + "=" + Plain(i + 0.5))).ToList();
            FilledUnderAFilter(schema, (object)table);
            Check("the new rows", "the 1,500 after the 3,000, each with its own name and Easting, in order", added.SequenceEqual(asked) ? "they are" : added.Count + " rows, or in another order", added.SequenceEqual(asked));
        }

        // A fill of one column over 3,000 rows, of which a filter hides half: refused with nothing changed, and how long that takes (#2697). Run on its own copy.
        private void FilledUnderAFilter(TableSchema schema, object like)
        {
            dynamic book = Open(Copy("G", "2f"));
            dynamic table = Table((object)book, schema);
            object[] keep = Cells((object)table).Skip(1).Select(r => r[0]).Where((_, i) => i % 2 == 0).Cast<object>().ToArray();
            table.Range.AutoFilter(1, keep, XlFilterValues);
            TableSnapshot read = Read(schema);
            List<string[]> want = Cells((object)table);
            const string due = "3000 rows, every second one hidden, and the add-in reads 3000";
            string sentence = HiddenWords((object)table);
            int[] second = Enumerable.Range(1, 1500).Select(r => 2 * r).ToArray();
            string Showing()
            {
                int rows = (int)table.ListRows.Count;
                int[] hidden = Enumerable.Range(1, rows).Where(r => (bool)table.DataBodyRange.Rows[r].EntireRow.Hidden).ToArray();
                return rows + " rows, " + (hidden.SequenceEqual(second) ? "every second one hidden" : hidden.Length + " hidden, and not every second one") + ", and the add-in reads " + read.Rows.Count;
            }
            string before = Showing();
            if (!Check("the filter for that", due, before, before == due)) { book.Close(false); return; }
            var clock = Stopwatch.StartNew();
            WriteResult result = _addin.CellsOfActive().Write(schema, read.Rows.Select((row, i) => new CellWrite(Ref(row), "Northing", row["Northing"], CellValue.FromNumber(i + 1.25))).ToList());
            clock.Stop();
            string after = Showing();
            ShowAll((object)table);
            string differ = Differ(want, Cells((object)table));
            Check("one column filled over 3,000 rows, every second one hidden by a filter", "refused: \"" + sentence + "\", with nothing changed and the same rows hidden", Of(result) + (differ == null ? "; nothing changed" : "; " + differ) + "; " + after + "; "
                + clock.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s from outside Excel", result.Outcome == WriteOutcome.RowsHidden && result.Detail == sentence && differ == null && after == due);
            book.Close(false);
        }

        // ---- hidden: what Excel answers about hidden rows, and where an array over them goes (#2697)

        private static string Answer(Func<object> ask)
        {
            try
            {
                object answer = ask();
                return answer == null ? "nothing" : answer is DBNull ? "DBNull" : answer.GetType().Name + " " + Plain(answer);
            }
            catch (Exception e) when (!(e is StopException)) { return "REFUSED, " + e.GetType().Name + " 0x" + e.HResult.ToString("X8"); }
        }

        // What the run of 2026-12-29 left open (its answers are on #1956). Questions to Excel: none is judged.
        private void HiddenRows()
        {
            TableSchema schema = Schema(Piles);
            foreach (bool isFiltered in new[] { false, true })
            {
                string name = "a hidden column inside a block of three rows that all show; " + (isFiltered ? "a filter hides row 5" : "no filter");
                Alone(name, "F", "hidden", book =>
                {
                    dynamic table = Table((object)book, schema), sheet = table.Parent;
                    ShowAll((object)table);
                    int left = (int)table.ListColumns["Easting"].Index;
                    dynamic body = table.DataBodyRange;
                    if (isFiltered) Filter((object)table, new[] { 5 });
                    body.Columns[left + 1].EntireColumn.Hidden = true;
                    dynamic block = sheet.Range[body.Cells[1, left], body.Cells[3, left + 2]];
                    string mode = Answer(() => sheet.FilterMode);
                    string taken = Answer(() => { block.Value2 = new object[,] { { 11.0, 12.0, 13.0 }, { 21.0, 22.0, 23.0 }, { 31.0, 32.0, 33.0 } }; return "taken"; });
                    string has = Answer(() => string.Join("/", Enumerable.Range(1, 3).Select(r => string.Join(",", Enumerable.Range(left, 3).Select(k => Plain((object)body.Cells[r, k].Value2))))));
                    Seen(name, "where an array over it goes; right is 11,12,13/21,22,23/31,32,33", "FilterMode: " + mode + "; the array: " + taken + "; it holds: " + has);
                });
            }

            // Excel's own answer to rows while only another table's filter is on: the add-in's calls of step 1 may be refused before they reach it.
            // The places are those of step 1: two rows before the fourth, and the second and third deleted, the lower first.
            foreach (var call in new (string What, Action<dynamic> Do)[]
            {
                ("a row added at 4", t => t.ListRows.Add(4)), ("rows added at 4 and then at 5", t => { t.ListRows.Add(4); t.ListRows.Add(5); }), ("a row added at the end", t => t.ListRows.Add()),
                ("row 2 deleted, a hidden one", t => t.ListRows[2].Delete()), ("row 3 deleted, one that shows", t => t.ListRows[3].Delete()), ("row 3 and then row 2 deleted", t => { t.ListRows[3].Delete(); t.ListRows[2].Delete(); }),
            })
            {
                string name = "Excel itself, with another table's filter on: " + call.What;
                Alone(name, "F", "hidden", book =>
                {
                    dynamic table = Table((object)book, schema);
                    Cover cover = Hide((object)table, By.FilterBeside, SecondAndFourth);
                    string Names(object of) => string.Join(",", Cells(of).Skip(1).Select(r => r[0].Length == 0 ? "-" : r[0]));
                    string was = Names((object)table) + " beside " + Names(cover.Beside);
                    string answer = Answer(() => { call.Do(table); return "taken"; });
                    Seen(name, "whether it takes it, and what the two tables hold then", "before: " + was + "; " + answer + "; after: " + Names((object)table) + " beside " + Names(cover.Beside));
                });
            }

            // Whether the sheet speaks for all of its tables, wherever the selection is.
            foreach (bool isMine in new[] { true, false })
            {
                string name = "the sheet's FilterMode, with " + (isMine ? "the table" : "another table beside it") + " filtered and the selection in each place";
                Alone(name, "F", "hidden", book =>
                {
                    dynamic mine = Table((object)book, schema), on = mine.Parent;
                    ShowAll((object)mine);
                    object side = Beside((object)mine);
                    on.Activate();
                    if (isMine) Filter((object)mine);
                    else ((dynamic)side).Range.AutoFilter(1, new object[] { "s1", "s3" }, XlFilterValues);
                    var told = new List<string>();
                    foreach (var place in new (string Name, object Cell)[] { ("the table", mine.Range.Cells[1, 1]), ("the other table", ((dynamic)side).Range.Cells[1, 1]), ("an empty cell", on.Cells[200, 1]) })
                        told.Add("in " + place.Name + ": " + Answer(() => { ((dynamic)place.Cell).Select(); return on.FilterMode; }));
                    Seen(name, "whether it is on wherever the selection is", string.Join("; ", told));
                });
            }

            Alone("a protected sheet, filtered before", "F", "hidden", book =>
            {
                dynamic safe = Table((object)book, schema);
                ShowAll((object)safe);
                Filter((object)safe);
                safe.Parent.Protect();
                Seen("a protected sheet, filtered before", "whether it answers there what the add-in asks", "FilterMode: " + Answer(() => safe.Parent.FilterMode) + "; row 1 hidden: " + Answer(() => safe.DataBodyRange.Cells[1, 1].EntireRow.Hidden)
                    + "; row 2 hidden: " + Answer(() => safe.DataBodyRange.Cells[2, 1].EntireRow.Hidden));
            });
        }

        // ---- rows: the first row of an empty table (#2956)

        // An empty table shows one blank row, and in case C5 the add-in's own came below it. This asks Excel which call makes a row of the blank one: none of it is judged.
        private void FirstRowOfAll()
        {
            TableSchema own = With(LegalOwner);
            dynamic added = null;
            void Ask(string name, params (string What, Action<dynamic> Do)[] calls) => Alone(name, "C", "rows", book =>
            {
                added = null;
                dynamic table = Table((object)book, own);
                if (Cells((object)table)[0].Contains(LegalOwner)) table.ListColumns[LegalOwner].Delete();
                while ((int)table.ListRows.Count > 0) table.ListRows[1].Delete();
                string Told(Func<string> ask) { try { return ask(); } catch (Exception e) when (!(e is StopException)) { return "NOT READ, " + e.GetType().Name + " 0x" + e.HResult.ToString("X8"); } }
                string Place(string of, object range) => range == null ? "no " + of : of + " " + (string)((dynamic)range).Address;
                string Now() => Told(() => ((int)table.ListRows.Count).ToString(CultureInfo.InvariantCulture)) + " row(s), " + Told(() => Place("body", (object)table.DataBodyRange)) + ", "
                                + Told(() => Place("blank row", (object)table.InsertRowRange))
                                + Told(() => (int)table.ListRows.Count == 0 ? "" : ", rows: " + string.Join(" / ", Cells((object)table).Skip(1).Take(3).Select(r => string.Join("", r.Where(v => v.Length > 0).DefaultIfEmpty("empty")))));
                var told = new List<string> { "at first " + Now() };
                foreach (var call in calls)
                {
                    string answer = "";
                    try { call.Do(table); }
                    catch (Exception e) when (!(e is StopException)) { answer = " REFUSED, " + (e is InvalidOperationException ? e.Message : e.GetType().Name + " 0x" + e.HResult.ToString("X8")); }
                    told.Add(call.What + answer + ": " + Now());
                }
                Seen(name, "how many rows Excel counts after each call", string.Join("; ", told));
            });
            // The row that Add itself gives, as the add-in takes it: not the first of the table, which may be another one.
            (string, Action<dynamic>) add = ("the column added", t => t.ListColumns.Add()), row = ("a row added at the end", t => added = t.ListRows.Add());
            // The run of 2026-12-29: the plain calls gave one row, and the add-in's own way two. What they did not do is set the three switches around a write, and write a value.
            CellValue owner = CellValue.FromText(own.Columns.First(c => c.Header == LegalOwner).Choices.First());
            (string, Action<dynamic>) Own(Func<object, string> header, CellValue value) => ("the add-in's row", t =>
            {
                WriteResult result = _addin.CellsOfActive().InsertRows(own, 0, new[] { NewRow(new Dictionary<string, CellValue> { [header((object)t)] = value }) });
                if (result.Outcome != WriteOutcome.Written) throw new InvalidOperationException(Of(result));
            });
            Ask("the add-in's own row, with a column that is not there", Own(_ => LegalOwner, owner));
            Ask("the add-in's own row, with no new column", Own(t => Cells(t)[0][0], CellValue.FromText("first")));
            (string, Action<dynamic>) value27 = ("a value in its last cell", t =>
            {
                if (added == null) throw new InvalidOperationException("no row came to write into");
                added.Range.Cells[1, (int)t.ListColumns.Count].Value2 = "'x";
            });
            Ask("a row and its value, no switch", row, value27);
            Ask("a column, a row and its value, no switch", add, row, value27);
            // The add-in turns these three off around its write, and back to what they were.
            var switches = new (string Name, Func<bool> Get, Action<bool> Set)[]
            {
                ("the screen's updating", () => (bool)App.ScreenUpdating, on => App.ScreenUpdating = on), ("events", () => (bool)App.EnableEvents, on => App.EnableEvents = on),
                ("Excel's messages", () => (bool)App.DisplayAlerts, on => App.DisplayAlerts = on),
            };
            foreach (var off in switches.Select(one => new[] { one }).Concat(new[] { switches }))
            {
                bool[] were = off.Select(_ => true).ToArray();
                string name = string.Join(" and ", off.Select(one => one.Name)) + " off", read = Answer(() => { for (int i = 0; i < off.Length; i++) were[i] = off[i].Get(); return "read"; });
                if (read != "String read")
                {
                    Seen("a column, a row and its value, with " + name, "whether the switches can be read", read);
                    continue;
                }
                void Back()
                {
                    for (int i = 0; i < off.Length; i++)
                    {
                        int at = i;
                        string back = Answer(() => { off[at].Set(were[at]); return "back"; });
                        if (back != "String back") Seen(off[at].Name, "whether it goes back to what it was", back);
                    }
                }
                try { Ask("a column, a row and its value, with " + name, (name, t => { foreach (var one in off) one.Set(false); }), add, row, value27, ("back as they were", t => Back())); }
                finally { Back(); }
            }
        }

        // ---- 3: a new column (#2678)

        private enum Comes { Last, NoRoom, Locked }

        private void NewColumn()
        {
            TableSchema schema = With(LegalOwner);
            string Choice(string header, bool isLast) { var words = With(header).Columns.First(c => c.Header == header).Choices; return isLast ? words.Last() : words.First(); }
            void Case(string name, string header, CellValue value, Comes comes, Action<dynamic, dynamic> before, bool isInsert = false)
            {
                TableSchema own = With(header);
                ColumnDraft look = TableSheetDraft.For(own).Columns.First(c => c.Header == header);
                dynamic book = Open(Copy("C", "3"));
                dynamic table = Table((object)book, own), sheet = table.Parent;
                if (Cells((object)table)[0].Contains(header)) table.ListColumns[header].Delete();
                int columns = (int)table.ListColumns.Count;
                string area = table.Range.Address;
                before(sheet, table);
                // Excel may take what is written beside a table into it. It goes out again, with its cells where they are: it is the user's own.
                if ((int)table.ListColumns.Count != columns) table.Resize(sheet.Range[area]);
                List<string[]> was = Cells((object)table);
                string beside = Beside((object)sheet, (int)table.Range.Column + columns), totals = Totals((object)table, columns);
                TableSnapshot read = Read(own);
                ITableStore store = _addin.CellsOfActive();
                WriteResult result = isInsert ? store.InsertRows(own, 0, new[] { NewRow(new Dictionary<string, CellValue> { [header] = value }) })
                                              : store.Write(own, new[] { new CellWrite(Ref(read.Rows[0]), header, CellValue.Empty, value) });
                List<string[]> now = Cells((object)table);
                string seen = Of(result), wrong = null;
                void Wrong(string what) => wrong = wrong == null ? what : wrong + "; " + what;

                if (comes == Comes.Last)
                {
                    if (result.Outcome != WriteOutcome.Written || now[0].Length != columns + 1) Wrong("it did not come");
                    else
                    {
                        string looks = Looks((object)table, look, out string seenLooks);
                        seen += "; last column \"" + now[0].Last() + "\", value \"" + now[1].Last() + "\", " + seenLooks;
                        if (now[0].Last() != header) Wrong("it is not the last column");
                        if (now[1].Last() != value.Text) Wrong("the value is not in its row");
                        if (looks != null) Wrong(looks);
                        string other = isInsert ? (now.Count != 2 ? now.Count - 1 + " rows" : now[1].Take(columns).All(c => c.Length == 0) ? null
                                                              : "the new row holds too: " + string.Join(", ", Enumerable.Range(0, columns).Where(c => now[1][c].Length > 0).Select(c => now[0][c] + " = " + now[1][c])))
                                                : Differ(was, now.Select(r => r.Take(columns).ToArray()).ToList());
                        if (other != null) Wrong("other cells changed: " + other);
                    }
                }
                else
                {
                    if (result.Outcome != (comes == Comes.Locked ? WriteOutcome.Locked : WriteOutcome.NoColumn)) Wrong("another answer was due");
                    string sentence = comes == Comes.Locked ? "The sheet '" + (string)sheet.Name + "' is protected."
                        : "The column '" + header + "' has no room on the sheet '" + (string)sheet.Name + "': something stands to the right of the table, or the sheet ends there. Make room, then try again.";
                    if (result.Detail != sentence) Wrong("the sentence is not: " + sentence);
                    string changed = Differ(was, now);
                    if (changed != null) Wrong("refused, and changed: " + changed);
                }
                if (Beside((object)sheet, (int)table.Range.Column + columns + (now[0].Length - columns)) != beside) Wrong("what stood beside the table is not the same");
                if (Totals((object)table, columns) != totals) Wrong("the row of totals is not the same");

                // The next edit goes on, whatever came of this one: on a protected sheet once it is free.
                if (comes == Comes.Locked) sheet.Unprotect();
                TableSnapshot again = Read(own);
                if (again.Rows.Count == 0)
                {
                    Check(name, "a row to go on with", seen + (wrong == null ? "" : ". WRONG: " + wrong) + "; the table has no row, so there is no next edit", false);
                    book.Close(false);
                    return;
                }
                string plain = PlainColumn(own, again, header);
                WriteResult then = _addin.CellsOfActive().Write(own, new[] { new CellWrite(Ref(again.Rows[0]), plain, again.Rows[0][plain], CellValue.FromText("next")) });
                List<string[]> last = Cells((object)table);
                if (then.Outcome != WriteOutcome.Written || last[1][Array.IndexOf(last[0], plain)] != "next") Wrong("the next edit did not go on");
                Check(name, (comes == Comes.Last ? "it comes last, with its name, format, list and width, and the value in its row; nothing else changed"
                                                 : comes == Comes.NoRoom ? "refused: \"… has no room on the sheet …\", with nothing changed" : "refused: \"The sheet … is protected.\", with nothing changed") + ". The next edit goes on",
                      seen + "; next edit: " + Of(then) + (wrong == null ? "" : ". WRONG: " + wrong), wrong == null);
                book.Close(false);
            }
            CellValue owner = CellValue.FromText(Choice(LegalOwner, false));
            Case("C1 as it is", LegalOwner, owner, Comes.Last, (_, __) => { });
            Case("C2 a list to the right", LegalOwner, owner, Comes.NoRoom, (sheet, table) =>
            {
                int row = (int)table.Range.Row, column = (int)table.Range.Column + (int)table.ListColumns.Count;
                for (int r = 0; r < 3; r++) sheet.Cells[row + r, column].Value2 = "mine " + r;
            });
            Case("C3 a taller table to the right, one column off", LegalOwner, owner, Comes.NoRoom, (sheet, table) =>
            {
                int row = (int)table.Range.Row, column = (int)table.Range.Column + (int)table.ListColumns.Count + 1;
                sheet.Cells[row, column].Value2 = "Mine";
                for (int r = 1; r < 9; r++) sheet.Cells[row + r, column].Value2 = r;
                sheet.ListObjects.Add(1, sheet.Range[sheet.Cells[row, column], sheet.Cells[row + 8, column]], Type.Missing, 1).Name = "MyOwnTable";
            });
            Case("C4 a row of totals", LegalOwner, owner, Comes.Last, (_, table) => table.ShowTotals = true);
            Case("C5 no row in the table", LegalOwner, owner, Comes.Last, (_, table) => { while ((int)table.ListRows.Count > 0) table.ListRows[1].Delete(); }, isInsert: true);
            Case("C6 merged cells to the right", LegalOwner, owner, Comes.NoRoom, (sheet, table) =>
            {
                int row = (int)table.Range.Row, column = (int)table.Range.Column + (int)table.ListColumns.Count;
                dynamic merged = sheet.Range[sheet.Cells[row, column], sheet.Cells[row + 1, column + 1]];
                merged.Merge();
                merged.Cells[1, 1].Value2 = "merged";
            });
            Case("C7 filtered, with its row hidden", LegalOwner, owner, Comes.Last, (_, table) =>
            {
                table.Range.AutoFilter(1, "nothing is called this");
                if (!(bool)table.DataBodyRange.Rows[1].EntireRow.Hidden) throw new InvalidOperationException("C7's filter hides nothing, so the case would say nothing.");
            });
            Case("C8 protected sheet", LegalOwner, owner, Comes.Locked, (sheet, _) => sheet.Protect());
            Case("C9 a unit chosen where its column lacks", UnitColumn, CellValue.FromText(Choice(UnitColumn, true)), Comes.Last, (_, __) => { });
        }

        // The new column's look in Excel, against what the product says of it. Null where it is right.
        private static string Looks(object of, ColumnDraft look, out string seen)
        {
            dynamic table = of, column = table.ListColumns[(int)table.ListColumns.Count], cell = column.DataBodyRange.Cells[1, 1];
            string format = cell.NumberFormat, list = null;
            int kind = 0, style = 0;
            bool isDropped = false;
            // A cell with no rule has no Formula1: Excel answers that with an error.
            try { kind = (int)cell.Validation.Type; style = (int)cell.Validation.AlertStyle; list = ((string)cell.Validation.Formula1).Replace(';', ','); isDropped = (bool)cell.Validation.InCellDropdown; }
            catch (COMException) { }
            double width = (double)column.Range.ColumnWidth, wide = look.Width ?? 0;
            if (look.Width == null)
            {
                // The product fits it to its header: Excel is asked for the same again.
                column.Range.Cells[1, 1].Columns.AutoFit();
                wide = (double)column.Range.ColumnWidth;
            }
            seen = "format " + format + ", list " + (list ?? "none") + ", width " + Plain(width);
            var wrong = new List<string>();
            if (format != (look.NumberFormat ?? "General")) wrong.Add("the format is not " + (look.NumberFormat ?? "General"));
            if (list != look.ChoiceList?.Replace(';', ',')) wrong.Add("the list is not " + (look.ChoiceList ?? "none"));
            else if (list != null && (kind != 3 || style != 2 || !isDropped)) wrong.Add("the list is not one that warns and drops down");
            // A header of more than one word folds, and Excel fits such a one to the width that it has at the time: a second fit gives another width.
            double off = look.Width == null && (bool)column.Range.Cells[1, 1].WrapText ? 1.5 : 0.3;
            if (Math.Abs(width - wide) > off) wrong.Add("the width is not " + Plain(wide));
            return wrong.Count == 0 ? null : string.Join("; ", wrong);
        }

        // A column for the next edit: any text goes into it.
        internal static string PlainColumn(TableSchema table, TableSnapshot has, string not) =>
            table.Columns.First(c => c.Header != not && !table.KeyHeaders.Contains(c.Header) && (c.Choices == null || c.Choices.Count == 0) && c.Type == ColumnType.Text && has.Headers.Contains(c.Header)).Header;

        // What the user has from this column on: every value and merge, each with its own place.
        private static string Beside(object on, int left)
        {
            dynamic sheet = on;
            var found = new List<string>();
            for (int r = 1; r < 18; r++)
                for (int c = left; c < left + 6; c++)
                {
                    dynamic cell = sheet.Cells[r, c];
                    string text = Plain((object)cell.Value2);
                    if (text.Length > 0 || (bool)cell.MergeCells) found.Add(r + "/" + c + " " + (string)cell.MergeArea.Address + " " + text);
                }
            return string.Join("|", found);
        }

        private static string Totals(object of, int columns)
        {
            dynamic table = of;
            if (!(bool)table.ShowTotals) return null;
            return string.Join("|", Enumerable.Range(1, columns).Select(c => Plain((object)table.TotalsRowRange.Cells[1, c].Formula)));
        }

        // ---- 4: a calculated column

        private void Calculated()
        {
            TableSchema schema = Schema(Piles);
            dynamic book = Open(Copy("B", "4"));
            dynamic table = Table((object)book, schema);
            int have = Read(schema).BodyRowCount;
            if (!Check("the table", "at least three piles, so that one can be typed over", have + " piles", have >= 3)) return;
            dynamic column = table.ListColumns.Add();
            column.Name = "Sum";
            column.DataBodyRange.Formula = "=[@Easting]+[@Northing]";
            column.DataBodyRange.Cells[2, 1].Value2 = 12345;
            string Column(string name) => string.Join(", ", Enumerable.Range(1, (int)table.ListRows.Count).Select(r => { dynamic c = table.ListColumns[name].DataBodyRange.Cells[r, 1]; return (bool)c.HasFormula ? (string)c.Formula : "\"" + Plain((object)c.Value2) + "\""; }));
            string was = Column("Sum");
            WriteResult result = _addin.CellsOfActive().InsertRows(schema, have, new[] { NewRow(new Dictionary<string, CellValue>
                { ["Pile"] = CellValue.FromText("N1"), ["Type"] = CellValue.FromText("P1"), ["Easting"] = CellValue.FromNumber(2), ["Northing"] = CellValue.FromNumber(3) }) });
            string now = Column("Sum");
            Check("a row added after one cell was typed over", "written, and the rows that were there keep what they had", Of(result) + "; before: " + was + "; now: " + now,
                  result.Outcome == WriteOutcome.Written && now.StartsWith(was + ", ", StringComparison.Ordinal));
            Seen("the new row then", "whether Excel fills it", now.Substring(now.LastIndexOf(", ", StringComparison.Ordinal) + 2));
            table.ListColumns["Sum"].DataBodyRange.Cells[2, 1].Formula = "=[@Easting]*3";
            Seen("another formula entered in the typed cell of that column", "whether Excel fills the rest of the column", Column("Sum"));
            dynamic second = table.ListColumns.Add();
            second.Name = "Later";
            second.DataBodyRange.Cells[1, 1].Formula = "=[@Easting]*3";
            Seen("one formula entered in an empty column", "whether Excel fills the rest of it", Column("Later"));
        }
    }
}
