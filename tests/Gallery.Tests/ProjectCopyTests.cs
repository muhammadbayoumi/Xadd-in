using System;
using System.IO;
using mbi.gallery;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Xunit;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
    [Collection(RealBrowserTests.Name)]
    public class ProjectCopyTests
    {
        [RealBrowserFact]
        public void Drawing_offers_both_exports_at_600_by_400()
        {
            PilesPage.Run("12-three-types.xlsx", page =>
            {
                var window = page.Window;
                Script(window, "[...document.querySelectorAll('.nav-row .fade')].find(e => e.textContent === 'Drawing').click()");
                Until(() => Script(window, "document.querySelector('.top-title')?.textContent.includes('Drawing')") == "true");
                const string options = "document.querySelector('[aria-label=\"Export options\"]')";
                Assert.True(page.Is(options + ".getClientRects().length > 0"));
                page.Size(600, 400);
                // The frame folds the split only when the row runs out of room.
                bool folded = page.Is(options + ".getClientRects().length === 0");
                page.Click(folded ? "document.querySelector('.top-more button')" : options);
                Until(() => page.Is("!!document.querySelector('.menu:popover-open')"));
                string menu = Script(window, "document.querySelector('.menu:popover-open').innerText");
                Assert.Contains("Export PDF", folded ? menu : Script(window, "document.querySelector('.top-row').innerText"));
                Assert.Contains("Export CAD (DWG + DXF)", menu);
            });
        }

        private const string NoFile = "This workbook has no file yet. Save it in Excel, then press New window again.";
        private const string Online = "This workbook is open from OneDrive or SharePoint, and the web window reads only a file on this computer or on a network drive. Save a copy in a folder outside OneDrive, open that copy, then press New window again.";

        [Theory]
        [InlineData("", "Book1", NoFile)]
        [InlineData("https://d.docs.live.net/x", "https://d.docs.live.net/x/a.xlsx", Online)]
        [InlineData(@"C:\a", @"C:\a\b.xlsx", null)]
        [InlineData(@"\\server\a", @"\\server\a\b.xlsx", null)]
        public void A_workbook_without_a_file_to_read_says_what_to_do(string folder, string whole, string expected)
        {
            Assert.Equal(expected, ProjectCopy.WhyNoFile(folder, whole));
            Assert.Equal("Excel has changes in this workbook that are not saved. Save it, then press New window again.", ProjectCopy.NotSaved);
        }

        [Theory]
        // What was typed, whether it was put back, whether a window shows it; what is seen, and whether it was read again.
        [InlineData(false, false, false, 1005, true)]
        [InlineData(true, false, false, 1001, false)]
        [InlineData(true, true, false, 1005, true)]
        [InlineData(false, false, true, 1000, false)]
        public void Opened_again_it_is_read_again_unless_that_loses_something(bool typed, bool undone, bool shown, int expected, bool again)
        {
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName, path = Path.Combine(root, "01-simple-pile.xlsx");
            var log = new WebLog();
            try
            {
                using (var from = GetType().Assembly.GetManifestResourceStream("Cases/01-simple-pile.xlsx"))
                using (var to = File.Create(path)) from.CopyTo(to);
                var owner = WebProduct.RebarX(log);
                using (var projects = WebProduct.ProjectsFor(owner, log))
                using (var excel = WebProduct.ProjectsFor(owner, log))
                {
                    OpenProject first = ProjectCopy.Open(projects, path, project => false).Project;
                    if (typed) Type(first, 1001);
                    if (undone) first.Edits.Undo();

                    OpenProject other = excel.OpenAsync(path).Result.Project;
                    Type(other, 1005);
                    Assert.Equal(FileProblem.None, excel.SaveAsync(other).Result.Problem);

                    OpenProject next = ProjectCopy.Open(projects, path, project => shown).Project;
                    Assert.Equal(expected, next.Edits.Current.Tables["Piles"].Rows[0]["Easting"].Number);
                    Assert.Equal(again, next != first);
                    Assert.Same(next, Assert.Single(projects.All));
                }
            }
            finally { Directory.Delete(root, true); }
        }

        private static void Type(OpenProject project, int easting)
        {
            RowSnapshot row = project.Edits.Current.Tables["Piles"].Rows[0];
            Assert.Equal(EditStatus.Written, project.Edits.Submit(new EditBatch("Type").Set("Piles", new RowRef(row.Key, row.SheetRow), "Easting", CellValue.FromNumber(easting))).Status);
        }

        [RealBrowserFact]
        public void Typing_follows_the_project_and_leaves_the_workbook_alone()
        {
            Sta.Run(() =>
            {
                var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
                var path = Path.Combine(root, "01-simple-pile.xlsx");
                var log = new WebLog();
                try
                {
                    using (var from = GetType().Assembly.GetManifestResourceStream("Cases/01-simple-pile.xlsx"))
                    using (var to = File.Create(path)) from.CopyTo(to);
                    var bytes = File.ReadAllBytes(path);
                    var time = File.GetLastWriteTimeUtc(path);
                    void Unchanged()
                    {
                        Assert.Equal(time, File.GetLastWriteTimeUtc(path));
                        Assert.Equal(bytes, File.ReadAllBytes(path));
                    }

                    var owner = WebProduct.RebarX(log);
                    using (var projects = WebProduct.ProjectsFor(owner, log))
                    using (var engine = new WebEngine(root, HoldWatch.Instance))
                    {
                        var project = projects.OpenAsync(path).Result.Project;
                        void TryWindow(string look, int before, int after)
                        {
                            using var window = WebProduct.Open(look, engine, new ShellSettingsFile(root, log), log, owner, project).Window;
                            PilesPage.OpenPiles(window);
                            Script(window, "window.got = []; chrome.webview.addEventListener('message', e => got.push(e.data));"
                                + " chrome.webview.postMessage({t:'ready',v:1}); 0");
                            Until(() => Script(window, "got.some(m => m.t === 'table')") == "true");
                            string frame = Script(window, "got.find(m => m.t === 'frame')");
                            Assert.Contains("not-saved", frame);
                            Assert.Contains("This is a copy of 01-simple-pile. Nothing you type here is saved, and closing Excel loses it. Your file does not change.", frame);
                            Assert.Equal("null", Script(window, "got.find(m => m.t === 'frame').page.banners.find(b => b.id === 'not-saved').close"));
                            Assert.Equal("[4]", Script(window, "got.filter(m => m.t === 'table').map(m => m.rows.length)"));
                            Assert.Contains(before.ToString(), Script(window, "got.find(m => m.t === 'table').rows[0]"));
                            Script(window, "const table = got.find(m => m.t === 'table');"
                                + " chrome.webview.postMessage({t:'typed',v:1,page:table.page,table:table.id,row:1,column:'Easting',"
                                + " edit:1,text:'" + after + "',back:false}); 0");
                            Until(() => Script(window, "got.some(m => m.t === 'answer')") == "true");
                            Assert.Contains(after.ToString(), Script(window, "got.find(m => m.t === 'answer')"));
                            Assert.Equal(after, project.Edits.Current.Tables["Piles"].Rows[0]["Easting"].Number);
                            Unchanged();
                            window.Close();
                            Unchanged();
                        }

                        TryWindow("clay.light", 1000, 1001);
                        TryWindow("supabase.dark", 1001, 1002);
                    }
                    Unchanged();
                    Assert.True(log.Lines.Count == 0, string.Join(Environment.NewLine, log.Lines));
                }
                finally
                {
                    WebEngine.ReleaseAbandoned();
                    Until(() =>
                    {
                        try { Directory.Delete(root, true); return true; }
                        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
                    });
                }
            }, TimeSpan.FromSeconds(400));
        }
    }
}
