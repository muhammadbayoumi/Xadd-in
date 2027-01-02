using System;
using System.Collections.Generic;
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
    internal sealed partial class Steps
    {
        private const int XlPdf = 0, PageBreakView = 2;

        internal static bool IsFormName(string name) => name.IndexOf("bar schedule", StringComparison.OrdinalIgnoreCase) >= 0;

        internal static string FormOf(string mark) => mark + " bar schedule";

        private static bool IsForm(object of)
        {
            dynamic sheet = of;
            return IsFormName((string)sheet.Name) && (int)sheet.ListObjects.Count == 0;
        }

        private static List<object> Sheets(object of) => ((System.Collections.IEnumerable)((dynamic)of).Worksheets).Cast<object>().ToList();

        private static string NameOf(object sheet) => (string)((dynamic)sheet).Name;

        // The first row of every page but the first, as Excel prints the sheet.
        private string BreaksOf(object of)
        {
            dynamic sheet = of;
            sheet.Activate();
            // Excel counts all its breaks only in the view that shows them.
            App.ActiveWindow.View = PageBreakView;
            var rows = new List<int>();
            for (int i = 1; i <= (int)sheet.HPageBreaks.Count; i++) rows.Add((int)sheet.HPageBreaks[i].Location.Row);
            int across = (int)sheet.VPageBreaks.Count;
            App.ActiveWindow.View = 1;
            return (rows.Count == 0 ? "none" : string.Join(", ", rows)) + (across == 0 ? "" : ", and " + across + " between columns");
        }

        private static string Rows(IEnumerable<int> firsts) => firsts.Any() ? string.Join(", ", firsts) : "none";

        // ---- 5: the printed sheet in a file of ours (#2691)

        private void PrintedFile()
        {
            foreach (string ours in new[] { Prepare.OurSheet, Prepare.LongSheet })
            {
                string source = Path.Combine(_copies, Prepare.Made, ours);
                dynamic book = Open(Copy(source, "5"));
                List<object> forms = Sheets((object)book).Where(IsForm).ToList();
                Dictionary<string, List<int>> breaks = Prepare.BreaksOf(source);
                Check(ours + ", opened", "no offer to repair, and the forms: " + string.Join(", ", breaks.Keys), "no dialog came; " + string.Join(", ", forms.Select(NameOf)), forms.Select(NameOf).SequenceEqual(breaks.Keys));
                foreach (object form in forms)
                {
                    dynamic sheet = form;
                    string name = NameOf(form), own = Prepare.PdfOf(source, name), pdf = Own("5-" + _made + "-" + name + ".pdf");
                    sheet.ExportAsFixedFormat(XlPdf, pdf);
                    int pages = Prepare.PagesOf(pdf), due = own == null ? 0 : Prepare.PagesOf(own);
                    string want = Rows(breaks[name]), have = BreaksOf(form);
                    Check("\"" + name + "\" of " + ours + ", as Excel's PDF", due + " page(s), as our own PDF; new pages at the rows: " + want, pages + " page(s); new pages at the rows: " + have + "; it prints at " + Plain((object)sheet.PageSetup.Zoom) + "%, as the build that made the copies wrote it",
                          due > 0 && due == breaks[name].Count + 1 && pages == due && have == want);
                }
                book.Close(false);
            }
        }

        // ---- 6: the printed sheet in an open workbook (#2692)

        private void PrintedInWorkbook()
        {
            string path = Copy("A", "6");
            dynamic book = Open(path);
            using (var desk = new Desk(_addin, _addin.Books, Path.Combine(_work, "unsaved-6"), _excel.MustLive))
            {
                ProjectActions one = desk.Open(path);
                var mine = new HashSet<string>();
                double diameter = 1300;
                void Wider()
                {
                    diameter += 10;
                    desk.Change(one.Project, b => b.Set(Types, FirstRow(one.Project, Types), Diameter(one.Project), CellValue.FromNumber(diameter)));
                }
                string Save() => desk.Press(one, one.Save);
                bool Saved(string said) => said.StartsWith("Saved", StringComparison.Ordinal) && !said.Contains("without its results");
                string Wrong() => FormsAreWrong((object)book, Prepare.Marks(one.Project), mine);
                Dictionary<string, string> All() => Sheets((object)book).ToDictionary(NameOf, Content);
                void Forms(string name, string expected, string said, string also = null)
                {
                    string wrong = Wrong() ?? also;
                    Check(name, expected, said + "; " + (wrong ?? "as the results say"), Saved(said) && wrong == null);
                }

                Wider();
                string first = Save();
                Forms("the first write", "saved; one form for each type, each value, width (within 0.4 points), height (within a pixel) and page as the results say", first);
                if (Sheets((object)book).All(s => NameOf(s) != FormOf(Prepare.Marks(one.Project).First()))) return;

                Dictionary<string, string> before = All();
                string file = Report.HashOf(path), off = Save();
                Check("Save again, with nothing changed", "the button is off and says so, so the writer of results is not asked; nothing is written", off, off.Contains("has no changes to save") && Same(before, All()) == null && Report.HashOf(path) == file);

                desk.Change(one.Project, b => b.Set(Piles, FirstRow(one.Project, Piles), "Easting", CellValue.FromNumber(4321)));
                string said = Save();
                Dictionary<string, string> after = All();
                Forms("a change that is not of the schedule", "saved; the forms as they were", said, before.Where(f => IsFormName(f.Key) && after[f.Key] != f.Value).Select(f => f.Key + " is another one").FirstOrDefault());

                before = All();
                string type = TwoBarsMore(_addin, desk, one.Project);
                said = Save();
                after = All();
                string others = string.Join(", ", before.Keys.Where(k => IsFormName(k) && after[k] != before[k]));
                Forms("two bars more in " + type, "saved; that type's form is another one, and the others as they were", said, others == FormOf(type) ? null : "the forms that changed: " + (others.Length == 0 ? "none" : others));

                // The user's own copies of a form: one as Excel names it, one renamed. All of each is looked at, not its values alone.
                string mark = Prepare.Marks(one.Project).First();
                foreach (string rename in new[] { null, "My own page" })
                {
                    dynamic form = book.Worksheets[FormOf(mark)];
                    form.Copy(Type.Missing, form);
                    if (rename != null) book.ActiveSheet.Name = rename;
                    mine.Add((string)book.ActiveSheet.Name);
                }
                Dictionary<string, string> copies = mine.ToDictionary(n => n, n => Whole((object)book.Worksheets[n]));
                string Copies() => mine.Where(n => Sheets((object)book).All(s => NameOf(s) != n) || Whole((object)book.Worksheets[n]) != copies[n]).Select(n => "the user's " + n + " is another one or gone").FirstOrDefault();
                Wider();
                Forms("a copy of a form, and a renamed one: " + string.Join(", ", mine), "saved; the forms are right, and both copies as they were: values, formulas, looks, widths, heights, merges", Save(), Copies());

                string gone = LastTypeAway(desk, one.Project);
                Forms("the type " + gone + " taken away", "saved; its form is gone, the others are right, and both copies as they were", Save(), Copies());

                bool isFiltered = false;
                try
                {
                    ((dynamic)book.Worksheets[FormOf(mark)]).UsedRange.AutoFilter(1);
                    isFiltered = (bool)book.Worksheets[FormOf(mark)].AutoFilterMode;
                }
                catch (COMException) { }
                if (!isFiltered) NotTried("a filter on the form", "Excel puts none on this sheet.");
                else
                {
                    Wider();
                    Forms("a filter on the form", "saved; the form is right, and the filter gone", Save(), (bool)book.Worksheets[FormOf(mark)].AutoFilterMode ? "the filter is on it still" : Copies());
                }

                // The window's Save writes the inputs always. What is refused is all of the results, and it says which sheet and what to do.
                void Refused(string name, string sentence, Action protect, Action change, Action free)
                {
                    protect();
                    change();
                    Dictionary<string, string> was = Results((object)book);
                    // What the project holds before the press: a save may take in what it finds in the workbook, and that must not count as asked for.
                    string due = Prepare.Inputs(one.Project), hash = Report.HashOf(path), words = Save();
                    string changed = Same(was, Results((object)book));
                    // The file on the disk, read anew: every input of the project, the rows that went among them.
                    bool isIn = Report.HashOf(path) != hash && InputsIn(path) == due;
                    Check(name, "the inputs are saved, no sheet of results is touched, and it says: … was saved without its results. " + sentence, words + "; the sheets of results: " + (changed ?? "as they were") + "; the inputs "
                        + (isIn ? "are in the file, each as in the project" : "ARE NOT ALL IN THE FILE") + "; the file was " + Short(hash) + " and is " + Short(Report.HashOf(path)), words.Contains("was saved without its results. " + sentence) && changed == null && isIn);
                    free();
                    Wider();
                    Forms(name + ", and free again", "saved, and the forms are right", Save(), Copies());
                }
                Refused("the form's sheet protected", "The sheet " + FormOf(mark) + " is protected. Unprotect it.", () => book.Worksheets[FormOf(mark)].Protect(), Wider, () => book.Worksheets[FormOf(mark)].Unprotect());
                string next = Prepare.Marks(one.Project).Last();
                Refused("the workbook's structure protected, and the type " + next + " taken away", "The workbook's structure is protected, so " + FormOf(next) + " can't be deleted. Unprotect it.",
                        () => book.Protect(Type.Missing, true), () => { Wider(); LastTypeAway(desk, one.Project); }, () => book.Unprotect());
            }
            NotTried("no printer", "It would need the user's printers taken away from Windows, which this program does not do.");
        }

        // Against what the add-in's own writer was asked for: a form for each type and no other, and each as it has to be. Null where all is right.
        private string FormsAreWrong(object book, IReadOnlyList<string> marks, ICollection<string> mine)
        {
            IReadOnlyList<PrintedSheet> asked = _addin.Results.Last?.Printed;
            if (asked == null) return "no results were written";
            List<object> forms = Sheets(book).Where(s => IsForm(s) && !mine.Contains(NameOf(s))).ToList();
            string want = string.Join(", ", marks.Select(FormOf).OrderBy(n => n)), have = string.Join(", ", forms.Select(NameOf).OrderBy(n => n));
            if (have != want || string.Join(", ", asked.Select(a => a.Name).OrderBy(n => n)) != want) return "the forms are " + (have.Length == 0 ? "none" : have) + ", and not " + want;
            foreach (object of in forms)
            {
                dynamic sheet = of;
                string name = NameOf(of);
                PrintedSheet form = asked.First(a => a.Name == name);
                int rows = form.RowsMm.Count, columns = form.ColumnsMm.Count;
                object all = sheet.Range[sheet.Cells[1, 1], sheet.Cells[rows, columns]].Value2;
                var has = (object[,])all;
                object[,] due = form.Values();
                int r0 = due.GetLowerBound(0), c0 = due.GetLowerBound(1);
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < columns; c++)
                        if (Kind(has[r + 1, c + 1]) != Kind(due[r + r0, c + c0]) || Plain(has[r + 1, c + 1]) != Plain(due[r + r0, c + c0])) return name + " has the " + Kind(has[r + 1, c + 1]) + " \"" + Plain(has[r + 1, c + 1]) + "\" in row " + (r + 1) + " column " + (c + 1) + ", and not the " + Kind(due[r + r0, c + c0]) + " \"" + Plain(due[r + r0, c + c0]) + "\"";
                dynamic used = sheet.UsedRange;
                if ((int)used.Row + (int)used.Rows.Count - 1 > rows || (int)used.Column + (int)used.Columns.Count - 1 > columns) return name + " holds more than its form: " + (string)used.Address;
                for (int c = 0; c < columns; c++)
                {
                    double width = (double)sheet.Columns[c + 1].Width, points = PrintedSheet.RowPoints(form.ColumnsMm[c]);
                    if (Math.Abs(width - points) > 0.4) return name + "'s column " + (c + 1) + " is " + Plain(width) + " points wide, and not " + Plain(points);
                }
                for (int r = 0; r < rows; r++)
                {
                    double height = (double)sheet.Rows[r + 1].Height, points = Math.Min(409.5, PrintedSheet.RowPoints(form.RowsMm[r]));
                    // A height is a whole number of the screen's pixels: at 125% they are 0.6 points each.
                    if (Math.Abs(height - points) > 0.75) return name + "'s row " + (r + 1) + " is " + Plain(height) + " points high, and not " + Plain(points);
                }
                var firsts = new List<int>();
                int row = 1;
                foreach (int page in form.PageRows.Take(form.PageRows.Count - 1)) firsts.Add(row += page);
                string breaks = BreaksOf(of);
                if (breaks != Rows(firsts)) return name + " has new pages at the rows: " + breaks + ", and not " + Rows(firsts);
                string size = Plain((object)sheet.PageSetup.Zoom);
                if (size != Plain(form.PrintPercent)) return name + " prints at " + size + "%, and not " + form.PrintPercent + "%";
            }
            return null;
        }

        /// <summary>Another number of bars in the first zone that has one. Gives its type. The command check tries it without Excel, too.</summary>
        internal static string TwoBarsMore(AddIn addin, Desk desk, OpenProject project)
        {
            TableSchema zones = addin.Product.Format.Tables.First(t => t.Columns.Any(c => c.Header == "Count") && t.Columns.Any(c => c.Header == "Bar"));
            RowSnapshot zone = project.Edits.Current.Tables[zones.TableId].Rows.First(r => r["Count"].Number > 0);
            desk.Change(project, b => b.Set(zones.TableId, Ref(zone), "Count", CellValue.FromNumber(zone["Count"].Number + 2)));
            return zone["Type"].Text;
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

        // A number and a text of the same signs are two things to the add-in.
        private static string Kind(object value) => Plain(value).Length == 0 ? "blank" : value is string ? "text" : value is bool ? "answer" : "number";

        private static string Hash(string text)
        {
            using (var hash = System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).Substring(0, 16);
        }

        // Every value of a sheet, and where it stands.
        private static string Content(object of)
        {
            dynamic used = ((dynamic)of).UsedRange;
            object all = used.Value2;
            return Hash((string)used.Address + ":" + (all is object[,] many ? string.Join("|", many.Cast<object>().Select(Plain)) : Plain(all)));
        }

        // All of a sheet that a user sees or prints: formulas, widths, heights, each cell's look, lines and merge, the page, and the names that are of the sheet.
        private static string Whole(object of) => Whole(of, true);

        // withNames: the names that are of the sheet too, and its print area. They hold the sheet's own name, so a copy's are others.
        private static string Whole(object of, bool withNames)
        {
            dynamic sheet = of, used = sheet.UsedRange;
            object all = used.Formula;
            var text = new System.Text.StringBuilder((string)used.Address + ":" + (all is object[,] many ? string.Join("|", many.Cast<object>().Select(Plain)) : Plain(all)));
            object values = used.Value2;
            text.Append(values is object[,] kinds ? string.Concat(kinds.Cast<object>().Select(v => Kind(v)[0])) : Kind(values));
            int rows = (int)used.Row + (int)used.Rows.Count - 1, columns = (int)used.Column + (int)used.Columns.Count - 1;
            for (int c = 1; c <= columns; c++) text.Append(";w").Append(Plain((object)sheet.Columns[c].Width));
            for (int r = 1; r <= rows; r++) text.Append(";h").Append(Plain((object)sheet.Rows[r].Height)).Append('b').Append(Plain((object)sheet.Rows[r].PageBreak));

            // Each call goes between two processes, and a cell at a time took 42 seconds for one form: so a whole area is asked, and halved where it is not all alike.
            void Look(string name, params Func<object, object>[] asks) => Areas(text.Append(";").Append(name), (object)sheet, 1, 1, rows, columns, asks);
            Look("size", r => ((dynamic)r).Font.Size, r => ((dynamic)r).Font.Name, r => ((dynamic)r).Font.Bold, r => ((dynamic)r).Font.Color);
            Look("place", r => ((dynamic)r).HorizontalAlignment, r => ((dynamic)r).VerticalAlignment);
            Look("fold", r => ((dynamic)r).WrapText, r => ((dynamic)r).ShrinkToFit, r => ((dynamic)r).NumberFormat);
            Look("ground", r => ((dynamic)r).Interior.ColorIndex, r => ((dynamic)r).Interior.Color);
            // Of an area: its four edges, and the lines between its cells across and down.
            foreach (int side in new[] { 7, 8, 9, 10, 11, 12 })
            {
                int at = side;
                Look("line" + at, r => ((dynamic)r).Borders[at].LineStyle, r => ((dynamic)r).Borders[at].Weight, r => ((dynamic)r).Borders[at].Color);
            }
            Areas(text.Append(";merged"), (object)sheet, 1, 1, rows, columns, r => ((dynamic)r).MergeCells is bool merged && !merged ? "no" : (string)((dynamic)r).Cells[1, 1].MergeArea.Address == (string)((dynamic)r).Address ? "one" : (object)null);
            dynamic page = sheet.PageSetup;
            text.Append(";p").Append(withNames ? (string)page.PrintArea : "").Append('/').Append(Plain((object)page.LeftMargin)).Append('/').Append(Plain((object)page.TopMargin)).Append('/').Append(Plain((object)page.Zoom)).Append('/').Append(Plain((object)page.Orientation))
                .Append('/').Append(Plain((object)page.PaperSize)).Append('/').Append(Plain((object)page.RightMargin)).Append('/').Append(Plain((object)page.BottomMargin)).Append('/').Append(Plain((object)page.HeaderMargin)).Append('/').Append(Plain((object)page.FooterMargin))
                .Append('/').Append(Plain((object)page.CenterHorizontally)).Append('/').Append(Plain((object)page.CenterVertically)).Append('/').Append(Plain((object)page.PrintTitleRows)).Append('/').Append(Plain((object)page.FitToPagesWide)).Append('/').Append(Plain((object)page.FitToPagesTall));
            if (withNames) foreach (dynamic name in sheet.Names) text.Append(";n").Append((string)name.Name).Append((string)name.RefersTo);
            return Hash(text.ToString());
        }

        // One look over an area: as one where every part of it answers alike, else over its two halves. Excel answers null or DBNull for an area that is not all alike.
        private static void Areas(System.Text.StringBuilder text, object on, int top, int left, int bottom, int right, params Func<object, object>[] asks)
        {
            dynamic sheet = on;
            object area = sheet.Range[Letters(left) + top + ":" + Letters(right) + bottom];
            var answers = new List<string>();
            foreach (var ask in asks)
            {
                object answer = ask(area);
                if (answer == null || answer is DBNull) break;
                answers.Add(Plain(answer));
            }
            bool isOne = top == bottom && left == right;
            if (answers.Count == asks.Length || isOne)
            {
                text.Append(' ').Append(top).Append('/').Append(left).Append('-').Append(bottom).Append('/').Append(right).Append('=').Append(string.Join(",", answers));
                return;
            }
            if (bottom - top >= right - left)
            {
                int half = (top + bottom) / 2;
                Areas(text, on, top, left, half, right, asks);
                Areas(text, on, half + 1, left, bottom, right, asks);
            }
            else
            {
                int half = (left + right) / 2;
                Areas(text, on, top, left, bottom, half, asks);
                Areas(text, on, top, half + 1, bottom, right, asks);
            }
        }

        private static string Letters(int column) => column <= 26 ? ((char)(64 + column)).ToString() : Letters((column - 1) / 26) + Letters((column - 1) % 26 + 1);

        // The sheets of results: those that hold no table of the project.
        private Dictionary<string, string> Results(object book)
        {
            var inputs = new HashSet<string>(_addin.Product.Format.Tables.Select(t => t.DefaultName), StringComparer.OrdinalIgnoreCase);
            return Sheets(book).Where(s => !((System.Collections.IEnumerable)((dynamic)s).ListObjects).Cast<dynamic>().Any(t => inputs.Contains((string)t.Name))).ToDictionary(NameOf, Whole);
        }

        private static string Same(Dictionary<string, string> was, Dictionary<string, string> now)
        {
            var wrong = was.Keys.Union(now.Keys).Where(k => !was.ContainsKey(k) || !now.ContainsKey(k) || was[k] != now[k]).ToList();
            return wrong.Count == 0 ? null : "another one, come or gone: " + string.Join(", ", wrong);
        }

        // ---- 7: saves and their events

        private delegate void BeforeClose(object book, ref bool cancel);
        private delegate void BeforeSave(object book, bool asksWhere, ref bool cancel);
        private delegate void AfterSave(object book, bool isSaved);
        private static readonly Guid AppEvents = new Guid("00024413-0000-0000-C000-000000000046");

        private void Saves()
        {
            const string heard = "the add-in: saved", closed = "the add-in: closed";
            string path = Copy("B", "7");
            dynamic book = Open(path);
            var events = new List<string>();
            bool cancel = false;
            string Name(object which) { try { return (string)((dynamic)which).Name; } catch (COMException) { return "?"; } }
            BeforeClose closing = (object which, ref bool stop) => { stop |= cancel; events.Add("WorkbookBeforeClose " + Name(which) + (cancel ? ", cancelled here" : "")); };
            BeforeSave saving = (object which, bool asks, ref bool _) => events.Add("WorkbookBeforeSave " + Name(which) + " SaveAsUI " + asks);
            AfterSave saved = (which, isSaved) => events.Add("WorkbookAfterSave " + Name(which) + " Success " + isSaved);
            object app = App;
            ComEventsHelper.Combine(app, AppEvents, 0x622, closing);
            ComEventsHelper.Combine(app, AppEvents, 0x623, saving);
            ComEventsHelper.Combine(app, AppEvents, 0xB5F, saved);
            ISpreadsheet books = _addin.Books;
            Action<IOpenBook> heardSaved = b => events.Add(heard + " " + Path.GetFileName(b.Path ?? "?")), heardClosed = b => events.Add(closed);
            books.Saved += heardSaved;
            books.Closed += heardClosed;
            try
            {
                using (var desk = new Desk(_addin, books, Path.Combine(_work, "unsaved-7"), _excel.MustLive))
                {
                    ProjectActions one = desk.Open(path);
                    string Events() { desk.Pump(1.5); string all = events.Count == 0 ? "no event" : string.Join("; ", events); events.Clear(); return all; }
                    void Change(double value) => desk.Change(one.Project, b => b.Set(Types, FirstRow(one.Project, Types), Diameter(one.Project), CellValue.FromNumber(value)));
                    Events();

                    Change(1310);
                    string said = desk.Press(one, one.Save), came = Events(), has = DiameterIn(path);
                    Check("a save through the workbook", "saved; Excel says that it saved, the add-in hears it, and the file has 1310", said + ". " + came + ". The file has " + has,
                          said.StartsWith("Saved", StringComparison.Ordinal) && came.Contains("Success True") && came.Contains(heard) && has == "1310");
                    book.SaveCopyAs(Own("7-copy.xlsx"));
                    Seen("SaveCopyAs", "what each event says, and what the window says", Events() + ". " + Desk.Says(one));
                    book.SaveAs(Own("7-as.xlsx"));
                    Seen("SaveAs", "what each event says, and what the window says", Events() + ". " + Desk.Says(one));
                    int open = (int)App.Workbooks.Count;
                    cancel = true;
                    book.Close(false);
                    came = Events();
                    Check("a close that is cancelled", "Excel asks before it, the workbook stays open, and the add-in hears no close", came + "; " + App.Workbooks.Count + " workbooks open, before " + open + ". " + Desk.Says(one),
                          came.Contains("WorkbookBeforeClose") && !came.Contains(closed) && (int)App.Workbooks.Count == open);
                    cancel = false;
                    book.Close(false);
                    came = Events() + "; " + Events();
                    // To a program outside it Excel hands its events on another thread than Excel's own, and there the add-in's clock for a close cannot ask Excel.
                    Seen("a close", "what each event says; whether the add-in hears it is seen on the screen, in the steps 16 and 21, where the events come on Excel's own thread", came + "; " + App.Workbooks.Count + " workbooks open");
                }

                // Last, and the stricter one last of all: Excel may answer it with a dialog, and that stops the run.
                foreach (var share in new[] { (How: FileShare.ReadWrite | FileShare.Delete, Words: "that lets others write"), (How: FileShare.Read, Words: "that lets others only read") })
                {
                    string name = "a save while another program reads the file, one " + share.Words, read = Copy("B", "7");
                    book = Open(read);
                    using (var desk = new Desk(_addin, books, Path.Combine(_work, "unsaved-7"), _excel.MustLive))
                    {
                        ProjectActions one = desk.Open(read);
                        desk.Change(one.Project, b => b.Set(Types, FirstRow(one.Project, Types), Diameter(one.Project), CellValue.FromNumber(1320)));
                        string Events() { desk.Pump(1.5); string all = events.Count == 0 ? "no event" : string.Join("; ", events); events.Clear(); return all; }
                        Events();
                        string said, has;
                        FileStream reader = null;
                        try { reader = new FileStream(read, FileMode.Open, FileAccess.Read, share.How); }
                        catch (IOException e) { NotTried(name, "Excel holds the file so that no such reader can come: " + e.Message); }
                        if (reader == null) { book.Close(false); continue; }
                        using (reader) said = desk.Press(one, one.Save);
                        has = DiameterIn(read);
                        Check(name, "saved, and the file has it; or not saved, and the window says so", said + ". " + Events() + ". The file has " + has, has == "1320" ? said.StartsWith("Saved", StringComparison.Ordinal) : one.Banners.Any(b => b.Id == ProjectActions.NotSavedId && b.Text.Length > 0));
                        said = desk.Press(one, one.Save);
                        has = DiameterIn(read);
                        Check("the save after that", "the file has 1320", said + ". " + Events() + ". The file has " + has, has == "1320");
                        book.Close(false);
                        desk.Pump(1);
                    }
                }
            }
            finally
            {
                books.Saved -= heardSaved;
                books.Closed -= heardClosed;
                ComEventsHelper.Remove(app, AppEvents, 0x622, closing);
                ComEventsHelper.Remove(app, AppEvents, 0x623, saving);
                ComEventsHelper.Remove(app, AppEvents, 0xB5F, saved);
            }
        }

        // Every input in the file as it is on the disk, by the add-in's own reader.
        private string InputsIn(string path) => Prepare.InputsIn(_addin, path, Own("read-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".xlsx"));

        // The first type's diameter in the file as it is on the disk, read by the add-in's own reader and not by Excel.
        private string DiameterIn(string path) => Prepare.DiameterIn(_addin, path, Own("read-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".xlsx"));

        // ---- 23: a read-only file, last of all

        private void ReadOnly()
        {
            const string file = "01-simple-pile.xlsx",
                         sentence = file + " is read-only, so Excel can't save it. Make the file writable, then close it in Excel and open it again. Or use Save as.";
            string path = Copy("H", "23", file);
            File.SetAttributes(path, FileAttributes.ReadOnly);
            string hash = Report.HashOf(path);
            dynamic book = Open(path);
            // Excel may calculate a file as it opens, and then it holds it for changed. From here on Saved is True, before the project comes near it, and neither
            // its opening nor a refusal may change that.
            bool opened = (bool)book.Saved;
            book.Saved = true;
            TableSchema types = Schema(Types);
            using (var desk = new Desk(_addin, _addin.Books, Path.Combine(_work, "unsaved-23"), _excel.MustLive))
            {
                ProjectActions one = desk.Open(path);
                desk.Pump(1);
                string header = Diameter(one.Project);
                Dictionary<string, List<string[]>> Inputs(object of) => _addin.Product.Format.Tables.Where(t => HasTable(of, t)).ToDictionary(t => t.DefaultName, t => Cells(Table(of, t)));
                string See() => "diameter " + Value((object)book, types, header, 1) + ", " + (int)book.Sheets.Count + " sheets, Saved " + (bool)book.Saved + ", " + Short(Report.HashOf(path));
                Dictionary<string, List<string[]>> inputs = Inputs((object)book);
                string was = See();
                if (!Check("before", "Excel has it open read-only, and the project's opening left Saved True", was + ", read-only " + (bool)book.ReadOnly + "; Saved was " + opened + " as it was opened", (bool)book.ReadOnly && (bool)book.Saved)) return;
                desk.Change(one.Project, b => b.Set(Types, FirstRow(one.Project, Types), header, CellValue.FromNumber(1234)));
                foreach (var press in new[] { (Button: one.Save, Banner: ProjectActions.NotSavedId), (Button: one.OpenThere, Banner: ProjectActions.NotThereId) })
                {
                    // Each press answers in a banner of its own: an older one's words prove nothing about this press.
                    bool wasThere = one.Banners.Any(b => b.Id == press.Banner);
                    desk.Press(one, press.Button);
                    string words = one.Banners.FirstOrDefault(b => b.Id == press.Banner)?.Text, now = See();
                    bool isHere = one.Project.Edits.Current.Tables[Types].Rows[0][header] == CellValue.FromNumber(1234) && one.Project.HasUnsavedWork;
                    Check(press.Button.Label, "refused: \"" + sentence + "\" No Save As window; diameter, sheets, Saved and the file as before; the change is in the project still, unsaved",
                          (words ?? "no answer of its own") + (wasThere ? " (that banner was there before the press)" : "") + " Then: " + now + (isHere ? "; the change is here, unsaved" : "; THE CHANGE IS NOT HERE"),
                          words != null && words.Contains(sentence) && !wasThere && now == was && Report.HashOf(path) == hash && isHere);
                }
                book.Close(false);
                desk.Pump(2);
                File.SetAttributes(path, FileAttributes.Normal);
                string last = desk.Press(one, one.Save);
                // Another look than the window's own: Excel opens the file anew.
                book = Open(path);
                string has = Value((object)book, types, header, 1);
                Dictionary<string, List<string[]>> after = Inputs((object)book);
                inputs[types.DefaultName][1][Array.IndexOf(inputs[types.DefaultName][0], header)] = "1234";
                string differ = inputs.Select(t => after.TryGetValue(t.Key, out List<string[]> rows) ? Differ(t.Value, rows) is string d ? t.Key + ": " + d : null : t.Key + " is gone").FirstOrDefault(d => d != null);
                Check("closed, the mark taken off, and Save", "saved; the file has the diameter 1234, and every other input as before", last + "; the diameter in the file is " + has + "; " + (differ ?? "every other input as before"),
                      last.StartsWith("Saved", StringComparison.Ordinal) && has == "1234" && differ == null);
                book.Close(false);
            }
        }

        private static bool HasTable(object of, TableSchema schema) =>
            Sheets(of).Any(s => ((System.Collections.IEnumerable)((dynamic)s).ListObjects).Cast<dynamic>().Any(t => string.Equals((string)t.Name, schema.DefaultName, StringComparison.OrdinalIgnoreCase)));
    }
}
