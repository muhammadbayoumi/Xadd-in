using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.validation;
using mbi.samples;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public class TwoProductsTests
    {
        private sealed class Clock : IValidationScheduler, IDisposable
        {
            // Only an explicit Check runs. Edits leave the next debounced check pending.
            public IDisposable After(TimeSpan delay, Action action) => this;
            public Task<T> Background<T>(Func<Task<T>> work) => work();
            public void Dispose() { }
        }

        [Fact]
        public void Each_project_keeps_its_own_tables_checks_and_drawing()
        {
            using var first = DuctX.Sample(new Clock());
            using var west = PumpX.Sample(new Clock());
            using var third = DuctX.Sample(new Clock());
            var ducts = new DuctX();
            var pumps = new PumpX();
            using var one = ducts.CreatePages(first, first.Open);
            using var two = pumps.CreatePages(west, west.Open);
            using var three = ducts.CreatePages(third, third.Open);
            var sent = new List<string>();
            var later = new Queue<Action>();
            var steps = new List<string>();
            var font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
            const int aboveDrawing = 45 + 45 + 44;
            using var talk = new WindowTalk(sent.Add, later.Enqueue, first, 1100, 500 + aboveDrawing, WindowSettings.Install.WithSidePaneAtStart(true),
                KeptParts.Install, change => { }, settings => "theme", change => { }, "DuctX", "1.2.3", NumberFormatInfo.InvariantInfo, font);
            // LucideIcons belongs to the Windows host. Use its two marks here on both runtimes.
            var layers = new[] { "path m16.02 12 5.48 3.13a1 1 0 0 1 0 1.74L13 21.74a2 2 0 0 1-2 0l-8.5-4.87a1 1 0 0 1 0-1.74L7.98 12", "path M13 13.74a2 2 0 0 1-2 0L2.5 8.87a1 1 0 0 1 0-1.74L11 2.26a2 2 0 0 1 2 0l8.5 4.87a1 1 0 0 1 0 1.74Z" };
            var gauge = new[] { "path m12 14 4-4", "path M3.34 19a10 10 0 1 1 17.32 0" };
            talk.Add(new FrameProject(first, one, layers));
            talk.Add(new FrameProject(west, two, gauge));
            talk.Add(new FrameProject(third, three, layers));

            void Say(string fields) => talk.Receive(PageMessage.Read("{\"v\":1," + fields + "}"));
            void Open(SampleProject project, string page) =>
                Say($"\"t\":\"open\",\"project\":\"{project.Key}\",\"page\":\"{page}\",\"tab\":\"\"");
            // A table's page includes the length of the project key.
            string Stable(string message)
            {
                var projects = new[] { first, west, third };
                for (int i = 0; i < projects.Length; i++)
                {
                    string key = projects[i].Key, name = "project-" + (i + 1);
                    message = message.Replace(WindowFrame.PlaceOf(key, ""), WindowFrame.PlaceOf(name, "")).Replace(key, name);
                }
                return message;
            }
            string[] Step(string name, string kinds)
            {
                while (later.Count > 0) later.Dequeue()();
                var all = sent.Where(m => m != "theme").Select(Stable).ToArray();
                sent.Clear();
                Assert.Equal(kinds, string.Join(" ", all.Select(m => m.Split('"')[3])));
                steps.Add("  " + name + ": [" + string.Join(",\n    ", all) + "]");
                return all;
            }

            Say("\"t\":\"ready\",\"protocol\":1");
            var initial = Step("ducts", "widths frame table table pane drawing marked");
            Assert.Contains("project-3", initial[1]);
            Assert.Equal("layers-2", ducts.Glyph);
            Assert.Equal("gauge", pumps.Glyph);
            Open(west, "pumps");
            var station = Step("pumps", "frame table pane drawing marked");
            Assert.Contains("\"tab\":\"layout\"", station[0]);
            foreach (int i in new[] { 1, 2, 3 }) Assert.Contains("row:sizes/P-" + i, station[3]);
            west.Check();
            var check = Step("checked", "rows")[0];
            Assert.Contains("\"row\":2,\"at\":1", check);
            Assert.Contains("\"mark\":\"error\"", check);
            Assert.Contains("Error: Pump P-2 has no flow.", check);

            Say($"\"t\":\"typed\",\"page\":\"{WindowFrame.PlaceOf(west.Key, "pumps")}\",\"table\":\"sizes\",\"row\":1,\"column\":\"Flow\",\"edit\":1,\"text\":\"20\",\"back\":false");
            Step("typed", "answer drawing");
            Assert.Equal(20, west.Edits.Current.Tables["sizes"].Rows.Single(r => r.Key == "P-1")["Flow"].Number);
            var size = first.Edits.Current.Tables["sizes"].Rows.Single(r => r.Key == "A");
            Assert.Equal(600, size["Width"].Number);
            Assert.Equal(300, size["Height"].Number);
            Open(west, "sheet");
            var sheet = Step("sheet", "frame words pane drawing");
            Assert.Equal(WebMessages.WordsText(""), sheet[1]);
            Assert.Contains("\"room\":\"page\"", sheet[2]);
            Assert.Contains("\"id\":\"plan\"", sheet[2]);
            Assert.Contains("\"id\":\"section\"", sheet[2]);
            Assert.Contains("\"height\":0", sheet[3]);
            Say($"\"t\":\"choose\",\"project\":\"{west.Key}\",\"tab\":\"\",\"page\":\"sheet\",\"what\":\"view\",\"value\":\"section\"");
            Step("section", "pane drawing");
            Open(west, "list");
            var back = Step("list", "frame pane table");
            Assert.Contains("\"view\":\"\"", back[1]);
            string list = back[2];
            Assert.DoesNotContain("\"caption\"", list);
            Assert.Contains("P-1", list);
            Assert.Contains("P-3", list);
            Assert.DoesNotContain("P-2", list);
            Open(first, "fittings");
            Assert.Contains("\"chosen\":\"D-01\"", Step("fittings", "frame table pane drawing marked")[0]);
            Open(third, "ducts");
            var other = Step("other", "frame table table drawing marked marked");
            foreach (int i in new[] { 1, 2 }) Assert.Contains("9:project-3ducts", other[i]);

            Assert.Contains("\"id\":\"add-fitting\",\"press\":14", other[0]);
            Say("\"t\":\"press\",\"button\":14,\"confirmed\":false");
            var added = Step("addFitting", "frame table go");
            Assert.Contains("\"page\":\"fittings\"", added[0]);
            Assert.Contains("\"page\":\"9:project-3fittings\",\"table\":\"fittings\",\"row\":0,\"column\":\"Kind\",\"stay\":false", added.Last());

            string file = Path.Combine(AppContext.BaseDirectory, "../../../../Web.Tests/js/products.data.js");
            string sample = "export const steps = {\n" + string.Join(",\n", steps) + "\n};\n";
            Assert.True(File.Exists(file) && File.ReadAllText(file).Replace("\r\n", "\n") == sample, sample);
        }
    }
}
