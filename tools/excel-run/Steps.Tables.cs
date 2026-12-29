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

        // Every pile but the second and the fourth.
        private static void Filter(object of)
        {
            dynamic table = of;
            object[] keep = Cells((object)table).Skip(1).Select(r => r[0]).Where((_, i) => i != 1 && i != 3).Cast<object>().ToArray();
            table.Range.AutoFilter(1, keep, XlFilterValues);
        }

        // What the filter has to be for the step to say anything: six rows, of which two are hidden.
        private static string FilterIsWrong(object of)
        {
            dynamic table = of;
            int rows = (int)table.ListRows.Count;
            string hidden = string.Join(", ", Enumerable.Range(1, rows).Where(r => (bool)table.DataBodyRange.Rows[r].EntireRow.Hidden));
            return rows == 6 && hidden == "2, 4" ? null : rows + " rows, and the filter hides: " + (hidden.Length == 0 ? "none" : hidden);
        }

        // ---- 1: a filtered table (#2697)

        private void Filtered()
        {
            TableSchema schema = Schema(Piles);
            void Case(string name, Action<dynamic> before, Func<ITableStore, TableSnapshot, WriteResult> write, Action<List<string[]>> expected)
            {
                dynamic book = Open(Copy("F", "1"));
                dynamic table = Table((object)book, schema);
                ShowAll((object)table);
                before(table);
                Filter((object)table);
                List<string[]> want = Cells((object)table);
                TableSnapshot read = Read(schema);
                string not = FilterIsWrong((object)table) ?? (read.Rows.Count == 6 && read.BodyRowCount == 6 ? null : "the add-in reads " + read.Rows.Count + " rows of " + read.BodyRowCount);
                if (not != null) Check(name, "six rows, of which the filter hides 2 and 4", not, false);
                else
                {
                    WriteResult result = write(_addin.CellsOfActive(), read);
                    expected(want);
                    ShowAll((object)table);
                    string differ = Differ(want, Cells((object)table));
                    Check(name, "written with the rows 2 and 4 hidden: every value in its own row, no other row changed", Of(result) + (differ == null ? "; every row as it should be" : "; " + differ),
                          result.Outcome == WriteOutcome.Written && differ == null);
                }
                book.Close(false);
            }
            int At(List<string[]> rows, string header) => Array.IndexOf(rows[0], header);
            CellWrite Cell(TableSnapshot read, int row, string header, double value) => new CellWrite(Ref(read.Rows[row]), header, read.Rows[row][header], CellValue.FromNumber(value));

            Case("a block of 3 rows and 2 columns over rows 1 to 3, by the write that a paste comes to; no clipboard was used", _ => { },
                 (store, read) => store.Write(schema, Enumerable.Range(0, 3).SelectMany(r => new[] { Cell(read, r, "Easting", 101 + r), Cell(read, r, "Northing", 201 + r) }).ToList()),
                 want => { for (int r = 0; r < 3; r++) { want[r + 1][At(want, "Easting")] = Plain(101d + r); want[r + 1][At(want, "Northing")] = Plain(201d + r); } });
            Case("one hidden row", _ => { }, (store, read) => store.Write(schema, new[] { Cell(read, 1, "Easting", 777) }), want => want[2][At(want, "Easting")] = "777");
            Case("two rows added in the middle", _ => { }, (store, read) => store.InsertRows(schema, 3, new[] { "N1", "N2" }.Select(k => NewRow(new Dictionary<string, CellValue>
                 { ["Pile"] = CellValue.FromText(k), ["Type"] = CellValue.FromText("P1"), ["Easting"] = CellValue.FromNumber(5) })).ToList()), want =>
            {
                foreach (string key in new[] { "N2", "N1" })
                {
                    var row = Enumerable.Repeat("", want[0].Length).ToArray();
                    row[At(want, "Pile")] = key;
                    row[At(want, "Type")] = "P1";
                    row[At(want, "Easting")] = "5";
                    want.Insert(4, row);
                }
            });
            Case("rows 2 and 3 deleted", _ => { }, (store, read) => store.DeleteRows(schema, new[] { Ref(read.Rows[1]), Ref(read.Rows[2]) }), want => want.RemoveRange(2, 2));
            KindsOfWrites();
            Case("a column added: Cap, taken out before", table => table.ListColumns["Cap"].Delete(),
                 (store, read) => store.Write(schema, new[] { new CellWrite(Ref(read.Rows[2]), "Cap", CellValue.Empty, CellValue.FromText("PC9")) }), want =>
            {
                for (int r = 0; r < want.Count; r++) want[r] = want[r].Concat(new[] { r == 0 ? "Cap" : r == 3 ? "PC9" : "" }).ToArray();
            });
        }

        // What Excel itself does with each kind of write under a filter that hides the rows 2 and 4 of six: not the add-in's calls, but what they rest on (#2697).
        private void KindsOfWrites()
        {
            void Kind(string name, string header, Action<dynamic, dynamic> write, Func<dynamic, string> each)
            {
                dynamic book = Open(Copy("F", "1k"));
                dynamic table = Table((object)book, Schema(Piles));
                ShowAll((object)table);
                Filter((object)table);
                dynamic body = table.ListColumns[header].DataBodyRange;
                write(table.Parent, body);
                ShowAll((object)table);
                Seen(name, "what each of the six rows has then", string.Join(", ", Enumerable.Range(1, 6).Select(r => r + ": " + each(body.Cells[r, 1]))));
                book.Close(false);
            }
            string Value(dynamic cell) => Plain((object)cell.Value2);
            Kind("one value given to all six rows at once", "Easting", (_, body) => body.Value2 = 5, Value);
            Kind("one formula given to all six rows at once", "Easting", (_, body) => body.FormulaR1C1 = "=ROW()", Value);
            Kind("one format given to all six rows at once", "Easting", (_, body) => body.NumberFormat = "0.0", c => (string)c.NumberFormat);
            Kind("one list given to all six rows at once", "Easting", (_, body) => { body.Validation.Delete(); body.Validation.Add(3, 2, Type.Missing, "1,2", Type.Missing); }, c => { try { return (string)c.Validation.Formula1; } catch (COMException) { return "none"; } });
            Kind("two cells of the hidden row 2 by one array: Easting, with Northing beside it", "Easting", (sheet, body) => sheet.Range[body.Cells[2, 1], body.Cells[2, 2]].Value2 = new object[,] { { 71.0, 72.0 } }, c => Value(c) + "/" + Value(c.Offset[0, 1]));
            Kind("an array over the rows 1 to 3", "Easting", (sheet, body) => sheet.Range[body.Cells[1, 1], body.Cells[3, 1]].Value2 = new object[,] { { 81.0 }, { 82.0 }, { 83.0 } }, Value);

            // The way that the mend takes: the hidden rows of a block are shown for the moment of one write, and hidden again. The filter stays on all the while.
            void Shown(string name, Action<dynamic, dynamic> act)
            {
                dynamic book = Open(Copy("F", "1s"));
                dynamic table = Table((object)book, Schema(Piles)), sheet = table.Parent;
                ShowAll((object)table);
                Filter((object)table);
                string Hidden() => string.Join(",", Enumerable.Range(1, (int)table.ListRows.Count).Where(r => (bool)table.DataBodyRange.Rows[r].EntireRow.Hidden));
                string Mode() => "hidden " + (Hidden().Length == 0 ? "none" : Hidden()) + ", filter " + ((bool)table.AutoFilter.FilterMode ? "on" : "off");
                var told = new List<string> { "at first " + Mode() };
                void Do(string what, Action one) { try { one(); told.Add(what + ": " + Mode()); } catch (COMException e) { told.Add(what + " REFUSED 0x" + e.HResult.ToString("X8") + ": " + Mode()); } }
                Do("shown", () => table.DataBodyRange.Rows["1:3"].EntireRow.Hidden = false);
                Do(name, () => act(sheet, table));
                Do("hidden again", () => { table.DataBodyRange.Rows[2].EntireRow.Hidden = true; });
                List<string[]> cells = Cells((object)table);
                int easting = Array.IndexOf(cells[0], "Easting"), pile = Array.IndexOf(cells[0], "Pile");
                string rows = string.Join(", ", cells.Skip(1).Select(r => r[pile] + "=" + r[easting]));
                Do("filter cleared", () => ShowAll((object)table));
                Seen("rows shown for a moment, then " + name, "whether Excel takes it, and what stands where", string.Join("; ", told) + "; rows: " + rows);
                book.Close(false);
            }
            Shown("an array over the rows 1 to 3", (sheet, table) => { dynamic body = table.ListColumns["Easting"].DataBodyRange; sheet.Range[body.Cells[1, 1], body.Cells[3, 1]].Value2 = new object[,] { { 81.0 }, { 82.0 }, { 83.0 } }; });
            Shown("a row added at 3", (_, table) => table.ListRows.Add(3));
            Shown("a row added at the end", (_, table) => table.ListRows.Add());
            Shown("row 3 deleted", (_, table) => table.ListRows[3].Delete());
            Shown("nothing but that all rows are shown, and a row added at 3", (_, table) => { table.DataBodyRange.EntireRow.Hidden = false; table.ListRows.Add(3); });
            Shown("nothing but that all rows are shown, and row 3 deleted", (_, table) => { table.DataBodyRange.EntireRow.Hidden = false; table.ListRows[3].Delete(); });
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

        // A fill of one column over 3,000 rows, of which a filter hides half: right in every row, and how long it takes (#2697). Run on its own copy.
        private void FilledUnderAFilter(TableSchema schema, object like)
        {
            dynamic book = Open(Copy("G", "2f"));
            dynamic table = Table((object)book, schema);
            object[] keep = Cells((object)table).Skip(1).Select(r => r[0]).Where((_, i) => i % 2 == 0).Cast<object>().ToArray();
            table.Range.AutoFilter(1, keep, XlFilterValues);
            TableSnapshot read = Read(schema);
            List<string[]> want = Cells((object)table);
            int northing = Array.IndexOf(want[0], "Northing");
            for (int r = 1; r < want.Count; r++) want[r][northing] = Plain(r + 0.25);
            var clock = Stopwatch.StartNew();
            WriteResult result = _addin.CellsOfActive().Write(schema, read.Rows.Select((row, i) => new CellWrite(Ref(row), "Northing", row["Northing"], CellValue.FromNumber(i + 1.25))).ToList());
            clock.Stop();
            ShowAll((object)table);
            string differ = Differ(want, Cells((object)table));
            Check("one column filled over 3,000 rows, every second one hidden by a filter", "written, every value in its own row", Of(result) + (differ == null ? "; every row as it should be" : "; " + differ) + "; "
                + clock.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s from outside Excel", result.Outcome == WriteOutcome.Written && differ == null);
            book.Close(false);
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
