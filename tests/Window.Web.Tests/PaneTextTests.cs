using System;
using System.IO;
using System.Threading.Tasks;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.samples;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public sealed class PaneTextTests : IValidationScheduler
    {
        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public Task<T> Background<T>(Func<Task<T>> work) => work();

        [Fact]
        public void The_sample_is_shared_with_the_page()
        {
            using var project = DuctX.Sample(this);
            using var pages = new DuctX().CreatePages(project, project.Open);
            string message = PaneText.Write("drawing", (DrawingBody)pages.Body("drawing"));
            string path = Path.Combine(AppContext.BaseDirectory, "../../../../Web.Tests/js/pane.data.js");
            string sample = "export const pane = " + message + ";\n";
            Assert.True(File.Exists(path) && File.ReadAllText(path).Replace("\r\n", "\n") == sample, sample);
        }

        [Fact]
        public void The_choice_notes_and_reason_have_their_fields_in_order()
        {
            var choice = new RowChoice("Type", new[] { new ChoiceRowItem("A"), new ChoiceRowItem("B", "Missing") },
                "A", _ => { }, new[] { new ChoiceRowRun("Count ", "2", FallbackKind.Derived, "Calculated") });
            var body = new DrawingBody(new[] { DrawingView.None("v", "View", "No rows") }, "v", choice: choice,
                notes: new[] { new BodyNote("One"), new BodyNote("Two", () => null) });
            Assert.Equal("""{"t":"pane","v":1,"room":"side","tab":"drawing","choice":{"label":"Type","chosen":"A","items":[{"text":"A","error":null},{"text":"B","error":"Missing"}],"line":[{"words":"Count ","value":"2","kind":"derived","says":"Calculated"}]},"views":[],"view":"v","notes":[{"text":"One","go":false},{"text":"Two","go":true}],"none":"No rows"}""",
                PaneText.Write("drawing", body));
        }
    }
}
