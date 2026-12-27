using System;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public sealed partial class PaneViewTests
    {
        private FrameAnswer SelectCell(TablesView tables, int row, string column = "Length")
        {
            var message = PageMessage.Read(new JsonText().Add("t", "select").Add("v", 1)
                .Add("page", WindowFrame.PlaceOf(project.Key, "ducts")).Add("table", "ducts")
                .Add("row", row).Add("column", column).ToString());
            var answer = pane.Receive(message);
            if (answer == FrameAnswer.NotMine) answer = tables.Receive(message);
            Flush();
            return answer;
        }

        [Fact]
        public void Selection_uses_the_live_row_and_clears_for_a_lost_or_empty_cell()
        {
            using var tables = new TablesView(frame, sent.Add, later.Enqueue, NumberFormatInfo.InvariantInfo);
            frame.Add(new FrameProject(project, ducts, Array.Empty<string>()));
            Flush();
            var channel = Content.Page("ducts").Selection;
            var row = project.Edits.Current.Tables["ducts"].Rows.First();
            Assert.Equal(FrameAnswer.Done, SelectCell(tables, 1));
            Assert.Equal(new PageSelection("ducts", "D-01", row.SheetRow, "Length"), channel.Current);
            Assert.Equal(SelectionSource.Page, channel.Source);
            SelectCell(tables, 0);
            Assert.Null(channel.Current);
            SelectCell(tables, 1);
            SelectCell(tables, 1, "");
            Assert.Null(channel.Current);
            SelectCell(tables, 2);
            project.Edits.Submit(new EditBatch("Delete").DeleteRow("ducts", new RowRef(row.Key, row.SheetRow)));
            SelectCell(tables, 1);
            Assert.Null(channel.Current);
            SelectCell(tables, 2);
            Assert.Equal("D-02", channel.Current.Key);
        }

        [Fact]
        public void Selection_reaches_the_replacement_channel()
        {
            using var tables = new TablesView(frame, sent.Add, later.Enqueue, NumberFormatInfo.InvariantInfo);
            drawing = (DrawingBody)ducts.Body("drawing");
            frame.Add(new FrameProject(project, this, Array.Empty<string>()));
            Flush();
            SelectCell(tables, 2);
            using var fresh = new mbi.samples.DuctX().CreatePages(project, project.Open);
            replacement = fresh.Content;
            ContentChanged();
            Flush();
            Assert.Equal("D-02", Content.Page("ducts").Selection.Current?.Key);
        }

        [Fact]
        public void Selection_changes_only_the_mark_and_a_pick_keeps_the_column()
        {
            using var tables = new TablesView(frame, sent.Add, later.Enqueue, NumberFormatInfo.InvariantInfo);
            frame.Add(new FrameProject(project, ducts, Array.Empty<string>()));
            frame.ShowTab("drawing");
            Flush();
            for (int i = 0; i < 10; i++)
            {
                sent.Clear();
                SelectCell(tables, 1 + i % 2);
                Assert.Contains("\"entities\":[\"row:ducts/D-0" + (1 + i % 2) + "\"]", Assert.Single(sent));
            }
            sent.Clear();
            pane.Receive(PageMessage.Read("""{"t":"picked","v":1,"entity":"row:ducts/D-01"}"""));
            Flush();
            Assert.Contains("\"table\":\"ducts\",\"row\":1,\"column\":\"Length\"", Assert.Single(sent));
        }
    }
}
