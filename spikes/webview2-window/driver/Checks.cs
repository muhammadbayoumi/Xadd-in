using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using MbiWebWindowTest;

internal static partial class Program
{
    // ---- known values
    private static string[] RowOf(int i, string tag) => new[]
    {
        tag + "-" + (i + 1).ToString("000"), i % 7 == 3 ? "" : "T" + (i % 4 + 1), (1000 + i * 1.375).ToString("R", CultureInfo.InvariantCulture), (-250.125 + i / 8.0).ToString("R", CultureInfo.InvariantCulture),
        i % 5 == 2 ? "" : (12.123456m + i).ToString(CultureInfo.InvariantCulture), (-18.5 - i % 3).ToString("R", CultureInfo.InvariantCulture), i % 2 == 0 ? "Yes" : "No", i % 3 == 0 ? "قاعدة " + (i + 1) : "00" + (i % 10), (0.1 * (i % 9)).ToString("0.0", CultureInfo.InvariantCulture),
    }.Select(v => v == "0.0" ? "0" : v).ToArray();

    private static string Compare(List<string[]> want, List<string[]> got)
    {
        if (want.Count != got.Count) return "rows: wanted " + want.Count + ", got " + got.Count;
        var wrong = new List<string>();
        for (int r = 0; r < want.Count; r++) for (int c = 0; c < want[r].Length; c++) if (want[r][c] != got[r][c]) wrong.Add("r" + (r + 1) + "c" + (c + 1) + " «" + want[r][c] + "»≠«" + got[r][c] + "»");
        return wrong.Count == 0 ? "" : wrong.Count + " cells differ: " + string.Join(", ", wrong.Take(4));
    }

    private static List<string[]> SheetRows(Desk d, dynamic range) => d.Ask(() =>
    {
        object v = range.Value2; var a = v as object[,];
        if (a == null) return new List<string[]> { new[] { Xlsx.Text(v) } };
        return Enumerable.Range(1, a.GetLength(0)).Select(r => Enumerable.Range(1, a.GetLength(1)).Select(c => Xlsx.Text(a[r, c])).ToArray()).ToList();
    });
    private static dynamic Table(Desk d, dynamic book) => d.Ask(() => { foreach (dynamic s in book.Worksheets) foreach (dynamic t in s.ListObjects) if ((string)t.Name == Xlsx.Table) return t; return null; });
    private static List<string[]> TableRows(Desk d, dynamic book) => Xlsx.Trim(SheetRows(d, Table(d, book).DataBodyRange));
    private static dynamic Book(Desk d, string name) => d.Ask(() => d.App.Workbooks[name]);
    private static string Books(string name) => Path.Combine(Desk.Out, "books", name);

    // ---- dialogs, which belong to the same Excel
    private static IntPtr Dialog(Desk d, string what)
    {
        IntPtr found = IntPtr.Zero;
        Desk.Wait("the question: " + what, 15, () => { found = d.Tops("#32770").FirstOrDefault(h => Desk.IsWindowVisible(h) && h == Desk.Front()); return found != IntPtr.Zero; });
        Thread.Sleep(150);
        return found;
    }
    private static void Answer(Desk d, string what, ushort key)
    {
        IntPtr h = Dialog(d, what);
        d.Key(key);
        Desk.Wait("the question to close: " + what, 10, () => !Desk.IsWindow(h) || !Desk.IsWindowVisible(h));
    }
    private static void SaveAs(Desk d, string path)
    {
        IntPtr h = Dialog(d, "Save as");
        Thread.Sleep(500);
        d.UseLayout(Desk.English);
        d.Key('A', ctrl: true);
        d.Type(path, Desk.English);
        d.Key(Enter);
        try { Desk.Wait("the save dialog to close", 15, () => !Desk.IsWindow(h)); }
        catch (TimeoutException) { d.Shot("save-stuck-" + d.Pid, h); throw; }
        Desk.Wait("the saved file", 10, () => File.Exists(path));
    }

    private static void Row(Desk d, params string[] values)
    {
        for (int i = 0; i < values.Length; i++)
        {
            bool arabic = values[i].Any(ch => ch > 0x600);
            d.UseLayout(arabic ? Desk.Arabic : Desk.English);
            d.Type(values[i], arabic ? Desk.Arabic : Desk.English);
            d.Key(i < values.Length - 1 ? Tab : Enter);
        }
        d.UseLayout(Desk.English);
    }
    private static void ToRow(Desk d, int row) { d.Key(Home, ctrl: true); for (int i = 0; i < row; i++) d.Key(Down); Expect2(d, row + ",0"); }
    private static void Expect2(Desk d, string at) => Desk.Wait("the cell " + at, 5, () => At(d) == at);

