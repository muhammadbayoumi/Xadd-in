using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.window.pages;

namespace mbi.excelrun
{
    /// <summary>
    /// The hidden steps of the list on #1956: 1 to 7, and 23, which is last of all and so is not in "all". 0 makes in Excel what only Excel can make in the
    /// copies D, E and F. Steps.Tables.cs has 0 to 4, and Steps.Sheets.cs 5 to 7 and 23.
    /// </summary>
    internal sealed partial class Steps
    {
        internal const string LegalOwner = "Legal owner", UnitColumn = "Bar projection unit";
        private const string Piles = "Piles", Types = "PileTypes";

        private readonly string _copies, _work;
        private readonly Report _report;
        private readonly HiddenExcel _excel;
        private readonly AddIn _addin;
        private readonly Dictionary<string, string> _hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // The files of the case that runs: it may change them, and no later one may.
        private readonly HashSet<string> _own = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // What stood beside the copies as the run began: the results of runs before, and what the steps on the screen left.
        private readonly HashSet<string> _there;
        private readonly HashSet<string> _opened = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private string _step;
        private int _made;

        private dynamic App => _excel.App;

        internal static int Run(string step, string copies)
        {
            var all = new (string Name, int Seconds, string[] Needs, Action<Steps> Do)[]
            {
                ("0", 120, new[] { "D.", "E.", "F." }, s => s.Variants()), ("1", 900, new[] { "F." }, s => s.Filtered()), ("2", 1200, new[] { "G." }, s => s.ManyRows()),
                ("3", 900, new[] { "C." }, s => s.NewColumn()), ("4", 120, new[] { "B." }, s => s.Calculated()), ("5", 240, new[] { Prepare.Made }, s => s.PrintedFile()),
                ("6", 1800, new[] { "A." }, s => s.PrintedInWorkbook()), ("7", 300, new[] { "B." }, s => s.Saves()), ("23", 240, new[] { "H." }, s => s.ReadOnly()),
                ("rows", 180, new[] { "C." }, s => s.FirstRowOfAll()), ("hidden", 600, new[] { "F.", "G." }, s => s.HiddenRows()),
                ("probe", 600, new[] { "A.", "B.", "F.", "H.", Prepare.Made }, null),
            };
            var asked = step == "all" ? all.Where(s => s.Name != "23" && s.Name != "probe" && s.Name != "rows" && s.Name != "hidden").ToArray() : all.Where(s => s.Name == step).ToArray();
            if (asked.Length == 0) throw new StopException("There is no step " + step + " here: probe, rows, hidden, 0 to 7, 23, or all, which is 0 to 7.");
            Home.MustBeMine(copies, asked.SelectMany(s => s.Needs).Concat(new[] { Path.Combine(Prepare.Made, Prepare.Starter) }).ToArray());
            var report = new Report(copies, step);
            Console.WriteLine(report.File_);
            string addins = Traces.AddIns(out string starts);
            report.Note("Excel's add-ins before: " + addins + ". " + starts + ".");
            if (Traces.First(copies, addins) != addins)
            {
                report.Note("**STOPPED.** Excel's add-ins do not stand as before the first run with these copies: " + Traces.First(copies, addins) + ". Nothing was started.");
                Console.Error.WriteLine("STOPPED. Excel's add-ins changed since the first run with these copies.");
                return 3;
            }
            int answer = 3;
            try
            {
                if (step == "probe")
                {
                    answer = RunProbe(copies, report);
                    report.Note(report.Failed + " call(s) without an answer.");
                }
                else answer = RunSteps(asked.Select(s => (s.Name, s.Seconds, s.Do)).ToArray(), copies, report);
            }
            finally
            {
                string after = Traces.AddIns(out starts);
                report.Note("Excel's add-ins after: " + (after == addins ? "as before" : "**CHANGED**: " + after) + ". " + starts + ".");
                if (after != addins)
                {
                    Console.Error.WriteLine("STOPPED. This run changed how Excel loads its add-ins. Start no other step.");
                    answer = 3;
                }
                // An Excel that was ended leaves its lines: they go before the user's next one.
                try { Traces.See(new Traces.OfExcel(), copies, Program.MayClear, report.Note); }
                catch (Exception e) { report.Note("After the run: " + (e is StopException ? e.Message : e.GetType().Name + ": " + e.Message)); }
            }
            return answer;
        }

