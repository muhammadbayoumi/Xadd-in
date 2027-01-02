using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.pages;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        [Theory]
        [InlineData("")]
        [InlineData("150")]
        [InlineData("200")]
        public void TitleColumnWidthInOldProject(string typed)
        {
            const string header = "Title column width";
            Open();
            Assert.True(_project.Edits.Current.Tables["Settings"].Rows.Single()[header].IsBlank);
            if (typed.Length > 0) Change("Settings", header, CellValue.FromText(typed));
            _project.Check();
            using var talk = SettingsWindow(out var sent, out var say);
            say(SelectSetting(header));
            if (typed == "200") say(SelectSetting(header).Add("fault", true));
            var record = (RecordBody)_pages.Body("settings");
            var topic = record.Topics.Single(t => t.Id == "title");
            Assert.Equal("ISO 9431:1990, 5.1", topic.Settings.Single(s => s.Row.Header == header).Row.Source);
            var cells = new RecordCells(record.Table, NumberFormatInfo.InvariantInfo);
            var line = cells.Lines(topic, h => _project.Edits.Current.Tables["Settings"].Rows.Single()[h]).Single(l => l.Header == header);
            Assert.Equal("mm", line.Unit);
            Assert.StartsWith("170", line.Blank);
            var warnings = _project.Findings.Current.Findings.Where(f => f.Title.Contains(header)).ToList();
            Assert.Equal(typed == "200" ? 1 : 0, warnings.Count);
            if (warnings.Count > 0)
            {
                Assert.NotNull(RebarXIssues.SettingDestination(warnings.Single()));
                Assert.Contains(sent, message => message.Contains("100 and 170 mm") && message.Contains("entered 200") && message.Contains("used 170 mm"));
            }
            string file = Path.Combine(_folder, "width.xlsx");
            Assert.Equal(mbi.platform.projects.FileProblem.None, _projects.SaveAsAsync(_project, file, false).Result.Problem);
            _projects.Close(_project);
            var saved = _projects.OpenAsync(file).Result.Project.Edits.Current.Tables["Settings"].Rows.Single()[header];
            Assert.Equal(typed, saved.IsBlank ? "" : saved.Text);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void PileTypeEditResendsSheetNotesOnlyWhileSettingsIsOpen(bool open)
        {
            Open("01-simple-pile");
            var pending = new Queue<Action>();
            using var talk = SettingsWindow(out var sent, out var say, pending);
            bool SettingsBody(string message) => message.StartsWith("{\"t\":\"record\"") && message.Contains("\"id\":\"sheet-notes\"");
            Assert.Contains(sent, m => SettingsBody(m) && m.Contains("COVER TO THE SPIRAL: 100 mm."));
            if (!open) say(OpenPage("pile-types"));
            sent.Clear();

            Change("PileTypes", "Cover", CellValue.FromNumber(85));
            while (pending.Count > 0) pending.Dequeue()();

            Assert.Equal(open, _events.Contains("settings"));
            if (open)
                Assert.Contains(sent, m => SettingsBody(m) && m.Contains("COVER TO THE SPIRAL: 85 mm."));
            else
                Assert.DoesNotContain(sent, SettingsBody);
        }

        [Fact]
        public void SheetNotesFollowTheFirstApplicableType()
        {
            Open("12-three-types");
            _pages.Opened("settings");
            RecordChoices Notes() => ((RecordBody)_pages.Body("settings")).Topics.Single(t => t.Id == "sheet-notes").Choices;
            var work = (RebarXProject)_project.Work;
            work.Read.Numbers(RebarXSheets.DefaultSize);
            var initial = Notes();
            Assert.Contains("SEE SHEET", initial.Items.Single(i => i.Id == "N-13").Words);
            Change("PileTypes", "Cover", CellValue.FromNumber(85));
            Assert.Contains("settings", _events);
            Assert.Contains("85 mm", Notes().Items.Single(i => i.Id == "N-04").Words);
            var batch = new EditBatch("Remove first spiral");
            foreach (var row in _project.Edits.Current.Tables["SpiralZones"].Rows.Where(r => r["Type"].Text == "P1"))
                batch.DeleteRow("SpiralZones", Ref(row));
            Write(batch);
            work.Read.Numbers(RebarXSheets.DefaultSize);
            var words = Notes().Items.Single(i => i.Id == "N-08").Words;
            Assert.Contains("THE SPIRAL TAKES", words);
            Assert.DoesNotContain("SHEET 1 DRAWS", words);
        }

        [Fact]
        public void SheetNotesUseProjectWordsAndSwitchOneLine()
        {
            Open("01-simple-pile");
            using var talk = SettingsWindow(out _, out var say);
            RecordChoices Notes() => ((RecordBody)_pages.Body("settings")).Topics.Single(t => t.Id == "sheet-notes").Choices;
            var choices = Notes();
            Assert.Equal(Enumerable.Range(1, 13).Select(i => $"N-{i:00}"), choices.Items.Select(i => i.Id));
            Assert.All(choices.Items, item =>
            {
                Assert.Equal(new[] { "On", "Off" }, item.Options);
                Assert.Equal(0, choices.Chosen(CellValue.Empty, item.Id));
            });
            var cover = choices.Items.Single(i => i.Id == "N-04");
            Assert.Equal("COVER TO THE SPIRAL: 100 mm.", cover.Words);
            Assert.Contains("H12", choices.Items.Single(i => i.Id == "N-05").Words);
            Assert.Equal("N-04 off, X-01 off", choices.With(CellValue.FromText("X-01 off"), cover.Id, 1));
            say(new JsonText().Add("t", "switch").Add("page", Address("settings")).Add("table", "Settings")
                .Add("topic", "sheet-notes").Add("line", cover.Id).Add("option", 1).Add("edit", 1));
            var cell = _project.Edits.Current.Tables["Settings"].Rows.Single()["Note choices"];
            Assert.Equal("N-04 off", cell.Text);
            Assert.Equal("1 off", choices.Line(cell));
            Assert.Equal(cover.Words, Notes().Items.Single(i => i.Id == cover.Id).Words);
            Assert.Empty(choices.With(cell, cover.Id, 0));
            Assert.EndsWith("LAPPED AS ABOVE.", choices.Items.Single(i => i.Id == "N-07").Words);
            Change("Settings", "Note choices", CellValue.FromText("N-05 off"));
            Assert.EndsWith("LONGER RUNS ARE LAPPED.", Notes().Items.Single(i => i.Id == "N-07").Words);
        }

        [Fact]
        public void The_window_focuses_the_second_finding_then_goes_back_to_its_setting()
        {
            Open(null);
            var row = _project.Edits.Current.Tables["Settings"].Rows.Single();
            Write(new EditBatch("Two settings").Set("Settings", Ref(row), "Minimum clear spacing", CellValue.FromNumber(-1))
                .Set("Settings", Ref(row), "Stock length", CellValue.FromNumber(-1)));
            _project.Check();
            using var talk = SettingsWindow(out var sent, out var say);
            say(SelectSetting("Stock length").Add("fault", true));
            say(OpenPage("", RebarXTabs.IssuesId));
            Assert.Contains(RebarXTabs.HelpId, PaneTabs(sent));
            Assert.Contains(RebarXTabs.IssuesId, PaneTabs(sent));
            Assert.DoesNotContain(RebarXTabs.DrawingId, PaneTabs(sent));
            Assert.DoesNotContain(RebarXTabs.DetailsId, PaneTabs(sent));
            var list = sent.Last(m => m.StartsWith("{\"t\":\"findings\""));
            Assert.Contains("\"at\":2", list);
            Assert.Contains("Settings · Stock & cutting · Stock length", list);
            say(ChooseFinding(2));
            Assert.Contains(sent, m => m.StartsWith("{\"t\":\"go\"") && m.Contains("\"column\":\"Stock length\""));
            say(OpenPage("pile-types"));
            Assert.Contains(RebarXTabs.DrawingId, PaneTabs(sent));
        }

        private static string PaneTabs(List<string> sent) => sent.Last(m => m.StartsWith("{\"t\":\"frame\""))
            .Split(new[] { "\"tabs\":" }, StringSplitOptions.None)[1].Split(']')[0];

        private WindowTalk SettingsWindow(out List<string> messages, out Action<JsonText> say, Queue<Action> pending = null)
        {
            var sent = new List<string>();
            var later = pending ?? new Queue<Action>();
            var font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
            var talk = new WindowTalk(sent.Add, later.Enqueue, this, 1100, 640, WindowSettings.Install, KeptParts.Install,
                _ => { }, _ => "theme", _ => { }, "RebarX", "1.0", NumberFormatInfo.InvariantInfo, font);
            talk.Add(new FrameProject(_project, _pages, Array.Empty<string>()));
            void Say(JsonText message)
            {
                talk.Receive(PageMessage.Read(message.Add("v", 1).ToString()));
                while (later.Count > 0) later.Dequeue()();
            }
            messages = sent;
            say = Say;
            Say(new JsonText().Add("t", "ready").Add("protocol", 1));
            Say(OpenPage("settings"));
            return talk;
        }

        private JsonText OpenPage(string page, string tab = "") => new JsonText().Add("t", "open")
            .Add("project", _project.Key).Add("page", page).Add("tab", tab);

        private string Address(string page) => _project.Key.Length + ":" + _project.Key + page;

        private JsonText ChooseFinding(int position) => new JsonText().Add("t", "choose").Add("project", _project.Key)
            .Add("page", "").Add("tab", RebarXTabs.IssuesId).Add("what", "finding").Add("value", position.ToString(CultureInfo.InvariantCulture));

        private JsonText SelectSetting(string column) => new JsonText().Add("t", "select").Add("page", Address("settings"))
            .Add("table", "Settings").Add("row", 1).Add("column", column).Add("here", true);

        [Fact]
        public void Bottom_cover_opens_P05_as_a_secondary_subject()
        {
            Open("12-three-types");
            foreach (var pile in Piles.Rows.Take(2))
                Write(new EditBatch("Short pile").Set("Piles", Ref(pile), "Cut-off", CellValue.FromNumber(1))
                    .Set("Piles", Ref(pile), "Toe", CellValue.FromNumber(0)));
            Change("Settings", "Minimum clear spacing", CellValue.FromNumber(-1));
            _project.Check();
            var ordered = FindingRows.Ordered(_project.Findings.Current).ToList();
            int index = ordered.FindIndex(f => f.RuleId == "P-05");
            Assert.True(index > 0);
            Assert.True(ordered.Count(f => f.RuleId == "P-05") >= 2);
            using var talk = SettingsWindow(out var sent, out var say);
            say(SelectSetting("Bottom cover").Add("fault", true));
            say(OpenPage("", RebarXTabs.IssuesId));
            Assert.Contains("\"at\":" + (index + 1), sent.Last(m => m.StartsWith("{\"t\":\"findings\"")));
            say(ChooseFinding(index + 1));
            Assert.Contains("\"table\":\"Piles\"", sent.Last(m => m.StartsWith("{\"t\":\"go\"")));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Empty_settings_help_follows_the_record_without_writing(bool viewing)
        {
            Open(null);
            Write(new EditBatch("Empty").DeleteRow("Settings", Ref(_project.Edits.Current.Tables["Settings"].Rows.Single())));
            _project.Edits.ReadOnly = viewing;
            var before = _project.Edits.Current;
            using var talk = SettingsWindow(out var sent, out var say);
            Assert.Equal(viewing, sent.Last(m => m.StartsWith("{\"t\":\"table\"")).Contains("\"readOnly\":"));
            var unit = RebarXSettings.Sections.SelectMany(s => s.Rows).First(r => r.UnitHeader != null);
            foreach (var label in new[] { RebarXSettings.DensityLabel, RebarXSettings.MassLabel, RebarXSettings.MinimumLapLabel,
                "Stock length", unit.UnitHeader, "Warning choices" })
            {
                say(SelectSetting(label));
                Assert.Equal("About · " + (label == unit.UnitHeader ? unit.Header : label), Help.Title);
            }
            say(SelectSetting("Bottom cover"));
            Assert.Contains(Help.Sections.SelectMany(s => s.Facts), f => f.Name == "If blank" && f.Value == "75 mm");
            Assert.Same(before, _project.Edits.Current);
            Assert.Empty(before.Tables["Settings"].Rows);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Warning_undo_and_redo_name_the_line_after_leaving_settings(bool empty)
        {
            Open(empty ? null : "01-simple-pile");
            if (empty) Write(new EditBatch("Empty").DeleteRow("Settings", Ref(_project.Edits.Current.Tables["Settings"].Rows.Single())));
            using var talk = SettingsWindow(out var sent, out var say);
            say(new JsonText().Add("t", "switch").Add("page", Address("settings")).Add("table", "Settings")
                .Add("topic", "warnings").Add("line", "P-06").Add("option", 1).Add("edit", 1));
            int edit = 1;
            foreach (var step in new[] { "undo", "redo" })
            {
                say(OpenPage("pile-types"));
                sent.Clear();
                say(new JsonText().Add("t", step).Add("page", Address("pile-types")).Add("edit", ++edit));
                var go = sent.Last(m => m.StartsWith("{\"t\":\"go\""));
                // With its row gone again, no setting is left to go to.
                if (empty && step == "undo")
                {
                    Assert.Contains("\"row\":0,\"column\":\"\"", go);
                    continue;
                }
                Assert.Contains("\"column\":\"Warning choices\"", go);
                Assert.Contains("\"line\":\"P-06\"", go);
            }
        }

        [Theory]
        [InlineData("chosen")]
        [InlineData("pinned")]
        [InlineData("detached")]
        public void Clean_settings_only_hides_Issues_in_its_pane(string mode)
        {
            Open(null);
            _project.Check();
            using var talk = SettingsWindow(out var sent, out var say);
            string Frame() => sent.Last(m => m.StartsWith("{\"t\":\"frame\""));
            say(OpenPage("pile-types"));
            DetachedTab detached = null;
            talk.Detaching += tab => detached = tab;
            say(OpenPage("", RebarXTabs.IssuesId));
            Assert.Contains("\"tab\":\"" + RebarXTabs.IssuesId + "\"", Frame());
            if (mode == "pinned")
            {
                say(new JsonText().Add("t", "pin").Add("project", _project.Key).Add("tab", RebarXTabs.IssuesId).Add("action", "show"));
                say(new JsonText().Add("t", "pin").Add("project", _project.Key).Add("tab", "").Add("action", "page"));
            }
            if (mode == "detached")
            {
                say(new JsonText().Add("t", "detach").Add("project", _project.Key).Add("tab", RebarXTabs.IssuesId));
                Assert.NotNull(detached);
                detached.Connect(_ => { }, 540, 640);
                detached.Receive(PageMessage.Read(@"{""t"":""ready"",""v"":1,""protocol"":1}"));
            }
            say(OpenPage("settings"));
            Assert.DoesNotContain(RebarXTabs.IssuesId, PaneTabs(sent));
            Assert.Contains(RebarXTabs.HelpId, PaneTabs(sent));
            var other = _projects.New(_owner.Product);
            using var pages = _owner.CreatePages(other, other.Work);
            talk.Add(new FrameProject(other, pages, Array.Empty<string>()));
            Assert.True(talk.Show(other.Key));
            say(new JsonText().Add("t", "open").Add("project", other.Key).Add("page", "pile-types").Add("tab", ""));
            Assert.Contains(RebarXTabs.IssuesId, PaneTabs(sent));
            Assert.True(talk.Show(_project.Key));
            say(OpenPage("pile-types"));
            if (mode == "chosen") Assert.Contains("\"tab\":\"" + RebarXTabs.IssuesId + "\"", Frame());
            if (mode == "pinned") Assert.Contains("\"pinned\":[{\"id\":\"" + RebarXTabs.IssuesId + "\"", Frame());
            if (mode == "detached") Assert.False(detached.IsClosed);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("01-simple-pile")]
        [InlineData("13-wrong-input")]
        public void Settings_opens_on_cover_with_the_whole_index(string project)
        {
            Open(project);
            var page = _pages.Content.Groups.Single().Elements.Single().Pages.Last();
            Assert.Equal("settings", page.Id);
            Assert.Null(page.Section);
            Assert.Null(page.Count);
            _pages.Opened(page.Id);
            var record = Assert.IsType<RecordBody>(_pages.Body(page.Id));
            Assert.Equal("cover", record.Opening);
            Assert.Equal(RebarXTabs.IssuesId, record.FaultsTab);
            Assert.Same(RebarXTables.Settings, record.Table.Schema);
            Assert.True(record.Table.FaultsInFindings);
            Assert.Equal(new[] { "codes", "materials", "warnings", "cover", "laps", "head", "concrete",
                "zones", "ties", "joints", "stock", "title", "notes", "sheet-notes", "exported-files" }, record.Topics.Select(t => t.Id));
            var headers = record.Topics.SelectMany(t => t.Settings).Select(s => s.Row.Header);
            Assert.Contains("Legal owner", headers);
            Assert.Contains(record.Topics, t => t.Choices?.Header == "Warning choices");
            Assert.Equal("About · Cover", Help.Title);
            using var talk = SettingsWindow(out _, out var say);
            say(SelectSetting("Spiral at a cage joint"));
            Assert.Equal("About · Spiral at a cage joint", Help.Title);
            Assert.Contains(Help.Sections.SelectMany(s => s.Facts), f => f.Name == "Scope");
        }

        [Theory]
        [InlineData(RebarXSettings.DensityLabel)]
        [InlineData(RebarXSettings.MassLabel)]
        [InlineData(RebarXSettings.MinimumLapLabel)]
        public void Help_shows_the_selected_fixed_value_and_its_source(string label)
        {
            Open();
            using var talk = SettingsWindow(out _, out var say);
            var row = RebarXSettingsTopics.Of().SelectMany(t => t.Settings).Single(s => s.Id == label).Row;
            say(SelectSetting(label));
            Assert.Equal("About · " + label, Help.Title);
            var facts = Help.Sections.SelectMany(s => s.Facts).ToList();
            Assert.Contains(facts, f => f.Name == "Fixed value" && f.Value == row.FixedValue + " " + row.FixedUnit);
            Assert.Contains(facts, f => f.Name == "Source" && f.Value == row.Source);
        }

        [Fact]
        public void Settings_issues_follow_the_findings_and_leave_Help_available()
        {
            Open(null);
            using var talk = SettingsWindow(out var sent, out var say);
            var table = RebarXTables.Settings.TableId;
            Finding At(string name) => new("Check", Severity.Error, "Check the value.", null, null,
                new[] { TableEntities.Column(table, name) }, null, null);
            Assert.Equal("Go to setting", Issues.Action(At("Cover")));
            Assert.Equal("Open Settings", Issues.Action(At("Unknown")));
            Assert.Null(Issues.Notice());
            var saved = _project.Edits.Current.Tables[table].Rows.Single();
            Write(new EditBatch("Stock").Set(table, Ref(saved), "Stock length", CellValue.FromNumber(-1)));
            _project.Check();
            say(OpenPage("", RebarXTabs.IssuesId));
            Assert.Contains(RebarXTabs.IssuesId, PaneTabs(sent));
            Assert.Contains(_project.Findings.Current.Findings, f => RebarXIssues.SettingDestination(f) != null);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            _project.Check();
            Assert.Empty(_project.Findings.Current.Findings);
            say(SelectSetting("Cover"));
            Assert.NotNull(_pages.Content.Tab(RebarXTabs.IssuesId));
            Assert.DoesNotContain(RebarXTabs.IssuesId, PaneTabs(sent));
            Assert.Contains(RebarXTabs.HelpId, PaneTabs(sent));
            say(OpenPage("pile-types"));
            Assert.Contains(RebarXTabs.IssuesId, PaneTabs(sent));
        }

        [Fact]
        public void Turning_off_P06_removes_the_finding_and_updates_the_open_Issues_note()
        {
            Open();
            _pages.Opened("settings");
            Change("PileTypes", "Pile count", CellValue.FromNumber(0));
            _project.Check();
            Assert.Contains(_project.Findings.Current.Findings, f => f.RuleId == "P-06");
            var issues = Issues;
            Assert.Null(issues.Notice());
            _events.Clear();
            Change("Settings", "Warning choices", CellValue.FromText("P-06 off"));
            _project.Check();
            Assert.DoesNotContain(_project.Findings.Current.Findings, f => f.RuleId == "P-06");
            Assert.Contains(RebarXTabs.IssuesId, _events);
            Assert.Equal("1 warning is turned off in Settings.", issues.Notice());
        }

        [Fact]
        public void Settings_edits_and_undo_refresh_the_project_and_its_schedule()
        {
            Open();
            _pages.Opened("settings");
            var record = Assert.IsType<RecordBody>(_pages.Body("settings"));
            var work = (RebarXProject)_project.Work;
            var before = work.Read;
            using var session = new TableSession(_project.Edits, record.Table, new EditNumbers(), NumberFormatInfo.InvariantInfo, _project.Findings);
            var row = Assert.Single(session.Rows);
            session.Type(1, row, "Cover", "60");
            Assert.NotSame(before, work.Read);
            Assert.Equal(60, work.Read.Schedule.Types.Single().Cover);
            Assert.Contains("settings", _events);
            Assert.Equal("60", Cell(session, "Cover").Text);
            session.Type(2, row, "Cover", "");
            Assert.True(double.IsNaN(work.Read.Schedule.Types.Single().Cover));
            Assert.True(_project.Edits.Current.Tables[record.Table.Schema.TableId].Rows.Single()["Cover"].IsBlank);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal("60", Cell(session, "Cover").Text);
            Assert.Equal(60, work.Read.Schedule.Types.Single().Cover);
        }
    }
}