    // Check 4. Record only.
    private static void Clicks(Desk d)
    {
        IntPtr excel = d.Tops("XLMAIN").First(Desk.IsWindowVisible), page = d.Window();
        // What a click on Excel's taskbar button does.
        Desk.PostMessage(excel, 0x112, (IntPtr)0xF120, IntPtr.Zero);
        Desk.Wait("Excel back by hand", 10, () => !Desk.IsIconic(excel));
        Thread.Sleep(500);
        Record("after bringing Excel back by hand, in front", null, (d.WindowInFront() ? "the window" : d.ExcelInFront() ? "Excel" : "another program") + "; window still visible: " + Desk.IsWindowVisible(page));
        dynamic sheet = d.Ask(() => d.App.ActiveWorkbook.ActiveSheet);
        d.Ask(() => { sheet.Range["G1:G20"].ClearContents(); sheet.Range["G1"].Select(); return 0; });
        if (d.ExcelInFront())
        {
            d.UseLayout(Desk.English); d.Mark(); d.Key('8'); d.Key(Enter); Thread.Sleep(200);
            Record("typing right after bringing Excel back, with no click, reached Excel", null, "G1=«" + Xlsx.Text(d.Ask(() => (object)sheet.Range["G1"].Value2)) + "»; keyboard " + Desk.KeyboardOwner());
        }
        Desk.ShowWindow(excel, 9); Desk.ShowWindow(page, 9);
        Desk.MoveWindow(excel, 0, 0, 930, 1000, true); Desk.MoveWindow(page, 935, 100, 980, 800, true);
        d.UseLayout(Desk.English); d.BringExcel(); d.BringWindow(); d.UseLayout(Desk.English); // both above every other program, side by side
        Thread.Sleep(700);
        int toExcel = 0, toPage = 0; var notes = new List<string>();
        for (int i = 0; i < 10; i++)
        {
            dynamic cell = d.Ask(() => sheet.Range["B" + (6 + i)]);
            double cx = d.Ask(() => (double)d.App.ActiveWindow.ActivePane.PointsToScreenPixelsX((int)((double)cell.Left + (double)cell.Width / 2)));
            double cy = d.Ask(() => (double)d.App.ActiveWindow.ActivePane.PointsToScreenPixelsY((int)((double)cell.Top + (double)cell.Height / 2)));
            if (i == 0) Record("where B6 is", null, cx + "," + cy);
            d.Mark(); d.Click(cx, cy);
            string owner = Desk.KeyboardOwner();
            d.Key((ushort)('1' + i % 9)); d.Key(Enter); Thread.Sleep(150);
            string at = d.Ask(() => (string)d.App.ActiveCell.Address[false, false]), got = Xlsx.Text(d.Ask(() => (object)cell.Value2));
            int leaked = d.Since().Count(e => e[1] == "key" && e[2].Contains("keydown"));
            if (got == (1 + i % 9).ToString()) toExcel++; else notes.Add("click " + (i + 1) + " in Excel: B" + (6 + i) + "=«" + got + "», at " + at + ", keyboard " + owner + ", page keys " + leaked);

            string value = "w" + i;
            d.ClickPage("r" + (i % 10) + "c0");
            owner = Desk.KeyboardOwner();
            d.Type(value, Desk.English); d.Key(Enter); Thread.Sleep(150);
            if (d.Cell(i % 10, 0) == value) toPage++; else notes.Add("click " + (i + 1) + " in the window: «" + d.Cell(i % 10, 0) + "», keyboard " + owner);
        }
        Record("clicks into Excel whose next key reached Excel", null, toExcel + " of 10");
        Record("clicks into the window whose next key reached the window", null, toPage + " of 10");
        foreach (string n in notes) Record("note", null, n);
        d.Shot("side-by-side-window", page);
    }

