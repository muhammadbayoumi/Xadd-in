using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Automation;

/// <summary>One Excel this driver started, its test window, and the real keyboard and mouse. Touches no other process.</summary>
internal sealed class Desk
{
    internal static readonly string Out = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\..\..\out"));
    internal static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    internal readonly int Pid;
    internal IntPtr ExcelWindow;
    internal dynamic App;
    private long _mark;

    private Desk(int pid) { Pid = pid; }
    internal string Folder => Path.Combine(Out, Pid.ToString());

    // ---- starting and finding
    internal static Desk Start(string file, IDictionary<string, string> environment = null, bool attach = true)
    {
        var info = new ProcessStartInfo(@"C:\Program Files\Microsoft Office\root\Office16\EXCEL.EXE", "/x \"" + file + "\"") { UseShellExecute = false };
        if (environment != null) foreach (var pair in environment) info.EnvironmentVariables[pair.Key] = pair.Value;
        Process p = Process.Start(info);
        File.AppendAllText(Path.Combine(Out, "started.txt"), p.Id + "\t" + p.StartTime.ToString("o") + "\n");
        var desk = new Desk(p.Id);
        if (attach) desk.Attach();
        else Wait("Excel's window", 60, () => (desk.ExcelWindow = desk.Tops("XLMAIN").FirstOrDefault(h => IsWindowVisible(h) && FindChild(h, "EXCEL7") != IntPtr.Zero)) != IntPtr.Zero && desk.Events().Any(e => e[1] == "startup"));
        return desk;
    }

    /// <summary>Only an Excel in started.txt with the same start time: never one that somebody else opened.</summary>
    internal static Desk Existing(int pid)
    {
        string started = Process.GetProcessById(pid).StartTime.ToString("o");
        if (!File.ReadAllLines(Path.Combine(Out, "started.txt")).Contains(pid + "\t" + started)) throw new InvalidOperationException("Not an Excel this test started: " + pid);
        var desk = new Desk(pid);
        desk.Attach();
        return desk;
    }

    internal static Desk Last() => Existing(int.Parse(File.ReadAllLines(Path.Combine(Out, "started.txt")).Last().Split('\t')[0]));

    private void Attach()
    {
        Wait("Excel's window", 60, () =>
        {
            foreach (IntPtr top in Tops("XLMAIN"))
            {
                IntPtr grid = FindChild(top, "EXCEL7");
                if (grid == IntPtr.Zero) continue;
                Guid dispatch = new Guid("00020400-0000-0000-C000-000000000046");
                if (AccessibleObjectFromWindow(grid, 0xFFFFFFF0, ref dispatch, out object window) != 0) continue;
                try { App = ((dynamic)window).Application; ExcelWindow = top; return true; } catch (COMException) { }
            }
            return false;
        });
    }

    internal List<IntPtr> Tops(string cls = null)
    {
        var found = new List<IntPtr>();
        EnumWindows((h, _) => { GetWindowThreadProcessId(h, out int pid); if (pid == Pid && (cls == null || Class(h) == cls)) found.Add(h); return true; }, IntPtr.Zero);
        return found;
    }

    internal static string Class(IntPtr h) { var b = new StringBuilder(256); GetClassName(h, b, 256); return b.ToString(); }
    internal static string Title(IntPtr h) { var b = new StringBuilder(512); GetWindowText(h, b, 512); return b.ToString(); }

    private static IntPtr FindChild(IntPtr top, string cls)
    {
        IntPtr found = IntPtr.Zero;
        EnumChildWindows(top, (h, _) => { if (Class(h) != cls) return true; found = h; return false; }, IntPtr.Zero);
        return found;
    }

    /// <summary>Excel refuses calls while it is busy; that is not a failure, so ask again.</summary>
    internal T Ask<T>(Func<T> call)
    {
        for (int i = 0; ; i++)
            try { return call(); }
            catch (COMException e) when (i < 50 && ((uint)e.HResult == 0x80010001 || (uint)e.HResult == 0x8001010A || (uint)e.HResult == 0x800AC472)) { Thread.Sleep(100); }
    }

