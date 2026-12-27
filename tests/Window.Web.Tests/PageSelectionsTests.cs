using System;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public sealed partial class PaneViewTests
    {
        private void StartGoing(string page)
        {
            frame.Add(new FrameProject(project, this, Array.Empty<string>()));
            frame.Open(project.Key, page);
            Flush();
            sent.Clear();
            tabled.Clear();
            framed.Clear();
        }

        private static PagePlace Length(string key) => PagePlace.Of("ducts", TableEntities.Cell("ducts", key, "Length"));

        [Fact]
        public void Going_waits_for_the_change_that_deletes_the_requested_row()
        {
            StartGoing("fittings");
            Going(Length("D-02"));
            Assert.Equal("fittings", frame.PageId);
            Edit(new EditBatch("Delete").DeleteRow("ducts", Row("D-02")));
            Assert.Equal("ducts", frame.PageId);
            Assert.DoesNotContain(sent, m => m.StartsWith("{\"t\":\"go\""));
        }

        [Fact]
        public void Only_the_last_Going_moves_the_cursor_on_an_unchanged_page()
        {
            StartGoing("ducts");
            Going(Length("D-01"));
            Going(Length("D-02"));
            Assert.Empty(sent);
            Flush();
            Assert.Empty(tabled);
            Assert.Empty(framed);
            Assert.Contains("\"table\":\"ducts\",\"row\":2,\"column\":\"Length\",\"stay\":false", Assert.Single(sent));
        }

        [Fact]
        public void A_missing_table_only_opens_the_page()
        {
            StartGoing("ducts");
            Going(PagePlace.Of("fittings", TableEntities.Row("ducts", "D-01")));
            Flush();
            Assert.Equal("fittings", frame.PageId);
            Assert.Empty(sent);
        }

        [Fact]
        public void A_read_only_project_only_opens_the_page_for_a_new_row()
        {
            project.Edits.ReadOnly = true;
            StartGoing("ducts");
            Going(PagePlace.NewRow("fittings", "fittings"));
            Flush();
            Assert.Equal("fittings", frame.PageId);
            Assert.Empty(sent);
        }

        [Fact]
        public void Add_duct_from_empty_fittings_takes_the_keys_to_the_new_mark()
        {
            frame.Add(new FrameProject(project, ducts, Array.Empty<string>()));
            frame.Open(project.Key, "fittings");
            var batch = new EditBatch("Delete");
            foreach (var row in project.Edits.Current.Tables["ducts"].Rows)
                batch.DeleteRow("ducts", Row(row.Key));
            Edit(batch);
            var action = Content.Page("fittings").EmptyAction;
            Assert.True(new ButtonSlot(ButtonScope.PerProduct, action.Id, action.Glyph, action.Action).Press());
            Flush();
            Assert.Equal("ducts", frame.PageId);
            Assert.Contains("\"table\":\"ducts\",\"row\":0,\"column\":\"Mark\",\"stay\":false", sent.Last());
        }

        [Fact]
        public void A_page_the_user_opens_wins_over_a_request_that_waits()
        {
            StartGoing("ducts");
            Going(PagePlace.NewRow("fittings", "fittings"));
            Assert.Equal(FrameAnswer.Done, frame.Receive(PageMessage.Read(WebMessages.Message("open")
                .Add("project", project.Key).Add("page", mbi.samples.DuctX.SettingsPage).Add("tab", "").ToString())));
            Flush();
            Assert.Equal(mbi.samples.DuctX.SettingsPage, frame.PageId);
            Assert.Empty(sent);
        }

        [Fact]
        public void A_request_ends_with_its_project()
        {
            using var other = mbi.samples.DuctX.Sample(this);
            using var others = new mbi.samples.DuctX().CreatePages(other, other.Open);
            frame.Add(new FrameProject(other, others, Array.Empty<string>()));
            StartGoing("ducts");
            Going(PagePlace.NewRow("fittings", "fittings"));
            Assert.True(frame.Remove(project.Key));
            Flush();
            Assert.Equal(other.Key, frame.ProjectKey);
            Assert.Equal("ducts", frame.PageId);
            Assert.DoesNotContain(sent, m => m.StartsWith("{\"t\":\"go\""));
        }

        [Fact]
        public void A_request_waits_for_the_button_that_still_runs()
        {
            StartGoing("ducts");
            void Pressing()
            {
                Going(Length("D-02"));
                // As a dialog does: the window's turns run before the button has ended.
                Flush();
                Assert.Empty(sent);
            }
            frame.Pressing += Pressing;
            Assert.Equal(FrameAnswer.Done, frame.Receive(PageMessage.Read(WebMessages.Message("press")
                .Add("button", 5).Add("confirmed", false).ToString())));
            Flush();
            Assert.Contains("\"table\":\"ducts\",\"row\":2,\"column\":\"Length\",\"stay\":false", Assert.Single(sent));
        }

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
            frame.Open(project.Key, mbi.samples.DuctX.SettingsPage);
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