    // Check 3. The whole flow, ten times.
    private static void Flow(Desk d, int from, int to)
    {
        dynamic other = Book(d, "Other.xlsx");
        if (from == 1) { d.BringExcel(); d.OpenWindow(); } // the add-in's button starts the flow
        string otherBefore = d.Everything(other), path = Books("Flow.xlsx"), model = Path.Combine(Desk.Out, "flow-model.json");
        var want = from > 1 ? Desk.Json.Deserialize<List<string[]>>(File.ReadAllText(model)) : new List<string[]>();
        if (from == 1) { File.Delete(path); if (Desk.Rows(d.Project()).Count > 0) { NewProject(d); } }
        for (int i = from; i <= to; i++)
        {
            string round = "round " + i + ": ", bad = "";
            void Check(string what, bool ok, string more = "") { if (!ok) bad += what + (more.Length > 0 ? " (" + more + ")" : "") + "; "; }
            // Typing starts with no click: the keyboard must already be in the window.
            Check("window in front, Excel minimized", d.WindowInFront() && d.ExcelMinimized());
            ToRow(d, want.Count);
            var typed = new[] { "W-" + i, "T" + i, (i * 1.25).ToString(CultureInfo.InvariantCulture), (-i / 8.0).ToString(CultureInfo.InvariantCulture), "", "-18.5", "Yes", i % 2 == 0 ? "قاعدة شرق" : "007", "0.75" };
            Row(d, typed); want.Add(typed);
            Desk.Wait("the typed row", 5, () => Desk.Rows(d.Project()).Count == want.Count);
            Check("the window's rows", Compare(want, Desk.Rows(d.Project())) == "", Compare(want, Desk.Rows(d.Project())));
            d.Key('S', ctrl: true);
            if (i == 1) SaveAs(d, path);
            Thread.Sleep(300);
            if (i == 1) Check("the saved file", Compare(want, Xlsx.Read(path)) == "", Compare(want, Xlsx.Read(path)));

            d.ToExcel();
            dynamic book = Book(d, "Flow.xlsx");
            Check("the tables in Excel", Compare(want, TableRows(d, book)) == "", Compare(want, TableRows(d, book)));
            // A new row the way a person adds one: Tab in the table's last cell. The selection moves by code, the keys are real.
            dynamic table = Table(d, book);
            d.Ask(() => { dynamic body = table.DataBodyRange; body.Cells[body.Rows.Count, body.Columns.Count].Select(); return 0; });
            d.Key(Tab);
            var inExcel = new[] { "E-" + i, "ن" + "وع", (i * 2.5).ToString(CultureInfo.InvariantCulture), "3", "1.5", "-20", "No", "C" + i, "0.5" };
            Row(d, inExcel); want.Add(inExcel);
            Desk.Wait("Excel to take the row", 5, () => TableRows(d, book).Count == want.Count);
            Check("keys typed in Excel", Compare(want, TableRows(d, book)) == "", Compare(want, TableRows(d, book)));
            Check("Excel in front", d.ExcelInFront());

            d.OpenWindow();
            Check("the window after Excel", Compare(want, Desk.Rows(d.Project())) == "", Compare(want, Desk.Rows(d.Project())));
            Check("the other workbook", d.Everything(other) == otherBefore);
            Record(round + "nothing lost, right program in front", bad == "", bad == "" ? want.Count + " rows; keyboard: " + Desk.KeyboardOwner() : bad);
        }
        File.WriteAllText(model, Desk.Json.Serialize(want), new UTF8Encoding(false));
        d.Shot("flow-" + to, d.Window());
    }

