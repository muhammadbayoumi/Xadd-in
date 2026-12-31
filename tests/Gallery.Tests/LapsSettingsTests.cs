using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.gallery;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Xunit;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
    [Collection(RealBrowserTests.Name)]
    public class LapsSettingsTests
    {
        [RealBrowserFact]
        public void Laps_follow_the_grades_until_overridden() => Inspect(false);

        [RealBrowserFact]
        public void Laps_in_the_light_theme() => Inspect(true);

        // Open the project itself. The gallery's ordinary copy adds a banner above the settings.
        private static void Inspect(bool light)
        {
            Sta.Run(() =>
            {
                var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
                var log = new WebLog();
                var owner = WebProduct.RebarX(log);
                var projects = WebProduct.ProjectsFor(owner, log);
                try
                {
                    using var engine = new WebEngine(root, HoldWatch.Instance);
                    var project = projects.New(owner.Product);
                    using var window = WebProduct.OpenProjects(light ? "clay.light" : "clay.dark", engine,
                        new ShellSettingsFile(root, log), log, owner, projects, project).Window;
                    var page = new PilesPage(window, project);
                    Until(() => Core(window) != null && page.Is("!!document.querySelector('.tables table')"));
                    Until(() => !page.Checking);
                    Walk(page, light);
                    Until(() => !page.Checking);
                    Assert.True(log.Lines.Count == 0, string.Join(Environment.NewLine, log.Lines));
                }
                finally
                {
                    WebProduct.End(projects);
                    WebEngine.ReleaseAbandoned();
                    Until(() =>
                    {
                        try { Directory.Delete(root, true); return true; }
                        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
                    });
                }
            }, TimeSpan.FromMinutes(3));
        }

        private static void Walk(PilesPage page, bool light)
        {
            const string longitudinal = "Longitudinal lap", spiral = "Spiral lap", ring = "Ring lap";
            const string stagger = "Stagger of the laps in a bundle";
            var output = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
            CellValue Stored(string column) => page.Project.Edits.Current.Tables["Settings"].Rows.Single()[column];
            void Saved(string column, CellValue expected)
            {
                var clock = Stopwatch.StartNew();
                Until(() => Stored(column) == expected || clock.Elapsed.TotalSeconds > 8);
                Assert.True(Stored(column) == expected, $"{column} expected {expected}, got {Stored(column)}.");
            }
            void Picture(string name)
            {
                if (!string.IsNullOrEmpty(output))
                    File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(output).FullName, name + ".png"), page.Picture());
            }
            void WaitFor(string expression)
            {
                var clock = Stopwatch.StartNew();
                bool matched = false;
                Until(() => (matched = page.Is(expression)) || clock.Elapsed.TotalSeconds > 8);
                if (!matched) Assert.Fail(expression + Environment.NewLine + page.Read<string>("document.body.innerText"));
            }
            void Navigate(string title)
            {
                string label = $"[...document.querySelectorAll('.nav-row .fade')].find(e=>e.textContent==='{title}')";
                WaitFor("!!" + label);
                page.Click(label);
            }
            void View(int i)
            {
                WaitFor($"row({i}).getAttribute('aria-current')==='true' && view()?.dataset.lapView==='{i}'");
                WaitFor("view().querySelectorAll('svg').length===1 && !view().querySelector('[data-detail-mark]')");
                WaitFor("view().querySelector('svg').getBoundingClientRect().width>view().clientWidth*.85");
            }
            void Automatic(LapGrades grades, int i, BarRole role)
            {
                string Bars(double diameter) => grades.LapInBars(role, diameter).ToString("0.##", CultureInfo.InvariantCulture) + "d";
                string small = Bars(PilePreferences.LargeBarFrom - 1), large = Bars(PilePreferences.LargeBarFrom);
                WaitFor($"field({i}).value==='' && hint({i}).includes('{small}') && hint({i}).includes('{large}')");
            }
            void Apply() => page.Click("q('.cover-draft button:last-child')");
            void Clear()
            {
                page.Read("field(0).focus()");
                WaitFor("!!row(0).querySelector('.record-blank > button')");
                page.Click("row(0).querySelector('.record-blank > button')");
                WaitFor("field(0).value==='' && !!q('.cover-draft')");
            }

            page.Size(1024, 800);
            Navigate("Settings");
            WaitFor("!!document.querySelector('.record[data-cover]')");
            Navigate("Laps & bundles");
            WaitFor("!!document.querySelector('.record[data-laps] .cover-detail')");
            page.Read(@"window.q=s=>document.querySelector(s);
                window.row=i=>document.querySelectorAll('.record tr[tabindex]')[i];
                window.field=i=>row(i).querySelector('input, .dropdown');
                window.view=()=>q('.cover-detail > figure [data-lap-view]');
                window.hint=i=>row(i).querySelector('.record-blank').innerText.replace(/\s+/g,'');
                window.enter=(i,v)=>{const f=field(i);f.focus();
                    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(f,v);
                    f.dispatchEvent(new Event('input',{bubbles:true}))};0");
            WaitFor("document.querySelectorAll('.record tr[tabindex]').length===5 && [0,1,2].every(i=>field(i).inputMode==='decimal')");
            View(0);
            var original = new LapGrades(PilePreferences.DefaultSteelGrade, null);
            Automatic(original, 0, BarRole.Longitudinal);
            Automatic(original, 1, BarRole.Spiral);
            Automatic(original, 2, BarRole.Ring);
            Assert.All(new[] { longitudinal, spiral, ring }, column => Assert.True(Stored(column).IsBlank));
            WaitFor("q('.record').scrollHeight<=q('.record').clientHeight+1");
            WaitFor(@"!!view().querySelector('[data-splice]') && (() => {
                const drawing=view().querySelector('svg'), dim=drawing.querySelector('[data-lap-measure] line');
                const [left,right]=drawing.querySelectorAll('[data-splice] rect');
                return left && right && Math.abs(dim.x1.baseVal.value-right.x.baseVal.value)<.01 &&
                  Math.abs(dim.x2.baseVal.value-left.x.baseVal.value-left.width.baseVal.value)<.01 &&
                  left.y.baseVal.value+left.height.baseVal.value===right.y.baseVal.value;
            })()");
            page.Read("window.minimumY=row(4).offsetTop");
            if (light)
            {
                WaitFor("document.documentElement.dataset.theme.endsWith('.light')");
                Picture("laps-light");
                return;
            }
            Picture("laps");
            page.Size(640, 812);
            View(0);
            WaitFor("q('.record').scrollWidth<=q('.record').clientWidth+1");
            Picture("laps-narrow");
            page.Size(1024, 800);
            var browser = page.Window.Controls.OfType<Microsoft.Web.WebView2.WinForms.WebView2>().Single();
            double scale = browser.ZoomFactor;
            browser.ZoomFactor = scale * 1.25;
            WaitFor("innerWidth<900 && q('.record').scrollWidth<=q('.record').clientWidth+1");
            View(0);
            Picture("laps-zoom");
            browser.ZoomFactor = scale;
            WaitFor("innerWidth===1024");

            // The enlarged drawing must leave the selection and the uncommitted edit intact.
            page.Read("enter(0,'٧٢')");
            WaitFor("field(0).value==='72' && !!q('.cover-draft')");
            WaitFor("row(4).offsetTop===minimumY && view().querySelector('.lap-values').textContent.includes('72d')");
            Picture("laps-edit");
            page.Read("field(0).setSelectionRange(1,2)");
            page.Click("q('.cover-tools button:last-child')");
            WaitFor("q('.cover-enlarged[open] [data-lap-view]')?.dataset.lapView==='0'");
            WaitFor(@"q('.cover-enlarged[open] .cover-tools b').textContent.replace(/\s+/g,'').includes('72d')");
            Picture("laps-detail");
            page.Click("q('.cover-enlarged[open] button')");
            WaitFor("!q('.cover-enlarged[open]') && document.activeElement===field(0) && field(0).selectionStart===1 && field(0).selectionEnd===2");
            Assert.True(Stored(longitudinal).IsBlank);
            Apply();
            Saved(longitudinal, CellValue.FromNumber(72));
            Clear();
            Assert.Equal(72d, Stored(longitudinal).Number);
            page.Click("q('.cover-draft button:first-child')");
            WaitFor("field(0).value==='72' && !q('.cover-draft')");
            Clear();
            Apply();
            Saved(longitudinal, CellValue.Empty);
            Automatic(original, 0, BarRole.Longitudinal);
            WaitFor("!!q('.record [aria-label=Undo]:enabled')");
            page.Click("q('.record [aria-label=Undo]')");
            Saved(longitudinal, CellValue.FromNumber(72));
            WaitFor("field(0).value==='72'");

            // Both grades change through the real editors. The typed lap remains a project value.
            Navigate("Materials & sizes");
            WaitFor("field(0)?.ariaLabel==='Concrete grade' && field(1)?.ariaLabel==='Steel grade'");
            page.Read("enter(0,'C25/30')");
            page.Press("Enter");
            Saved("Concrete grade", CellValue.FromText("C25/30"));
            page.Read("enter(1,'420')");
            page.Press("Enter");
            Saved("Steel grade", CellValue.FromText("420"));
            Navigate("Laps & bundles");
            View(0);
            var changed = new LapGrades("420", "C25/30");
            WaitFor("field(0).value==='72'");
            Assert.Equal(72d, Stored(longitudinal).Number);
            Automatic(changed, 1, BarRole.Spiral);
            Automatic(changed, 2, BarRole.Ring);
            Picture("laps-override");
            Clear();
            Apply();
            Saved(longitudinal, CellValue.Empty);
            Automatic(changed, 0, BarRole.Longitudinal);
            Picture("laps-grades");

            page.Read("field(1).focus()");
            View(1);
            Picture("laps-spiral");
            page.Press("7", "0", "Enter");
            Saved(spiral, CellValue.FromNumber(70));
            View(2);
            Picture("laps-ring");
            page.Press("6", "0");
            WaitFor("field(2).value==='60' && !!q('.cover-draft')");
            page.Press("Escape");
            Automatic(changed, 2, BarRole.Ring);
            Assert.True(Stored(ring).IsBlank);

            page.Read("field(3).focus()");
            View(3);
            WaitFor("field(3).matches('[data-kind=plain][role=combobox]') && field(3).ariaLabel==='Bundle lap stagger'");
            Picture("laps-stagger");
            page.Read(@"window.staggerRatio=()=>{
                const svg=view().querySelector('svg'), ends=svg.querySelectorAll('[data-splice] [data-overlap]');
                const line=svg.querySelector('[data-lap-measure] line');
                if(ends.length!==2 || !line)return 0;
                const [first,second]=[...ends].map(e=>e.x.baseVal.value);
                if(Math.abs(line.x1.baseVal.value-first)>.01 || Math.abs(line.x2.baseVal.value-second)>.01)return 0;
                return (second-first)/ends[0].width.baseVal.value;
            };0");
            WaitFor("Math.abs(staggerRatio()-1.3)<.001");
            page.Press("ArrowDown");
            WaitFor("field(3).ariaExpanded==='true' && !!q('.record .list:popover-open [aria-selected=true]')");
            Picture("laps-dropdown");
            page.Press("End", "Enter");
            Saved(stagger, CellValue.FromText("One lap"));
            WaitFor("field(3).ariaExpanded==='false' && field(3).innerText.includes('One lap')");
            WaitFor("Math.abs(staggerRatio()-1)<.001");
            Picture("laps-one");

            page.Press("Tab");
            View(4);
            WaitFor("document.activeElement===row(4) && !row(4).querySelector('input,textarea,select,button')");
            WaitFor($"row(4).innerText.replace(/\\s+/g,'').includes('{PilePreferences.MinimumLap}mm')");
            Picture("laps-minimum");
        }
    }
}
