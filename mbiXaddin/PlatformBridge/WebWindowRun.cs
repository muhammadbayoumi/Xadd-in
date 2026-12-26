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

            // After the page's own handler, so the browser has ended before its engine lets the folder go.
            _window.Disposed += (s, e) => ModuleGuard.Run(log, "Ending the web window", () =>
            {
                Ended();
                // Only a window that is still down comes back, in the state it was in; the user may have brought it back by hand.
                if (api.IsWindow(excel) && IsIconic(excel)) api.Restore(excel);
                if (api.IsWindow(excel)) api.Activate(excel);
            });
            // After the web window is shown, because it opens on the screen of the window in front.
            if (api.IsWindow(excel)) ShowWindow(excel, SW_MINIMIZE);
            return null;
        }

        /// <summary>Closes the window as Excel ends; nothing when it is not open.</summary>
        public static void Close() => _window?.Close();

        private static void Ended()
        {
            _window = null;
            _engine?.Dispose();
            _engine = null;
        }

        // RebarX's tables read into memory and drawn; or why there is no sheet to show.
        private static WebSheets SheetsOf(ITableStore store, IContentHasher hasher, IModuleLog log, out string problem)
        {
            problem = null;
            Dictionary<TableSchema, ReadResult> reads = RebarXTables.All.ToDictionary(schema => schema, schema => store.Read(schema));
            if (!reads.Values.Any(read => read.Found))
            {
                problem = "This workbook has no RebarX tables. Open RebarX in it once, or open a workbook that has them.";
                return null;
            }

            RebarXSheets sheets = RebarXSheets.Of(RebarXRead.Of(reads, hasher), log);
            if (sheets == null)
            {
                problem = "RebarX's tables cannot be read:\n" + string.Join("\n", reads.Where(read => !read.Value.Found)
                    .Select(read => read.Key.DefaultName + ": " + (read.Value.Detail ?? read.Value.Outcome.ToString())));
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