    // Check 3b. Two projects, two workbooks, one window.
    private static void Two(Desk d)
    {
        List<string[]> a = Enumerable.Range(0, 5).Select(i => RowOf(i, "A")).ToList(), b = Enumerable.Range(0, 6).Select(i => RowOf(i, "B")).ToList();
        Xlsx.Write(Books("A.xlsx"), a); Xlsx.Write(Books("B.xlsx"), b);
        d.BringExcel();
        dynamic other = Book(d, "Other.xlsx"); string otherBefore = d.Everything(other);
        dynamic bookA = d.Ask(() => d.App.Workbooks.Open(Books("A.xlsx"))), bookB = d.Ask(() => d.App.Workbooks.Open(Books("B.xlsx")));
        d.OpenWindow();
        string Id(string name) => (string)((System.Collections.ArrayList)d.State()["projects"]).Cast<Dictionary<string, object>>().First(p => (string)p["name"] == name)["id"];
        List<string[]> Of(string name) => Desk.Rows(d.Project(Id(name)));
        Record("both workbooks are listed", Compare(a, Of("A.xlsx")) + Compare(b, Of("B.xlsx")) == "", Compare(a, Of("A.xlsx")) + Compare(b, Of("B.xlsx")));

        d.ClickPage("project-" + Id("A.xlsx")); d.ClickPage("r0c0"); d.Type("A-changed", Desk.English); d.Key(Enter); a[0][0] = "A-changed";
        d.ClickPage("project-" + Id("B.xlsx")); d.ClickPage("r1c0"); d.Type("B-changed", Desk.English); d.Key(Enter); b[1][0] = "B-changed";
        d.ClickPage("project-" + Id("A.xlsx"));
        d.Ask(() => { bookB.Activate(); return 0; }); Thread.Sleep(400);
        Record("the active workbook changes and the window keeps the keyboard", d.WindowInFront(), Desk.KeyboardOwner());
        d.ClickPage("r2c0"); d.Type("A-again", Desk.English); d.Key(Enter); a[2][0] = "A-again";
        Expect("typing still goes to A", "A-again", () => Of("A.xlsx")[2][0]);
        d.ToExcel();
        Record("Open in Excel shows A", d.Ask(() => (string)d.App.ActiveWorkbook.Name) == "A.xlsx", d.Ask(() => (string)d.App.ActiveWorkbook.Name));
        var fileB = Xlsx.Read(Books("B.xlsx"));
        Record("A's workbook has A's rows", Compare(a, TableRows(d, bookA)) == "", Compare(a, TableRows(d, bookA)));
        Record("B's workbook is untouched", Compare(fileB, TableRows(d, bookB)) == "", Compare(fileB, TableRows(d, bookB)));
        d.OpenWindow();
        Record("B's change is still in the window", Compare(b, Of("B.xlsx")) == "", Compare(b, Of("B.xlsx")));

        d.Ask(() => { bookA.Close(true); return 0; });
        Desk.Wait("the window to say A is closed", 10, () => Convert.ToBoolean(d.Project(Id("A.xlsx"))["closed"]));
        Record("A's workbook closed and the window says so", true, "in front: " + (d.WindowInFront() ? "the window" : d.ExcelInFront() ? "Excel" : "another program") + "; Excel minimized: " + d.ExcelMinimized());
        d.Shot("workbook-closed", d.Window());
        if (!d.WindowInFront()) d.Ask(() => { Desk.SetForegroundWindow(d.Window()); return 0; });
        d.ClickPage("project-" + Id("B.xlsx")); d.ClickPage("r3c0"); d.Type("B-after", Desk.English); d.Key(Enter); b[3][0] = "B-after";
        d.ToExcel();
        Record("B still works after A closed", Compare(b, TableRows(d, bookB)) == "", Compare(b, TableRows(d, bookB)));
        Record("A's file kept A's rows", Compare(a, Xlsx.Read(Books("A.xlsx"))) == "", Compare(a, Xlsx.Read(Books("A.xlsx"))));
        d.OpenWindow();
        d.ClickPage("project-" + Id("A.xlsx")); d.ClickPage("r4c0"); d.Type("A-closed", Desk.English); d.Key(Enter); a[4][0] = "A-closed";
        d.Key('S', ctrl: true); Thread.Sleep(500);
        Record("A can be saved with its workbook closed", Compare(a, Xlsx.Read(Books("A.xlsx"))) == "", Compare(a, Xlsx.Read(Books("A.xlsx"))));
        Record("the other workbook is unchanged", d.Everything(other) == otherBefore);
    }

    // Check 5, closing the window. Starts in Excel or with the window open.
    private static void CloseWindow(Desk d)
    {
        if (!d.WindowInFront()) { d.BringExcel(); d.OpenWindow(); }
        NewProject(d);
        d.Type("keep", Desk.English); d.Key(Enter);
        Desk.Wait("the typed cell", 5, () => d.Cell(0, 0) == "keep");
        d.Key(115, alt: true);
        Answer(d, "save on close", Esc);
        Record("Alt+F4 asks, and Cancel keeps the window and its rows", d.WindowInFront() && d.Cell(0, 0) == "keep");
        string path = Books("Closed.xlsx"); File.Delete(path);
        d.Key(115, alt: true);
        Answer(d, "save on close", 'Y');
        SaveAs(d, path);
        Desk.Wait("Excel in front", 10, () => d.ExcelInFront());
        Record("closing the window brings Excel back in front", d.ExcelInFront() && !Desk.IsIconic(Desk.Front()), Desk.KeyboardOwner());
        Record("what was typed is in the file", Xlsx.Read(path)[0][0] == "keep");
        d.OpenWindow();
        d.Click(Right2(d.Window()).Item1, Right2(d.Window()).Item2);
        Desk.Wait("Excel in front", 10, () => d.ExcelInFront());
        Record("the X button with nothing to save brings Excel back", d.ExcelInFront() && !d.Tops("XLMAIN").Where(Desk.IsWindowVisible).All(Desk.IsIconic));
    }
    private static Tuple<double, double> Right2(IntPtr h) { Desk.Rect r = Desk.Frame(h); return Tuple.Create(r.Right - 25.0, r.Top + 18.0); }

