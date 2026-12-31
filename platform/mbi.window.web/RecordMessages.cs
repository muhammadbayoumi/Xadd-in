using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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

        internal string ChangedLine(int row, string header, CellValue? previous)
        {
            if (!previous.HasValue) return null;
            var choices = body.Topics.FirstOrDefault(t => t.Choices?.Header == header)?.Choices;
            if (choices == null) return null;
            var now = Values(row, out _)(header);
            return choices.Items.FirstOrDefault(item => choices.Chosen(previous.Value, item.Id) != choices.Chosen(now, item.Id))?.Id;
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
                // A refused text never reached the project, which goes on with the value under it: its own, or one that waits.
                string text = cell.Held ?? cell.Opens;
                if (cell.State != CellState.Waiting && input.OpeningText(header, held) == text) return held;
                return input.Typed(text, header, held);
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
                if (topic.Cover != null) json.Add("cover", Cover(topic.Cover));
                if (topic.Laps?.DefaultsOf(value, input.Numbers) is RecordLapDefaults defaults)
                    json.Add("laps", Laps(topic.Laps, defaults));
                if (topic.Head != null) json.Add("head", Head(topic.Head));
                if (choices == null) return json.Add("rows", cells.Lines(topic, value).Select(Row));

                var words = choices.Words;
                return json.Add("choices", new JsonText().Add("column", choices.Header).Add("name", words.Name).Add("value", words.Value)
                    .Add("usual", words.Usual).Add("one", words.One).Add("all", words.All).Add("note", words.Note)
                    .Add("line", choices.Line(value(choices.Header))).Add("items", cells.Choices(topic, value).Select(Item)));
            }

            var record = WebMessages.Message(WebMessages.Record).Add("page", page).Add("id", id)
                .Add("of", new JsonText().Add("project", project).Add("page", pageId)).Add("opening", opening)
                .Add("undo", Edits.CanUndo).Add("redo", Edits.CanRedo).Add("topics", body.Topics.Select(Topic));
            if (body.FaultsTab != null) record.Add("faultsTab", body.FaultsTab);
            return record.ToString();
        }

        private JsonText Head(RecordHead head) => new JsonText()
            .Add("headings", head.Headings).Add("hints", head.Hints).Add("captions", head.Captions).Add("labels", head.Labels)
            .Add("decimal", input.Numbers.NumberDecimalSeparator).Add("units", head.Units).Add("setback", head.Setback)
            .Add("cutOff", head.CutOff).Add("soffit", head.Soffit).Add("ends", head.Ends)
            .Add("automatic", head.Automatic).Add("scope", head.Scope).Add("unitNames", head.UnitNames)
            .Add("exampleDiameter", head.ExampleDiameter).Add("example", head.Example).Add("flush", head.Flush);

        private JsonText Laps(RecordLaps laps, RecordLapDefaults defaults)
        {
            JsonText Range((int Small, int? Large) length)
            {
                var json = new JsonText().Add("small", length.Small);
                if (length.Large.HasValue) json.Add("large", length.Large.Value);
                return json;
            }

            return new JsonText().Add("headings", laps.Headings).Add("hints", laps.Hints).Add("scope", laps.Scope)
                .Add("decimal", input.Numbers.NumberDecimalSeparator).Add("threshold", laps.Threshold)
                .Add("materials", defaults.Materials).Add("defaults", defaults.Lengths.Select(Range))
                .Add("stagger", laps.Stagger).Add("labels", laps.Labels).Add("captions", laps.Captions)
                .Add("lap", laps.Lap).Add("offset", laps.Offset)
                .Add("below", laps.Below).Add("from", laps.From);
        }

        private JsonText Cover(RecordCover cover)
        {
            JsonText Stroke(RecordCoverPath path)
            {
                var json = new JsonText().Add("d", path.Data).Add("width", path.Width);
                if (path.Dash != null) json.Add("dash", path.Dash);
                return json;
            }

            var side = cover.Side;
            var bottom = cover.Bottom;
            return new JsonText()
                .Add("headings", cover.Headings).Add("definitions", cover.Definitions).Add("hints", cover.Hints)
                .Add("individual", cover.Individual).Add("scope", cover.Scope).Add("bottomDefault", cover.BottomDefault)
                .Add("bottom", new JsonText().Add("title", bottom.Title).Add("end", bottom.End)
                    .Add("face", bottom.Face).Add("outside", bottom.Outside))
                .Add("side", new JsonText().Add("decimal", input.Numbers.NumberDecimalSeparator)
                    .Add("diameter", side.Diameter).Add("count", side.Count).Add("longitudinal", side.Longitudinal)
                    .Add("spiral", side.Spiral).Add("ring", side.Ring).Add("ringInset", side.RingInset)
                    .Add("mark", side.Mark).Add("title", side.Title).Add("face", side.Face).Add("outer", side.Outer)
                    .Add("steel", side.Steel).Add("variable", side.Variable).Add("contact", side.Contact)
                    .Add("outside", side.Outside))
                .Add("captions", cover.Captions).Add("labels", cover.Labels).Add("toe", cover.Toe.Select(Stroke));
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
