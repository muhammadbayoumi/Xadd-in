using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.gallery;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Xunit;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
    [Collection(RealBrowserTests.Name)]
    public class CoverSettingsTests
    {
        [RealBrowserFact]
        public void OpenEditAndInspect() => Inspect(false);

        [RealBrowserFact]
        public void Light_theme_with_a_decimal_comma() => Inspect(true);

        private static void Inspect(bool light)
        {
            var output = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
            Sta.Run(() =>
            {
                if (light) CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
                var log = new WebLog();
                var owner = WebProduct.RebarX(log);
                var projects = WebProduct.ProjectsFor(owner, log);
                try
                {
                    using var engine = new WebEngine(root, HoldWatch.Instance);
                    var sample = projects.New(owner.Product);
                    using var window = WebProduct.OpenProjects(light ? "clay.light" : "clay.dark", engine,
                        new ShellSettingsFile(root, log), log, owner, projects, sample).Window;
                    var page = new PilesPage(window, sample);
                    Until(() => Core(window) != null && page.Is("!!document.querySelector('.tables table')"));
                    Until(() => !page.Checking);
                    Walk(page);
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

            void Walk(PilesPage page)
            {
                var sample = page.Project;
                var window = page.Window;
                string Local(double value) => value.ToString(CultureInfo.CurrentCulture);
                string Js(string script) => Script(window, script);
                void WaitFor(string script)
                {
                    var clock = Stopwatch.StartNew();
                    Until(() => clock.ElapsedMilliseconds > 6500 || Js(script) == "true");
                    Assert.True(Js(script) == "true", script + " in " + Js("document.body.innerText.slice(0,900)"));
                }
                void Picture(string name)
                {
                    if (string.IsNullOrEmpty(output)) return;
                    File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(output).FullName, name + ".png"), page.Picture());
                }
                void InspectNarrow(string name, bool enlarged)
                {
                    Js("window.hadDraft=!!q('.cover-draft');0");
                    page.Size(640, 812);
                    WaitFor("innerWidth<=655 && hadDraft===!!q('.cover-draft')");
                    if (enlarged)
                        WaitFor(@"Array.from(document.querySelectorAll('.cover-enlarged[open] svg')).filter(e=>e.getBoundingClientRect().width>100).length===2 &&
                                  q('.cover-enlarged[open]').scrollHeight<=q('.cover-enlarged[open]').clientHeight+1");
                    else
                        WaitFor(@"Math.abs(q('.cover-draft').getBoundingClientRect().top-field(1).getBoundingClientRect().top)<6 &&
                                  q('.cover-draft').getBoundingClientRect().right<field(1).getBoundingClientRect().left");
                    if (enlarged && name.StartsWith("side-", StringComparison.Ordinal))
                        WaitFor("cleanDimension(q('.cover-enlarged[open]'))");
                    Picture(name);
                    page.Size(1024, 800);
                    WaitFor("innerWidth===1024 && hadDraft===!!q('.cover-draft')");
                }
                OpenSettings();
                if (light)
                {
                    CheckLightTheme();
                    return;
                }
                CheckSide();
                CheckBottom();
                CheckCorrections();
                CheckSpacing();
                CheckNavigation();

                void OpenSettings()
                {
                    page.Size(1024, 800);
                    WaitFor("!![...document.querySelectorAll('.nav-row .fade')].find(e=>e.textContent==='Settings')");
                    page.Click("[...document.querySelectorAll('.nav-row .fade')].find(e=>e.textContent==='Settings')");
                    WaitFor("!!document.querySelector('.record[data-cover] .cover-detail')");
                    Js(@"window.q=s=>document.querySelector(s);window.row=i=>document.querySelectorAll('.record tr[tabindex]')[i];window.field=i=>row(i).querySelector('input, .dropdown');
                         window.enter=(i,v)=>{const f=field(i);f.focus();Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(f,v);f.dispatchEvent(new Event('input',{bubbles:true}))};
                         window.key=k=>document.activeElement.dispatchEvent(new KeyboardEvent('keydown',{key:k,bubbles:true,cancelable:true}));0");
                    WaitFor("field(0).value==='75' && field(1).value==='75'");
                    WaitFor("field(0).getAttribute('aria-label')==='Side cover' && field(1).getAttribute('aria-label')==='Bottom cover'");
                }

                void CheckLightTheme()
                {
                    WaitFor("document.documentElement.dataset.theme.endsWith('.light') && innerWidth===1024");
                    Picture("light");
                    Js("enter(0,'٧٥٫٥');0");
                    WaitFor("field(0).value==='75,5' && q('.side-figure').textContent==='75,5 mm'");
                    Js("q('.cover-tools button:last-child').click()");
                    WaitFor("!!q('.cover-enlarged[open]')");
                    WaitFor("getComputedStyle(q('.cover-enlarged')).backgroundColor.startsWith('rgb(')");
                    Js("q('.cover-enlarged button').click()");
                    WaitFor("document.activeElement===field(0)");
                    Js("key('Enter')");
                    Until(() => sample.Edits.Current.Tables["Settings"].Rows.Single()["Cover"].Number == 75.5d);
                }

                void CheckSide()
                {
                    Picture("window");
                    Js(@"window.helpAt=i=>field(i).getAttribute('aria-describedby').split(' ').map(id=>document.getElementById(id).innerText).join(' ');
                         window.bothHints=()=>helpAt(0).includes('outermost reinforcement') && helpAt(0).includes('by pile type') &&
                           helpAt(1).includes('Minimum gap') && helpAt(1).includes('Leave blank to use 75 mm.');0");
                    WaitFor("bothHints()");
                    Js(@"window.coverButton=i=>row(i).querySelector('.record-blank > button');
                         window.measures=()=>[...q('.cover-detail > figure').querySelectorAll('[data-measure]')].map(el=>el.dataset.measure).join('/');
                         window.pressApply=()=>q('.cover-draft button:last-child').click();0");
                    Js(@"window.cleanDimension=scope=>{
                          const ticks=scope.querySelector('[data-ticks]'), dim=scope.querySelector('[data-measure] line');
                          if(!ticks || !dim)return false;
                          const first=ticks.getPointAtLength(0).matrixTransform(ticks.getScreenCTM());
                          const mid=ticks.getPointAtLength(ticks.getTotalLength()/4).matrixTransform(ticks.getScreenCTM());
                          const note=scope.querySelector('.side-figure'), box=note.getBBox();
                          const leader=scope.querySelector('[data-leader]'), tail=leader.getPointAtLength(leader.getTotalLength()).x;
                          return Math.abs(mid.x-first.x-4)<.12 && Math.abs(first.y-mid.y-4)<.12 &&
                            getComputedStyle(ticks).vectorEffect==='non-scaling-stroke' && parseFloat(getComputedStyle(ticks).strokeWidth)===1.6 &&
                            getComputedStyle(dim).vectorEffect==='non-scaling-stroke' && parseFloat(getComputedStyle(dim).strokeWidth)===1 &&
                            tail>=box.x+box.width && tail<box.x+box.width+5 && note.querySelector('tspan').textContent.trim()==='mm';
                        };
                        window.sideAt=mm=>{
                          const [plan,detail]=document.querySelectorAll('.cover-detail > figure .side-plots svg');
                          if(!detail || measures()!==String(mm))return false;
                          const mark=detail.querySelector('[data-measure] line');
                          const concrete=detail.querySelector('[data-face]');
                          const scale=concrete.r.baseVal.value/500;
                          const face=concrete.parentNode.transform.baseVal[0].matrix.e+concrete.r.baseVal.value;
                          if(mm*scale*detail.getScreenCTM().a>=12){
                            if(!mark || Math.abs(mark.x2.baseVal.value-face)>.001 ||
                               Math.abs(mark.x1.baseVal.value-(face-mm*scale))>.001)return false;
                          }else if(mark)return false;
                          return [plan,detail].every(view=>{
                            const all=view.querySelectorAll('[data-longitudinal]'), spiral=view.querySelector('[data-spiral]');
                            const radius=view.querySelector('[data-face]').r.baseVal.value, scale=radius/500;
                            const width=Number(spiral.getAttribute('stroke-width'));
                            const ring=view.querySelector('[data-ring]');
                            return all.length===13 && Math.abs(all[0].r.baseVal.value/scale-16)<.001 &&
                              Math.abs(Number(ring.getAttribute('stroke-width'))/scale-20)<.001 &&
                              Math.abs((radius-ring.r.baseVal.value)/scale-mm-56)<.001 &&
                              Math.abs(width/scale-12)<.001 && Math.abs((radius-spiral.r.baseVal.value-width/2)/scale-mm)<.001;
                          });
                        };0");
                    WaitFor("sideAt(75) && field(1).value==='75'");
                    WaitFor("q('[data-detail-mark]').textContent==='M' && q('.side-plots').innerText.includes('Detail M · Side cover')");
                    WaitFor("cleanDimension(q('.cover-detail > figure')) && q('.side-plots').querySelectorAll('.side-edges circle').length===4");
                    Js("window.numberSize=getComputedStyle(q('.side-figure')).fontSize;0");
                    Assert.False(Js("document.activeElement===field(0)") == "true", "The first value is already selected on open");
                    Js("q('.cover-tools button:last-child').click()");
                    WaitFor("!!q('.cover-enlarged[open]')");
                    WaitFor("cleanDimension(q('.cover-enlarged[open]')) && q('.cover-enlarged .side-key').innerText.includes('H20 ring')");
                    Picture("side-75");
                    InspectNarrow("side-75-detail", true);
                    Js("q('.cover-enlarged button').click()");
                    WaitFor("!q('.cover-enlarged[open]')");
                    WaitFor("q('.record').scrollHeight<=q('.record').clientHeight+1");
                    WaitFor("row(0).offsetHeight===68 && row(1).offsetHeight===69 && q('.record-value .input').offsetHeight===28");
                    Js("window.initialY=row(3).offsetTop;0");
                    Js("row(0).querySelector('th').click()");
                    WaitFor("document.activeElement===field(0) && field(0).selectionEnd===2");
                    Js("enter(0,'١٢٠');0");
                    WaitFor("sideAt(120) && field(1).value==='75'");
                    WaitFor("bothHints() && q('.cover-draft').getBoundingClientRect().right<field(0).getBoundingClientRect().left");
                    Picture("side-draft");
                    Js("q('.cover-tools button:last-child').click()");
                    WaitFor("!!q('.cover-enlarged[open]')");
                    Picture("side-large");
                    InspectNarrow("side-detail", true);
                    Js("q('.cover-enlarged button').click()");
                    WaitFor("!!q('.cover-draft') && document.activeElement===field(0)");
                    Js("pressApply()");
                    WaitFor("field(0).value==='120' && !q('.cover-draft') && sideAt(120)");
                    Until(() => sample.Edits.Current.Tables["Settings"].Rows.Single()["Cover"].Number == 120d);
                    Js("q('.record [aria-label=Undo]').click()");
                    WaitFor("field(0).value==='75' && sideAt(75)");
                    foreach (int gap in new[] { 1, 20, 300 })
                    {
                        Js($"enter(0,'{gap}');0");
                        WaitFor($"sideAt({gap})");
                        Picture("side-" + gap);
                        Js("key('Escape')");
                        WaitFor("sideAt(75)");
                    }
                    Js("enter(0,'٠');0");
                    WaitFor("field(0).value==='0' && sideAt(0) && !q('.side-plots [data-band]')");
                    Picture("zero");
                    Js("key('Escape')");
                    WaitFor("field(0).value==='75' && !q('.cover-draft')");
                    Js("enter(0,'٧٥٫٥');0");
                    WaitFor($"sideAt(75.5) && q('.cover-detail').innerText.includes('{Local(75.5)} mm')");
                    Picture("side-fraction");
                    Js("enter(0,'١١٢٫٢٥');0");
                    WaitFor($"sideAt(112.25) && cleanDimension(q('.cover-detail > figure')) && q('.side-figure').textContent==='{Local(112.25)} mm'");
                    WaitFor("getComputedStyle(q('.side-figure')).fontSize===numberSize");
                    Picture("side-precision");
                    Js("enter(0,'500');0");
                    WaitFor("!!q('.side-unavailable') && measures()==='' && field(0).value==='500'");
                    WaitFor("row(3).offsetTop===initialY && q('.side-unavailable').innerText.includes('500 mm')");
                    Picture("side-outside");
                    Js("key('Escape')");
                    WaitFor("sideAt(75)");
                }

                void CheckBottom()
                {
                    Js("enter(1,'٨٥٫٥');0");
                    Js(@"window.bottomAt=mm=>{
                        const view=q('.cover-detail > figure [data-toe-view]');
                        if (!view || measures()!==String(mm) || !q('.cover-detail > figure').innerText.includes('Detail M · Bottom cover')) return false;
                        const dim=q('.cover-detail > figure [data-measure] line');
                        if(!mm) return !dim && !view.querySelector('[data-band]');
                        const band=view.querySelector('[data-band]');
                        if(!dim || !band)return false;
                        const scale=view.getScreenCTM().a;
                        const bounds=band.getBoundingClientRect(),line=dim.getBoundingClientRect();
                        return Math.abs(bounds.height/scale-mm*.128)<.001 && Math.abs(bounds.top-line.top)<.01 &&
                          Math.abs(bounds.bottom-line.bottom)<.01 && line.width<.001;
                      };0");
                    WaitFor($"field(1).value==='{Local(85.5)}' && bottomAt(85.5)");
                    Js("enter(1,'0');0");
                    WaitFor("bottomAt(0)");
                    Js("key('Escape')");
                    WaitFor("field(1).value==='75' && !q('.cover-draft')");
                    Js("enter(1,'٨٥');0");
                    WaitFor("field(1).value==='85' && !!q('.cover-draft')");
                    WaitFor("row(3).offsetTop===initialY && q('.cover-draft').getBoundingClientRect().right < field(1).getBoundingClientRect().left");
                    Js("q('.cover-tools button').click()");
                    WaitFor("!q('.cover-detail > figure .cover-plots') && field(1).value==='85' && !!q('.cover-draft')");
                    WaitFor("bothHints()");
                    Picture("edit-hidden");
                    Js("q('.cover-tools button').click()");
                    WaitFor("q('.cover-detail').innerText.includes('Draft') && q('.cover-detail').innerText.includes('85 mm')");
                    Picture("edit");
                    InspectNarrow("bottom-edit", false);
                    WaitFor("q('.record').scrollHeight<=q('.record').clientHeight+1");
                    Js("field(1).setSelectionRange(1,2);q('.cover-tools button:last-child').click()");
                    WaitFor("!!q('.cover-enlarged[open]')");
                    WaitFor("getComputedStyle(q('.cover-enlarged')).backgroundColor.startsWith('rgb(')");
                    Picture("enlarged");
                    InspectNarrow("bottom-detail", true);
                    Js("q('.cover-enlarged button').click()");
                    WaitFor("document.activeElement===field(1) && field(1).value==='85' && field(1).selectionStart===1 && !!q('.cover-draft')");
                    Js("key('Escape')");
                    WaitFor("field(1).value==='75' && !q('.cover-draft')");
                    Js("enter(1,'۸۵');0");
                    WaitFor("field(1).value==='85' && !!q('.cover-draft')");
                    Js("key('Enter')");
                    WaitFor("document.activeElement===field(2) && !q('.cover-draft')");
                    WaitFor("q('.cover-detail > figure [data-gap]').dataset.gap==='76' && [...document.querySelectorAll('.cover-detail > figure [data-gap]')].every(el=>el.dataset.gap==='76')");
                    Picture("minimum");
                    Js("field(1).focus()");
                    WaitFor("q('.cover-detail').innerText.includes('85 mm')");
                    Assert.Equal(85d, sample.Edits.Current.Tables["Settings"].Rows.Single()["Bottom cover"].Number);
                    Js("row(1).querySelector('.record-blank button').click()");
                    WaitFor("!!q('.cover-draft') && row(1).innerText.includes('Will use 75 mm') && bottomAt(75)");
                    WaitFor("helpAt(1).includes('Minimum gap') && helpAt(1).includes('Will use 75 mm')");
                    Assert.Equal(85d, sample.Edits.Current.Tables["Settings"].Rows.Single()["Bottom cover"].Number);
                    Picture("clear-draft");
                    Js("key('Escape')");
                    WaitFor("field(1).value==='85' && bottomAt(85) && !q('.cover-draft')");
                    Js("coverButton(1).click()");
                    WaitFor("!!q('.cover-draft')");
                    Js("pressApply()");
                    WaitFor("field(1).value==='' && row(1).innerText.includes('Using 75 mm')");
                    Picture("blank");
                    Js("q('.record [aria-label=Undo]').click()");
                    WaitFor("field(1).value==='85'");
                    Js("q('.record [aria-label=Redo]').click()");
                    WaitFor("field(1).value==='' && row(1).innerText.includes('Using 75 mm')");
                    Js("q('.record [aria-label=Undo]').click()");
                    WaitFor("field(1).value==='85'");
                }

                void CheckCorrections()
                {
                    Js("row(0).querySelector('.record-blank button').click()");
                    WaitFor("!!q('.cover-draft') && measures()==='' && !q('.side-plots [data-band]') && q('.cover-detail').innerText.includes('By pile type')");
                    Js("q('.cover-draft button').click()");
                    WaitFor("field(0).value==='75' && !q('.cover-draft')");
                    Js("enter(0,'');0");
                    WaitFor("!!q('.cover-draft') && measures()==='' && field(1).value==='85'");
                    Js("pressApply()");
                    WaitFor("field(0).value==='' && row(0).innerText.includes('Each pile type') && field(1).value==='85'");
                    WaitFor("helpAt(0).includes('outermost reinforcement') && helpAt(0).includes('Each pile type')");
                    Picture("by-type");
                    Js("enter(0,'7O');0");
                    WaitFor("!!q('.cover-draft')");
                    Js("pressApply()");
                    WaitFor("q('.record-note')?.innerText.includes('Restore blank') && q('.record-note').innerText.includes('Side cover')");
                    Js("q('.record-note button').click()");
                    WaitFor("field(0).value==='' && !q('.record-note')");
                    Js("q('.record [aria-label=Undo]').click()");
                    WaitFor("field(0).value==='75'");
                    Js("enter(0,'99');0");
                    WaitFor("!!q('.cover-draft')");
                    Js("q('.cover-draft button').click()");
                    WaitFor("field(0).value==='75' && !q('.cover-draft')");
                    Js("enter(0,'7O');0");
                    WaitFor("!!q('.cover-draft')");
                    Js("q('.cover-draft button:last-child').click()");
                    WaitFor("!!q('.record-note') && field(0).value==='7O'");
                    WaitFor("q('.record-note').innerText.includes('Side cover')");
                    WaitFor("bothHints() && helpAt(0).includes('Restore 75 mm')");
                    WaitFor("sideAt(75) && q('.cover-detail').innerText.includes('Last accepted')");
                    Picture("refused");
                    Js("enter(0,'60');0");
                    WaitFor("field(0).value==='60' && !!q('.cover-draft')");
                    Js("q('.cover-draft button').click()");
                    WaitFor("field(0).value==='75' && !q('.record-note') && !q('.cover-draft')");
                    Js("enter(0,'7O');0");
                    WaitFor("!!q('.cover-draft')");
                    Js("pressApply()");
                    WaitFor("!!q('.record-note') && field(0).value==='7O'");
                    Js("field(0).focus();key('Escape')");
                    WaitFor("field(0).value==='75'");
                }

                void CheckSpacing()
                {
                    Js("field(3).focus()");
                    WaitFor("q('.cover-detail').innerText.includes('Each bar alone')");
                    WaitFor("[...document.querySelectorAll('.cover-detail > figure .cover-plots svg')].filter(el=>el.querySelectorAll('circle').length===4).length===2");
                    Picture("lap");
                    WaitFor("field(3).matches('[data-kind=plain][role=combobox]') && q('.record-value .input').dataset.kind==='quiet'");
                    Js("key('ArrowDown')");
                    WaitFor("field(3).ariaExpanded==='true' && q('.record .list [aria-selected=true]').innerText.includes('Pair as one bar')");
                    Js("key('End')");
                    WaitFor("q('.record .list [data-current]').innerText.includes('Each bar alone')");
                    Js("key('Escape')");
                    WaitFor("field(3).ariaExpanded==='false' && field(3).innerText.includes('Pair as one bar') && document.activeElement===field(3)");
                    Js("field(3).click()");
                    WaitFor("!!q('[role=option]')");
                    Picture("dropdown");
                    WaitFor("q('.record .list:popover-open').getBoundingClientRect().bottom<=innerHeight && q('.record .list:popover-open').getBoundingClientRect().right<=innerWidth");
                    Js("[...document.querySelectorAll('[role=option]')].find(x=>x.innerText.includes('Each bar alone')).click()");
                    WaitFor("q('.cover-detail [data-highlight]').innerText.includes('Each bar alone')");
                    Picture("each");
                    Js("field(3).focus();key('Enter');key('Home');key('Enter')");
                    WaitFor("field(3).innerText.includes('Use default') && q('.cover-detail [data-highlight]').innerText.includes('Pair as one bar')");
                    Js("field(3).focus();key('F4');key('End');key('Enter')");
                    WaitFor("field(3).innerText.includes('Each bar alone')");
                    Js("enter(2,'130');0");
                    WaitFor("!!q('.cover-draft')");
                    Js("key('Enter')");
                    WaitFor("!q('.cover-draft') && field(2).value==='130'");
                    Js("enter(2,'');0");
                    WaitFor("!!q('.cover-draft')");
                    Js("key('Tab')");
                    WaitFor("field(2).value==='' && !q('.cover-draft') && !!q('.record-note button')");
                    WaitFor("q('.record-note button').innerText.includes('130 mm') && row(2).innerText.includes('Kept 130 mm')");
                    Js("field(2).focus()");
                    Picture("spacing");
                    Js("q('.record-note button').click()");
                    WaitFor("field(2).value==='130' && !q('.record-note')");
                    Js("q('.record [aria-label=Undo]').click()");
                    WaitFor("field(2).value==='100'");
                    Js("q('.cover-tools button').click()");
                    WaitFor("!q('.cover-detail > figure .cover-plots') && q('.cover-tools').innerText.includes('Show diagram')");
                    Picture("hidden");
                    Js("q('.cover-tools button').click()");
                    WaitFor("!!q('.cover-detail > figure .cover-plots')");
                }

                void CheckNavigation()
                {
                    Js("window.topicByName=n=>[...document.querySelectorAll('.topics button')].find(el=>el.innerText.includes(n)).click(); topicByName('Laps & bundles')");
                    WaitFor("!q('.record[data-cover]') && q('.record h2').innerText==='Laps & bundles'");
                    Js("topicByName('Cover & spacing')");
                    WaitFor("!!q('.cover-detail') && field(1).value==='85'");
                    Js(@"window.searchFor=v=>{const input=q('.sidebar .record-find input');input.focus();
                        Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(input,v);
                        input.dispatchEvent(new Event('input',{bubbles:true}))};searchFor('Side cover');0");
                    WaitFor("!q('.cover-detail') && row(0).querySelector('th').innerText.includes('Side cover')");
                    Js("key('Enter')");
                    WaitFor("!!q('.cover-detail') && field(0).value==='75' && document.activeElement===field(0)");
                    Js(@"const search=q('.sidebar .record-find input');search.focus();
                        Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(search,'Bottom cover');
                        search.dispatchEvent(new Event('input',{bubbles:true}));0");
                    WaitFor("!q('.cover-detail') && q('.record h2').innerText==='Search results' && q('.record tbody').innerText.includes('Bottom cover')");
                    WaitFor("row(0).querySelector('th').innerText.includes('Bottom cover')");
                    Js("key('Enter')");
                    WaitFor("!!q('.cover-detail') && field(1).value==='85' && document.activeElement===field(1)");
                    var browser = window.Controls.OfType<Microsoft.Web.WebView2.WinForms.WebView2>().Single();
                    browser.ZoomFactor = 1.25;
                    WaitFor("innerWidth<900 && q('.record').scrollWidth<=q('.record').clientWidth+1");
                    Picture("zoom");
                    browser.ZoomFactor = 1;
                    WaitFor("innerWidth>=1000");
                    page.Size(640, 460);
                    WaitFor("innerWidth<=660");
                    Js("field(0).focus()");
                    Picture("small");
                    WaitFor("q('.record').scrollWidth<=q('.record').clientWidth+1");
                    Js("field(3).focus();field(3).scrollIntoView({block:'end'});field(3).click()");
                    WaitFor("field(3).ariaExpanded==='true' && q('.record .list:popover-open').getBoundingClientRect().top>=0");
                    WaitFor("row(3).getBoundingClientRect().bottom<=q('.record').getBoundingClientRect().bottom+1");
                    Picture("small-dropdown");
                    Js("key('Escape')");
                    WaitFor("field(3).ariaExpanded==='false'");
                    Js("q('.record header button[aria-pressed]').click()");
                    WaitFor("!q('.cover-detail') && q('.record header').innerText.includes('Show all')");
                }
            }
        }
    }
}
