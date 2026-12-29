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
        public void Go_reports_which_place_was_reached_even_without_a_row_key()
        {
            var owner = new FrameProject(project, this, Array.Empty<string>());
            frame.Add(owner);
            Flush();
            Assert.Equal(TableGoTo.Shown, selections.Go(owner, PagePlace.Of(mbi.samples.DuctX.StartPage)));
            Assert.Equal(TableGoTo.NotThisTable, selections.Go(owner, PagePlace.Of("missing")));
            Assert.Equal(TableGoTo.NotThisTable, selections.Go(owner, PagePlace.Of("fittings", TableEntities.Table("ducts"))));
            Assert.Equal(TableGoTo.Gone, selections.Go(owner, Length("missing")));
            Assert.Equal(TableGoTo.Shown, selections.Go(owner, Length("D-02")));
            var batch = new EditBatch("Delete");
            foreach (var item in project.Edits.Current.Tables["ducts"].Rows) batch.DeleteRow("ducts", Row(item.Key));
            Edit(batch);
            sent.Clear();
            Assert.Equal(TableGoTo.Shown, selections.Go(owner, PagePlace.Of("ducts", TableEntities.Column("ducts", "Size"))));
            Assert.Empty(sent);
        }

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

        // A finding about a setting, and Go to cell for a refused one, ask for a cell of the record.
        [Fact]
        public void A_place_in_a_record_takes_the_cursor_to_its_cell()
        {
            StartGoing("ducts");
            Going(PagePlace.Of(mbi.samples.DuctX.SettingsPage, TableEntities.Column("settings", "Air density")));
            Flush();
            Assert.Equal(mbi.samples.DuctX.SettingsPage, frame.PageId);
            Assert.Contains("\"table\":\"settings\",\"row\":1,\"column\":\"Air density\",\"stay\":false", Assert.Single(sent, m => m.StartsWith("{\"t\":\"go\"")));
        }

        // Help and the drawings follow the cursor by the page's selection.
        [Fact]
        public void The_cursor_in_a_record_is_the_selection_of_its_page()
        {
            StartGoing(mbi.samples.DuctX.SettingsPage);
            var channel = Content.Page(mbi.samples.DuctX.SettingsPage).Selection;
            selections.Select(PageMessage.Read(WebMessages.Message(WebMessages.Select).Add("page", WindowFrame.PlaceOf(project.Key, mbi.samples.DuctX.SettingsPage))
                .Add("table", "settings").Add("row", 1).Add("column", "Air density").Add("here", true).ToString()));
            Assert.Equal(("settings", "Air density"), (channel.Current.TableId, channel.Current.Column));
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

        [Fact]
        public void Returning_restores_the_cell_before_a_note_moves_it()
        {
            StartGoing("ducts");
            SelectCell(2);
            var channel = Content.Page("ducts").Selection;
            frame.Open(project.Key, mbi.samples.DuctX.SettingsPage);
            Flush();
            Edit(new EditBatch("Clear").Set("ducts", Row("D-01"), "Length", CellValue.Empty));
            tabled.Clear();
            Going(Length("D-01"));
            Flush();
            Assert.Contains(tabled, m => m.Contains("\"cursor\":{\"row\":2,\"column\":\"Length\"}"));
            Assert.Equal("D-02", channel.Current.Key);
            Assert.Contains(sent, m => m.Contains("\"row\":1,\"column\":\"Length\""));
            SelectCell(1);
            Assert.Equal("D-01", channel.Current.Key);
        }

        [Fact]
        public void A_deleted_selection_reopens_on_the_first_project_row()
        {
            StartGoing("ducts");
            SelectCell(2);
            frame.Open(project.Key, mbi.samples.DuctX.SettingsPage);
            Flush();
            Edit(new EditBatch("Delete").DeleteRow("ducts", Row("D-02")));
            tabled.Clear();
            frame.Open(project.Key, "ducts");
            Flush();
            Assert.DoesNotContain(tabled, m => m.Contains("\"cursor\""));
            var channel = Content.Page("ducts").Selection;
            Assert.Equal("D-01", channel.Current?.Key);
            Assert.Equal(SelectionSource.Opened, channel.Source);
        }

        [Fact]
        public void An_empty_table_is_skipped_on_open()
        {
            StartGoing(mbi.samples.DuctX.SettingsPage);
            var batch = new EditBatch("Delete");
            foreach (var item in project.Edits.Current.Tables["ducts"].Rows)
                batch.DeleteRow("ducts", Row(item.Key));
            Edit(batch);
            frame.Open(project.Key, "ducts");
            Flush();
            var channel = Content.Page("ducts").Selection;
            Assert.Equal("sizes", channel.Current?.TableId);
            Assert.Equal(SelectionSource.Opened, channel.Source);
        }

        [Fact]
        public void A_table_with_only_an_unwritten_row_is_skipped_on_open()
        {
            StartGoing("ducts");
            var batch = new EditBatch("Delete");
            foreach (var item in project.Edits.Current.Tables["ducts"].Rows)
                batch.DeleteRow("ducts", Row(item.Key));
            Edit(batch);
            Say(new JsonText().Add("t", "add"));
            Say(new JsonText().Add("t", "typed").Add("row", 3).Add("column", "Length").Add("edit", 1).Add("text", "abc").Add("back", false));
            frame.Open(project.Key, mbi.samples.DuctX.SettingsPage);
            Flush();
            tabled.Clear();
            frame.Open(project.Key, "ducts");
            Flush();
            Assert.Contains(tabled, m => m.Contains("\"id\":\"ducts\"") && m.Contains("abc"));
            Assert.Empty(project.Edits.Current.Tables["ducts"].Rows);
            var channel = Content.Page("ducts").Selection;
            Assert.Equal(("sizes", SelectionSource.Opened), (channel.Current?.TableId, channel.Source.Value));
        }

        [Fact]
        public void A_moved_opening_row_keeps_its_source_on_return()
        {
            StartGoing("ducts");
            frame.Open(project.Key, mbi.samples.DuctX.SettingsPage);
            Flush();
            Edit(new EditBatch("Insert").InsertRow("ducts", 0, new System.Collections.Generic.Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("D-00") }));
            tabled.Clear();
            frame.Open(project.Key, "ducts");
            Flush();
            var channel = Content.Page("ducts").Selection;
            Assert.Equal("D-01", channel.Current?.Key);
            Assert.Equal(SelectionSource.Opened, channel.Source);
            Assert.Contains(tabled, m => m.Contains("\"cursor\""));
        }

        [Fact]
        public void Only_a_choice_promotes_the_opening_cell()
        {
            StartGoing("ducts");
            var channel = Content.Page("ducts").Selection;
            Assert.Equal("D-01", channel.Current?.Key);
            int changes = 0;
            channel.Changed += (_, _) => changes++;
            SelectCell(1, "Mark", false);
            Assert.Equal(SelectionSource.Opened, channel.Source);
            SelectCell(1, "Mark");
            SelectCell(1, "Mark", false);
            Assert.Equal(SelectionSource.Page, channel.Source);
            Assert.Equal(1, changes);
        }

        [Fact]
        public void An_unfocused_report_only_follows_the_active_table_or_a_completed_move()
        {
            StartGoing("ducts");
            var channel = Content.Page("ducts").Selection;
            SelectCell(2);
            SelectCell(1, "Size", false, "sizes");
            Assert.Equal("D-02", channel.Current?.Key);
            SelectCell(1, "Size", false, "sizes", true);
            Assert.Equal("sizes", channel.Current?.TableId);
            SelectCell(1, "Length", false);
            Assert.Equal("sizes", channel.Current?.TableId);
            SelectCell(2);
            Edit(new EditBatch("Delete").DeleteRow("ducts", Row("D-02")));
            Assert.Null(channel.Current);
            SelectCell(1, "Length", false);
            Assert.Equal("D-01", channel.Current?.Key);
        }

        [Fact]
        public void Returning_tells_the_product_of_no_other_cell()
        {
            StartGoing("ducts");
            SelectCell(2);
            var channel = Content.Page("ducts").Selection;
            var heard = new System.Collections.Generic.List<string>();
            channel.Changed += (_, change) => heard.Add(change.Selection?.Key + "/" + change.Selection?.Column);
            frame.Open(project.Key, mbi.samples.DuctX.SettingsPage);
            Flush();
            frame.Open(project.Key, "ducts");
            Flush();
            Assert.Equal(("D-02", "Length"), (channel.Current?.Key, channel.Current?.Column));
            Assert.Empty(heard);
        }

        [Fact]
        public void A_row_deleted_in_the_second_table_leaves_the_cursor_in_that_table()
        {
            // The product's own pages, which show the page again after an edit of its sizes.
            frame.Add(new FrameProject(project, ducts, Array.Empty<string>()));
            frame.Open(project.Key, "ducts");
            Flush();
            SelectCell(1, "Size", true, "sizes");
            var channel = Content.Page("ducts").Selection;
            string key = channel.Current.Key;
            var row = project.Edits.Current.Tables["sizes"].Rows.Single(r => r.Key == key);
            Edit(new EditBatch("Delete").DeleteRow("sizes", new RowRef(row.Key, row.SheetRow)));
            Assert.Null(channel.Current);
            // The drawing has the keys: the table says where its cursor went.
            SelectCell(2, "Size", false, "sizes");
            Assert.Equal(("sizes", SelectionSource.Page), (channel.Current?.TableId, channel.Source.Value));
        }

        [Fact]
        public void A_page_with_no_row_left_has_no_selection()
        {
            StartGoing("ducts");
            SelectCell(2);
            frame.Open(project.Key, mbi.samples.DuctX.SettingsPage);
            Flush();
            foreach (string table in new[] { "ducts", "sizes" })
            {
                var batch = new EditBatch("Delete");
                foreach (var item in project.Edits.Current.Tables[table].Rows) batch.DeleteRow(table, new RowRef(item.Key, item.SheetRow));
                Edit(batch);
            }
            frame.Open(project.Key, "ducts");
            Flush();
            Assert.Null(Content.Page("ducts").Selection.Current);
        }

        private FrameAnswer SelectCell(int row, string column = "Length", bool here = true, string table = "ducts", bool went = false)
        {
            var message = PageMessage.Read(new JsonText().Add("t", "select").Add("v", 1)
                .Add("page", WindowFrame.PlaceOf(project.Key, "ducts")).Add("table", table).Add("here", here).Add("went", went)
                .Add("row", row).Add("column", column).ToString());
            if (frame.BringUpToDate()) selections.Select(message);
            var answer = tables.Receive(message);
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
            pane.Receive(PageMessage.Read("{\"t\":\"picked\",\"v\":1,\"room\":\"side\",\"project\":\"" + project.Key + "\",\"tab\":\"drawing\",\"entity\":\"row:ducts/D-99\"}"));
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

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Selection_reaches_the_replacement_channel(bool chosen)
        {
            drawing = (DrawingBody)ducts.Body("drawing");
            frame.Add(new FrameProject(project, this, Array.Empty<string>()));
            Flush();
            if (chosen) SelectCell(2);
            using var fresh = new mbi.samples.DuctX().CreatePages(project, project.Open);
            replacement = fresh.Content;
            ContentChanged();
            Flush();
            var channel = Content.Page("ducts").Selection;
            Assert.Equal(chosen ? "D-02" : "D-01", channel.Current?.Key);
            Assert.Equal(chosen ? SelectionSource.Page : SelectionSource.Opened, channel.Source);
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
                SelectCell(2 - i % 2);
                Assert.Contains("\"entities\":[\"row:ducts/D-0" + (2 - i % 2) + "\"]", Assert.Single(sent));
            }
            sent.Clear();
            pane.Receive(PageMessage.Read("{\"t\":\"picked\",\"v\":1,\"room\":\"side\",\"project\":\"" + project.Key + "\",\"tab\":\"drawing\",\"entity\":\"row:ducts/D-01\"}"));
            Flush();
            // The cursor is on that row already, so its mark comes back at once.
            Assert.Equal(2, sent.Count);
            Assert.Contains("\"entities\":[\"row:ducts/D-01\"]", sent[0]);
            Assert.Contains("\"page\":\"" + WindowFrame.PlaceOf(project.Key, "ducts") + "\",\"table\":\"ducts\",\"row\":1,\"column\":\"Length\",\"stay\":true", sent[1]);
        }
    }
}
