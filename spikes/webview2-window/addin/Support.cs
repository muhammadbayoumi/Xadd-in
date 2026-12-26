using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

[assembly: AssemblyTitle("MbiWebWindowTest")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: ComVisible(false)]

namespace MbiWebWindowTest
{
    /// <summary>Test-only: writes what happened, and the window's state, where the driver outside Excel reads it.</summary>
    internal static class TestLog
    {
        internal static readonly string Dir = Path.GetDirectoryName(new Uri(Assembly.GetExecutingAssembly().CodeBase).LocalPath);
        internal static readonly string Out = Path.GetFullPath(Path.Combine(Dir, @"..\..\..\out"));
        private static readonly string Mine = Path.Combine(Out, Process.GetCurrentProcess().Id.ToString());
        internal static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        private static readonly object Gate = new object();

        internal static long Now => Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency;

        internal static void Write(string kind, object data = null)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Mine);
                    File.AppendAllText(Path.Combine(Mine, "events.log"), Now + "\t" + kind + "\t" + Json.Serialize(data) + "\n", new UTF8Encoding(false));
                }
            }
            catch (IOException) { }
        }

        internal static void State(object state)
        {
            try
            {
                Directory.CreateDirectory(Mine);
                string path = Path.Combine(Mine, "state.json"), temp = path + ".new";
                File.WriteAllText(temp, Json.Serialize(state), new UTF8Encoding(false));
                // The driver may be reading the file just now. A dropped state would leave it waiting for the next one.
                for (int i = 0; ; i++)
                {
                    try { if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path); return; }
                    catch (Exception e) when (i < 20 && (e is IOException || e is UnauthorizedAccessException)) { System.Threading.Thread.Sleep(5); }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Write("state-lost", e.Message); }
        }

        /// <summary>Settings the driver leaves for one check, such as the browser arguments of WebView2Feedback #5770.</summary>
        internal static Dictionary<string, object> Hooks()
        {
            try
            {
                string path = Path.Combine(Out, "hooks.json");
                if (File.Exists(path)) return Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
            }
            catch (IOException) { }
            return new Dictionary<string, object>();
        }
    }

    internal static class Native
    {
        internal const int ShowMinNoActive = 7, Restore = 9, ShowNoActivate = 4;
        [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr window, int how);
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr SetFocus(IntPtr window);
        [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr window, out int process);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);

        /// <summary>
        /// WebView2Feedback #951: after a click on Excel the page keeps the keyboard, so what is typed goes to the wrong
        /// program. When the front window is one of this Excel's workbooks, its grid is given the keyboard.
        /// </summary>
        internal static void KeyboardToExcel() => KeyboardTo(GetForegroundWindow());

        private static void KeyboardTo(IntPtr front)
        {
            GetWindowThreadProcessId(front, out int process);
            IntPtr desk = FindWindowEx(front, IntPtr.Zero, "XLDESK", null), grid = desk == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(desk, IntPtr.Zero, "EXCEL7", null);
            if (process != Process.GetCurrentProcess().Id || grid == IntPtr.Zero) return;
            SetFocus(grid);
            TestLog.Write("keyboard-to-excel");
        }

        // A click on Excel from a window of Excel's own process moves the selection but does not bring Excel to the front,
        // so nothing says the window lost it. This looks at the clicks of Excel's own thread only, and acts when one lands
        // on a workbook window that is not in front.
        private delegate IntPtr MouseProc(int code, IntPtr message, IntPtr data);
        private static readonly MouseProc Clicked = OnMouse;
        private static IntPtr _hook;
        [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int kind, MouseProc proc, IntPtr module, int thread);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, int how);
        [DllImport("kernel32.dll")] private static extern int GetCurrentThreadId();

        internal static void WatchClicks() => _hook = SetWindowsHookEx(7, Clicked, IntPtr.Zero, GetCurrentThreadId());
        internal static void StopWatching() { if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook); _hook = IntPtr.Zero; }

        private static IntPtr OnMouse(int code, IntPtr message, IntPtr data)
        {
            int m = message.ToInt32();
            // Left, right and middle button down, in the window or on its frame.
            if (code == 0 && (m == 0x201 || m == 0x204 || m == 0x207 || m == 0xA1 || m == 0xA4 || m == 0xA7))
            {
                IntPtr top = GetAncestor(Marshal.ReadIntPtr(data, 8), 2), front = GetForegroundWindow();
                GetWindowThreadProcessId(front, out int process);
                if (top != front && process == Process.GetCurrentProcess().Id && FindWindowEx(top, IntPtr.Zero, "XLDESK", null) != IntPtr.Zero)
                {
                    SetForegroundWindow(top);
                    KeyboardTo(top);
                }
            }
            return CallNextHookEx(_hook, code, message, data);
        }
        [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr window);
    }

    /// <summary>
    /// Excel's plain text on the clipboard is what a cell shows, so 12.123456 shown with two decimals arrives as 12.12.
    /// Its "XML Spreadsheet" format holds the value itself. A page cannot read that format, so the host does.
    /// </summary>
    internal static class Clip
    {
        internal static List<object[]> ExactNumbers()
        {
            var cells = new List<object[]>();
            try
            {
                if (!(System.Windows.Forms.Clipboard.GetData("XML Spreadsheet") is MemoryStream stream)) return cells;
                System.Xml.Linq.XNamespace ss = "urn:schemas-microsoft-com:office:spreadsheet";
                string text = Encoding.UTF8.GetString(stream.ToArray()).TrimEnd('\0');
                System.Xml.Linq.XElement table;
                using (var reader = System.Xml.XmlReader.Create(new StringReader(text))) table = System.Linq.Enumerable.FirstOrDefault(System.Xml.Linq.XDocument.Load(reader).Descendants(ss + "Table"));
                if (table == null) return cells;
                int r = -1;
                foreach (var row in table.Elements(ss + "Row"))
                {
                    r = (int?)row.Attribute(ss + "Index") - 1 ?? r + 1;
                    int c = -1;
                    foreach (var cell in row.Elements(ss + "Cell"))
                    {
                        c = (int?)cell.Attribute(ss + "Index") - 1 ?? c + 1;
                        var data = cell.Element(ss + "Data");
                        if (data != null && (string)data.Attribute(ss + "Type") == "Number" && Xlsx.Number(data.Value, out double v)) cells.Add(new object[] { r, c, Xlsx.Text(v) });
                        c += (int?)cell.Attribute(ss + "MergeAcross") ?? 0;
                    }
                    r += (int?)row.Attribute(ss + "Span") ?? 0;
                }
            }
            catch (Exception e) when (e is ExternalException || e is System.Xml.XmlException) { TestLog.Write("clipboard", e.Message); }
            return cells;
        }
    }
}