    private static List<ManagementObject> WebProcesses(int excel)
    {
        var all = new ManagementObjectSearcher("select ProcessId, ParentProcessId, CommandLine, PrivatePageCount, WorkingSetSize from Win32_Process where Name='msedgewebview2.exe'").Get().Cast<ManagementObject>().ToList();
        var browser = all.Where(p => Convert.ToInt32(p["ParentProcessId"]) == excel).ToList();
        var ids = new HashSet<int>(browser.Select(p => Convert.ToInt32(p["ProcessId"])));
        return browser.Concat(all.Where(p => ids.Contains(Convert.ToInt32(p["ParentProcessId"])))).ToList();
    }

    // Check 5, the page crashes. Ends only processes whose parent is this Excel's own browser process.
    private static void Crash(Desk d, string kind)
    {
        if (!d.WindowInFront()) { d.BringExcel(); d.OpenWindow(); }
        NewProject(d);
        d.Type("before", Desk.English); d.Key(Enter); d.Type("half", Desk.English);
        Desk.Wait("the unfinished cell", 5, () => (string)d.Grid()["value"] == "half");
        var targets = WebProcesses(d.Pid).Where(p => kind == "page" ? ((string)p["CommandLine"]).Contains("--type=renderer") : Convert.ToInt32(p["ParentProcessId"]) == d.Pid).ToList();
        // The browser keeps a spare page process beside the window's own, so each is ended in turn until the window's is hit.
        for (int i = 0; i < targets.Count; i++)
        {
            d.Mark();
            Process.GetProcessById(Convert.ToInt32(targets[i]["ProcessId"])).Kill();
            for (int wait = 0; wait < 100 && !d.Since().Any(e => e[1] == "process-failed"); wait++) Thread.Sleep(30);
            if (d.Since().Any(e => e[1] == "process-failed")) { Record("the " + kind + " process", null, (i + 1) + " of " + targets.Count + " ended was the window's"); break; }
            d.Mark(); d.Key(0, shift: true); Thread.Sleep(300);
            Record(kind + " process " + (i + 1) + " of " + targets.Count + " was a spare: the page still answers", d.KeyDowns("ShiftLeft") == 1);
        }
        Desk.Wait("the add-in to notice", 30, () => d.Since().Any(e => e[1] == "process-failed"));
        Desk.Wait("Excel back on screen", 10, () => d.Tops("XLMAIN").Where(Desk.IsWindowVisible).Any(h => !Desk.IsIconic(h)));
        Record("the " + kind + " process ended: Excel is back on screen", true);
        Desk.Wait("the page to load again", 30, () => d.Since().Any(e => e[1] == "usable"));
        Thread.Sleep(700);
        Record("the window came back with the typed row", d.Cell(0, 0) == "before", d.Cell(0, 0));
        Record("the unfinished cell came back too", (string)d.Grid()["value"] == "half", (string)d.Grid()["value"]);
        if (!d.WindowInFront()) { Record("in front after the crash", null, d.ExcelInFront() ? "Excel" : "another program"); d.ClickPage("r1c0"); }
        d.Key(Enter); d.Type("later", Desk.English); d.Key(Enter); Thread.Sleep(300);
        Record("typing works after the crash", d.Cell(2, 0) == "later" || d.Cell(1, 0) == "later" , "r2 «" + d.Cell(1, 0) + "», r3 «" + d.Cell(2, 0) + "»; keyboard " + Desk.KeyboardOwner());
    }

    /// <summary>Waits for the page to hold the new project: a key pressed before that goes to the old one.</summary>
    private static void NewProject(Desk d)
    {
        d.Mark(); d.ClickPage("new");
        Desk.Wait("a new project", 5, () => d.Since().Any(e => e[1] == "usable") && Desk.Rows(d.Project()).Count == 0);
        Thread.Sleep(100);
    }

