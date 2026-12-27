using System;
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
        private FrameAnswer SelectCell(int row, string column = "Length")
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
            frame.Add(new FrameProject(project, ducts, Array.Empty<string>()));
            Flush();
            var channel = Content.Page("ducts").Selection;
            var row = project.Edits.Current.Tables["ducts"].Rows.First();
            Assert.Equal(FrameAnswer.Done, SelectCell(1));
            Assert.Equal(new PageSelection("ducts", "D-01", row.SheetRow, "Length"), channel.Current);
            Assert.Equal(SelectionSource.Page, channel.Source);
            SelectCell(0);
            Assert.Null(channel.Current);
            SelectCell(1);
            SelectCell(1, "");
            Assert.Null(channel.Current);
            SelectCell(2);
            project.Edits.Submit(new EditBatch("Delete").DeleteRow("ducts", new RowRef(row.Key, row.SheetRow)));
            SelectCell(1);
            Assert.Null(channel.Current);
            SelectCell(2);
            Assert.Equal("D-02", channel.Current.Key);
        }

        // A row that began on the page keeps the number the page gave it: the new-row line's -1, or the next one of the table after Add.
        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void A_row_added_on_the_page_is_followed_both_ways(bool isAdded, bool isSelectedFirst)
        {
            frame.Add(new FrameProject(project, ducts, Array.Empty<string>()));
            frame.ShowTab("drawing");
            Flush();
            int row = -1;
            if (isAdded)
            {
                // Two rows are added and the second one gets the name, so its number is not the one its place would give it.
                Say(new JsonText().Add("t", "add"));
                Say(new JsonText().Add("t", "add"));
                row = project.Edits.Current.Tables["ducts"].Rows.Count + 2;
            }
            if (isSelectedFirst) SelectCell(row, "Mark");
            Say(new JsonText().Add("t", "typed").Add("row", row).Add("column", "Mark").Add("edit", 1).Add("text", "D-99").Add("back", false));
            Assert.Equal("D-99", project.Edits.Current.Tables["ducts"].Rows.Last().Key);
            if (!isSelectedFirst) SelectCell(row, "Mark");
            Assert.Equal("D-99", Content.Page("ducts").Selection.Current?.Key);

            // With a size and a length it is drawn, and a press on it there leads to its row.
            Say(new JsonText().Add("t", "typed").Add("row", row).Add("column", "Size").Add("edit", 2).Add("text", project.Edits.Current.Tables["ducts"].Rows.First()["Size"].ToString()).Add("back", false));
            Say(new JsonText().Add("t", "typed").Add("row", row).Add("column", "Length").Add("edit", 3).Add("text", "1000").Add("back", false));
            SelectCell(1);
            Assert.Contains(sent, text => text.Contains("row:ducts/D-99"));
            sent.Clear();
            pane.Receive(PageMessage.Read("""{"t":"picked","v":1,"entity":"row:ducts/D-99"}"""));
            Flush();
            Assert.Contains("\"table\":\"ducts\",\"row\":" + row + ",\"column\"", Assert.Single(sent, text => text.StartsWith("{\"t\":\"go\"")));
        }

        private void Say(JsonText fields)
        {
            tables.Receive(PageMessage.Read(fields.Add("v", 1).Add("page", WindowFrame.PlaceOf(project.Key, "ducts")).Add("table", "ducts").ToString()));
            Flush();
        }

        private void Edit(EditBatch batch)
        {
            Assert.Equal(EditStatus.Written, project.Edits.Submit(batch).Status);
            Flush();
        }

        private RowRef Row(string key)
        {
            var row = project.Edits.Current.Tables["ducts"].Rows.Single(r => r.Key == key);
            return new RowRef(row.Key, row.SheetRow);
        }

        [Fact]
        public void A_selected_row_is_followed_as_it_moves_and_marked_again_as_the_drawing_is_drawn_anew()
        {
            frame.Add(new FrameProject(project, ducts, Array.Empty<string>()));
            frame.ShowTab("drawing");
            Flush();
            SelectCell(2);
            int? sheet = Content.Page("ducts").Selection.Current.SheetRow;
            Edit(new EditBatch("Insert").InsertRow("ducts", 0, new System.Collections.Generic.Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("D-00") }));
            Assert.Equal(("D-02", sheet + 1), (Content.Page("ducts").Selection.Current.Key, Content.Page("ducts").Selection.Current.SheetRow));

            sent.Clear();
            Edit(new EditBatch("Length").Set("ducts", Row("D-02"), "Length", CellValue.FromNumber(5600)));
            Assert.StartsWith("{\"t\":\"drawing\"", sent[0]);
            Assert.Contains(sent.Skip(1), text => text.StartsWith("{\"t\":\"marked\"") && text.Contains("row:ducts/D-02"));
        }

        [Fact]
        public void A_page_that_was_left_is_not_followed_any_more()
        {
            var shown = new FrameProject(project, ducts, Array.Empty<string>());
            frame.Add(shown);
            Flush();
            SelectCell(1);
            var before = Content.Page("ducts").Selection.Current;
            frame.Go(shown, PagePlace.Of(mbi.samples.DuctX.SettingsPage));
            Flush();
            Assert.Equal(mbi.samples.DuctX.SettingsPage, frame.PageId);
            Edit(new EditBatch("Length").Set("ducts", Row("D-01"), "Length", CellValue.FromNumber(5600)));
            SelectCell(2);
            Assert.Same(before, Content.Page("ducts").Selection.Current);
        }

        [Fact]
        public void Selection_reaches_the_replacement_channel()
        {
            drawing = (DrawingBody)ducts.Body("drawing");
            frame.Add(new FrameProject(project, this, Array.Empty<string>()));
            Flush();
            SelectCell(2);
            using var fresh = new mbi.samples.DuctX().CreatePages(project, project.Open);
            replacement = fresh.Content;
            ContentChanged();
            Flush();
            Assert.Equal("D-02", Content.Page("ducts").Selection.Current?.Key);
        }

        [Fact]
        public void Selection_changes_only_the_mark_and_a_pick_keeps_the_column()
        {
            frame.Add(new FrameProject(project, ducts, Array.Empty<string>()));
            frame.ShowTab("drawing");
            Flush();
            for (int i = 0; i < 10; i++)
            {
                sent.Clear();
                SelectCell(1 + i % 2);
                Assert.Contains("\"entities\":[\"row:ducts/D-0" + (1 + i % 2) + "\"]", Assert.Single(sent));
            }
            sent.Clear();
            pane.Receive(PageMessage.Read("""{"t":"picked","v":1,"entity":"row:ducts/D-01"}"""));
            Flush();
            Assert.Contains("\"page\":\"" + WindowFrame.PlaceOf(project.Key, "ducts") + "\",\"table\":\"ducts\",\"row\":1,\"column\":\"Length\",\"stay\":true", Assert.Single(sent));
        }
    }
}
