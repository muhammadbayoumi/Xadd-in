using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.window;
using mbi.project.file;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Xunit;
using static Gallery.Tests.WebRunTests;

// Only the members the press reads. The tests need neither Office nor its interop assembly.
namespace mbiXaddin.Core
{
    internal static class Paths
    {
        internal static string ModulesDir;
        internal static string LocalRoot => ModulesDir;
    }
}

namespace mbiXaddin.PlatformBridge
{
    /// <summary>Excel's workbooks for one window: the one in front, which has RebarX's tables where it has a file.</summary>
    internal sealed class ExcelBooks : IDisposable, ISpreadsheet, IOpenBook
    {
        internal ExcelBooks(ShellHostServices services, ProjectFormat format)
        {
            Services = services;
            TableNames = format.Tables.Select(t => t.DefaultName).ToList();
        }

        internal ShellHostServices Services { get; }
        internal ISpreadsheet Books => this;
        internal bool IsDisposed;
        internal int Listeners;
        // Whether something of the window still heard Excel as its workbooks ended.
        internal bool WasHeard;

        public void Dispose()
        {
            WasHeard = Listeners != 0;
            IsDisposed = true;
        }

        public string Name => "Excel";
        public string Glyph => "excel";
        public IOpenBook Find(string path) => null;
        public IReadOnlyList<IOpenBook> All(out bool isWhole) { isWhole = true; return new IOpenBook[0]; }
        public IOpenBook Front() => Services.Front == null ? null : this;
        public BookOpening Open(string path) => BookOpening.Refused("No.");
        public event Action<IOpenBook> Saved { add { Listeners++; } remove { Listeners--; } }
        public event Action<IOpenBook> Closed { add { Listeners++; } remove { Listeners--; } }

        public string Path => Services.Front;
        public IReadOnlyCollection<string> TableNames { get; }
        public ITableStore Cells => null;
        public WriteResult ReadQuestions(out string questions) => throw new NotSupportedException();
        public WriteResult WriteQuestions(string questions) => throw new NotSupportedException();
        public string WriteResults(ProjectFileResults results) => throw new NotSupportedException();
        public WriteResult CanSave() => throw new NotSupportedException();
        public WriteResult Save() => throw new NotSupportedException();
        public void Show(string tableName) => throw new NotSupportedException();
    }

    internal sealed class ShellHostServices
    {
        internal readonly Gallery.Tests.WebLog Log = new Gallery.Tests.WebLog();
        /// <summary>The file of the workbook in front; null for none.</summary>
        internal string Front;
        internal readonly List<ExcelBooks> Made = new List<ExcelBooks>();
        internal Func<ShellAccount> SignedIn = () => null;
        internal ShellAccount Account => SignedIn();
        internal mbi.platform.window.TableNumberFormat TableNumbers { get; } = new mbi.platform.window.TableNumberFormat(() => null);