    // Check 5, closing Excel while the window holds something not saved. As for a user: nothing outside Excel holds its
    // objects, since Excel stays alive while another program does. The control closes an Excel whose window never opened.
    private static void Quit(bool window)
    {
        Desk d = Desk.Start(Desk.OtherBook("Quit-other.xlsx"), null, false);
        Process excel = Process.GetProcessById(d.Pid);
        try
        {
            Thread.Sleep(2500); d.BringExcel();
            string path = Books("Quit.xlsx"); File.Delete(path);
            var web = new List<int>();
            if (window)
            {
                d.OpenWindow(); NewProject(d);
                d.Type("at-quit", Desk.English); d.Key(Enter);
                Desk.Wait("the typed cell", 5, () => d.Cell(0, 0) == "at-quit");
                web = WebProcesses(d.Pid).Select(p => Convert.ToInt32(p["ProcessId"])).ToList();
            }
            // What Close window on Excel's taskbar button does.
            foreach (IntPtr h in d.Tops("XLMAIN").Where(Desk.IsWindowVisible)) Desk.PostMessage(h, 0x112, (IntPtr)0xF060, IntPtr.Zero);
            if (window)
            {
                IntPtr q = IntPtr.Zero;
                Desk.Wait("the question before Excel closes", 20, () => (q = d.Tops("#32770").FirstOrDefault(Desk.IsWindowVisible)) != IntPtr.Zero);
                Record("closing Excel asks about what was typed", true, "question in front: " + (Desk.Front() == q));
                if (Desk.Front() != q) Desk.SetForegroundWindow(q);
                Thread.Sleep(300);
                d.Key('Y'); SaveAs(d, path);
                Record("what was typed is in the file", Xlsx.Read(path)[0][0] == "at-quit");
            }
            var clock = Stopwatch.StartNew();
            bool ended = excel.WaitForExit(30000);
            Record(window ? "Excel's process ended" : "control, window never opened: Excel's process ended", ended, ended ? clock.ElapsedMilliseconds + " ms" : "still there after 30 s, visible windows: " + d.Tops().Count(Desk.IsWindowVisible));
            Thread.Sleep(1500);
            var left = web.Where(id => { try { return Process.GetProcessById(id).ProcessName == "msedgewebview2"; } catch (ArgumentException) { return false; } }).ToList();
            if (window) Record("the web processes ended", left.Count == 0, left.Count + " left of " + web.Count);
        }
        finally
        {
            // Stopped half way: close what is open first, since an Excel that is ended by force leaves a recovery entry.
            for (int i = 0; i < 8 && !excel.HasExited; i++)
            {
                foreach (IntPtr h in d.Tops("#32770").Where(Desk.IsWindowVisible)) Desk.PostMessage(h, 0x111, (IntPtr)2, IntPtr.Zero);
                excel.WaitForExit(1000);
            }
            if (!excel.HasExited) excel.Kill();
        }
    }

    // Check 2. 500 rows from Excel, and back.
    private static void Paste(Desk d, bool formatted)
    {
        var want = Enumerable.Range(0, 500).Select(i => RowOf(i, "Q")).ToList();
        d.BringExcel();
        dynamic book = d.Ask(() => d.App.Workbooks.Add()), sheet = d.Ask(() => book.Worksheets[1]);
        d.Ask(() =>
        {
            for (int c = 0; c < 9; c++) if (!Xlsx.Numbers[c]) sheet.Columns[c + 1].NumberFormat = "@"; else if (formatted) sheet.Columns[c + 1].NumberFormat = "0.00";
            var cells = new object[500, 9];
            for (int r = 0; r < 500; r++) for (int c = 0; c < 9; c++) cells[r, c] = want[r][c] == "" ? null : Xlsx.Numbers[c] ? (object)double.Parse(want[r][c], CultureInfo.InvariantCulture) : want[r][c];
            dynamic range = sheet.Range["A1:I500"]; range.Value2 = cells; sheet.Columns["A:I"].AutoFit(); book.Activate(); range.Select();
            return 0;
        });
        d.BringBook(book);
        Thread.Sleep(300);
        d.Key('C', ctrl: true); Thread.Sleep(400);
        d.OpenWindow();
        if (Desk.Rows(d.Project()).Count > 0) { NewProject(d); }
        var clock = Stopwatch.StartNew();
        d.Key('V', ctrl: true);
        Desk.Wait("the pasted rows", 30, () => Desk.Rows(d.Project()).Count > 0);
        string diff = "?";
        while ((diff = Compare(want, Desk.Rows(d.Project()))) != "" && clock.ElapsedMilliseconds < 4000) Thread.Sleep(20);
        long ms = clock.ElapsedMilliseconds; Thread.Sleep(300);
        Record(formatted ? "500 rows shown with 2 decimals in Excel keep every decimal" : "500 rows from Excel match", diff == "", diff == "" ? ms + " ms" : diff);
        d.Shot(formatted ? "paste-formatted" : "paste", d.Window());
        if (formatted) { d.Ask(() => { book.Close(false); return 0; }); return; }
        d.Key('Z', ctrl: true);
        Expect("one Ctrl+Z removes the whole paste", 0, () => Desk.Rows(d.Project()).Count);
        d.Key('Y', ctrl: true);
        Expect("Ctrl+Y puts it back", "", () => Compare(want, Desk.Rows(d.Project())));
        d.Key('A', ctrl: true); d.Key('C', ctrl: true); Thread.Sleep(400);
        string path = Books("Pasted.xlsx"); File.Delete(path);
        d.ClickPage("excel"); SaveAs(d, path);
        Desk.Wait("Excel in front", 30, () => d.ExcelInFront() && !Desk.IsWindowVisible(d.Window()));
        dynamic pasted = Book(d, "Pasted.xlsx");
        Record("the same 500 rows reached the table in Excel", Compare(want, TableRows(d, pasted)) == "", Compare(want, TableRows(d, pasted)));
        dynamic blank = d.Ask(() => { dynamic s = book.Worksheets.Add(); book.Activate(); s.Activate(); s.Range["A1"].Select(); return s; });
        d.BringBook(book);
        d.Key('V', ctrl: true); Thread.Sleep(1500);
        string back = Compare(want, SheetRows(d, d.Ask(() => blank.Range["A1:I500"])));
        Record("500 rows copied in the window match in Excel", back == "", back);
        d.Ask(() => { book.Close(false); return 0; });
    }

