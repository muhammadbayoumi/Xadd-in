#if DEBUG
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.project.file;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using mbi.window.webview;
using mbiXaddin.Core;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// The web window from Excel, in a Developer build only (#2029, #2681): a product's window on real projects. A press shows the project of the workbook in front.
    /// A project whose workbook is open is read from it and saved through it, and work that was not saved comes back after Excel's end. A release build holds none of
    /// this file.
    /// </summary>
    internal static class WebWindowRun
    {
        internal const string Unreadable = "The window could not identify the workbook. Press New window again.";

        // Filled at the press (rule L5), so Excel's start loads none of it.
        private static Projects _projects;
        private static RecoveryFolder _copies;
        private static IModuleLog _log;
        // The window, and what lives as long as it does.
        private static ProductWindow _shown;
        private static WebEngine _engine;
        private static ClicksOnExcel _clicks;
        private static ExcelBooks _books;
        // The Excel windows that went down for it, the last one pressed last.
        private static List<IntPtr> _down;
        // Showing the window and starting the browser read messages, so a second press or Excel's end can come inside.
        private static bool _opening;
        private static bool _ended;

        /// <summary>
        /// Opens the window, or brings the open one to the front, with the project of the workbook in front (<see cref="ProductWindow.Pressed"/>). Gives null when it is
        /// open, and where the user gave up at the card for WebView2; else why it is not, in words for the user.
        /// </summary>
        /// <param name="services">The shell's services: Excel and its workbooks, the log, the hasher, the scheduler and the store of the windows' places.</param>
        /// <param name="excel">The Excel window the press came from.</param>
        /// <param name="owner">The product whose pages are shown.</param>
        /// <param name="store">Reads and writes the workbooks' tables.</param>
        /// <param name="results">Writes their result sheets.</param>
        /// <param name="theme">Makes one source per window, shared by all its theme refreshes.</param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string Open(ShellHostServices services, IntPtr excel, IPagedProduct owner, IWorkbookTableStore store, IResultSheets results, Func<ThemeSignalSource> theme)
        {
            if (_ended) return null;
            if (_opening)
            {
                // Pressed again, in another workbook perhaps, while the first press opens the window.
                _shown?.Pressed();
                return null;
            }
            _opening = true;
            try
            {
                return OpenOn(services, excel, owner, store, results, theme);
            }
            finally
            {
                _opening = false;
            }
        }

        private static string OpenOn(ShellHostServices services, IntPtr excel, IPagedProduct owner, IWorkbookTableStore store, IResultSheets results, Func<ThemeSignalSource> theme)
        {
            // Before anything else of WebView2: Excel does not look for its loader in the add-in's folder.
            WebRuntime.UseLoader(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runtimes",
                                              IntPtr.Size == 8 ? "win-x64" : "win-x86", "native"));
            NativeShellWindowApi api = NativeShellWindowApi.Instance;
            // Where it is missing the card says why, so the ribbon says nothing more. While it stands Excel can begin to close, or this window can go.
            if (!WebRuntimeCard.Ask(excel, () => !_ended && api.IsWindow(excel), () => api.DpiOf(excel), () => theme().ThemeFor(services.Settings.ReadWindowSettings() ?? WindowSettings.Install), NativeWindowFrameApi.Instance,
                                    NativeDpiApi.Instance, services.CreateLog("WebWindow"), address => Process.Start(new ProcessStartInfo(address) { UseShellExecute = true })?.Dispose())) return null;

            // Closed by the user, unseen, and still waiting for its browser: it is no window to come back to. The page ends a browser
            // that has not answered by then, so this holds nothing.
            if (_shown?.Window.Opacity == 0) _shown.Window.Close();
            if (_projects == null)
            {
                _log = services.CreateLog("WebWindow");
                _copies = new RecoveryFolder(Path.Combine(Paths.LocalRoot, "Unsaved"), _log);
                _projects = new Projects(new[] { owner.Product }, new ProjectFiles(), services.Hasher, services.Scheduler, _log,
                                         () => DateTimeOffset.Now, ShellContextValidation.Debounce, _copies);
            }

            if (_shown == null) OpenWindow(services, excel, owner, store, results, theme, api);
            else
            {
                _shown.Pressed();
                _shown.Window.ComeInSight();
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

        // The name and plan the ribbon shows, read for each frame. Null is nobody, and a failed read too: the sidebar then shows the product.
        private static FrameAccount AccountOf(ShellHostServices services)
        {
            try
            {
                ShellAccount account = services.Account;
                return account == null ? null : new FrameAccount(account.Name, account.Plan, Array.Empty<FrameButton[]>());
            }
            catch (Exception ex)
            {
                _log.Error("Reading who is signed in failed; the sidebar shows the product instead.", ex);
                return null;
            }
        }

        private static void OpenWindow(ShellHostServices services, IntPtr excel, IPagedProduct owner, IWorkbookTableStore store, IResultSheets results,
                                       Func<ThemeSignalSource> theme, IShellWindowApi api)
        {
            _engine = new WebEngine(Path.Combine(Paths.ModulesDir, "web", "excel"), HoldWatch.Instance);
            try
            {
                byte[] font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
                _shown = new ProductWindow(api, NativeDpiApi.Instance, NativeWindowFrameApi.Instance, _engine, services.Settings, _log, owner.Product.Name, excel, owner.Product.Id,
                                           theme().ThemeFor, owner.Product.Name, typeof(WebWindowRun).Assembly.GetName().Version.ToString(), NumberFormatInfo.CurrentInfo, font, new FramePlaces(account: () => AccountOf(services)));
                _shown.ShowMark(owner.Product.Glyph);
                _down = new List<IntPtr>();
                // After the window's own end, which lets go of the workbooks. The page has disposed its view. The browser process can still be using the folder as
                // it exits.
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
                _books = services.BooksOf(owner.Product.Format, store, results);
                WebWindow web = _shown.Window;
                _shown.Follow(new WindowProjects(_projects, project => PagesOf(owner, project, web), _books.Books));
                _clicks = new ClicksOnExcel(_shown.Owns, _log);
                // Before it is shown, so that it opens on the project.
                _shown.Pressed();
                _shown.Open();
            }
            catch
            {
                try { _shown?.Window.Dispose(); }
                finally { Ended(); }
                throw;
            }
        }

        // A project's pages for the window, which ends them as the project leaves it. The list closes the project.
        private static FrameProject PagesOf(IPagedProduct owner, OpenProject open, WebWindow window)
        {
            var project = new WindowProject(open, (Validator)open.Findings, window, _log);
            try
            {
                IProductPages pages = owner.CreatePages(project, open.Work);
                return new FrameProject(project, pages, LucideIcons.ShapesOf(owner.Product.Glyph), ended: () =>
                {
                    try { pages.Dispose(); }
                    finally { project.Dispose(); }
                });
            }
            catch
            {
                project.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Closes the window as Excel ends, with no question, and then the projects. What was not saved in them comes back at the next start (the owner, #1956). Excel's
        /// signals end after this, and the held workbooks last (<see cref="ModuleBridge.ShutdownAll"/>).
        /// </summary>
        public static void Close()
        {
            _ended = true;
            try
            {
                _shown?.Window.Close();
            }
            finally
            {
                // The window's end did this already, but where it failed: Excel's workbooks are not heard any more either way.
                Ended();
                if (_projects != null)
                {
                    _log.Info(string.Format(CultureInfo.InvariantCulture, "Excel ends: {0} of {1} project(s) have unsaved work, which comes back the next time.",
                                            _projects.All.Count(project => project.HasUnsavedWork), _projects.All.Count));
                    KeepUnsaved();
                    _projects.Dispose();
                    _projects = null;
                    _copies.Dispose();
                    _copies = null;
                }
            }
        }

        // Excel waits for this, so it gets a few seconds: a save to a network place that does not answer never ends.
        private static void KeepUnsaved()
        {
            try
            {
                if (!_projects.KeepUnsavedAsync().Wait(TimeSpan.FromSeconds(5))) _log.Warning("Excel ended before all unsaved work was written down. The copies from before stay.");
            }
            catch (AggregateException exception)
            {
                _log.Error("Unsaved work was not written down as Excel ended. The copies from before stay.", exception);
            }
        }

        private static void Ended()
        {
            _shown = null;
            _down = null;
            _clicks?.Dispose();
            _clicks = null;
            _books?.Dispose();
            _books = null;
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

            private readonly Func<IntPtr, bool> _ours;
            private readonly IModuleLog _log;
            // Held here for as long as the hook is: Windows keeps no reference to it.
            private readonly MouseProc _proc;
            private IntPtr _hook;
            private bool _over;

            // Hooks that Windows would not take away: their delegates stay here, or a later click would call collected code.
            private static readonly List<ClicksOnExcel> Kept = new List<ClicksOnExcel>();

            public ClicksOnExcel(Func<IntPtr, bool> ours, IModuleLog log)
            {
                _ours = ours;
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
                // Only from the web window or the window of one of its tabs. A dialog of Excel in front may be waiting for this very click, to pick cells, and has
                // to keep the front and the keyboard; so has any other window.
                if (!_ours(GetForegroundWindow())) return;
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