        internal ExcelBooks BooksOf(ProjectFormat format, IWorkbookTableStore store, IResultSheets results)
        {
            Made.Add(new ExcelBooks(this, format));
            return Made.Last();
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
        [RealBrowserFact]
        public void Two_presses_share_one_window_which_brings_both_forms_back_and_Excels_end_keeps_the_unsaved_work()
        {
            Sta.Run(() =>
            {
                string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
                mbiXaddin.Core.Paths.ModulesDir = root;
                using var first = new Form();
                using var second = new Form();
                try
                {
                    var services = new ShellHostServices { SignedIn = () => new ShellAccount("Sample user", "Premium") };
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
                        services.Front = path;
                        form.Show();
                        WebWindowRun.Open(services, form.Handle, owner, null, null, Signals);
                        Assert.Equal(FormWindowState.Minimized, form.WindowState);
                    }
                    // Without WebView2 the press shows a card (#2672). The variable is WebView2's own: it looks in that folder alone.
                    int cards = 0;
                    bool alone = true;
                    var labels = new List<string>();
                    void Answer(string button, Action before)
                    {
                        var timer = new Timer { Interval = 50 };
                        timer.Tick += (s, e) =>
                        {
                            var card = Application.OpenForms.OfType<AlertCard>().SingleOrDefault();
                            if (card == null || !card.Visible) return;
                            timer.Dispose();
                            cards++;
                            // The button again while the card stands: no other card and no window.
                            WebWindowRun.Open(services, first.Handle, owner, null, null, Signals);
                            alone &= Application.OpenForms.OfType<AlertCard>().Count() == 1 && !Application.OpenForms.OfType<WebWindow>().Any(w => w.Opacity == 0);
                            // Read here and asserted below: a failure inside the tick would leave the card standing.
                            labels.Add(card.Controls.Find("action", true).Single().Text + ", " + card.Controls.Find("second", true).Single().Text);
                            before();
                            ((IButtonControl)card.Controls.Find(button, true).Single()).PerformClick();
                        };
                        timer.Start();
                    }
                    const string folder = "WEBVIEW2_BROWSER_EXECUTABLE_FOLDER";
                    string had = Environment.GetEnvironmentVariable(folder);
                    try
                    {
                        Environment.SetEnvironmentVariable(folder, Directory.CreateDirectory(Path.Combine(root, "none")).FullName);
                        first.Show();
                        Answer("second", () => Answer("cancel", () => { }));
                        WebWindowRun.Open(services, first.Handle, owner, null, null, Signals);
                        Assert.Equal(2, cards);
                        Assert.Empty(Application.OpenForms.OfType<WebWindow>());
                        Assert.NotEqual(FormWindowState.Minimized, first.WindowState);
                        // Installed while the card stands, then Retry: the press goes on.
                        Answer("second", () => Environment.SetEnvironmentVariable(folder, had));
                        Press(first, "missing.xlsx", "xl/tables/table2.xml", "RebarX_PileTypes", "Other");
                        Assert.Equal(3, cards);
                    }
                    finally
                    {
                        Environment.SetEnvironmentVariable(folder, had);
                    }
                    // Both copies still open for editing, even without a Pile types table or with a Diameter but no Type.
                    var window = Assert.Single(Application.OpenForms.OfType<WebWindow>());
                    Until(() => window.Opacity > 0 && Core(window) != null);
                    Press(second, "blank.xlsx", "xl/worksheets/sheet2.xml", "<t>P1</t>", "<t/>");
                    Assert.True(alone);
                    Assert.All(labels, two => Assert.Equal("Download from Microsoft, Retry", two));
                    // One for each card and one for the window.
                    Assert.Equal(4, sources);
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
                    const string footer = "document.querySelector('.nav-foot')?.textContent";
                    Until(() => Script(window, footer).Contains("Sample user"));
                    Assert.Contains("Premium", Script(window, footer));
                    // Who signs out, or in again, shows with no other press.
                    var signedIn = services.SignedIn;
                    services.SignedIn = () => null;
                    WebWindowRun.AccountChanged();
                    Until(() => Script(window, footer).Contains(owner.Product.Name));
                    services.SignedIn = signedIn;
                    WebWindowRun.AccountChanged();
                    Until(() => Script(window, footer).Contains("Sample user"));
                    // Without a licence, or with one that cannot be read, the next frame shows the product.
                    services.SignedIn = () => throw new InvalidOperationException("No licence.");
                    Press(second, "blank.xlsx", "xl/worksheets/sheet2.xml", "<t>P1</t>", "<t/>");
                    Until(() => Script(window, footer).Contains(owner.Product.Name));
                    Assert.DoesNotContain("Premium", Script(window, footer));
                    services.SignedIn = () => null;
                    window.Close();
                    Until(() => first.WindowState == FormWindowState.Normal && second.WindowState == FormWindowState.Normal);

                    // Each window had Excel's workbooks for itself, and nothing of it heard them as they ended.
                    Assert.Equal(2, services.Made.Count);
                    Assert.All(services.Made, books => Assert.True(books.IsDisposed && !books.WasHeard));

                    // Excel ends with something typed and not saved. Nothing is asked, its windows stay as they are, and the work is there at the next start.
                    Press(first, "typed.xlsx", "xl/worksheets/sheet2.xml", "<t>P1</t>", "<t>P1</t>");
                    window = Assert.Single(Application.OpenForms.OfType<WebWindow>());
                    Until(() => window.Opacity > 0 && Core(window) != null);
                    string typed = Path.Combine(root, "typed.xlsx");
                    OpenProject Typed() => ((Projects)typeof(WebWindowRun).GetField("_projects", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null)).All.FirstOrDefault(p => p.Path == typed);
                    Until(() => Typed() != null);
                    RowSnapshot row = Typed().Edits.Current.Tables["Piles"].Rows.First();
                    Assert.Equal(EditStatus.Written, Typed().Edits.Submit(new EditBatch("Type").Set("Piles", new RowRef(row.Key, row.SheetRow), "Easting", CellValue.FromNumber(1234))).Status);
                    // It ends while the card of another press stands. Retry finds WebView2 there, and no window opens for a closing Excel.
                    try
                    {
                        Environment.SetEnvironmentVariable(folder, Path.Combine(root, "none"));
                        Answer("second", () =>
                        {
                            WebWindowRun.Close();
                            Environment.SetEnvironmentVariable(folder, had);
                        });
                        WebWindowRun.Open(services, first.Handle, owner, null, null, Signals);
                        Assert.Equal(4, cards);
                    }
                    finally
                    {
                        Environment.SetEnvironmentVariable(folder, had);
                    }
                    Assert.Equal(3, services.Made.Count);
                    Assert.True(window.IsDisposed);
                    Assert.Equal(FormWindowState.Minimized, first.WindowState);
                    Assert.All(services.Made, books => Assert.True(books.IsDisposed && !books.WasHeard));
                    WebWindowRun.Open(services, first.Handle, owner, null, null, Signals);
                    Assert.Empty(Application.OpenForms.OfType<WebWindow>());
                    using var copies = new RecoveryFolder(Path.Combine(root, "Unsaved"), services.Log);
                    using var next = new Projects(new[] { owner.Product }, new ProjectFiles(), services.Hasher, services.Scheduler, services.Log, () => DateTimeOffset.Now, TimeSpan.Zero, copies);
                    OpenProject back = Assert.Single(System.Threading.Tasks.Task.Run(() => next.BringBackAsync()).Result);
                    Assert.Equal(typed, back.Path);
                    Assert.Equal(1234, back.Edits.Current.Tables["Piles"].Rows.First()["Easting"].Number);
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
