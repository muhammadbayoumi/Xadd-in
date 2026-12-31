using System;
using System.Diagnostics;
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
    public class PileHeadSettingsTests
    {
        [RealBrowserFact]
        public void Projection_units_and_spiral_height_follow_the_project() => Inspect(false);

        [RealBrowserFact]
        public void Pile_head_in_the_light_theme() => Inspect(true);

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
            const string projection = "Bar projection", unit = "Bar projection unit", embedment = "Embedment";
            const string first = "Spiral and rings 75 mm from head", extend = "Spiral into the pile cap";
            const string height = "Spiral height in the pile cap";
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
                WaitFor($"row({i}).getAttribute('aria-current')==='true' && view()?.dataset.headView==='{i}'");
                WaitFor(@"[...q('.cover-detail > figure').querySelectorAll('svg')].filter(s=>s.getBoundingClientRect().width>100).length===1
                    && !view().querySelector('[data-detail-mark]')");
            }
            void Measure(string value) =>
                WaitFor($"!!view().querySelector('[data-head-measure]') && labels().includes('{value}') && (view().dataset.headView!=='0' || aligned())");
            void Apply()
            {
                WaitFor("!!q('.cover-draft button:last-child')");
                page.Click("q('.cover-draft button:last-child')");
                WaitFor("!q('.cover-draft')");
            }
            void Undo()
            {
                WaitFor("!!q('.record [aria-label=Undo]:enabled')");
                page.Click("q('.record [aria-label=Undo]')");
            }
            void Clear(int i)
            {
                page.Read($"field({i}).focus()");
                string button = $"row({i}).querySelector('.record-blank > button')";
                WaitFor("!!" + button);
                page.Click(button);
                WaitFor($"field({i}).value==='' && !!q('.cover-draft')");
            }
            void Switch(int i, string column, bool on)
            {
                page.Click($"flag({i})");
                Saved(column, CellValue.FromBoolean(on));
                WaitFor($"flag({i}).getAttribute('aria-checked')==='{(on ? "true" : "false")}'");
                View(i);
            }
            void ChangeUnit(string next, bool capture = false)
            {
                page.Click("unit()");
                WaitFor("unit().ariaExpanded==='true' && !!q('.record .list:popover-open [aria-selected=true]')");
                WaitFor(@"[...q('.record .list:popover-open').querySelectorAll('[role=option]')]
                    .map(o=>o.innerText.trim()).join('/')==='Diameters · 60d/Millimetres · 60 mm'");
                if (capture)
                {
                    Picture("head-unit");
                    page.Press("End", "Escape");
                    WaitFor("unit().ariaExpanded==='false' && unit().innerText.trim()==='d' && !q('.cover-draft')");
                    Assert.Equal(CellValue.FromText("d"), Stored(unit));
                    Measure("60d");
                    page.Click("unit()");
                    WaitFor("unit().ariaExpanded==='true'");
                }
                page.Press(next == "mm" ? "End" : "Home", "Enter");
                Saved(unit, CellValue.FromText(next));
                WaitFor($"unit().ariaExpanded==='false' && unit().innerText.trim()==='{next}' && field(0).value==='60'");
                Assert.Equal(60d, Stored(projection).Number);
                View(0);
                Measure("60" + next);
            }

            page.Size(1024, 800);
            Navigate("Settings");
            WaitFor("!!document.querySelector('.record[data-cover]')");
            Navigate("Pile head");
            WaitFor("!!document.querySelector('.record[data-head] .cover-detail')");
            page.Read(@"window.q=s=>document.querySelector(s);
                window.row=i=>document.querySelectorAll('.record tr[tabindex]')[i];
                window.field=i=>row(i).querySelector('.record-value input');
                window.unit=()=>row(0).querySelector('.record-value .dropdown');
                window.flag=i=>row(i).querySelector('[role=switch]');
                window.view=()=>q('.cover-detail > figure [data-head-view]');
                window.aligned=()=>{
                    const dim=view().querySelector('[data-head-measure] line'), bars=[...view().querySelectorAll('line[data-projected]')];
                    return dim && dim.y1.baseVal.value<dim.y2.baseVal.value && bars.length===7 && new Set(bars.map(b=>b.x1.baseVal.value)).size===7 &&
                        bars.every(b=>b.getBoundingClientRect().height>0 && b.y1.baseVal.value===dim.y1.baseVal.value && b.y2.baseVal.value===dim.y2.baseVal.value)};
                window.labels=()=>[...view().querySelectorAll('text')].map(t=>t.textContent.replace(/[\s×·]+/g,'')).join('|');
                window.capTies=()=>!!view().querySelector('[data-cap-ties]');
                window.editable=i=>!!field(i) && !field(i).matches(':disabled,[readonly]') && !field(i).closest('[inert],[aria-disabled=true]');
                window.enter=(i,v)=>{const f=field(i);f.focus();
                    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(f,v);
                    f.dispatchEvent(new Event('input',{bubbles:true}))};0");
            WaitFor("document.querySelectorAll('.record tr[tabindex]').length===5");
            View(0);
            WaitFor($"field(0).value==='{PilePreferences.DefaultProjection}' && unit().innerText.trim()==='d'");
            Measure(PilePreferences.DefaultProjection + "d");
            WaitFor($"field(1).value==='{PilePreferences.DefaultEmbedment}' && field(1).inputMode==='decimal'");
            WaitFor("flag(2).ariaChecked==='true' && flag(3).ariaChecked==='false' && !editable(4) && row(4).offsetHeight>0");
            Assert.Equal(CellValue.FromText("d"), Stored(unit));
            Assert.Equal(CellValue.FromBoolean(PilePreferences.DefaultTransverseBelowHead), Stored(first));
            Assert.Equal(CellValue.FromBoolean(false), Stored(extend));
            Assert.True(Stored(height).IsBlank);
            if (light)
            {
                WaitFor("document.documentElement.dataset.theme.endsWith('.light')");
                Picture("head-light");
                return;
            }
            Picture("head");
            page.Size(640, 812);
            View(0);
            WaitFor(@"q('.record').scrollWidth<=q('.record').clientWidth+1 &&
                (field(0).getBoundingClientRect().right<=unit().getBoundingClientRect().left ||
                 field(0).getBoundingClientRect().bottom<=unit().getBoundingClientRect().top)");
            Picture("head-narrow");
            page.Size(1024, 800);

            // Enlarging the drawing keeps both the draft and its insertion point.
            page.Read("enter(0,'٦٠')");
            WaitFor("field(0).value==='60' && !!q('.cover-draft')");
            Measure("60d");
            Picture("head-edit");
            page.Read("field(0).setSelectionRange(1,2)");
            page.Click("q('.cover-tools button:last-child')");
            WaitFor("q('.cover-enlarged[open] [data-head-view]')?.dataset.headView==='0'");
            Picture("head-detail");
            page.Click("q('.cover-enlarged[open] button')");
            WaitFor("!q('.cover-enlarged[open]') && document.activeElement===field(0) && field(0).selectionStart===1 && field(0).selectionEnd===2");
            Assert.Equal(PilePreferences.DefaultProjection, Stored(projection).Number);
            Apply();
            Saved(projection, CellValue.FromNumber(60));

            // Changing the unit reinterprets the number. Clearing removes both cells in one edit.
            ChangeUnit("mm", capture: true);
            Picture("head-mm");
            Undo();
            Saved(unit, CellValue.FromText("d"));
            WaitFor("unit().innerText.trim()==='d' && field(0).value==='60'");
            Measure("60d");
            ChangeUnit("mm");
            Clear(0);
            page.Click("q('.cover-draft button:first-child')");
            WaitFor("field(0).value==='60' && unit().innerText.trim()==='mm' && !q('.cover-draft')");
            Clear(0);
            Apply();
            Saved(projection, CellValue.Empty);
            Saved(unit, CellValue.Empty);
            WaitFor("field(0).value==='' && unit().innerText.trim()==='d'");
            Measure("Ld");
            Picture("head-auto");
            Undo();
            Saved(projection, CellValue.FromNumber(60));
            Saved(unit, CellValue.FromText("mm"));
            WaitFor("field(0).value==='60' && unit().innerText.trim()==='mm'");
            Measure("60mm");

            page.Read("enter(0,'0')");
            WaitFor("!!q('.cover-draft') && !!view().querySelector('[data-no-projection]') && !view().querySelector('[data-head-measure]')");
            Assert.Equal(60d, Stored(projection).Number);
            Picture("head-zero");
            page.Read("enter(0,'1000')");
            Apply();
            Saved(projection, CellValue.FromNumber(1000));
            Measure("1000mm");
            Picture("head-1000");
            Undo();
            Saved(projection, CellValue.FromNumber(60));
            WaitFor("field(0).value==='60' && unit().innerText.trim()==='mm'");
            Measure("60mm");

            // A 60 mm projection leaves no room below the ends for automatic cap ties.
            Switch(3, extend, true);
            WaitFor("!capTies()");
            Switch(3, extend, false);
            ChangeUnit("d");

            page.Read("enter(1,'125')");
            View(1);
            Apply();
            Saved(embedment, CellValue.FromNumber(125));
            Measure("125mm");
            Picture("head-embed");
            Clear(1);
            Apply();
            Saved(embedment, CellValue.Empty);
            Assert.Equal(60d, Stored(projection).Number);
            Undo();
            Saved(embedment, CellValue.FromNumber(125));
            WaitFor("field(1).value==='125'");

            // The first transverse position and the cap extension are independent switches.
            Switch(2, first, false);
            Assert.False(Stored(extend).Boolean);
            Picture("head-first");
            Switch(2, first, true);
            Switch(3, extend, true);
            WaitFor("capTies() && editable(4) && field(4).value===''");
            Picture("head-spiral");
            page.Read("enter(4,'450')");
            View(4);
            Apply();
            Saved(height, CellValue.FromNumber(450));
            WaitFor("capTies()");
            Measure("450mm");
            Picture("head-height");

            // Turning off the spiral must not discard the engineer's explicit dimension.
            Switch(3, extend, false);
            WaitFor("!capTies() && !editable(4) && row(4).offsetHeight>0 && !row(4).querySelector('.cover-draft')");
            Assert.Equal(450d, Stored(height).Number);
            Picture("head-off");
            Switch(3, extend, true);
            WaitFor("capTies() && editable(4) && field(4).value==='450'");
            Assert.Equal(450d, Stored(height).Number);
            Clear(4);
            Apply();
            Saved(height, CellValue.Empty);
            Assert.True(Stored(extend).Boolean);
            Undo();
            Saved(height, CellValue.FromNumber(450));
            WaitFor("editable(4) && field(4).value==='450'");

            // The automatic gap is not a maximum for an explicit height. It returns if the height exceeds the projection.
            page.Read("enter(0,'600')");
            Apply();
            Saved(projection, CellValue.FromNumber(600));
            page.Click("unit()");
            WaitFor("unit().ariaExpanded==='true'");
            page.Press("End", "Enter");
            Saved(unit, CellValue.FromText("mm"));
            page.Read("enter(4,'600')");
            View(4);
            Measure("600mm");
            WaitFor("capTies() && view().querySelector('[data-head-measure] text').textContent.trim()==='600 mm'");
            page.Read("enter(4,'650')");
            Measure("75mm");
            page.Press("Escape");
            WaitFor("field(4).value==='450'");
            Assert.Equal(450d, Stored(height).Number);
        }
    }
}
