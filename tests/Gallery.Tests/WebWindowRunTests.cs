#if DEBUG
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Xunit;
using static Gallery.Tests.WebRunTests;

// Only the members the press reads. The tests need neither Office nor its interop assembly.
namespace Microsoft.Office.Interop.Excel
{
    internal sealed class Workbook
    {
        internal string FileName;
        internal bool Busy;
        internal string FullName => Busy ? throw new COMException("private") : FileName;
        internal string Path => System.IO.Path.GetDirectoryName(FileName);
        internal bool Saved => true;
    }
}

namespace mbiXaddin.Core
{
    internal static class Paths
    {
        internal static string ModulesDir;
    }
}

namespace mbiXaddin.PlatformBridge
{
    internal sealed class ShellHostServices
    {
        internal readonly Gallery.Tests.WebLog Log = new Gallery.Tests.WebLog();
        internal ShellHostServices ExcelAnchors => this;
        internal Microsoft.Office.Interop.Excel.Workbook Book;
        internal bool Protected;
        internal AnchorResult Resolve(WorkbookRef workbook) =>
            AnchorResult.Refused(Protected ? AnchorRefusal.ProtectedView : AnchorRefusal.NoWorkbook);
        internal bool TryFindHeld(WorkbookRef workbook, out Microsoft.Office.Interop.Excel.Workbook book)
        {
            book = Book;
            return book != null;
        }

        internal IModuleLog CreateLog(string name) => Log;
        internal TableEditorSamples.Hasher Hasher => TableEditorSamples.Hasher.Instance;
        internal ValidationScheduler Scheduler => new ValidationScheduler(e => Log.Error("Checking", e));
        internal ShellSettingsFile Settings => new ShellSettingsFile(Core.Paths.ModulesDir, Log);
    }
}

namespace Gallery.Tests
{
    [Collection(RealBrowserTests.Name)]
    public class WebWindowRunTests
    {
        [Fact]
        public void Protected_view_is_not_an_absent_workbook()
        {
            var services = new ShellHostServices { Protected = true };
            Assert.Equal("This workbook is in Protected View. Open a workbook outside Protected View, then press New window again.",
                WebWindowRun.FileOf(services, null, out _, out _));
            services.Protected = false;
            Assert.Equal("Open a workbook with RebarX's tables first, then press New window again.",
                WebWindowRun.FileOf(services, null, out _, out _));
        }

        [Fact]
        public void A_refused_file_name_gives_one_reason()
        {
            var services = new ShellHostServices { Book = new Microsoft.Office.Interop.Excel.Workbook { Busy = true } };
            Assert.Equal("The window could not identify the workbook. Press New window again.",
                WebWindowRun.FileOf(services, new WorkbookRef("1", "Book"), out _, out _));
            // A workbook that was in front and is not to be had any more is no missing workbook.
            services.Book = null;
            Assert.Equal(WebWindowRun.Unreadable, WebWindowRun.FileOf(services, new WorkbookRef("1", "Book"), out _, out _));
        }

        [RealBrowserFact]
        public void Two_presses_share_one_window_and_closing_it_brings_both_forms_back()
        {
            Sta.Run(() =>
            {
                string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
                mbiXaddin.Core.Paths.ModulesDir = root;
                using var first = new Form();
                using var second = new Form();
                try
                {
                    var services = new ShellHostServices { Book = new Microsoft.Office.Interop.Excel.Workbook() };
                    var owner = WebProduct.RebarX(services.Log);
                    int sources = 0;
                    ThemeSignalSource Signals()
                    {
                        sources++;
                        return new ThemeSignalSource((key, name) => null, () => false, (message, ex) => services.Log.Warning(message));
                    }
                    void Press(Form form, string file, string part, string before, string after)
                    {
                        string path = Path.Combine(root, file);
                        using (var from = GetType().Assembly.GetManifestResourceStream("Cases/01-simple-pile.xlsx"))
                        using (var to = File.Create(path)) from.CopyTo(to);
                        using (var zip = new ZipArchive(File.Open(path, FileMode.Open), ZipArchiveMode.Update))
                        {
                            var entry = zip.GetEntry(part);
                            string xml;
                            using (var reader = new StreamReader(entry.Open())) xml = reader.ReadToEnd();
                            Assert.Contains(before, xml);
                            entry.Delete();
                            using (var writer = new StreamWriter(zip.CreateEntry(part).Open())) writer.Write(xml.Replace(before, after));
                        }
                        services.Book.FileName = path;
                        form.Show();
                        Assert.Null(WebWindowRun.Open(services, new WorkbookRef(file, file), form.Handle, owner, Signals));
                        Assert.Equal(FormWindowState.Minimized, form.WindowState);
                    }
                    // Both copies still open for editing, even without a Pile types table or with a Diameter but no Type.
                    Press(first, "missing.xlsx", "xl/tables/table2.xml", "RebarX_PileTypes", "Other");
                    var window = Assert.Single(Application.OpenForms.OfType<WebWindow>());
                    Until(() => window.Opacity > 0 && Core(window) != null);
                    Press(second, "blank.xlsx", "xl/worksheets/sheet2.xml", "<t>P1</t>", "<t/>");
                    Assert.Equal(1, sources);
                    Assert.Same(window, Assert.Single(Application.OpenForms.OfType<WebWindow>()));

                    // The X while the browser hangs, and the button again while that window still waits, unseen: it goes, and another opens
                    // (#2258). Its browser is ended for it, and does not hold Excel until the watch over the closing has to end it.
                    using (Process browser = Process.GetProcessById((int)Core(window).BrowserProcessId))
                    {
                        Assert.Equal(0, NtSuspendProcess(browser.Handle));
                        SendMessage(window.Handle, 0x0112, new IntPtr(0xF060), IntPtr.Zero);
                        Assert.Equal(0, window.Opacity);
                        Assert.False(window.IsDisposed);
                        Press(first, "again.xlsx", "xl/worksheets/sheet2.xml", "<t>P1</t>", "<t/>");
                        Assert.True(window.IsDisposed);
                        Assert.True(browser.WaitForExit(30000));
                    }
                    Assert.Contains("The page's browser does not answer and is ended.", services.Log.Lines);
                    Assert.DoesNotContain("The page's browser held the closing and was ended.", services.Log.Lines);
                    window = Assert.Single(Application.OpenForms.OfType<WebWindow>());
                    Until(() => window.Opacity > 0 && Core(window) != null);
                    Press(second, "blank.xlsx", "xl/worksheets/sheet2.xml", "<t>P1</t>", "<t/>");
                    window.Close();
                    Until(() => first.WindowState == FormWindowState.Normal && second.WindowState == FormWindowState.Normal);
                }
                finally
                {
                    WebWindowRun.Close();
                    WebEngine.ReleaseAbandoned();
                    Until(() =>
                    {
                        try { Directory.Delete(root, true); return true; }
                        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
                    });
                }
            }, TimeSpan.FromSeconds(300));
        }

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("ntdll.dll")] private static extern int NtSuspendProcess(IntPtr process);
    }
}
#endif