    // Check 6. Record only.
    private static void Others(Desk d)
    {
        d.BringExcel();
        string Name(IntPtr h) => Desk.Title(h).Split(new[] { " - " }, StringSplitOptions.None)[0];
        string All() => string.Join(", ", d.Tops("XLMAIN").Where(Desk.IsWindowVisible).Select(h => Name(h) + "=" + (Desk.IsIconic(h) ? "minimized" : Desk.IsZoomed(h) ? "maximized" : "normal")).OrderBy(x => x));
        foreach (string n in new[] { "One.xlsx", "Two.xlsx", "Three.xlsx" }) d.Ask(() => d.App.Workbooks.Open(Desk.OtherBook(n)));
        IntPtr W(string n) => d.Tops("XLMAIN").First(h => Desk.IsWindowVisible(h) && Desk.Title(h).StartsWith(n.Replace(".xlsx", "")));
        Desk.ShowWindow(W("One"), 9); Desk.ShowWindow(W("Two"), 3); Desk.ShowWindow(W("Three"), 6);
        d.Ask(() => { d.App.Workbooks["One.xlsx"].Activate(); return 0; }); Thread.Sleep(600);
        string before = All();
        d.Ask(() => { d.App.WindowState = -4140; return 0; }); Thread.Sleep(700);
        Record("Excel's own Application.WindowState = minimized", null, "before: " + before + " | after: " + All());
        Desk.ShowWindow(W("One"), 9); Desk.ShowWindow(W("Two"), 3); Desk.ShowWindow(W("Three"), 6);
        d.Ask(() => { d.App.Workbooks["One.xlsx"].Activate(); return 0; }); Thread.Sleep(600);
        d.BringBook(d.Ask(() => d.App.Workbooks["One.xlsx"])); before = All();
        d.OpenWindow();
        Record("the test add-in's button", null, "before: " + before + " | after: " + All());
        d.Click(Right2(d.Window()).Item1, Right2(d.Window()).Item2);
        Thread.Sleep(1200);
        if (d.Tops("#32770").Any(Desk.IsWindowVisible)) { Answer(d, "save on close", 'N'); Thread.Sleep(1200); }
        Record("and after the window closes", null, All() + "; window still there: " + Desk.IsWindow(d.Window()));
        d.Ask(() => { foreach (string n in new[] { "One.xlsx", "Two.xlsx", "Three.xlsx" }) d.App.Workbooks[n].Close(false); return 0; });
    }