    internal static void Wait(string what, double seconds, Func<bool> done)
    {
        var clock = Stopwatch.StartNew();
        while (!done()) { if (clock.Elapsed.TotalSeconds > seconds) throw new TimeoutException("Waited " + seconds + " s for: " + what); Thread.Sleep(20); }
    }

    // ---- what the add-in reports
    internal Dictionary<string, object> State()
    {
        for (int i = 0; ; i++)
            try { return Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(Folder, "state.json"))); }
            catch (Exception e) when (i < 50 && (e is IOException || e is ArgumentException || e is UnauthorizedAccessException)) { Thread.Sleep(10); }
    }

    internal Dictionary<string, object> Grid() => (Dictionary<string, object>)State()["grid"];
    internal IntPtr Window() => File.Exists(Path.Combine(Folder, "state.json")) ? new IntPtr(Convert.ToInt64(State()["window"])) : IntPtr.Zero;
    internal Dictionary<string, object> Project(string id = null)
    {
        var s = State();
        return ((System.Collections.ArrayList)s["projects"]).Cast<Dictionary<string, object>>().FirstOrDefault(p => (string)p["id"] == (id ?? (string)s["active"]));
    }
    internal static List<string[]> Rows(Dictionary<string, object> project) => ((System.Collections.ArrayList)project["rows"]).Cast<System.Collections.ArrayList>().Select(r => r.Cast<string>().ToArray()).ToList();
    internal string Cell(int r, int c) { var rows = Rows(Project()); return r < rows.Count ? rows[r][c] : ""; }

    internal List<string[]> Events()
    {
        string path = Path.Combine(Folder, "events.log");
        if (!File.Exists(path)) return new List<string[]>();
        using (var r = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
            return r.ReadToEnd().Split('\n').Where(l => l.Length > 0).Select(l => l.Split(new[] { '\t' }, 3)).ToList();
    }
    internal void Mark() => _mark = Events().Count;
    internal List<string[]> Since() => Events().Skip((int)_mark).ToList();
    internal int KeyDowns(string code) => Since().Count(e => e[1] == "key" && e[2].Contains("\"type\":\"keydown\"") && e[2].Contains("\"code\":\"" + code + "\"") && e[2].Contains("\"repeat\":false"));

    // ---- the front window and the keyboard's owner
    internal static IntPtr Front() => GetForegroundWindow();
    internal static int FrontPid() { GetWindowThreadProcessId(GetForegroundWindow(), out int pid); return pid; }
    internal bool WindowInFront() => Front() == Window() && Window() != IntPtr.Zero;
    internal bool ExcelInFront() => FrontPid() == Pid && Class(Front()) == "XLMAIN";
    internal bool ExcelMinimized() => Tops("XLMAIN").Where(IsWindowVisible).All(IsIconic);
    internal static string KeyboardOwner()
    {
        int thread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        var info = new GuiThreadInfo { Size = Marshal.SizeOf(typeof(GuiThreadInfo)) };
        if (!GetGUIThreadInfo(thread, ref info) || info.Focus == IntPtr.Zero) return "none";
        GetWindowThreadProcessId(info.Focus, out int pid);
        return Process.GetProcessById(pid).ProcessName + "/" + Class(info.Focus);
    }

    private void Guard(string what)
    {
        for (int i = 0; i < 25; i++) { if (FrontPid() == Pid) return; Thread.Sleep(20); }
        throw new InvalidOperationException("Stopped before " + what + ": the front window belongs to another program (" + Process.GetProcessById(FrontPid()).ProcessName + ").");
    }

    // ---- real input
    internal void Key(ushort vk, bool ctrl = false, bool shift = false, bool alt = false)
    {
        Guard("a key press");
        var keys = new List<Input>();
        if (ctrl) keys.Add(KeyInput(0x11, false)); if (shift) keys.Add(KeyInput(0x10, false)); if (alt) keys.Add(KeyInput(0x12, false));
        if (vk != 0) { keys.Add(KeyInput(vk, false)); keys.Add(KeyInput(vk, true)); }
        if (alt) keys.Add(KeyInput(0x12, true)); if (shift) keys.Add(KeyInput(0x10, true)); if (ctrl) keys.Add(KeyInput(0x11, true));
        Send(keys);
        Thread.Sleep(25);
    }

    internal void Type(string text, IntPtr layout)
    {
        foreach (char ch in text)
        {
            short k = VkKeyScanEx(ch, layout);
            if (k == -1) throw new InvalidOperationException("No key types " + (int)ch);
            Key((ushort)(k & 0xFF), shift: (k & 0x100) != 0);
        }
    }

    private static Input KeyInput(ushort vk, bool up)
    {
        bool extended = vk >= 0x21 && vk <= 0x2E;
        return new Input { Type = 1, Data = new InputUnion { Key = new KeyboardInput { Vk = vk, Scan = (ushort)MapVirtualKey(vk, 0), Flags = (extended ? 1u : 0) | (up ? 2u : 0) } } };
    }

    private static void Send(List<Input> list) { if (SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(Input))) != list.Count) throw new InvalidOperationException("Windows refused the input."); }

    internal static readonly IntPtr English = Layout(0x0409), Arabic = Layout(0x0401);
    private static IntPtr Layout(int language)
    {
        var all = new IntPtr[GetKeyboardLayoutList(0, null)];
        GetKeyboardLayoutList(all.Length, all);
        return all.FirstOrDefault(l => ((long)l & 0xFFFF) == language);
    }
    internal static IntPtr CurrentLayout()
    {
        int thread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        var info = new GuiThreadInfo { Size = Marshal.SizeOf(typeof(GuiThreadInfo)) };
        GetGUIThreadInfo(thread, ref info);
        return GetKeyboardLayout(GetWindowThreadProcessId(info.Focus, out _));
    }
    internal bool UseLayout(IntPtr layout)
    {
        Guard("a language change");
        int thread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        var info = new GuiThreadInfo { Size = Marshal.SizeOf(typeof(GuiThreadInfo)) };
        GetGUIThreadInfo(thread, ref info);
        PostMessage(info.Focus, 0x50, IntPtr.Zero, layout);
        for (int i = 0; i < 50; i++) { if (((long)CurrentLayout() & 0xFFFF) == ((long)layout & 0xFFFF)) return true; Thread.Sleep(20); }
        return false;
    }

    internal void Click(double x, double y, bool twice = false)
    {
        GetWindowThreadProcessId(GetAncestor(WindowFromPoint(new Point((int)x, (int)y)), 2), out int pid);
        if (pid != Pid) throw new InvalidOperationException("Stopped before a click at " + (int)x + "," + (int)y + ": that place belongs to another program (" + Process.GetProcessById(pid).ProcessName + ").");
        SetCursorPos((int)x, (int)y);
        Thread.Sleep(40);
        for (int i = 0; i < (twice ? 2 : 1); i++)
            Send(new List<Input> { new Input { Type = 0, Data = new InputUnion { Mouse = new MouseInput { Flags = 2 } } }, new Input { Type = 0, Data = new InputUnion { Mouse = new MouseInput { Flags = 4 } } } });
        Thread.Sleep(60);
    }

    internal void ClickPage(string name, bool twice = false)
    {
        Wait("the page's " + name, 5, () => ((Dictionary<string, object>)State()["rects"])?.ContainsKey(name) == true);
        var s = State();
        var r = ((System.Collections.ArrayList)((Dictionary<string, object>)s["rects"])[name]).Cast<object>().Select(Convert.ToDouble).ToArray();
        Click(Convert.ToDouble(s["x"]) + r[0] + r[2] / 2, Convert.ToDouble(s["y"]) + r[1] + r[3] / 2, twice);
    }

    /// <summary>A real click on the test's ribbon button in the Excel window in front.</summary>
    internal void ClickRibbon(string button)
    {
        IntPtr top = ExcelInFront() ? Front() : ExcelWindow;
        AutomationElement excel = AutomationElement.FromHandle(top), found = null;
        AutomationElement Find(string name) => excel.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, name));
        var clock = Stopwatch.StartNew();
        Wait("the ribbon button " + button, 12, () =>
        {
            found = Find(button);
            if (found != null && !found.Current.BoundingRectangle.IsEmpty && !found.Current.IsOffscreen && found.Current.IsEnabled) return true;
            if (clock.ElapsedMilliseconds > 3000 && !IsZoomed(top)) { ShowWindow(top, 3); Thread.Sleep(500); }
            AutomationElement tab = Find("Web window test");
            if (tab != null && !tab.Current.BoundingRectangle.IsEmpty) { var t = tab.Current.BoundingRectangle; Click(t.X + t.Width / 2, t.Y + t.Height / 2); Thread.Sleep(300); }
            return false;
        });
        var r = found.Current.BoundingRectangle;
        Click(r.X + r.Width / 2, r.Y + r.Height / 3);
    }

    /// <summary>Only for setting a check up, never inside one: puts Excel in front from outside.</summary>
    internal void BringExcel()
    {
        Raise(Tops("XLMAIN").First(IsWindowVisible), () => ExcelInFront());
    }
    /// <summary>Setup: one workbook's own window in front, as if the user had clicked it.</summary>
    internal void BringBook(dynamic book)
    {
        IntPtr w = Ask(() => { book.Activate(); return new IntPtr((int)book.Windows[1].Hwnd); });
        Raise(w, () => Front() == w);
        Thread.Sleep(300);
    }
    /// <summary>Setup too: the test's window in front, when something outside the test covered it.</summary>
    internal void BringWindow()
    {
        Thread.Sleep(700);
        IntPtr w = Window();
        if (w != IntPtr.Zero && IsWindowVisible(w) && !WindowInFront()) { Console.WriteLine("SETUP: put the test window back in front"); Raise(w, () => WindowInFront()); Thread.Sleep(300); }
    }
    private static void Raise(IntPtr top, Func<bool> done)
    {
        for (int i = 0; i < 20 && !done(); i++)
        {
            int mine = GetCurrentThreadId(), front = GetWindowThreadProcessId(GetForegroundWindow(), out _);
            AttachThreadInput(mine, front, true);
            if (IsIconic(top)) ShowWindow(top, 9);
            BringWindowToTop(top); SetForegroundWindow(top);
            AttachThreadInput(mine, front, false);
            Thread.Sleep(150);
        }
        if (!done()) throw new InvalidOperationException("Could not put the test in front.");
    }

    /// <summary>Presses the button and waits until the table can take a key.</summary>
    internal double OpenWindow()
    {
        Mark();
        ClickRibbon("RebarX web test");
        Wait("a usable table", 60, () => Since().Any(e => e[1] == "usable") && WindowInFront() && Convert.ToBoolean(State()["focused"]));
        return Convert.ToDouble(Json.Deserialize<Dictionary<string, object>>(Since().Last(e => e[1] == "usable")[2])["ms"]);
    }

    internal void ToExcel()
    {
        ClickPage("excel");
        Wait("Excel in front with the window hidden", 30, () => ExcelInFront() && !IsWindowVisible(Window()));
    }

    /// <summary>Only the test's own window or Excel's, never the rest of the screen.</summary>
    internal string Shot(string name, IntPtr window)
    {
        DwmGetWindowAttribute(window, 9, out Rect r, Marshal.SizeOf(typeof(Rect)));
        using (var b = new Bitmap(r.Right - r.Left, r.Bottom - r.Top))
        {
            using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Left, r.Top, 0, 0, b.Size);
            Directory.CreateDirectory(Path.Combine(Out, "shots"));
            string path = Path.Combine(Out, "shots", name + ".png");
            b.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            return path;
        }
    }

    /// <summary>A workbook with known values and nothing of RebarX's.</summary>
    internal static string OtherBook(string name)
    {
        string path = Path.Combine(Out, "books", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.Delete(path);
        using (var zip = ZipFileCreate(path))
        {
            void Add(string part, string xml) { using (var w = new StreamWriter(zip.CreateEntry(part).Open(), new UTF8Encoding(false))) w.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" + xml); }
            const string ct = "application/vnd.openxmlformats-officedocument.spreadsheetml.", rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            Add("[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"" + ct + "sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"" + ct + "worksheet+xml\"/></Types>");
            Add("_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"" + rel + "/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Add("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"" + rel + "/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
            Add("xl/workbook.xml", "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"" + rel + "\"><sheets><sheet name=\"Other\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Add("xl/worksheets/sheet1.xml", "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>" + string.Concat(Enumerable.Range(1, 20).Select(r => "<row r=\"" + r + "\">" + string.Concat("ABCDE".Select(c => "<c r=\"" + c + r + "\"><v>" + (r * 100 + c) + "</v></c>")) + "</row>")) + "</sheetData></worksheet>");
        }
        return path;
    }
    private static ZipArchive ZipFileCreate(string path) => new ZipArchive(File.Create(path), ZipArchiveMode.Create);

    /// <summary>Every used cell of every sheet of a workbook, as one text to compare.</summary>
    internal string Everything(dynamic book) => Ask(() =>
    {
        var s = new StringBuilder();
        foreach (dynamic sheet in book.Worksheets)
        {
            dynamic used = sheet.UsedRange; object v = used.Value2;
            s.Append((string)sheet.Name + "!" + (string)used.Address + "=" + Json.Serialize(v is object[,] a ? a.Cast<object>().ToArray() : new[] { v }) + "\n");
        }
        return s.ToString();
    });

    // ---- Windows
    internal delegate bool EnumProc(IntPtr h, IntPtr p);
    [StructLayout(LayoutKind.Sequential)] internal struct Rect { internal int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct GuiThreadInfo { internal int Size, Flags; internal IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret; internal Rect CaretRect; }
    [StructLayout(LayoutKind.Sequential)] private struct Input { internal uint Type; internal InputUnion Data; }
    [StructLayout(LayoutKind.Explicit)] private struct InputUnion { [FieldOffset(0)] internal MouseInput Mouse; [FieldOffset(0)] internal KeyboardInput Key; }
    [StructLayout(LayoutKind.Sequential)] private struct MouseInput { internal int X, Y; internal uint Data, Flags, Time; internal IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] private struct KeyboardInput { internal ushort Vk, Scan; internal uint Flags, Time; internal IntPtr Extra; }
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc f, IntPtr p);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr h, EnumProc f, IntPtr p);
    [DllImport("user32.dll")] internal static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder b, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder b, int n);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr h, int how);
    [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] internal static extern IntPtr GetWindow(IntPtr h, int how);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr h, int how);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(int thread, ref GuiThreadInfo i);
    [DllImport("user32.dll")] private static extern uint SendInput(uint n, Input[] list, int size);
    [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint vk, uint how);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern short VkKeyScanEx(char c, IntPtr layout);
    [DllImport("user32.dll")] private static extern int GetKeyboardLayoutList(int n, IntPtr[] list);
    [DllImport("user32.dll")] private static extern IntPtr GetKeyboardLayout(int thread);
    [DllImport("user32.dll")] internal static extern bool MoveWindow(IntPtr h, int x, int y, int w, int t, bool paint);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr h, int i);
    internal static int ExStyle(IntPtr h) => GetWindowLong(h, -20);
    internal static Rect Frame(IntPtr h) { DwmGetWindowAttribute(h, 9, out Rect r, Marshal.SizeOf(typeof(Rect))); return r; }
    [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(int a, int b, bool on);
    [DllImport("kernel32.dll")] private static extern int GetCurrentThreadId();
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int a, out Rect r, int size);
    [DllImport("oleacc.dll")] private static extern int AccessibleObjectFromWindow(IntPtr h, uint id, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
}
