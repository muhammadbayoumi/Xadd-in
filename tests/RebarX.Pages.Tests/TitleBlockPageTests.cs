using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using mbi.platform.projects;
using mbi.project.file;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.pages;
using mbi.rebarx.ui;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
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
            session.Type(4, row, "Name", new string('N', 300));
            var party = Assert.Single(_project.Edits.Current.Tables["Parties"].Rows);
            Assert.Equal("Owner", party["Role"].Text, ignoreCase: true);
            Assert.Equal("المالك", party["Arabic name"].Text);
            Assert.Equal(new string('N', 300), party["Name"].Text);
            Assert.Equal(300, party["Address"].Text.Length);
            session.Type(5, row, "Role", "Unknown");
            var invalid = Cell(session, "Role", row);
            Assert.Equal("Unknown", invalid.Text);
            Assert.Contains("Contractor", invalid.Reason ?? invalid.Mark?.Message);
        }

        [Theory]
        [InlineData(WriteOutcome.Missing)]
        [InlineData(WriteOutcome.Busy)]
        public void Title_block_explains_unread_tables(WriteOutcome outcome)
        {
            var read = ReadResult.Fail(outcome, null);
            var parts = new RebarXParts(_ => read, null, null);
            foreach (var table in new[] { RebarXTables.Parties, RebarXTables.Revisions, RebarXTables.References })
                Assert.Equal(RebarXWords.Unread(table, read), parts.Of(table, () => NumberFormatInfo.InvariantInfo).WhyNoRows);
        }

        [Theory]
        [InlineData(TableRuleIds.DuplicateKey, "A")]
        [InlineData(TableRuleIds.MissingKey, "")]
        public void Title_block_key_issues_name_the_key_even_when_it_is_not_first(string rule, string key)
        {
            Open();
            var issue = new Finding(rule, Severity.Error, "Key", null, null,
                new[] { TableEntities.Row("References", key) }, null, null);
            Assert.Equal(TableEntities.Cell("References", key, "Document no."), Issues.GoTo(issue).Entity);
        }

        [Fact]
        public async Task Title_block_issue_press_goes_to_the_party_and_the_address_heading_opens_help()
        {
            Open();
            // Import an invalid second party. Typing it through the editor would be refused.
            var tables = _project.FileAsOpened.Tables.Select(t => t.TableId != "Parties" ? t :
                new TableContent(t.TableId, t.ExcelName, t.HeaderRow, t.Headers,
                    new[] { t.Rows.First(), new[] { t.Rows.First()[0], CellValue.Empty, CellValue.Empty, CellValue.Empty } })).ToArray();
            var path = Path.Combine(_folder, "duplicate.xlsx");
            File.WriteAllBytes(path, ProjectFileWriter.Write(_owner.Product.Format, new ProjectFileContent(tables)));
            _pages.Dispose();
            _projects.Close(_project);
            _project = (await _projects.OpenAsync(path)).Project;
            _pages = _owner.CreatePages(_project, _project.Work);
            var row = _project.Edits.Current.Tables["Parties"].Rows.Last();
            _project.Check();
            var cell = TableEntities.Cell("Parties", row.Key, "Name");
            int index = FindingRows.Ordered(_project.Findings.Current).ToList().FindIndex(f => f.Subjects.FirstOrDefault().Equals(cell));
            Assert.True(index >= 0);
            using var talk = SettingsWindow(out var sent, out var say);
            say(OpenPage("", RebarXTabs.IssuesId));
            say(ChooseFinding(index + 1));
            var go = PageMessage.Read(sent.Last(m => m.StartsWith("{\"t\":\"go\"")));
            Assert.Equal((Address("title-block"), "Parties", 2, "Name"),
                (go.Text("page"), go.Text("table"), go.Number("row"), go.Text("column")));
            JsonText Select(string column) => new JsonText().Add("t", "select").Add("page", go.Text("page"))
                .Add("table", go.Text("table")).Add("row", go.Number("row")).Add("column", column);
            say(Select(go.Text("column")).Add("went", true));
            Assert.Equal("About · Name", Help.Title);
            Assert.Equal(row.SheetRow, _pages.Content.Page("title-block").Selection.Current.SheetRow);
            say(Select("Address").Add("here", true));
            Assert.Equal("About · Address", Help.Title);
            Assert.Empty(Help.Sections.SelectMany(s => s.Sketches));
            Assert.Null(Details.None);
        }

        [Theory]
        [InlineData(0, "1899-12-30")]
        [InlineData(60, "1900-02-28")]
        [InlineData(-1, "1899-12-29")]
        [InlineData(45658, "2025-01-01")]
        [InlineData(45658.75, "2025-01-01")]
        [InlineData(1e9, "1000000000")]
        [InlineData(2958465, "9999-12-31")]
        [InlineData(2958465.9999999991, "2958465.9999999991")]
        public void Title_block_revision_date_shows_opens_and_copies_as_printed(double number, string expected)
        {
            var cells = new TableCells(RebarXTables.Revisions, NumberFormatInfo.InvariantInfo);
            var value = CellValue.FromNumber(number);
            Assert.Equal(expected, cells.Shown("Date", value));
            Assert.Equal(expected, cells.OpeningText("Date", value));
            Assert.Equal(expected, cells.Plain("Date", value));
            Assert.Equal(TextSide.Left, cells.SideOf("Date", value.Kind));
            Assert.Equal(value, cells.Typed(expected, "Date", value));
        }

        [Fact]
        public void Title_block_revision_date_alone_takes_a_number_as_a_date()
        {
            Assert.Same(RebarXTables.Revisions.FindColumn("Date"), Assert.Single(RebarXTables.All.SelectMany(t => t.Columns), c => c.HoldsDates));
            var cells = new TableCells(RebarXTables.Revisions, NumberFormatInfo.InvariantInfo);
            Assert.Equal("45658", cells.Shown("Rev", CellValue.FromNumber(45658)));
            Assert.Equal("", cells.Shown("Date", CellValue.Empty));
            foreach (var text in new[] { "2025-01-01", "01/02/2025", "=TODAY()" })
            {
                var value = CellValue.FromText(text);
                Assert.Equal(text, cells.Shown("Date", value));
                Assert.Equal(value, cells.Typed(text, "Date", CellValue.Empty));
            }
        }

        [Theory]
        [InlineData(45658)]
        [InlineData(45658.75)]
        public void Title_block_revision_date_left_unchanged_or_pasted_back_writes_nothing(double number)
        {
            Open();
            var value = CellValue.FromNumber(number);
            var first = _project.Edits.Current.Tables["Revisions"].Rows.First();
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(new EditBatch("Date").Set("Revisions", Ref(first), "Date", value)).Status);
            using var session = TitleSession("Revisions");
            var before = _project.Edits.Current;
            var cell = Cell(session, "Date");
            Assert.Equal(("2025-01-01", "2025-01-01", "2025-01-01", TextSide.Left), (cell.Text, cell.Opens, cell.Copies, cell.Side));
            session.Type(1, cell.Row, "Date", cell.Opens);
            Assert.Same(before, _project.Edits.Current);
            session.Paste(2, new[] { cell.Row }, new[] { "Date" }, new CopiedText(cell.Copies, null, false, false));
            Assert.Same(before, _project.Edits.Current);
            Assert.Equal(value, _project.Edits.Current.Tables["Revisions"].Rows.First()["Date"]);

            session.Type(3, cell.Row, "Date", "2025-01-02");
            Assert.Equal(CellValue.FromText("2025-01-02"), _project.Edits.Current.Tables["Revisions"].Rows.First()["Date"]);
            _project.Edits.Undo();
            Assert.Equal(value, _project.Edits.Current.Tables["Revisions"].Rows.First()["Date"]);
        }

        [Fact]
        public void Title_block_revision_date_changes_the_saved_file_only_when_numeric()
        {
            var revisions = RebarXTables.Revisions;
            var before = new TableSchema(revisions.TableId, revisions.DefaultName, revisions.KeyHeaders,
                revisions.Columns.Select(c => c.Header == "Date" ? new ColumnSpec("Date", ColumnType.Text, false) : c).ToArray(), revisions.Layout);
            var format = new ProjectFormat("RebarX", 1, new[] { revisions });
            var old = new ProjectFormat("RebarX", 1, new[] { before });
            foreach (var date in new[] { CellValue.Empty, CellValue.FromText("01/02/2025"), CellValue.FromText("2025-01-01"), CellValue.FromNumber(45658) })
            {
                var table = new TableContent(revisions.TableId, revisions.DefaultName, 4, new[] { "Rev", "Date", "Description" },
                    new[] { new[] { CellValue.FromNumber(1), date, CellValue.FromText("Change") } });
                var content = new ProjectFileContent(new[] { table });
                var file = ProjectFileWriter.Write(format, content);
                Assert.Equal(date, ProjectFileReader.Read(new MemoryStream(file), format).Tables.Single().Rows.Single()[1]);
                Assert.Equal(date.Kind != CellKind.Number, file.SequenceEqual(ProjectFileWriter.Write(old, content)));
            }
        }

        [Fact]
        public void Title_block_sends_an_Excel_date_and_a_typed_date_to_Drawing()
        {
            Open();
            using var session = TitleSession("Revisions");
            var first = _project.Edits.Current.Tables["Revisions"].Rows.First();
            var batch = new EditBatch("Date").Set("Revisions", Ref(first), "Date", CellValue.FromNumber(45658));
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(batch).Status);
            _pages.Opened("title-block");
            _pages.Content.Page("title-block").Selection.Select(
                new PageSelection("Revisions", first.Key, first.SheetRow, "Date"), SelectionSource.Page);
            Assert.Equal("2025-01-01", Details.Sections.Single().Facts.Single(f => f.Name == "Date").Value);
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