    // Check 8. Each case is a fresh Excel.
    private static void Hooks(string json) { string p = Path.Combine(Desk.Out, "hooks.json"); if (json == null) File.Delete(p); else File.WriteAllText(p, json); }
    private const string OfficeArgs = " --enable-features=msAbydosForWindowlessWV2";
    private static string OpenOrFail(Desk d, string button, string good)
    {
        d.BringExcel(); d.Mark(); d.ClickRibbon(button);
        Desk.Wait("the window or an error", 60, () => d.Since().Any(e => e[1] == good || e[1] == "open-failed"));
        string[] bad = d.Since().FirstOrDefault(e => e[1] == "open-failed");
        return bad == null ? "" : bad[2];
    }
    private static void Args()
    {
        Hooks(null);
        Desk one = Desk.Start(Desk.OtherBook("Args1.xlsx")), two = null;
        try
        {
            string r = OpenOrFail(one, "RebarX web test", "usable");
            Record("variable not set: the window opens", r == "", r);
            Hooks("{\"setArgs\":\"" + OfficeArgs + "\"}");
            r = OpenOrFail(one, "Sample web test", "sample-usable");
            Record("variable set inside the running Excel after the first opening: a second window opens", r == "", r);
            one.Shot("sample-product", one.Tops().First(h => Desk.IsWindowVisible(h) && Desk.Title(h).StartsWith("Paint planner")));
            two = Desk.Start(Desk.OtherBook("Args2.xlsx"));
            r = OpenOrFail(two, "RebarX web test", "usable");
            Record("a second Excel with the variable set before its first opening: the window opens", r == "", r);
            Hooks("{\"setArgs\":\"" + OfficeArgs + "\",\"sharedFolder\":true,\"newEnvironment\":true}");
            string first = OpenOrFail(two, "Sample web test", "sample-usable");
            Hooks("{\"setArgs\":\"\",\"sharedFolder\":true,\"newEnvironment\":true}");
            IntPtr sample = one.Tops().First(h => Desk.IsWindowVisible(h) && Desk.Title(h).StartsWith("Paint planner"));
            Desk.PostMessage(sample, 0x10, IntPtr.Zero, IntPtr.Zero); Thread.Sleep(800);
            string second = OpenOrFail(one, "Sample web test", "sample-usable");
            Record("control: without the two precautions the known fault appears", null, "first " + (first == "" ? "opened" : first) + " | second " + (second == "" ? "opened" : second));
        }
        finally { Hooks(null); if (two != null) CloseExcel(two); CloseExcel(one); }
    }

    // Check 9. Report only.
    private static void Timing()
    {
        Hooks(null);
        Desk d = Desk.Start(Desk.OtherBook("Time.xlsx"));
        try
        {
            d.BringExcel(); Thread.Sleep(4000);
            double Mb(ulong b) => Math.Round(b / 1048576.0);
            double Excel() { using (Process p = Process.GetProcessById(d.Pid)) return Mb((ulong)p.PrivateMemorySize64); }
            double before = Excel();
            double cold = d.OpenWindow(); Thread.Sleep(3000);
            var web = WebProcesses(d.Pid);
            Record("first opening in a new Excel, button to usable table", null, cold + " ms");
            Record("memory", null, "Excel " + before + " → " + Excel() + " MB private; " + web.Count + " web processes, " + web.Sum(p => Mb((ulong)p["PrivatePageCount"])) + " MB private");
            var again = new List<double>();
            for (int i = 0; i < 3; i++) { d.Click(Right2(d.Window()).Item1, Right2(d.Window()).Item2); Desk.Wait("Excel in front", 10, () => d.ExcelInFront()); Thread.Sleep(500); again.Add(d.OpenWindow()); }
            Record("opening again after closing the window", null, string.Join(", ", again) + " ms");
        }
        finally { CloseExcel(d); }
    }

    /// <summary>Closes an Excel this driver started, without saving the sample workbooks.</summary>
    private static void CloseExcel(Desk d)
    {
        Process p = Process.GetProcessById(d.Pid);
        try { d.Ask(() => { d.App.DisplayAlerts = false; foreach (dynamic b in d.App.Workbooks) b.Saved = true; return 0; }); d.App.Quit(); } catch (COMException) { }
        d.App = null; GC.Collect(); GC.WaitForPendingFinalizers();
        for (int i = 0; i < 30 && !p.HasExited; i++)
        {
            // The add-in may ask about unsaved rows; these are the test's own, so the answer is No.
            IntPtr q = d.Tops("#32770").FirstOrDefault(Desk.IsWindowVisible);
            if (q != IntPtr.Zero) Desk.PostMessage(q, 0x111, (IntPtr)7, IntPtr.Zero);
            p.WaitForExit(500);
        }
        Record("Excel " + d.Pid + " ended by itself", p.HasExited);
        if (!p.HasExited) p.Kill();
    }

    // Away from Excel: the file this test writes comes back the same.
    private static void FileOnly()
    {
        Directory.CreateDirectory(Path.Combine(Desk.Out, "books"));
        var want = Enumerable.Range(0, 500).Select(i => RowOf(i, "F")).ToList();
        want[3][4] = "abc"; want[4][0] = "a<b>&\"c\""; want[5][7] = " two  spaces ";
        Xlsx.Write(Books("FileOnly.xlsx"), want);
        Record("500 rows written and read without Excel", Compare(want, Xlsx.Read(Books("FileOnly.xlsx"))) == "", Compare(want, Xlsx.Read(Books("FileOnly.xlsx"))));
        Xlsx.Write(Books("Empty.xlsx"), new List<string[]>());
        Record("an empty project written and read", Xlsx.Read(Books("Empty.xlsx")).Count == 0);
    }
}
