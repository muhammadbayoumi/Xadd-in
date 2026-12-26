#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using mbi.gallery;
using mbi.platform.drawing.pdf;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.rebarx.ui;
using mbi.window.webview;
using mbiXaddin.Core;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// The web window from Excel, in a Developer build only (#2029): RebarX's sheets of the workbook in front, in the same window
    /// the gallery opens (<see cref="WebRun"/>), so the two-monitor test reads the same things in both. Nothing is written to the
    /// workbook. A release build holds none of this file.
    /// </summary>
    internal static class WebWindowRun
    {
        private const string FirstLook = "clay.dark";

        // Filled at the press (rule L5), so Excel's start loads none of it.
        private static WebWindow _window;
        private static WebEngine _engine;
        private static ClicksOnExcel _clicks;
        // Showing the window and starting the browser read messages, so a second press or Excel's end can come inside an opening.
        private static bool _opening;
        private static bool _ended;

        /// <summary>
        /// Opens the window, or brings the open one to the front. Gives null when it is open, and else why it is not, in words
        /// for the user.
        /// </summary>
        /// <param name="tables">The reader of the workbook's tables.</param>
        /// <param name="services">The shell's services: the log, the hasher and the store of the windows' places.</param>
        /// <param name="workbook">The workbook in front; null when none is.</param>
        /// <param name="excel">The Excel window the press came from.</param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string Open(ExcelTableStore tables, ShellHostServices services, WorkbookRef workbook, IntPtr excel)
        {
            NativeShellWindowApi api = NativeShellWindowApi.Instance;
            if (_window != null)
            {
                if (_window.WindowState == System.Windows.Forms.FormWindowState.Minimized) api.Restore(_window.Handle);
                api.Activate(_window.Handle);
                return null;
            }

            if (_opening || _ended) return null;
            _opening = true;
            try
            {
                return OpenNew(tables, services, workbook, excel, api);
            }
            finally
            {
                _opening = false;
            }
        }

        private static string OpenNew(ExcelTableStore tables, ShellHostServices services, WorkbookRef workbook, IntPtr excel, NativeShellWindowApi api)
        {
            // Before anything else of WebView2: Excel does not look for its loader in the add-in's folder.
            WebRuntime.UseLoader(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runtimes",
                                              IntPtr.Size == 8 ? "win-x64" : "win-x86", "native"));
            string problem = WebRuntime.Problem();
            if (problem != null) return problem;

            if (workbook == null) return "Open a workbook with RebarX's tables first, then press Web window again.";
            IModuleLog log = services.CreateLog("WebWindow");
            WebSheets sheets = SheetsOf(tables.StoreFor(workbook), services.Hasher, log, out problem);
            if (problem != null) return problem;

            _engine = new WebEngine(Path.Combine(Paths.ModulesDir, "web", "excel"));
            try
            {
                _window = WebRun.Open(sheets, _engine, services.Settings, log);
            }
            catch
            {
                Ended();
                throw;
            }

            // Closed already, while it opened: nobody would hear of its end.
            if (_window.IsDisposed)
            {
                Ended();
                return null;
            }

            _clicks = new ClicksOnExcel(log);
            // After the page's own handler, so the browser has ended before its engine lets the folder go.
            _window.Disposed += (s, e) => ModuleGuard.Run(log, "Ending the web window", () =>
            {
                Ended();
                // Only a window that is still down comes back, in the state it was in; the user may have brought it back by hand.
                if (api.IsWindow(excel) && IsIconic(excel)) api.Restore(excel);
                if (api.IsWindow(excel)) api.Activate(excel);
            });
            // Excel began to close while the window opened.
            if (_ended)
            {
                _window.Close();
                return null;
            }

            // After the web window is shown, because it opens on the screen of the window in front.
            if (api.IsWindow(excel)) ShowWindow(excel, SW_MINIMIZE);
            return null;
        }

        /// <summary>Closes the window as Excel ends; nothing when it is not open.</summary>
        public static void Close()
        {
            _ended = true;
            _window?.Close();
        }

        private static void Ended()
        {
            _window = null;
            _clicks?.Dispose();
            _clicks = null;
            _engine?.Dispose();
            _engine = null;
        }

        // RebarX's tables read into memory and drawn; or why there is no sheet to show.
        private static WebSheets SheetsOf(ITableStore store, IContentHasher hasher, IModuleLog log, out string problem)
        {
            problem = null;
            Dictionary<TableSchema, ReadResult> reads = RebarXTables.All.ToDictionary(schema => schema, schema => store.Read(schema));
            // A table that is there and cannot be read, or Excel busy, comes before "there are none".
            string refused = Reasons(reads, missing: false);
            if (refused == null && !reads.Values.Any(read => read.Found))
            {
                problem = "This workbook has no RebarX tables. In RebarX's own window press Choose element, then Pile, or open a workbook that has them.";
                return null;
            }

            RebarXSheets sheets = refused != null ? null : RebarXSheets.Of(RebarXRead.Of(reads, hasher), log);
            if (sheets == null)
            {
                problem = "RebarX's tables cannot be read:\n" + (refused ?? Reasons(reads, missing: true));
                return null;
            }

            if (sheets.Drawings.Types.Count == 0)
            {
                problem = sheets.Drawings.LeftOut.Count == 0
                    ? "This project has no pile types yet. Type one in Pile types first."
                    : "No pile type of this project can be drawn:\n" + string.Join("\n", sheets.Drawings.LeftOut.Select(type => type.Mark + ": " + type.Why));
                return null;
            }

            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            return new WebSheets(sheets, font, FirstLook, null);
        }

        /// <summary>
        /// Gives a workbook's window the front and the keyboard when it is clicked while the web window has them. A click on
        /// Excel from a window of its own process selects the cell but does not bring Excel to the front, so the next key would
        /// go to the page; and the web window is never deactivated, so nothing of its own can tell. A mouse hook on Excel's
        /// thread sees the click first. It is there only while the web window is open.
        /// </summary>
        private sealed class ClicksOnExcel : IDisposable
        {
            private const int WH_MOUSE = 7;
            private const uint GA_ROOT = 2;

            // The three buttons going down, on a window and on its frame.
            private static readonly int[] Down = { 0x0201, 0x0204, 0x0207, 0x00A1, 0x00A4, 0x00A7 };

            private readonly IModuleLog _log;
            // Held here for as long as the hook is: Windows keeps no reference to it.
            private readonly MouseProc _proc;
            private IntPtr _hook;
            private bool _over;

            // Hooks that Windows would not take away: their delegates stay here, or a later click would call collected code.
            private static readonly List<ClicksOnExcel> Kept = new List<ClicksOnExcel>();

            public ClicksOnExcel(IModuleLog log)
            {
                _log = log;
                _proc = OnMouse;
                _hook = SetWindowsHookEx(WH_MOUSE, _proc, IntPtr.Zero, GetCurrentThreadId());
                if (_hook == IntPtr.Zero) log.Warning("Clicks on Excel are not watched, so a key after one can reach the web window.");
            }

            public void Dispose()
            {
                _over = true;
                if (_hook != IntPtr.Zero && !UnhookWindowsHookEx(_hook))
                {
                    _log.Warning("The watch on clicks could not be taken away; it does nothing from now on.");
                    Kept.Add(this);
                }

                _hook = IntPtr.Zero;
            }

            private IntPtr OnMouse(int code, IntPtr message, IntPtr data)
            {
                if (code == 0 && !_over && Array.IndexOf(Down, (int)message) >= 0)
                    ModuleGuard.Run(_log, "Giving Excel the keyboard", () => Give(Marshal.ReadIntPtr(data, 8))); // MOUSEHOOKSTRUCT.hwnd
                return CallNextHookEx(IntPtr.Zero, code, message, data);
            }

            private static void Give(IntPtr clicked)
            {
                IntPtr top = GetAncestor(clicked, GA_ROOT), front = GetForegroundWindow();
                if (top == front) return;
                // Another program's window in front is Windows' to handle.
                GetWindowThreadProcessId(front, out uint process);
                if (process != GetCurrentProcessId()) return;
                // Only a workbook's window has a desk, and in it the grid.
                IntPtr desk = FindWindowEx(top, IntPtr.Zero, "XLDESK", null);
                if (desk == IntPtr.Zero) return;
                SetForegroundWindow(top);
                // The grid takes the keyboard before Excel handles the click, which moves it on where the click was elsewhere.
                IntPtr grid = FindWindowEx(desk, IntPtr.Zero, "EXCEL7", null);
                if (grid != IntPtr.Zero) SetFocus(grid);
            }

            private delegate IntPtr MouseProc(int code, IntPtr message, IntPtr data);

            [DllImport("user32.dll", SetLastError = true)]
            private static extern IntPtr SetWindowsHookEx(int kind, MouseProc proc, IntPtr module, uint thread);

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool UnhookWindowsHookEx(IntPtr hook);

            [DllImport("user32.dll")]
            private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);

            [DllImport("kernel32.dll")]
            private static extern uint GetCurrentThreadId();

            [DllImport("kernel32.dll")]
            private static extern uint GetCurrentProcessId();

            [DllImport("user32.dll")]
            private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint process);

            [DllImport("user32.dll")]
            private static extern IntPtr GetAncestor(IntPtr hwnd, uint which);

            [DllImport("user32.dll")]
            private static extern IntPtr GetForegroundWindow();

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool SetForegroundWindow(IntPtr hwnd);

            [DllImport("user32.dll")]
            private static extern IntPtr SetFocus(IntPtr hwnd);

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string title);
        }

        // Why tables were not read, a line each: those that are missing, or those that are there and were refused. Null for none.
        private static string Reasons(Dictionary<TableSchema, ReadResult> reads, bool missing)
        {
            string[] lines = reads.Where(read => !read.Value.Found && (read.Value.Outcome == WriteOutcome.Missing) == missing)
                .Select(read => read.Key.DefaultName + ": " + (read.Value.Outcome == WriteOutcome.Busy
                    ? "Excel is busy. Finish the cell you are typing in, then press Web window again."
                    : read.Value.Detail ?? read.Value.Outcome.ToString())).ToArray();
            return lines.Length == 0 ? null : string.Join("\n", lines);
        }

        private const int SW_MINIMIZE = 6;

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(IntPtr hwnd, int command);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(IntPtr hwnd);
    }
}
#endif
