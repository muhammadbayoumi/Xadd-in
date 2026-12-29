using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.pages;

namespace mbi.window.web
{
    /// <summary>The topics beside the one row of a record.</summary>
    internal sealed class RecordMessages
    {
        private readonly string page, project, pageId;
        private readonly RecordBody body;
        private readonly TableSession session;
        private readonly RecordCells cells;
        private readonly TableCells input;

        internal RecordMessages(string page, string project, string pageId, RecordBody body, TableSession session,
            EditService edits, NumberFormatInfo separators)
        {
            this.page = page;
            this.project = project;
            this.pageId = pageId;
            this.body = body;
            this.session = session;
            Edits = edits;
            cells = new RecordCells(body.Table, separators);
            input = new TableCells(body.Table, separators);
        }

        internal EditService Edits { get; }

        internal string TableId => body.Table.Schema.TableId;

        internal string Figure(string setting, TrueTypeFont font, Action<string, Exception> error)
        {
            RecordFigure figure = null;
            string svg = null;
            try
            {
                if (body.Figure != null && body.Topics.Any(t => t.Settings.Any(s => s.Id == setting)))
                    figure = body.Figure(setting, Values(session.Rows.FirstOrDefault(), out _));
                if (figure != null)
                {
                    const double scale = PaperTransform.MillimetresPerInch / 96;
                    var room = new Bounds(0, 0, figure.Width * scale, figure.Height * scale);
                    var paper = new PaperTransform(room, scale, 1, new Point2(figure.Width / 2, figure.Height / 2));
                    svg = SceneSvg.Write(figure.Scene, paper, font);
                }
            }
            catch (Exception problem)
            {
                error?.Invoke("Could not draw the selected setting.", problem);
                figure = null;
            }

            var json = WebMessages.Message(WebMessages.Figure).Add("page", page).Add("id", TableId).Add("setting", setting);
            if (svg == null) json.AddNull("svg");
            else json.Add("svg", svg);
            return json.Add("caption", figure?.Caption ?? string.Empty).Add("toScale", figure?.ToScale ?? false).ToString();
        }

        internal bool Switch(PageMessage message)
        {
            string topic = message.Text("topic"), line = message.Text("line");
            int option = message.Number("option");
            var choices = body.Topics.FirstOrDefault(t => t.Id == topic)?.Choices;
            var item = choices?.Items.FirstOrDefault(i => i.Id == line);
            if (item == null || option < 0 || option >= item.Options.Count) return false;

            int row = session.Rows.FirstOrDefault();
            var value = Values(row, out _);
            string text = choices.With(value(choices.Header), line, option);
            session.Type(message.Number("edit"), row, choices.Header, text);
            return true;
        }

        private Func<string, CellValue> Values(int row, out Dictionary<string, ShownCell> cellsByHeader)
        {
            string id = TableId;
            var shown = session.CellsOf(row).ToDictionary(c => c.Header, StringComparer.OrdinalIgnoreCase);
            cellsByHeader = shown;
            int sheet = session.SheetRowOf(row);
            var saved = Edits.Current.Tables.TryGetValue(id, out TableSnapshot table)
                ? table.Rows.FirstOrDefault(r => r.SheetRow == sheet) : null;

            CellValue Value(string header)
            {
                if (!shown.TryGetValue(header, out ShownCell cell)) return CellValue.Empty;
                // Keep the exact stored value when it matches. Opening text keeps a fallback blank
                // and uses the user's separators even while a write waits.
                var held = input.WorkedOut(header) ? CellValue.Empty : saved?[header] ?? CellValue.Empty;
                // A refused text never reached the project, which goes on with its own value.
                if (cell.State == CellState.Refused) return held;
                if (cell.State == CellState.Written && input.OpeningText(header, held) == cell.Opens) return held;
                return input.Typed(cell.Opens, header, held);
            }

            return Value;
        }

        internal string Whole(string opening)
        {
            string id = TableId;
            var value = Values(session.Rows.FirstOrDefault(), out var shown);

            JsonText Topic(RecordTopic topic)
            {
                var json = new JsonText().Add("id", topic.Id).Add("group", topic.Group).Add("title", topic.Title)
                    .Add("icon", topic.Icon.Select(FrameProject.Shape)).Add("own", cells.Own(topic, value));
                var choices = topic.Choices;
                var headers = choices == null
                    ? topic.Settings.SelectMany(s => new[] { s.Row.Header, s.Row.UnitHeader })
                    : new[] { choices.Header };
                var marks = headers.Where(h => h != null && shown.ContainsKey(h)).Select(h => shown[h].Mark).Where(m => m != null);
                if (marks.Any()) json.Add("fault", marks.Any(m => m.Severity == Severity.Error) ? "error" : "warning");
                if (choices == null) return json.Add("rows", cells.Lines(topic, value).Select(Row));

                var words = choices.Words;
                return json.Add("choices", new JsonText().Add("name", words.Name).Add("value", words.Value)
                    .Add("usual", words.Usual).Add("one", words.One).Add("all", words.All).Add("note", words.Note)
                    .Add("line", choices.Line(value(choices.Header))).Add("items", cells.Choices(topic, value).Select(Item)));
            }

            return WebMessages.Message(WebMessages.Record).Add("page", page).Add("id", id)
                .Add("of", new JsonText().Add("project", project).Add("page", pageId)).Add("opening", opening)
                .Add("undo", Edits.CanUndo).Add("redo", Edits.CanRedo).Add("topics", body.Topics.Select(Topic)).ToString();
        }

        private static JsonText Row(RecordLine line)
        {
            var json = new JsonText().Add("id", line.Id).Add("name", line.Name);
            if (line.Header != null) json.Add("column", line.Header);
            if (line.Unit != null) json.Add("unit", line.Unit);
            if (line.UnitHeader != null) json.Add("unitColumn", line.UnitHeader);
            json.Add("control", line.Control.ToString().ToLowerInvariant());
            if (line.IsPlain) json.Add("value", line.Value);
            return json.Add("blank", line.Blank).Add("own", line.IsOwn);
        }

        private static JsonText Item(RecordChoiceLine line)
        {
            var item = line.Choice;
            var json = new JsonText().Add("id", item.Id).Add("group", item.Group).Add("title", item.Title).Add("words", item.Words);
            if (item.Note != null) json.Add("note", item.Note);
            json.Add("options", item.Options).Add("chosen", line.Chosen).Add("usual", item.Usual);
            if (item.AlwaysText != null) json.Add("always", item.AlwaysText);
            return json;
        }
    }
}
