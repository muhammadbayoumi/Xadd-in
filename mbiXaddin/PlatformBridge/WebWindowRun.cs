#if DEBUG
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using mbi.gallery;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.project.file;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.webview;
using mbiXaddin.Core;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// The web window from Excel, in a Developer build only (#2029, #2391): a product's pages on a copy of the workbook in front. The
    /// copies stay in memory for as long as Excel runs, so what was typed is there when the window opens again. Nothing is written to a
    /// workbook or to a file. A release build holds none of this file.
    /// </summary>
    internal static class WebWindowRun
    {
        internal const string Unreadable = "The window could not identify the workbook. Press New window again.";

        // Filled at the press (rule L5), so Excel's start loads none of it.
        private static Projects _projects;
        private static IModuleLog _log;
        private static ProductWindow _shown;
        private static WebEngine _engine;
        private static ClicksOnExcel _clicks;
        // The projects the window shows, by their keys, and the Excel windows that went down for it, the last one pressed last.
        private static HashSet<string> _keys;
        private static List<IntPtr> _down;
        // Opening a file, showing the window and starting the browser read messages, so a second press or Excel's end can come inside.
        private static bool _opening;
        private static bool _ended;

        /// <summary>
        /// Opens the window on a copy of the workbook, or brings the open one to the front with it. Gives null when it is open, and else
        /// why it is not, in words for the user.
        /// </summary>
        /// <param name="services">The shell's services: the held workbooks, the log, the hasher, the scheduler and the store of the windows' places.</param>
        /// <param name="workbook">The workbook in front; null when none is.</param>
        /// <param name="excel">The Excel window the press came from.</param>
        /// <param name="owner">The product whose pages are shown.</param>
        /// <param name="theme">Makes one source per window, shared by all its theme refreshes.</param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string Open(ShellHostServices services, WorkbookRef workbook, IntPtr excel, IPagedProduct owner, Func<ThemeSignalSource> theme)
        {
            if (_opening || _ended) return null;
            _opening = true;
            try
            {
                return OpenOn(services, workbook, excel, owner, theme);
            }
            finally
            {
                _opening = false;
            }
        }

        internal static string FileOf(ShellHostServices services, WorkbookRef workbook, out Excel.Workbook book, out string path)
        {
            book = null;
            path = null;
            try
            {
                if (!services.ExcelAnchors.TryFindHeld(workbook, out book))
                {
                    if (workbook != null) return Unreadable;
                    return services.ExcelAnchors.Resolve(null).Refusal == AnchorRefusal.ProtectedView
                        ? "This workbook is in Protected View. Open a workbook outside Protected View, then press New window again."
                        : "Open a workbook with RebarX's tables first, then press New window again.";
                }
                path = book.FullName;
                if (string.IsNullOrEmpty(path)) return Unreadable;
                return ProjectCopy.WhyNoFile(book.Path, path);
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidComObjectException)
            {
                return Unreadable;
            }
        }

        private static string OpenOn(ShellHostServices services, WorkbookRef workbook, IntPtr excel, IPagedProduct owner, Func<ThemeSignalSource> theme)
        {
            // Before anything else of WebView2: Excel does not look for its loader in the add-in's folder.
            WebRuntime.UseLoader(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runtimes",
                                              IntPtr.Size == 8 ? "win-x64" : "win-x86", "native"));
            string problem = WebRuntime.Problem();
            if (problem != null) return problem;

            // Closed by the user, unseen, and still waiting for its browser: it is no window to come back to. The page ends a browser
            // that has not answered by then, so this holds nothing.
            if (_shown?.Window.Opacity == 0) _shown.Window.Close();

            problem = FileOf(services, workbook, out Excel.Workbook book, out string path);
            if (problem != null) return problem;

            // Excel can have begun to close while it was asked: nobody would end the projects then.
            if (_ended) return null;
            if (_projects == null)
            {
                _log = services.CreateLog("WebWindow");
                _projects = new Projects(new[] { owner.Product }, new ProjectFiles(), services.Hasher, services.Scheduler, _log,
                                         () => DateTimeOffset.Now, ShellContextValidation.Debounce);
            }

            var clock = Stopwatch.StartNew();
            ProjectOpened opened = ProjectCopy.Open(_projects, path, project => _keys?.Contains(project.Key) == true);
            // Excel began to close while the file was read.
            if (_ended) return null;
            if (opened.Project == null)
            {
                _log.Warning("The workbook was not opened: " + opened.Problem + ".");
                return opened.Problem == FileProblem.NoTables && !book.Saved ? opened.Reason + "\n\n" + ProjectCopy.NotSaved : opened.Reason;
            }

            ProjectFileRead file = opened.Project.FileAsOpened;
            _log.Info(string.Format(CultureInfo.InvariantCulture, "The workbook was {0} in {1} ms; {2} table(s) missing, {3} cell(s) not read.",
                                    opened.WasOpen ? "open already" : "read", clock.ElapsedMilliseconds, file?.Missing.Count ?? 0, file?.Unread.Count ?? 0));
            NativeShellWindowApi api = NativeShellWindowApi.Instance;
            if (_shown == null) OpenWindow(services, excel, owner, theme, opened.Project, api);
            else
            {
                Add(owner, opened.Project);
                _shown.Show(opened.Project.Key);
                if (_shown.Window.WindowState == System.Windows.Forms.FormWindowState.Minimized) api.Restore(_shown.Window.Handle);
                api.Activate(_shown.Window.Handle);
            }

            // It can have been closed while it opened, and Excel can have begun to close.
            if (_ended) _shown?.Window.Close();
            if (_shown == null || !api.IsWindow(excel)) return null;
            // After the web window is shown, because it opens on the screen of the window in front.
            _down.Remove(excel);
            _down.Add(excel);
            ShowWindow(excel, SW_MINIMIZE);
            return null;
        }

        private static void OpenWindow(ShellHostServices services, IntPtr excel, IPagedProduct owner, Func<ThemeSignalSource> theme, OpenProject project, IShellWindowApi api)
        {
            _engine = new WebEngine(Path.Combine(Paths.ModulesDir, "web", "excel"), HoldWatch.Instance);
            try
            {
                byte[] font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
                _shown = new ProductWindow(api, NativeDpiApi.Instance, NativeWindowFrameApi.Instance, _engine, services.Settings, _log, owner.Product.Name, excel, owner.Product.Id,
                                           theme().ThemeFor, owner.Product.Name, typeof(WebWindowRun).Assembly.GetName().Version.ToString(), NumberFormatInfo.CurrentInfo, font);
                _shown.Window.ShowMark(owner.Product.Glyph);
                _keys = new HashSet<string>(StringComparer.Ordinal);
                _down = new List<IntPtr>();
                // The page has disposed its view. The browser process can still be using the folder as it exits.
                _shown.Window.Disposed += (s, e) => ModuleGuard.Run(_log, "Ending the web window", () =>
                {
                    List<IntPtr> down = _down;
                    Ended();
                    // Excel is closing: its windows are not brought up again for that.
                    if (_ended) return;
                    // Only a window that is still down comes back, in the state it was in; the user may have brought it back by hand.
                    foreach (IntPtr window in down.Where(window => api.IsWindow(window) && IsIconic(window))) api.Restore(window);
                    IntPtr last = down.LastOrDefault(api.IsWindow);
                    if (last != IntPtr.Zero) api.Activate(last);
                });
                Add(owner, project);
                _clicks = new ClicksOnExcel(_shown.Window.Handle, _log);
                _shown.Open();
            }
            catch
            {
                _shown?.Window.Dispose();
                Ended();
                throw;
            }
        }

        private static void Add(IPagedProduct owner, OpenProject project)
        {
            if (_keys.Contains(project.Key)) return;
            // Two files of one name in two folders are told apart by their folders.
            Projects projects = _projects;
            ProjectCopy.Add(_shown, project, owner, _log, () => projects.TitleOf(project));
            // Last: one whose pages could not be made is tried again at the next press.
            _keys.Add(project.Key);
        }

        /// <summary>Closes the window as Excel ends, and then the copies, with what was typed in them.</summary>
        public static void Close()
        {
            _ended = true;
            try
            {
                _shown?.Window.Close();
            }
            finally
            {
                if (_projects != null)
                {
                    _log.Info(string.Format(CultureInfo.InvariantCulture, "Excel ends: {0} of {1} project(s) held typed values.",
                                            _projects.All.Count(project => project.HasUnsavedWork), _projects.All.Count));
                    _projects.Dispose();
                    _projects = null;
                }
            }
        }

        private static void Ended()
        {
            _shown = null;
            _keys = null;
            _down = null;
            _clicks?.Dispose();
            _clicks = null;
            _engine?.Dispose();
            _engine = null;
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

            private readonly IntPtr _web;
            private readonly IModuleLog _log;
            // Held here for as long as the hook is: Windows keeps no reference to it.
            private readonly MouseProc _proc;
            private IntPtr _hook;
            private bool _over;

            // Hooks that Windows would not take away: their delegates stay here, or a later click would call collected code.
            private static readonly List<ClicksOnExcel> Kept = new List<ClicksOnExcel>();

            public ClicksOnExcel(IntPtr web, IModuleLog log)
            {
                _web = web;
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

            private void Give(IntPtr clicked)
            {
                // Only from the web window. A dialog of Excel in front may be waiting for this very click, to pick cells, and has
                // to keep the front and the keyboard; so has any other window.
                if (GetForegroundWindow() != _web) return;
                IntPtr top = GetAncestor(clicked, GA_ROOT);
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