        private static int RunSteps((string Name, int Seconds, Action<Steps> Do)[] asked, string copies, Report report)
        {
            HiddenExcel excel = null;
            try
            {
                string starter = Path.Combine(copies, Prepare.Made, Prepare.Starter);
                Traces.See(new Traces.OfExcel(), copies, Program.MayClear, report.Note);
                excel = HiddenExcel.Start(starter, copies);
                excel.MustBeSafe(starter, seen => report.Note("Safe mode, by what is loaded in the process: " + seen));
                string version = excel.App.Version, build = Convert.ToString((object)excel.App.Build, CultureInfo.InvariantCulture);
                report.Note("Excel " + version + " build " + build + ", process " + excel.Id + ", with no add-in running in it, on a hidden desktop. The add-in's code ran from outside it.");
                using (var addin = new AddIn((object)excel.App, line => report.Note("Logged by the add-in: " + line)))
                {
                    var steps = new Steps(copies, report, excel, addin);
                    foreach (var one in asked)
                    {
                        steps._step = one.Name;
                        excel.Limit("step " + one.Name, one.Seconds);
                        try { one.Do(steps); }
                        catch (Exception e) when (!(e is StopException))
                        {
                            excel.MustLive();
                            // A fault of the program or of one step: the next ones stand on copies of their own.
                            report.Case(one.Name, "the step itself", "it runs to its end", e.GetType().Name + ": " + e.Message + " at " + (e.StackTrace ?? "").Split('\n').FirstOrDefault()?.Trim(), false);
                        }
                        excel.MustLive();
                        excel.Limit("the end of step " + one.Name, 60);
                        string stranger = excel.CloseBooks(copies, Prepare.Starter);
                        if (stranger != null) throw new StopException("A workbook that is not of this run was open in the hidden Excel. All of it is kept in " + stranger + ".");
                        steps.Settle();
                        // The first look was at one moment. What came later counts as well, for the step that just ran.
                        string late = SafeMode.Wrong(excel.Id, out _);
                        if (late != null) throw new StopException("After step " + one.Name + ": " + late);
                    }
                }
            }
            catch (StopException stop)
            {
                report.Note("**STOPPED.** " + stop.Message + " Nothing after this was tried.");
                Console.Error.WriteLine("STOPPED. " + stop.Message);
                return 3;
            }
            catch (Exception e)
            {
                // Not of one case: between the steps, or before the first. Where the watch ended Excel, that is the reason, and not the error that came of it.
                report.Note("**STOPPED.** " + (excel?.Ended ?? e.GetType().Name + ": " + e.Message + " " + e.StackTrace) + " Nothing after this was tried.");
                Console.Error.WriteLine("STOPPED. " + (excel?.Ended ?? e.Message));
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
            _copies = copies.TrimEnd('\\');
            _work = Path.Combine(_copies, Prepare.Work, "run-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(_work);
            _report = report;
            _excel = excel;
            _addin = addin;
            foreach (string file in Home.Files(_copies)) _hashes[file] = Report.HashOf(file);
            _there = new HashSet<string>(Around(), StringComparer.OrdinalIgnoreCase);
            // By what was opened or made here, not by what stands in the folder.
            Func<string, bool> starter = excel.IsOurs;
            excel.IsOurs = file => starter(file) || _opened.Contains(file) || _own.Contains(file);
        }

        // ---- the files

        // After every case, not only after a step: nothing but its own files may be another one.
        private bool Check(string name, string expected, string seen, bool isRight)
        {
            _report.Case(_step, name, expected, seen, isRight);
            MustBeUntouched();
            return isRight;
        }

        private void Seen(string name, string question, string seen)
        {
            _report.Seen(_step, name, question, seen);
            MustBeUntouched();
        }

        private void NotTried(string name, string why) => _report.NotTried(_step, name, why);

        private IEnumerable<string> Around() => Directory.GetFiles(_copies).Concat(Directory.GetFiles(Path.Combine(_copies, Prepare.Made), "*", SearchOption.AllDirectories));

        private void MustBeUntouched()
        {
            _excel.MustLive();
            foreach (var one in _hashes)
                if (!File.Exists(one.Key) || Report.HashOf(one.Key) != one.Value) throw new StopException(one.Key.Substring(_copies.Length + 1) + " changed during step " + _step + ", which does not name it.");
            foreach (string file in Directory.GetFiles(_work, "*", SearchOption.AllDirectories).Concat(Around().Where(f => !_there.Contains(f) && f != _report.File_)))
                if (!_hashes.ContainsKey(file) && !_own.Contains(file) && !Path.GetFileName(file).StartsWith("~$", StringComparison.Ordinal) && !file.Contains(@"\unsaved-"))
                    throw new StopException("A file came during step " + _step + ", which does not name it: " + file.Substring(_copies.Length + 1) + ".");
        }

        // The files of the case before are done, and stay as they are from here on.
        private void Settle()
        {
            MustBeUntouched();
            foreach (string file in _own.Where(File.Exists)) _hashes[file] = Report.HashOf(file);
            _own.Clear();
        }

        // A fresh copy, for one case. folder: where its name has to stay, one of its own.
        private string Copy(string from, string name, string realName = null)
        {
            Settle();
            string to = Path.Combine(_work, name + "-" + (++_made).ToString("00"));
            if (realName != null) Directory.CreateDirectory(to);
            to = realName == null ? to + ".xlsx" : Path.Combine(to, realName);
            _own.Add(to);
            File.Copy(from.Contains("\\") ? from : Path.Combine(_copies, from + ".xlsx"), to);
            File.SetAttributes(to, FileAttributes.Normal);
            return to;
        }

        // Another file that this case makes.
        private string Own(string name)
        {
            string file = Path.Combine(_work, name);
            _own.Add(file);
            return file;
        }

        private static string Short(string hash) => "SHA-256 " + hash.Substring(0, 16);

        private dynamic Open(string path)
        {
            _opened.Add(path);
            dynamic book = App.Workbooks.Open(path, 0, false);
            book.Activate();
            return book;
        }

        // ---- the tables

        private TableSchema Schema(string id) => _addin.Product.Format.Tables.First(t => t.TableId == id);

        private TableSchema With(string header) => _addin.Product.Format.Tables.First(t => t.Columns.Any(c => c.Header == header));

        private static object Table(object of, TableSchema schema)
        {
            dynamic book = of;
            foreach (dynamic sheet in book.Worksheets)
                foreach (dynamic table in sheet.ListObjects)
                    if (string.Equals((string)table.Name, schema.DefaultName, StringComparison.OrdinalIgnoreCase)) return table;
            throw new InvalidOperationException("There is no table " + schema.DefaultName + " in " + (string)book.Name + ".");
        }

        private static string Plain(object value) => value == null ? "" : value is double number ? number.ToString("R", CultureInfo.InvariantCulture) : Convert.ToString(value, CultureInfo.InvariantCulture);

        // A table's cells as Excel itself has them, not as the add-in reads them: its headers, then its rows, without a row of totals.
        private static List<string[]> Cells(object of)
        {
            dynamic table = of;
            object all = table.Range.Value2;
            var values = (object[,])all;
            int rows = values.GetLength(0) - ((bool)table.ShowTotals ? 1 : 0);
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

        // One value of a table, by its header and the row, counted from 1, as Excel has it.
        private string Value(object book, TableSchema schema, string header, int row)
        {
            List<string[]> cells = Cells(Table(book, schema));
            int column = Array.IndexOf(cells[0], header);
            return column < 0 ? "(no column " + header + ")" : cells[row][column];
        }

        private static string Of(WriteResult result) => result.Outcome + (result.Detail == null ? "" : ": " + result.Detail);

        private TableSnapshot Read(TableSchema schema)
        {
            ReadResult read = _addin.CellsOfActive().Read(schema);
            if (read.Snapshot == null) throw new InvalidOperationException("The add-in could not read " + schema.DefaultName + ": " + read.Outcome + " " + read.Detail);
            return read.Snapshot;
        }

        private static RowRef Ref(RowSnapshot row) => new RowRef(row.Key, row.SheetRow);

        // A new row as the add-in hands one to a workbook: its calculated columns keep their formulas.
        private static IReadOnlyDictionary<string, CellValue> NewRow(IReadOnlyDictionary<string, CellValue> cells) => new RowCells(cells, new NamelessCell[0], true);

        internal static RowRef FirstRow(OpenProject project, string table) => Ref(project.Edits.Current.Tables[table].Rows[0]);

        internal static string Diameter(OpenProject project) => project.Edits.Current.Tables[Types].Headers.First(h => h.StartsWith("Diameter", StringComparison.Ordinal) && !h.EndsWith("unit", StringComparison.Ordinal));
    }
}
