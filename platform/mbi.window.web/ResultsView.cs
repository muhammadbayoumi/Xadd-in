using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.window.pages;

namespace mbi.window.web
{
    /// <summary>Calculated tables have no editing session. The window sends each whole when it changes.</summary>
    internal sealed class ResultsView : IDisposable
    {
        private readonly WindowFrame frame;
        private readonly Action<string> send;
        private readonly NumberFormatInfo separators;
        private readonly Dictionary<string, string> last = new Dictionary<string, string>();
        private string page, previous;
        private string[] left = Array.Empty<string>();

        internal ResultsView(WindowFrame frame, Action<string> send, NumberFormatInfo separators)
        {
            this.frame = frame;
            this.send = send;
            this.separators = separators;
            frame.Settled += Settled;
            frame.BodyShown += Shown;
        }

        internal void Ready()
        {
            last.Clear();
            left = Array.Empty<string>();
        }

        private void Settled()
        {
            string next = frame.ProjectKey == null || frame.PageId == null ? null : WindowFrame.PlaceOf(frame.ProjectKey, frame.PageId);
            bool results = frame.PageBody is ResultsBody;
            bool clear = last.Count > 0 && !results && TablesView.PartsOf(frame.PageBody) == null;
            if (page != next || (!results && last.Count > 0))
            {
                // A selection made just before the turn, or before this page got another body, can still be on its way.
                previous = page;
                left = last.Keys.ToArray();
                page = next;
                last.Clear();
            }
            if (clear) send(WebMessages.WordsText(string.Empty));
        }

        internal FrameAnswer Receive(PageMessage message)
        {
            if (message.Name != WebMessages.Select) return FrameAnswer.NotMine;
            string at = message.Text("page"), table = message.Text("table");
            return (at == page && last.ContainsKey(table)) || (at == previous && left.Contains(table))
                ? FrameAnswer.Done : FrameAnswer.NotMine;
        }

        private void Shown(FrameProject project, string id, PageData data)
        {
            if (!(data is ResultsBody body) || page != WindowFrame.PlaceOf(project.Project.Key, id)) return;
            string[] names = body.Blocks.Where(b => b.Table != null).Select(b => b.Table.Name).ToArray();
            foreach (string gone in last.Keys.Except(names).ToArray()) last.Remove(gone);
            var above = new List<JsonText>();
            foreach (ResultBlock block in body.Blocks)
            {
                ResultTable table = block.Table;
                if (table == null)
                {
                    above.Add(new JsonText().Add("title", block.Title).Add("lines", block.Lines));
                    continue;
                }
                var head = new JsonText().Add("caption", block.Title);
                if (block.Lines.Count > 0) head.Add("lines", block.Lines);
                if (above.Count > 0) head.Add("above", above);
                above.Clear();
                var columns = table.Columns;
                int keys = columns.Take(2).TakeWhile(c => c.Kind == ResultColumnKind.Text).Count();
                head.Add("readOnly", "This table is calculated, so nothing can be typed in it.").Add("deletes", false)
                    .Add("keys", Enumerable.Range(0, keys)).Add("copied", columns.Select(c => c.Header))
                    .Add("columns", columns.Select(c => new JsonText().Add("name", c.Header).Add("title", c.Header)
                        .Add("side", c.Kind == ResultColumnKind.Number ? "right" : "left").Add("kind", "typed")));
                // The button's words are the window's. The page copies the table as Ctrl+A and Ctrl+C do, without its headers.
                if (string.Equals(body.Copy, table.Name, StringComparison.OrdinalIgnoreCase))
                    head.Add("copy", new JsonText().Add("label", "Copy").Add("name", "Copy " + block.Title).Add("done", "Copied")
                        .Add("refused", "The table was not copied. Select it, then press Ctrl+C."));
                string text = WebMessages.Message(WebMessages.Table).Add("page", page).Add("tables", names)
                    .Add("id", table.Name).Add("last", 0).Add("lowest", 0).Add("head", head).Add("rows", Rows(table)).ToString();
                if (last.TryGetValue(table.Name, out string before) && before == text) continue;
                last[table.Name] = text;
                send(text);
            }
        }

        private IEnumerable<JsonText> Rows(ResultTable table)
        {
            var columns = table.Columns.Select(c => c.Kind == ResultColumnKind.Number
                ? new ColumnSpec(c.Header, ColumnType.Number, required: false, numberFormat: c.NumberFormat)
                : new ColumnSpec(c.Header, ColumnType.Text, required: false)).ToArray();
            var schema = new TableSchema(table.Name, table.Name, Array.Empty<string>(), columns, new TableSheetLayout("Results"));
            var cells = new TableCells(schema, separators);
            int id = 0;
            JsonText Row(IReadOnlyList<CellValue> values)
            {
                var texts = new string[columns.Length];
                var more = new List<JsonText>();
                for (int i = 0; i < columns.Length; i++)
                {
                    string header = columns[i].Header;
                    texts[i] = cells.Shown(header, values[i]);
                    string open = cells.OpeningText(header, values[i]);
                    if (open != texts[i]) more.Add(new JsonText().Add("at", i).Add("open", open));
                }
                var row = new JsonText().Add("id", ++id).Add("texts", texts);
                return more.Count == 0 ? row : row.Add("more", more);
            }
            foreach (var values in table.Rows) yield return Row(values);
            if (table.TotalRow != null) yield return Row(table.TotalRow).Add("total", true);
        }

        /// <summary>Stops listening to the window.</summary>
        public void Dispose()
        {
            frame.Settled -= Settled;
            frame.BodyShown -= Shown;
        }
    }
}
