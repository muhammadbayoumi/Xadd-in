using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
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
        [Fact]
        public void The_window_focuses_the_second_finding_then_goes_back_to_its_setting()
        {
            Open(null);
            var row = _project.Edits.Current.Tables["Settings"].Rows.Single();
            Write(new EditBatch("Two settings").Set("Settings", Ref(row), "Minimum clear spacing", CellValue.FromNumber(-1))
                .Set("Settings", Ref(row), "Stock length", CellValue.FromNumber(-1)));
            _project.Check();
            var sent = new List<string>();
            var later = new Queue<Action>();
            var font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
            using var talk = new WindowTalk(sent.Add, later.Enqueue, this, 1100, 640, WindowSettings.Install, KeptParts.Install,
                _ => { }, _ => "theme", _ => { }, "RebarX", "1.0", NumberFormatInfo.InvariantInfo, font);
            talk.Add(new FrameProject(_project, _pages, Array.Empty<string>()));
            void Say(JsonText message)
            {
                talk.Receive(PageMessage.Read(message.Add("v", 1).ToString()));
                while (later.Count > 0) later.Dequeue()();
            }
            JsonText At(string message, string page, string tab) => new JsonText().Add("t", message)
                .Add("project", _project.Key).Add("page", page).Add("tab", tab);
            Say(new JsonText().Add("t", "ready").Add("protocol", 1));
            Say(At("open", "settings", ""));
            var address = _project.Key.Length + ":" + _project.Key + "settings";
            Say(new JsonText().Add("t", "select").Add("page", address).Add("table", "Settings").Add("row", 1)
                .Add("column", "Stock length").Add("here", true).Add("fault", true));
            Say(At("open", "", RebarXTabs.IssuesId));
            string Tabs() => sent.Last(m => m.StartsWith("{\"t\":\"frame\"")).Split(new[] { "\"tabs\":" }, StringSplitOptions.None)[1].Split(']')[0];
            Assert.Contains(RebarXTabs.HelpId, Tabs());
            Assert.Contains(RebarXTabs.IssuesId, Tabs());
            Assert.DoesNotContain(RebarXTabs.DrawingId, Tabs());
            Assert.DoesNotContain(RebarXTabs.DetailsId, Tabs());
            var list = sent.Last(m => m.StartsWith("{\"t\":\"findings\""));
            Assert.Contains("\"at\":2", list);
            Assert.Contains("Settings · Stock & cutting · Stock length", list);
            Say(At("choose", "", RebarXTabs.IssuesId).Add("what", "finding").Add("value", "2"));
            Assert.Contains(sent, m => m.StartsWith("{\"t\":\"go\"") && m.Contains("\"column\":\"Stock length\""));
            Say(At("open", "pile-types", ""));
            Assert.Contains(RebarXTabs.DrawingId, Tabs());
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
            Assert.Equal(RebarXSettingsTopics.Of().Select(t => t.Id), record.Topics.Select(t => t.Id));
            var headers = record.Topics.SelectMany(t => t.Settings).Select(s => s.Row.Header);
            Assert.Contains("Legal owner", headers);
            Assert.Contains(record.Topics, t => t.Choices?.Header == "Warning choices");
            Assert.Equal("About · Cover", Help.Title);
            var table = RebarXTables.Settings.TableId;
            var row = _project.Edits.Current.Tables[table].Rows.FirstOrDefault();
            page.Selection.Select(new PageSelection(table, row?.Key, row?.SheetRow, "Spiral at a cage joint"), SelectionSource.Page);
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
            _pages.Opened("settings");
            var row = RebarXSettingsTopics.Of().SelectMany(t => t.Settings).Single(s => s.Id == label).Row;
            var table = RebarXTables.Settings.TableId;
            var saved = _project.Edits.Current.Tables[table].Rows.Single();
            _pages.Content.Page("settings").Selection.Select(new PageSelection(table, saved.Key, saved.SheetRow, label), SelectionSource.Page);
            Assert.Equal("About · " + label, Help.Title);
            var facts = Help.Sections.SelectMany(s => s.Facts).ToList();
            Assert.Contains(facts, f => f.Name == "Fixed value" && f.Value == row.FixedValue + " " + row.FixedUnit);
            Assert.Contains(facts, f => f.Name == "Source" && f.Value == row.Source);
        }

        [Fact]
        public void Settings_issues_follow_the_findings_and_leave_Help_available()
        {
            Open(null);
            _pages.Opened("settings");
            var table = RebarXTables.Settings.TableId;
            Finding At(string name) => new("Check", Severity.Error, "Check the value.", null, null,
                new[] { TableEntities.Column(table, name) }, null, null);
            Assert.Equal("Go to setting", Issues.Action(At("Cover")));
            Assert.Equal("Open Settings", Issues.Action(At("Unknown")));
            Assert.Null(Issues.Notice());
            var saved = _project.Edits.Current.Tables[table].Rows.Single();
            Write(new EditBatch("Stock").Set(table, Ref(saved), "Stock length", CellValue.FromNumber(-1)));
            _project.Check();
            Assert.NotNull(_pages.Content.Tab(RebarXTabs.IssuesId));
            Assert.Contains(_project.Findings.Current.Findings, f => RebarXIssues.SettingDestination(f) != null);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            _project.Check();
            Assert.Empty(_project.Findings.Current.Findings);
            Assert.Null(_pages.Content.Tab(RebarXTabs.IssuesId));
            Assert.NotNull(_pages.Content.Tab(RebarXTabs.HelpId));
            _pages.Opened("pile-types");
            Assert.NotNull(_pages.Content.Tab(RebarXTabs.IssuesId));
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
            Open(null);
            _pages.Opened("settings");
            var record = Assert.IsType<RecordBody>(_pages.Body("settings"));
            var work = (RebarXProject)_project.Work;
            var before = work.Read;
            using var session = new TableSession(_project.Edits, record.Table, new EditNumbers(), NumberFormatInfo.InvariantInfo, _project.Findings);
            var row = Assert.Single(session.Rows);
            session.Type(1, row, "Cover", "60");
            Assert.NotSame(before, work.Read);
            Assert.Contains("settings", _events);
            Assert.Equal("60", Cell(session, "Cover").Text);
            session.Type(2, row, "Cover", "");
            Assert.True(_project.Edits.Current.Tables[record.Table.Schema.TableId].Rows.Single()["Cover"].IsBlank);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal("60", Cell(session, "Cover").Text);
        }
    }
}
