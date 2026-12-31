using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.pages;
using mbi.rebarx.ui;
using mbi.window.core;
using mbi.window.pages;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        private TablesBody TitleBlock => Assert.IsType<TablesBody>(_pages.Body("title-block"));

        private TableSession TitleSession(string table) =>
            new TableSession(_project.Edits, TitleBlock.Tables.Single(t => t.Schema.TableId == table),
                new EditNumbers(), NumberFormatInfo.InvariantInfo, _project.Findings);

        [Fact]
        public void Title_block_is_last_under_Input_and_opens_on_Drawing()
        {
            Open();
            var page = _pages.Content.Groups.Single().Elements.Single().Pages.Last(p => p.Section == "Input");
            Assert.Equal(("title-block", "Title block", (int?)null, "rebarx.drawing"),
                (page.Id, page.Title, page.Count, page.OpensWithTab));
            Assert.Equal(new[] { "Parties", "Revisions", "References" }, TitleBlock.Tables.Select(t => t.Caption));
            Assert.Equal(new[] { RebarXTables.Parties, RebarXTables.Revisions, RebarXTables.References },
                TitleBlock.Tables.Select(t => t.Schema));
            Assert.Equal(new[] { 2, 1, 1 }, TitleBlock.Tables.Select(t => _project.Edits.Current.Tables[t.Schema.TableId].Rows.Count));
            foreach (var part in TitleBlock.Tables)
            {
                using var session = TitleSession(part.Schema.TableId);
                Assert.Equal(_project.Edits.Current.Tables[part.Schema.TableId].Rows.Select(r => r.SheetRow),
                    session.Rows.Select(session.SheetRowOf));
                Assert.All(session.CellsOf(session.Add()), c => Assert.Empty(c.Opens));
            }
        }

        [Theory]
        [InlineData("Parties", "party", "parties")]
        [InlineData("Revisions", "revision", "revisions")]
        [InlineData("References", "reference", "references")]
        public void Title_block_starts_empty(string table, string one, string many)
        {
            Open(null);
            using var session = TitleSession(table);
            var part = session.Part;
            Assert.Empty(session.Rows);
            Assert.Equal(("Add " + one, "New " + one, "No " + many + " yet."),
                (part.Words.Add, part.Words.NewRow, part.Words.Empty));
            Assert.False(part.AddCopiesLast);
            Assert.True(part.FaultsInFindings);
            Assert.Equal(RebarXTabs.HelpId, part.About);
            Assert.Empty(part.Derived);
        }

        [Theory]
        [InlineData("Parties", "Role")]
        [InlineData("Revisions", "Rev")]
        [InlineData("References", "Document no.")]
        public void Title_block_refuses_a_repeated_key(string table, string header)
        {
            Open();
            using var session = TitleSession(table);
            var first = Cell(session, header).Text;
            var added = session.Add();
            session.Type(1, added, header, first);
            var cell = Cell(session, header, added);
            Assert.Equal(CellState.Refused, cell.State);
            Assert.Contains(first + " is already on row ", cell.Reason);
            Assert.Contains(" of " + table + ".", cell.Reason);
        }

        [Fact]
        public void Title_block_party_list_and_text()
        {
            Open(null);
            using var session = TitleSession("Parties");
            var cells = new TableCells(session.Part, NumberFormatInfo.InvariantInfo);
            Assert.Equal(RebarXTables.Parties.FindColumn("Role").Choices, cells.ItemsOf("Role"));
            var row = session.Add();
            session.Type(1, row, "Role", "owner");
            session.Type(2, row, "Arabic name", "المالك");
            session.Type(3, row, "Address", new string('A', 300));
            var party = Assert.Single(_project.Edits.Current.Tables["Parties"].Rows);
            Assert.Equal("Owner", party["Role"].Text, ignoreCase: true);
            Assert.Equal("المالك", party["Arabic name"].Text);
            Assert.Equal(300, party["Address"].Text.Length);
            session.Type(4, row, "Role", "Unknown");
            var invalid = Cell(session, "Role", row);
            Assert.Equal("Unknown", invalid.Text);
            Assert.Contains("Contractor", invalid.Reason ?? invalid.Mark?.Message);
        }

        [Fact]
        public void Title_block_issue_and_address_heading_reach_the_same_cell()
        {
            Open();
            var row = _project.Edits.Current.Tables["Parties"].Rows.First();
            var cell = TableEntities.Cell("Parties", row.Key, "Address");
            var issue = new Finding("V-01", Severity.Warning, "Title", null, null, new[] { cell }, null, null);
            Assert.True(Issues.Options.CanGoTo(issue));
            var place = Issues.GoTo(issue);
            Assert.Equal(("title-block", cell), (place.PageOrTabId, place.Entity));
            _pages.Opened(place.PageOrTabId);
            _pages.Content.Page(place.PageOrTabId).Selection.Select(
                new PageSelection("Parties", row.Key, row.SheetRow, "Address"), SelectionSource.Page);
            Assert.Equal("About · Address", Help.Title);
            Assert.Empty(Help.Sections.SelectMany(s => s.Sketches));
            Assert.Null(Details.None);
        }

        [Fact]
        public void Title_block_sends_an_Excel_date_and_a_typed_date_to_Drawing()
        {
            Open();
            using var session = TitleSession("Revisions");
            var first = _project.Edits.Current.Tables["Revisions"].Rows.First();
            var batch = new EditBatch("Date").Set("Revisions", Ref(first), "Date", CellValue.FromNumber(45658));
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(batch).Status);
            session.Paste(1, new[] { session.Add() }, new[] { "Rev" }, new CopiedText("Z9\tToday\tChange", null, false, false));
            _pages.Opened("drawing");
            _ = Sheets;
            var revisions = ((RebarXProductPages)_pages).Sheets.Revisions;
            Assert.Contains(revisions, r => r.Rev == first.Key && r.Date == "2025-01-01");
            Assert.Contains(revisions, r => r.Rev == "Z9" && r.Date == "Today" && r.Description == "Change");
        }

        [Fact]
        public void Title_block_pastes_forty_revisions_and_undoes_five_together()
        {
            Open();
            using var session = TitleSession("Revisions");
            int count = session.Rows.Count;
            var before = Drawing.MainPart.Scene;
            void Paste(int start, int size) => session.Paste(start, new[] { session.Add() }, new[] { "Rev" },
                new CopiedText(string.Join("\n", Enumerable.Range(start, size).Select(i => "R" + i + "\tToday\tChange")), null, false, false));
            Paste(1, 35);
            Paste(36, 5);
            Assert.Equal(count + 40, session.Rows.Count);
            Assert.Equal("Today", Cell(session, "Date", session.Rows.Last()).Text);
            Assert.NotSame(before, Drawing.MainPart.Scene);
            _project.Edits.Undo();
            Assert.Equal(count + 35, session.Rows.Count);
            session.Delete(41, new[] { session.Rows.Last() });
            Assert.Equal(count + 34, session.Rows.Count);
        }
    }
}
