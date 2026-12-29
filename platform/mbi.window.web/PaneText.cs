using System.Linq;
using mbi.platform.window;
using mbi.window.pages;

namespace mbi.window.web
{
    internal static class PaneText
    {
        internal static string Write(string tab, DrawingBody body)
        {
            var pane = WebMessages.Message(WebMessages.Pane).Add("room", tab == "" ? "page" : "side").Add("tab", tab).Object("choice", Choice(body?.Choice));
            if (body == null)
                return pane.Add("views", new JsonText[0]).Add("view", "").Add("notes", new JsonText[0]).AddNull("none").ToString();
            pane.Add("views", body.Views.Where(v => body.Views.Count > 1)
                .Select(v => new JsonText().Add("id", v.Id).Add("title", v.Title)))
                .Add("view", body.Shown.Id)
                .Add("notes", body.Notes.Select(n => new JsonText().Add("text", n.Text).Add("go", n.GoTo != null)));
            if (body.FirstGroup != null) pane.Add("firstGroup", body.FirstGroup);
            return Optional(pane, "none", body.Shown.WhyNone).ToString();
        }

        /// <summary>A row of choices, over the pane or over the page's tables; null for none.</summary>
        internal static JsonText Choice(RowChoice choice) => choice == null ? null : new JsonText().Add("label", choice.Label).Add("chosen", choice.Chosen)
            .Add("items", choice.Items.Select(i => Optional(new JsonText().Add("text", i.Text), "error", i.Error)))
            .Add("line", choice.Line.Select(Run));

        private static JsonText Run(ChoiceRowRun run)
        {
            string kind = run.Kind == null ? "typed" : run.Kind == FallbackKind.Derived ? "derived" : "inherited";
            return Optional(new JsonText().Add("words", run.Words).Add("value", run.Value).Add("kind", kind), "says", run.Description);
        }

        private static JsonText Optional(JsonText item, string key, string value)
            => value == null ? item.AddNull(key) : item.Add(key, value);
    }
}
