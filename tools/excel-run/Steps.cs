using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.excelrun
{
    /// <summary>The hidden steps of the list on #1956: 1 to 7, and 23 last. 0 makes in Excel what only Excel can make in the copies D, E and F.</summary>
    internal sealed class Steps
    {
        internal const string LegalOwner = "Legal owner", UnitColumn = "Bar projection unit";
        private const string Piles = "Piles", Types = "PileTypes";
        private const int XlFilterValues = 7, XlPdf = 0, XlUp = -4162;

        private readonly string _copies, _work;
        private readonly Report _report;
        private readonly HiddenExcel _excel;
        private readonly AddIn _addin;
        private readonly List<string> _events = new List<string>();
        private readonly Dictionary<string, string> _hashes = new Dictionary<string, string>();
        private int _made;

        private dynamic App => _excel.App;

        internal static int Run(string step, string copies)
        {
            var all = new (string Name, int Seconds, Action<Steps> Do)[]
            {
                ("0", 120, s => s.Variants()), ("1", 180, s => s.Filtered()), ("2", 600, s => s.ManyRows()), ("3", 420, s => s.NewColumn()), ("4", 120, s => s.Calculated()),
                ("5", 180, s => s.PrintedFile()), ("6", 900, s => s.PrintedInWorkbook()), ("7", 240, s => s.Saves()), ("23", 240, s => s.ReadOnly()),
            };
            var asked = step == "all" ? all : all.Where(s => s.Name == step).ToArray();
            if (asked.Length == 0) throw new StopException("There is no step " + step + " here: 0 to 7, 23, or all.");
            if (!File.Exists(Path.Combine(copies, "A.xlsx"))) throw new StopException("These are no copies: " + copies);
            var report = new Report(copies, step);
            Console.WriteLine(report.File_);
            HiddenExcel excel = null;
            try
            {
                excel = HiddenExcel.Start(Path.Combine(copies, Prepare.Made, Prepare.Starter));
                report.Note("Excel " + excel.App.Version + " build " + excel.App.Build + ", process " + excel.Id + ", in safe mode, on a hidden desktop. The add-in's code ran from outside it.");
                using (var addin = new AddIn((object)excel.App, line => report.Note("Logged by the add-in: " + line)))
                {
                    var steps = new Steps(copies, report, excel, addin);
                    foreach (var one in asked)
                    {
                        excel.Limit("step " + one.Name, one.Seconds);
                        try { one.Do(steps); }
                        catch (Exception e) when (!(e is StopException))
                        {
                            excel.MustLive();
                            // A fault of the program or of one step: the next ones stand on copies of their own.
                            report.Case(one.Name, "the step itself", "it runs to its end", e.GetType().Name + ": " + e.Message + " at " + (e.StackTrace ?? "").Split('\n').FirstOrDefault()?.Trim(), false);
                        }
                        excel.MustLive();
                        steps.CloseAll();
                        steps.MustBeUntouched(one.Name);
                    }
                }
            }
            catch (StopException stop)
            {
                report.Note("**STOPPED.** " + stop.Message + " Nothing after this was tried.");
                Console.Error.WriteLine("STOPPED. " + stop.Message);
                return 3;
            }
            finally
            {
                if (excel != null)
                {
                    excel.Dispose();
                    report.Note("Windows that this Excel showed on the hidden desktop: " + string.Join("; ", excel.Windows) + ".");
                }
                report.Note(report.Passed + " passed, " + report.Failed + " failed.");
            }
            return report.Failed == 0 ? 0 : 1;
        }

        private Steps(string copies, Report report, HiddenExcel excel, AddIn addin)
        {
            _copies = copies;
            _work = Path.Combine(copies, Prepare.Work);
            _report = report;
            _excel = excel;
            _addin = addin;
            Look();
        }

        // ---- what the steps stand on

        private void Look()
        {
            foreach (string file in Directory.GetFiles(_copies, "*.xlsx").Concat(Directory.GetFiles(Path.Combine(_copies, Prepare.Made)))) _hashes[file] = Report.HashOf(file);
        }

        private void MustBeUntouched(string step)
        {
            foreach (var one in _hashes.ToList())
                if (!File.Exists(one.Key) || Report.HashOf(one.Key) != one.Value) throw new StopException(Path.GetFileName(one.Key) + " changed during step " + step + ", which does not name it.");
        }

        private string Copy(string from, string name)
        {
            string to = Path.Combine(_work, name + "-" + (++_made).ToString("00") + ".xlsx");
            File.Copy(from.Contains("\\") ? from : Path.Combine(_copies, from + ".xlsx"), to);
            File.SetAttributes(to, FileAttributes.Normal);
            return to;
        }

        private dynamic Open(string path)
        {
            dynamic book = App.Workbooks.Open(path, 0, false);
            book.Activate();
            return book;
        }

        private void CloseAll()
        {
            foreach (object one in ((System.Collections.IEnumerable)App.Workbooks).Cast<object>().ToList())
            {
                dynamic book = one;
                if (!((string)book.FullName).EndsWith(Prepare.Starter, StringComparison.OrdinalIgnoreCase)) book.Close(false);
            }
        }

        private TableSchema Schema(string id) => _addin.Product.Format.Tables.First(t => t.TableId == id);

        private TableSchema With(string header) => _addin.Product.Format.Tables.First(t => t.Columns.Any(c => c.Header == header));

        private static object Table(object of, TableSchema schema)
        {
            dynamic book = of;
            foreach (dynamic sheet in book.Worksheets)
                foreach (dynamic table in sheet.ListObjects)
                    if (string.Equals((string)table.Name, schema.DefaultName, StringComparison.OrdinalIgnoreCase)) return table;
            throw new StopException("There is no table " + schema.DefaultName + " in " + book.Name + ".");
        }

        private static string Plain(object value) => value == null ? "" : value is double number ? number.ToString("R", CultureInfo.InvariantCulture) : Convert.ToString(value, CultureInfo.InvariantCulture);

        // A table's cells as Excel itself has them, not as the add-in reads them: its headers, then its rows.
        private static List<string[]> Cells(object of)
        {
            dynamic table = of;
            object all = table.Range.Value2;
            var values = (object[,])all;
            int rows = values.GetLength(0) - (table.ShowTotals ? 1 : 0);
            return Enumerable.Range(1, rows).Select(r => Enumerable.Range(1, values.GetLength(1)).Select(c => Plain(values[r, c])).ToArray()).ToList();
        }

        private static string Differ(List<string[]> want, List<string[]> have)
        {
            if (want.Count != have.Count) return have.Count - 1 + " rows, and not " + (want.Count - 1);
            var wrong = new List<string>();
            for (int r = 0; r < want.Count; r++)
                for (int c = 0; c < Math.Max(want[r].Length, have[r].Length); c++)
                {
                    string a = c < want[r].Length ? want[r][c] : "(none)", b = c < have[r].Length ? have[r][c] : "(none)";
                    if (a != b) wrong.Add("row " + r + " column " + (c + 1) + ": \"" + b + "\" and not \"" + a + "\"");
                }
            return wrong.Count == 0 ? null : string.Join("; ", wrong.Take(6)) + (wrong.Count > 6 ? "; and " + (wrong.Count - 6) + " more" : "");
        }

        private static string Of(WriteResult result) => result.Outcome + (result.Detail == null ? "" : ": " + result.Detail);

        private TableSnapshot Read(TableSchema schema)
        {
            ReadResult read = _addin.CellsOfActive().Read(schema);
            if (read.Snapshot == null) throw new StopException("The add-in could not read " + schema.DefaultName + ": " + read.Outcome + " " + read.Detail);
            return read.Snapshot;
        }

        private static RowRef Ref(RowSnapshot row) => new RowRef(row.Key, row.SheetRow);

        internal static RowRef FirstRow(OpenProject project, string table) => Ref(project.Edits.Current.Tables[table].Rows[0]);

        internal static string Diameter(OpenProject project) => project.Edits.Current.Tables[Types].Headers.First(h => h.StartsWith("Diameter", StringComparison.Ordinal) && !h.EndsWith("unit", StringComparison.Ordinal));

        // ---- 0: what only Excel can make in the copies that the steps on the screen use

        private void Variants()
        {
            void Change(string name, string what, Action<dynamic> act, Func<dynamic, string> seen)
            {
                string file = Path.Combine(_copies, name + ".xlsx");
                dynamic book = Open(file);
                act(book);
                book.Save();
                book.Close(false);
                book = Open(file);
                string is_ = seen(book);
                book.Close(false);
                _hashes[file] = Report.HashOf(file);
                _report.Case("0", name + ": " + what, "it is so in the saved file", is_ ?? "it is", is_ == null);
            }
            Change("D", "the structure is protected", b => b.Protect(Type.Missing, true), b => (bool)b.ProtectStructure ? null : "it is not");
            Change("E", "a last column Warning choices in Settings", b =>
            {
                dynamic table = Table((object)b, With("Stock length"));
                dynamic column = table.ListColumns.Add();
                column.Name = "Warning choices";
            }, b => Cells(Table((object)b, With("Stock length")))[0].Last() == "Warning choices" ? null : "the last column is " + Cells(Table((object)b, With("Stock length")))[0].Last());
            Change("F", "rows 2 and 4 are hidden by a filter", b => Filter(Table((object)b, Schema(Piles))), b =>
            {
                dynamic table = Table((object)b, Schema(Piles));
                bool two = table.DataBodyRange.Rows[2].EntireRow.Hidden, four = table.DataBodyRange.Rows[4].EntireRow.Hidden, three = table.DataBodyRange.Rows[3].EntireRow.Hidden;
                return two && four && !three ? null : "hidden: 2 " + two + ", 3 " + three + ", 4 " + four;
            });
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

        // ---- 1: a filtered table (#2697)

        private void Filtered()
        {
            TableSchema schema = Schema(Piles);
            void Case(string name, Action<dynamic> before, Func<ITableStore, TableSnapshot, WriteResult> write, Action<List<string[]>> expected)
            {
                string from = Path.Combine(_copies, "F.xlsx");
                dynamic book = Open(Copy(from, "1"));
                dynamic table = Table((object)book, schema);
                ShowAll((object)table);
                before(table);
                Filter((object)table);
                List<string[]> want = Cells((object)table);
                TableSnapshot read = Read(schema);
                WriteResult result = write(_addin.CellsOfActive(), read);
                expected(want);
                ShowAll((object)table);
                string differ = Differ(want, Cells((object)table));
                _report.Case("1", name, "written, every value in its own row, no other row changed", Of(result) + (differ == null ? "; every row as it should be" : "; " + differ),
                             result.Outcome == WriteOutcome.Written && differ == null);
                book.Close(false);
            }
            int At(List<string[]> rows, string header) => Array.IndexOf(rows[0], header);
            CellWrite Cell(TableSnapshot read, int row, string header, double value) => new CellWrite(Ref(read.Rows[row]), header, read.Rows[row][header], CellValue.FromNumber(value));

            Case("a block of 3 rows and 2 columns over rows 1 to 3, by the write that a paste comes to; no clipboard was used", _ => { },
                 (store, read) => store.Write(schema, Enumerable.Range(0, 3).SelectMany(r => new[] { Cell(read, r, "Easting", 101 + r), Cell(read, r, "Northing", 201 + r) }).ToList()),
                 want => { for (int r = 0; r < 3; r++) { want[r + 1][At(want, "Easting")] = Plain(101d + r); want[r + 1][At(want, "Northing")] = Plain(201d + r); } });
            Case("one hidden row", _ => { }, (store, read) => store.Write(schema, new[] { Cell(read, 1, "Easting", 777) }), want => want[2][At(want, "Easting")] = "777");
            Case("two rows added in the middle", _ => { }, (store, read) => store.InsertRows(schema, 3, new[] { "N1", "N2" }.Select(k => (IReadOnlyDictionary<string, CellValue>)new Dictionary<string, CellValue>
                 { ["Pile"] = CellValue.FromText(k), ["Type"] = CellValue.FromText("P1"), ["Easting"] = CellValue.FromNumber(5) }).ToList()), want =>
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
            Case("a column added: Cap, taken out before", table => table.ListColumns["Cap"].Delete(),
                 (store, read) => store.Write(schema, new[] { new CellWrite(Ref(read.Rows[2]), "Cap", CellValue.Empty, CellValue.FromText("PC9")) }), want =>
            {
                for (int r = 0; r < want.Count; r++) want[r] = want[r].Concat(new[] { r == 0 ? "Cap" : r == 3 ? "PC9" : "" }).ToArray();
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
            column.DataBodyRange.Formula = "=[@Easting]*2";
            var times = new List<string>();
            for (int turn = 0; turn < 5; turn++)
            {
                int have = Read(schema).BodyRowCount;
                var rows = Enumerable.Range(0, 300).Select(i => (IReadOnlyDictionary<string, CellValue>)new Dictionary<string, CellValue>
                {
                    ["Pile"] = CellValue.FromText("R" + turn + "-" + i), ["Type"] = CellValue.FromText("P1"), ["Easting"] = CellValue.FromNumber(i), ["Northing"] = CellValue.FromNumber(turn),
                }).ToList();
                var clock = Stopwatch.StartNew();
                WriteResult result = _addin.CellsOfActive().InsertRows(schema, have, rows);
                clock.Stop();
                times.Add(clock.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s");
                int now = (int)table.ListRows.Count;
                if (!_report.Case("2", "300 rows, turn " + (turn + 1), "written; " + (have + 300) + " rows", Of(result) + "; " + now + " rows", result.Outcome == WriteOutcome.Written && now == have + 300)) return;
            }
            _report.Seen("2", "the time", "how long each 300 rows took, on #2617", string.Join(", ", times) + ". Timed from outside Excel, where every call goes between two processes: inside the add-in it is shorter");
            object formulas = table.ListColumns["Twice"].DataBodyRange.HasFormula;
            _report.Case("2", "the calculated column", "a formula in every row", formulas is bool all && all ? "in every row" : "not in every row (" + (formulas ?? "mixed") + ")", formulas is bool yes && yes);
            List<string[]> cells = Cells((object)table);
            int easting = Array.IndexOf(cells[0], "Easting"), twice = Array.IndexOf(cells[0], "Twice");
            int wrong = cells.Skip(1).Count(r => double.TryParse(r[easting], NumberStyles.Any, CultureInfo.InvariantCulture, out double e) && r[twice] != Plain(e * 2));
            _report.Case("2", "its values", "twice the Easting in every row", wrong == 0 ? "in every row" : wrong + " rows are wrong", wrong == 0);
        }

        // ---- 3: a new column (#2678)

        private void NewColumn()
        {
            TableSchema schema = With(LegalOwner);
            void Case(string name, string header, CellValue value, Action<dynamic, dynamic> before, bool isInsert = false)
            {
                TableSchema own = With(header);
                ColumnSpec spec = own.Columns.First(c => c.Header == header);
                dynamic book = Open(Copy("C", "3"));
                dynamic table = Table((object)book, own), sheet = table.Parent;
                if (Cells((object)table)[0].Contains(header)) table.ListColumns[header].Delete();
                int columns = (int)table.ListColumns.Count;
                string area = table.Range.Address;
                before(sheet, table);
                // Excel may take what is written beside a table into it. It goes out again, with its cells where they are: it is the user's own.
                if ((int)table.ListColumns.Count != columns) table.Resize(sheet.Range[area]);
                List<string[]> was = Cells((object)table);
                int firstFree = (int)table.Range.Column + (int)table.Range.Columns.Count;
                string beside = Beside((object)sheet, (object)table);
                TableSnapshot read = Read(own);
                ITableStore store = _addin.CellsOfActive();
                WriteResult result = isInsert
                    ? store.InsertRows(own, 0, new[] { (IReadOnlyDictionary<string, CellValue>)own.Columns.Where(c => own.KeyHeaders.Contains(c.Header)).ToDictionary(c => c.Header, c => CellValue.FromText(c.Choices == null || c.Choices.Count == 0 ? "First" : c.Choices[0]))
                        .Concat(new[] { new KeyValuePair<string, CellValue>(header, value) }).ToDictionary(p => p.Key, p => p.Value) })
                    : store.Write(own, new[] { new CellWrite(Ref(read.Rows[0]), header, CellValue.Empty, value) });
                List<string[]> now = Cells((object)table);
                string seen = Of(result), wrong = null;
                if (result.Outcome == WriteOutcome.Written)
                {
                    dynamic column = table.ListColumns[(int)table.ListColumns.Count];
                    dynamic cell = column.DataBodyRange.Cells[1, 1];
                    string list = null;
                    try { list = (string)cell.Validation.Formula1; } catch (COMException) { }
                    seen += "; last column \"" + column.Name + "\", value \"" + Plain((object)cell.Value2) + "\", format " + cell.NumberFormat + ", list " + (list ?? "none") + ", width " + Plain((object)column.Range.ColumnWidth);
                    if ((string)column.Name != header) wrong = "it is not the last column";
                    else if (Plain((object)cell.Value2) != value.Text) wrong = "the value is not in its row";
                    else if (spec.Choices != null && spec.Choices.Count > 0 && list == null) wrong = "it has no list";
                    else if (!isInsert && Differ(was, now.Select(r => r.Take(was[0].Length).ToArray()).ToList()) is string other) wrong = "other cells changed: " + other;
                }
                else if (Differ(was, now) is string changed) wrong = "refused, and changed: " + changed;
                if (Beside((object)sheet, (object)table) != beside) wrong = (wrong == null ? "" : wrong + "; ") + "what stood beside the table is not the same";
                // The next edit goes on, whatever came of this one.
                TableSnapshot again = Read(own);
                string next = "no row to edit";
                if (again.Rows.Count > 0 && !name.Contains("protected"))
                {
                    string plain = PlainColumn(own, again, header);
                    WriteResult then = _addin.CellsOfActive().Write(own, new[] { new CellWrite(Ref(again.Rows[0]), plain, again.Rows[0][plain], CellValue.FromText("next")) });
                    next = Of(then);
                    if (then.Outcome != WriteOutcome.Written) wrong = (wrong == null ? "" : wrong + "; ") + "the next edit was refused";
                }
                bool mayRefuse = name.Contains("protected") || name.Contains("right");
                _report.Case("3", name, "last, with its name, format, list and width, and the value in its row" + (mayRefuse ? "; or refused in words with nothing changed" : "") + ". The next edit goes on",
                             seen + "; next edit: " + next + (wrong == null ? "" : ". WRONG: " + wrong), wrong == null && (mayRefuse || result.Outcome == WriteOutcome.Written));
                book.Close(false);
            }
            CellValue owner = CellValue.FromText("ACME");
            Case("C1 as it is", LegalOwner, owner, (_, __) => { });
            Case("C2 a list to the right", LegalOwner, owner, (sheet, table) => { for (int r = 0; r < 3; r++) sheet.Cells[(int)table.Range.Row + r, (int)table.Range.Column + (int)table.Range.Columns.Count].Value2 = "mine " + r; });
            Case("C3 a taller table to the right", LegalOwner, owner, (sheet, table) =>
            {
                int row = (int)table.Range.Row, column = (int)table.Range.Column + (int)table.Range.Columns.Count + 1;
                sheet.Cells[row, column].Value2 = "Mine";
                for (int r = 1; r < 9; r++) sheet.Cells[row + r, column].Value2 = r;
                sheet.ListObjects.Add(1, sheet.Range[sheet.Cells[row, column], sheet.Cells[row + 8, column]], Type.Missing, 1).Name = "MyOwnTable";
            });
            Case("C4 a row of totals", LegalOwner, owner, (_, table) => table.ShowTotals = true);
            Case("C5 no row in the table", LegalOwner, owner, (_, table) => { while ((int)table.ListRows.Count > 0) table.ListRows[1].Delete(); }, isInsert: true);
            Case("C6 merged cells to the right", LegalOwner, owner, (sheet, table) =>
            {
                int row = (int)table.Range.Row, column = (int)table.Range.Column + (int)table.Range.Columns.Count;
                dynamic merged = sheet.Range[sheet.Cells[row, column], sheet.Cells[row + 1, column + 1]];
                merged.Merge();
                merged.Cells[1, 1].Value2 = "merged";
            });
            Case("C7 filtered", LegalOwner, owner, (_, table) => table.Range.AutoFilter(1, new object[] { Cells((object)table)[1][0] }, XlFilterValues));
            Case("C8 protected sheet", LegalOwner, owner, (sheet, _) => sheet.Protect());
            Case("C9 a unit chosen where its column lacks", UnitColumn, CellValue.FromText(With(UnitColumn).Columns.First(c => c.Header == UnitColumn).Choices?.LastOrDefault() ?? "m"), (_, __) => { });
        }

        // A column for the next edit: any text goes into it.
        internal static string PlainColumn(TableSchema table, TableSnapshot has, string not) =>
            table.Columns.First(c => c.Header != not && !table.KeyHeaders.Contains(c.Header) && (c.Choices == null || c.Choices.Count == 0) && c.Type == ColumnType.Text && has.Headers.Contains(c.Header)).Header;

        // What the user has to the right of the table: every value and merge, wherever it stands by now.
        private static string Beside(object on, object of)
        {
            dynamic sheet = on, table = of;
            int left = (int)table.Range.Column + (int)table.Range.Columns.Count, top = (int)table.Range.Row;
            var found = new List<string>();
            for (int r = top; r < top + 12; r++)
                for (int c = left; c < left + 6; c++)
                {
                    dynamic cell = sheet.Cells[r, c];
                    string text = Plain((object)cell.Value2);
                    if (text.Length > 0) found.Add(r + ":" + text + ((bool)cell.MergeCells ? "(merged)" : ""));
                }
            return string.Join("|", found);
        }

        // ---- 4: a calculated column

        private void Calculated()
        {
            TableSchema schema = Schema(Piles);
            dynamic book = Open(Copy("B", "4"));
            dynamic table = Table((object)book, schema);
            dynamic column = table.ListColumns.Add();
            column.Name = "Sum";
            column.DataBodyRange.Formula = "=[@Easting]+[@Northing]";
            column.DataBodyRange.Cells[2, 1].Value2 = 12345;
            int have = Read(schema).BodyRowCount;
            WriteResult result = _addin.CellsOfActive().InsertRows(schema, have, new[] { (IReadOnlyDictionary<string, CellValue>)new Dictionary<string, CellValue>
                { ["Pile"] = CellValue.FromText("N1"), ["Type"] = CellValue.FromText("P1"), ["Easting"] = CellValue.FromNumber(2), ["Northing"] = CellValue.FromNumber(3) } });
            string Column() => string.Join(", ", Enumerable.Range(1, (int)table.ListRows.Count).Select(r => { dynamic c = table.ListColumns["Sum"].DataBodyRange.Cells[r, 1]; return (bool)c.HasFormula ? "formula" : "\"" + Plain((object)c.Value2) + "\""; }));
            _report.Case("4", "a row added after one cell was typed over", "written", Of(result), result.Outcome == WriteOutcome.Written);
            _report.Seen("4", "the column then", "whether Excel fills the new row, and leaves the typed cell", Column());
            dynamic second = table.ListColumns.Add();
            second.Name = "Later";
            second.DataBodyRange.Cells[1, 1].Formula = "=[@Easting]*3";
            int filled = Enumerable.Range(1, (int)table.ListRows.Count).Count(r => (bool)table.ListColumns["Later"].DataBodyRange.Cells[r, 1].HasFormula);
            _report.Seen("4", "one formula entered in an empty column", "whether Excel fills the rest of it", filled + " of " + table.ListRows.Count + " rows have it");
        }

        // ---- 5: the printed sheet in a file of ours (#2691)

        internal static bool IsFormName(string name) => name.IndexOf("bar schedule", StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool IsForm(object sheet) => IsFormName((string)((dynamic)sheet).Name);

        private void PrintedFile()
        {
            string ours = Copy(Path.Combine(_copies, Prepare.Made, Prepare.OurSheet), "5");
            dynamic book = Open(ours);
            _report.Case("5", "opened", "no offer to repair", "opened with no dialog; " + string.Join(", ", ((System.Collections.IEnumerable)book.Worksheets).Cast<dynamic>().Select(s => (string)s.Name)), true);
            string[] pdfs = Directory.GetFiles(Path.Combine(_copies, Prepare.Made), "*Bar schedule*.pdf").Concat(Directory.GetFiles(Path.Combine(_copies, Prepare.Made), "*BBS*.pdf")).OrderBy(p => p).ToArray();
            int at = 0, forms = 0;
            foreach (dynamic sheet in book.Worksheets)
            {
                if (!IsForm((object)sheet) || sheet.ListObjects.Count > 0) continue;
                forms++;
                string pdf = Path.Combine(_work, "5-" + forms + ".pdf");
                sheet.Activate();
                sheet.ExportAsFixedFormat(XlPdf, pdf);
                int pages = Prepare.PagesOf(pdf), own = at < pdfs.Length ? Prepare.PagesOf(pdfs[at]) : -1;
                // Excel counts all its breaks only in the view that shows them.
                App.ActiveWindow.View = 2;
                var breaks = new List<int>();
                for (int i = 1; i <= (int)sheet.HPageBreaks.Count; i++) breaks.Add((int)sheet.HPageBreaks[i].Location.Row);
                _report.Case("5", "\"" + sheet.Name + "\" as Excel's PDF", (own < 0 ? "our own PDF of it" : Path.GetFileName(pdfs[at]) + ": " + own + " page(s)") + ", and no column on a page of its own",
                             pages + " page(s); breaks before the rows " + (breaks.Count == 0 ? "none" : string.Join(", ", breaks)) + "; " + sheet.VPageBreaks.Count + " breaks between columns", pages == own && (int)sheet.VPageBreaks.Count == 0);
                at++;
            }
            _report.Case("5", "the printed sheets", "one for each of our PDFs: " + pdfs.Length, forms.ToString(), forms == pdfs.Length && forms > 0);
        }

        // ---- 6: the printed sheet in an open workbook (#2692)

        private void PrintedInWorkbook()
        {
            string path = Copy("A", "6");
            dynamic book = Open(path);
            using (var desk = new Desk(_addin, _addin.Books, Path.Combine(_work, "unsaved-6"), _excel.MustLive))
            {
                ProjectActions one = desk.Open(path);
                string Forms(bool withCells = false)
                {
                    var found = new List<string>();
                    foreach (dynamic sheet in book.Worksheets)
                        if (sheet.ListObjects.Count == 0 && IsForm((object)sheet)) found.Add(sheet.Name + (withCells ? "#" + Content((object)sheet) : ""));
                    return string.Join(", ", found);
                }
                int Count() => Forms().Length == 0 ? 0 : Forms().Split(new[] { ", " }, StringSplitOptions.None).Length;
                double diameter = 1300;
                string Save()
                {
                    diameter += 10;
                    desk.Change(one.Project, b => b.Set(Types, FirstRow(one.Project, Types), Diameter(one.Project), CellValue.FromNumber(diameter)));
                    return desk.Press(one, one.Save);
                }
                int types = Prepare.Marks(one.Project).Count;
                string said = Save();
                _report.Case("6", "the first write", "saved; one form for each of " + types + " types", said + "; " + Forms(), said.StartsWith("Saved", StringComparison.Ordinal) && Count() == types);
                Widths((object)book);

                string before = Forms(true);
                TableSnapshot piles = one.Project.Edits.Current.Tables[Piles];
                desk.Change(one.Project, b => b.Set(Piles, FirstRow(one.Project, Piles), "Easting", CellValue.FromNumber(4321)));
                said = desk.Press(one, one.Save);
                _report.Case("6", "again, with nothing of the schedule changed", "saved; the same forms, with the same words", said + "; " + (Forms(true) == before ? "the same" : "not the same: " + Forms()), said.StartsWith("Saved", StringComparison.Ordinal) && Forms(true) == before);

                TwoBarsMore(_addin, desk, one.Project);
                said = desk.Press(one, one.Save);
                _report.Case("6", "two bars more in one type", "saved; " + types + " forms, and other words", said + "; " + Forms(), said.StartsWith("Saved", StringComparison.Ordinal) && Count() == types && Forms(true) != before);

                // The user's own copies of a form: one as Excel names it, one renamed.
                string copied = null;
                dynamic First()
                {
                    foreach (dynamic sheet in book.Worksheets) if (sheet.ListObjects.Count == 0 && IsForm((object)sheet) && (string)sheet.Name != copied) return sheet;
                    return null;
                }
                dynamic form = First();
                if (form == null) return;
                form.Copy(Type.Missing, form);
                copied = book.ActiveSheet.Name;
                string copyWas = Content((object)book.ActiveSheet);
                form.Copy(Type.Missing, form);
                book.ActiveSheet.Name = "My own page";
                string renamedWas = Content((object)book.Worksheets["My own page"]);
                said = Save();
                bool kept = Content((object)book.Worksheets[copied]) == copyWas && Content((object)book.Worksheets["My own page"]) == renamedWas;
                _report.Case("6", "a copy of a form, and a renamed one", "saved, and both copies are left alone", said + "; " + (kept ? "both as they were" : "a copy changed"), said.StartsWith("Saved", StringComparison.Ordinal) && kept);

                string last = LastTypeAway(desk, one.Project);
                said = desk.Press(one, one.Save);
                string names = Forms();
                _report.Case("6", "the type " + last + " taken away", "saved, its form is gone, and the user's copies are there", said + "; " + names, said.StartsWith("Saved", StringComparison.Ordinal) && !names.Split(',').Any(n => n.Contains(last) && n.Trim() != copied));

                try { First().UsedRange.AutoFilter(1); }
                catch (COMException e) { _report.NotTried("6", "a filter on the form", "Excel puts none on it: " + e.Message); }
                said = Save();
                _report.Case("6", "a filter on the form", "saved", said, said.StartsWith("Saved", StringComparison.Ordinal));

                string firstForm = First().Name;
                Refused("the form's sheet protected", () => book.Worksheets[firstForm].Protect(), () => book.Worksheets[firstForm].Unprotect());
                Refused("the workbook's structure protected", () => book.Protect(Type.Missing, true), () => book.Unprotect());

                void Refused(string name, Action protect, Action free)
                {
                    protect();
                    string AllCells() => string.Join("/", ((System.Collections.IEnumerable)book.Worksheets).Cast<object>().Select(Content));
                    string forms = Forms(true), cells = AllCells(), file = Report.HashOf(path);
                    string words = Save();
                    bool sameForms = Forms(true) == forms, sameCells = AllCells() == cells;
                    string now = Report.HashOf(path);
                    // The inputs may be saved all the same, where the window says that the schedules were not.
                    bool isRight = words.Contains("without its results") ? sameForms : sameForms && sameCells && now == file && !words.StartsWith("Saved.", StringComparison.Ordinal);
                    _report.Case("6", name, "refused in words before any form is written: nothing written, or the inputs saved and said to be without its results", words + "; the forms are "
                        + (sameForms ? "as they were" : "CHANGED") + ", the other cells " + (sameCells ? "as they were" : "changed") + "; the file was " + Short(file) + " and is " + Short(now), isRight);
                    free();
                    desk.Press(one, one.Save);
                }
            }
            _report.NotTried("6", "no printer", "It would need the user's printers taken away from Windows, which this program does not do.");
        }

        /// <summary>Another number of bars in the first zone that has one. The command check tries it without Excel, too.</summary>
        internal static void TwoBarsMore(AddIn addin, Desk desk, OpenProject project)
        {
            TableSchema zones = addin.Product.Format.Tables.First(t => t.Columns.Any(c => c.Header == "Count") && t.Columns.Any(c => c.Header == "Bar"));
            RowSnapshot zone = project.Edits.Current.Tables[zones.TableId].Rows.First(r => r["Count"].Number > 0);
            desk.Change(project, b => b.Set(zones.TableId, Ref(zone), "Count", CellValue.FromNumber(zone["Count"].Number + 2)));
        }

        /// <summary>The last pile type and all that is of it. Gives its mark.</summary>
        internal static string LastTypeAway(Desk desk, OpenProject project)
        {
            string last = Prepare.Marks(project).Last();
            desk.Change(project, b =>
            {
                foreach (var table in project.Edits.Current.Tables.Values.Where(t => t.Headers.Contains("Type") && t.TableId != Types && t.TableId != "References"))
                    foreach (RowSnapshot row in table.Rows.Where(r => r["Type"].Text == last)) b.DeleteRow(table.TableId, Ref(row));
                b.DeleteRow(Types, Ref(project.Edits.Current.Tables[Types].Rows.Last(r => r["Type"].Text == last)));
            });
            return last;
        }

        private static string Short(string hash) => "SHA-256 " + hash.Substring(0, 16);

        // Every value of a sheet, and where it stands.
        private static string Content(object of)
        {
            dynamic used = ((dynamic)of).UsedRange;
            object all = used.Value2;
            string text = used.Address + ":" + (all is object[,] many ? string.Join("|", many.Cast<object>().Select(Plain)) : Plain(all));
            using (var hash = System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).Substring(0, 12);
        }

        // Against the same form in a file that our writer made with no Excel.
        private void Widths(object of)
        {
            dynamic book = of;
            dynamic ours = Open(Copy(Path.Combine(_copies, Prepare.Made, Prepare.OurSheet), "6w"));
            foreach (dynamic sheet in book.Worksheets)
            {
                if (sheet.ListObjects.Count != 0 || !IsForm((object)sheet)) continue;
                dynamic like = null;
                foreach (dynamic other in ours.Worksheets) if ((string)other.Name == (string)sheet.Name) like = other;
                if (like == null) { _report.Case("6", "the widths of \"" + sheet.Name + "\"", "a form of that name in our own file", "none", false); continue; }
                double worst = 0;
                int at = 0, columns = (int)like.UsedRange.Column + (int)like.UsedRange.Columns.Count - 1;
                for (int c = 1; c <= columns; c++)
                {
                    double off = Math.Abs((double)sheet.Columns[c].Width - (double)like.Columns[c].Width);
                    if (off > worst) { worst = off; at = c; }
                }
                _report.Case("6", "the widths of \"" + sheet.Name + "\"", "each of " + columns + " columns within 0.4 points of our own file's", "the most is " + worst.ToString("0.00", CultureInfo.InvariantCulture) + " points" + (at == 0 ? "" : ", in column " + at), worst <= 0.4);
            }
            ours.Close(false);
            book.Activate();
        }

        // ---- 7: saves and their events

        private delegate void BeforeClose(object book, ref bool cancel);
        private delegate void BeforeSave(object book, bool asksWhere, ref bool cancel);
        private delegate void AfterSave(object book, bool isSaved);
        private static readonly Guid AppEvents = new Guid("00024413-0000-0000-C000-000000000046");

        private void Saves()
        {
            string path = Copy("B", "7");
            dynamic book = Open(path);
            bool cancel = false;
            string Name(object which) { try { return (string)((dynamic)which).Name; } catch (Exception) { return "?"; } }
            BeforeClose closing = (object which, ref bool stop) => { stop |= cancel; _events.Add("WorkbookBeforeClose " + Name(which) + (cancel ? ", cancelled here" : "")); };
            BeforeSave saving = (object which, bool asks, ref bool _) => _events.Add("WorkbookBeforeSave " + Name(which) + " SaveAsUI " + asks);
            AfterSave saved = (which, isSaved) => _events.Add("WorkbookAfterSave " + Name(which) + " Success " + isSaved);
            object app = App;
            ComEventsHelper.Combine(app, AppEvents, 0x622, closing);
            ComEventsHelper.Combine(app, AppEvents, 0x623, saving);
            ComEventsHelper.Combine(app, AppEvents, 0xB5F, saved);
            ISpreadsheet books = _addin.Books;
            Action<IOpenBook> heardSaved = b => _events.Add("the add-in: saved " + Path.GetFileName(b.Path ?? "?")), heardClosed = b => _events.Add("the add-in: closed");
            books.Saved += heardSaved;
            books.Closed += heardClosed;
            try
            {
                using (var desk = new Desk(_addin, books, Path.Combine(_work, "unsaved-7"), _excel.MustLive))
                {
                    ProjectActions one = desk.Open(path);
                    string Events() { desk.Pump(1.5); string all = _events.Count == 0 ? "no event" : string.Join("; ", _events); _events.Clear(); return all; }
                    void Change(double value) => desk.Change(one.Project, b => b.Set(Types, FirstRow(one.Project, Types), Diameter(one.Project), CellValue.FromNumber(value)));
                    Events();

                    Change(1310);
                    string said = desk.Press(one, one.Save);
                    _report.Case("7", "a save through the workbook", "saved, and the add-in hears it", said + ". " + Events(), said.StartsWith("Saved", StringComparison.Ordinal));
                    foreach (var share in new[] { (FileShare.ReadWrite | FileShare.Delete, "that lets others write"), (FileShare.Read, "that lets others only read") })
                    {
                        Change(share.Item1 == FileShare.Read ? 1330 : 1320);
                        using (new FileStream(path, FileMode.Open, FileAccess.Read, share.Item1)) said = desk.Press(one, one.Save);
                        _report.Seen("7", "a save while another program reads the file, one " + share.Item2, "what is said, and what each event says", said + ". " + Events());
                        said = desk.Press(one, one.Save);
                        _report.Case("7", "the save after that", "saved, or nothing to save", said, said.Contains("Saved"));
                        Events();
                    }
                    book.SaveCopyAs(Path.Combine(_work, "7-copy.xlsx"));
                    _report.Seen("7", "SaveCopyAs", "what each event says, and what the window says", Events() + ". " + Desk.Says(one));
                    book.SaveAs(Path.Combine(_work, "7-as.xlsx"));
                    _report.Seen("7", "SaveAs", "what each event says, and what the window says", Events() + ". " + Desk.Says(one));
                    cancel = true;
                    book.Close(false);
                    _report.Seen("7", "a close that is cancelled", "what each event says; the add-in must not hear a close", Events() + ". " + Desk.Says(one));
                    cancel = false;
                    book.Close(false);
                    string heard = Events();
                    desk.Pump(1.5);
                    heard += _events.Count == 0 ? "" : "; " + string.Join("; ", _events);
                    _report.Case("7", "a close", "the add-in hears it once", heard, System.Text.RegularExpressions.Regex.Matches(heard, "the add-in: closed").Count == 1);
                }
            }
            finally
            {
                books.Saved -= heardSaved;
                books.Closed -= heardClosed;
                ComEventsHelper.Remove(app, AppEvents, 0x622, closing);
                ComEventsHelper.Remove(app, AppEvents, 0x623, saving);
                ComEventsHelper.Remove(app, AppEvents, 0xB5F, saved);
                _events.Clear();
            }
        }

        // ---- 23: a read-only file, last

        private void ReadOnly()
        {
            string path = Copy("H", "23");
            File.SetAttributes(path, FileAttributes.ReadOnly);
            string file = Report.HashOf(path);
            dynamic book = Open(path);
            TableSchema types = Schema(Types);
            dynamic table = Table((object)book, types);
            string Seen() => "diameter " + Cells((object)table)[1][1] + ", " + book.Worksheets.Count + " sheets, Saved " + book.Saved + ", the file " + (Report.HashOf(path) == file ? "" : "CHANGED: ") + Short(Report.HashOf(path));
            using (var desk = new Desk(_addin, _addin.Books, Path.Combine(_work, "unsaved-23"), _excel.MustLive))
            {
                ProjectActions one = desk.Open(path);
                desk.Pump(1);
                string was = Seen();
                _report.Seen("23", "before", "the value, the sheets, Saved and the file", was);
                desk.Change(one.Project, b => b.Set(Types, FirstRow(one.Project, Types), Diameter(one.Project), CellValue.FromNumber(1234)));
                foreach (PageAction button in new[] { one.Save, one.OpenThere })
                {
                    string said = desk.Press(one, button);
                    string now = Seen();
                    bool isHere = one.Project.Edits.Current.Tables[Types].Rows[0][Diameter(one.Project)] == CellValue.FromNumber(1234) && one.Project.HasUnsavedWork;
                    _report.Case("23", button.Label, "refused with \"is read-only, so Excel can't save it.\"; no Save As window; all as before; the change is in the project still, unsaved",
                                 said + " Then: " + now + (isHere ? "; the change is here, unsaved" : "; THE CHANGE IS NOT HERE"), said.Contains("is read-only, so Excel can't save it.") && now == was && isHere);
                }
                book.Close(false);
                desk.Pump(2);
                File.SetAttributes(path, FileAttributes.Normal);
                string last = desk.Press(one, one.Save);
                _report.Case("23", "closed, the mark taken off, and Save", "saved, and the file is another one", last + "; the file " + (Report.HashOf(path) == file ? "is as it was" : "has it"), last.StartsWith("Saved", StringComparison.Ordinal) && Report.HashOf(path) != file);
            }
        }
    }
}
