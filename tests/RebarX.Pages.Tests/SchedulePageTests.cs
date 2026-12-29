using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.projects;
using mbi.project.file;
using mbi.rebarx.project;
using mbi.rebarx.ui.results;
using mbi.window.core;
using mbi.window.pages;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        private sealed class Sha256 : IContentHasher
        {
            public string Sha256Hex(string text)
            {
                using var hash = SHA256.Create();
                return string.Concat(hash.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
            }
        }

        [Fact]
        public void Schedule_ignores_a_party_address()
        {
            Open();
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(new EditBatch("Address").Set("Parties", Ref(_project.Edits.Current.Tables["Parties"].Rows.First()),
                "Address", CellValue.FromText("Here"))).Status);
            Assert.Empty(Schedule.Banners);
            Assert.Equal(CurrentText, Calculate.Text);
        }

        [Fact]
        public void Schedule_from_types_and_zones_entered_in_a_new_project()
        {
            Open();
            var source = _project.Edits.Current.Tables;
            _pages.Dispose();
            Open(null);
            foreach (var id in new[] { "PileTypes", "LongitudinalZones", "SpiralZones", "RingZones", "Piles" })
            {
                var table = source[id];
                int index = 0;
                foreach (var row in table.Rows)
                    Write(new EditBatch("Add").InsertRow(id, index++, table.Headers.ToDictionary(h => h, h => row[h])));
            }
            Assert.True(Button(Assert.Single(Assert.IsType<StartBody>(_pages.Body("schedule")).Actions)).Press());
            Assert.Equal(4, Schedule.Count);
            Assert.Equal("P1-01", Blocks[1].Table.Rows.First()[1].Text);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Closing_on_schedule_status_stops_later_events(bool calculate)
        {
            Open();
            _pages.Going += place => _events.Add(place.PageOrTabId);
            _pages.StatusChanged += _pages.Dispose;
            if (calculate) Assert.True(Calculate.Place.Press());
            else Edit();
            Assert.Equal(new[] { "count 4" }, _events);
        }

        /// <summary>Runs what a save works out in the background once <see cref="Gate"/> opens.</summary>
        private sealed class Held : mbi.platform.validation.IValidationScheduler
        {
            public TaskCompletionSource<bool> Gate;
            public IDisposable After(TimeSpan delay, Action action) => null;
            public async Task<T> Background<T>(Func<Task<T>> work)
            {
                if (Gate != null) await Gate.Task;
                return await work();
            }
        }

        /// <summary>
        /// A save that joins what another program saved puts its results in with no word (#2801), over those of a Calculate pressed meanwhile. The page's words are of
        /// the schedule that it shows, whichever that is.
        /// </summary>
        [Fact]
        public async Task Schedule_shown_after_a_joined_save_says_whether_it_is_of_the_inputs()
        {
            string path = Path.Combine(_folder, "joined.xlsx");
            using (var from = GetType().Assembly.GetManifestResourceStream("Cases/01-simple-pile.xlsx"))
            using (var to = File.Create(path)) from.CopyTo(to);
            var held = new Held();
            using var projects = new Projects(new[] { _owner.Product }, new ProjectFiles(), new Sha256(), held, this, () => DateTimeOffset.Now, TimeSpan.Zero);
            _project = (await projects.OpenAsync(path)).Project;
            _pages = _owner.CreatePages(_project, _project.Work);
            // With a time of its own in its results: two files that are the same are not joined.
            var product = new RebarXProduct(() => DateTimeOffset.Now.AddHours(-1), RebarX.Tests.SheetFontOfWindows.Read);
            using (var others = new Projects(new[] { product }, new ProjectFiles(), new Sha256(), this, this, () => DateTimeOffset.Now, TimeSpan.Zero))
            {
                var other = (await others.OpenAsync(path)).Project;
                Assert.Equal(EditStatus.Written, Zone(other, "Count", 10));
                Assert.Equal(FileProblem.None, (await others.SaveAsync(other)).Problem);
            }

            // The very edit of the other program, so that taking its change in alters no table here, and nothing tells the page.
            Assert.Equal(EditStatus.Written, Zone(_project, "Count", 10));
            held.Gate = new TaskCompletionSource<bool>();
            var saving = projects.SaveAsync(_project);
            Assert.Equal(EditStatus.Written, Zone(_project, "Bar", 32));
            Assert.True(Button(Assert.Single(Schedule.Banners).Actions.Single()).Press());
            Assert.Equal(CurrentText, Calculate.Text);
            held.Gate.SetResult(true);
            Assert.Equal(FileProblem.None, (await saving).Problem);
            _project.TakeIn();

            _ = Blocks;
            bool isCurrent = ((RebarXProject)_project.Work).IsUpToDate;
            Assert.Equal(isCurrent ? CurrentText : ChangedText, Calculate.Text);
            Assert.Equal(isCurrent ? 0 : 1, Schedule.Banners.Count);
        }

        private static EditStatus Zone(OpenProject project, string column, double value) => project.Edits.Submit(new EditBatch("Type")
            .Set("LongitudinalZones", Ref(project.Edits.Current.Tables["LongitudinalZones"].Rows.First()), column, CellValue.FromNumber(value))).Status;

        /// <summary>A row of Pile types with no Type is no type yet, as on Cage: Calculate says so, and is on once it has one.</summary>
        [Fact]
        public void Calculate_waits_for_a_type_with_a_name()
        {
            Open(null);
            Write(new EditBatch("Add").InsertRow("PileTypes", 0, new Dictionary<string, CellValue> { ["Diameter"] = CellValue.FromNumber(1000) }));
            foreach (var button in new[] { Calculate.Place, Button(Assert.Single(Assert.IsType<StartBody>(_pages.Body("schedule")).Actions)) })
            {
                Assert.False(button.Press());
                Assert.Equal("No pile types yet.", button.ReasonText);
            }
            var row = Assert.Single(_project.Edits.Current.Tables["PileTypes"].Rows);
            Write(new EditBatch("Name").Set("PileTypes", Ref(row), "Type", CellValue.FromText("P1")));
            Assert.Equal(ButtonState.Active, Calculate.Place.State);
        }

        private const string ChangedText = "Calculate · inputs changed";
        private const string CurrentText = "Bar schedule calculated";
        private readonly List<Exception> _errors = new List<Exception>();
        private WindowPage Schedule => _pages.Content.Page("schedule");
        private StatusItem Calculate => _pages.Content.StatusItems.First();
        private IReadOnlyList<ResultBlock> Blocks => Assert.IsType<ResultsBody>(_pages.Body("schedule")).Blocks;
        private static ButtonSlot Button(PageAction action)
        {
            Assert.Equal("Calculate", action.Label);
            return new ButtonSlot(ButtonScope.PerProduct, action.Id, null, action.Action);
        }

        private void ChangeCount() => Assert.Equal(EditStatus.Written, _project.Edits.Submit(new EditBatch("Type")
            .Set("LongitudinalZones", Ref(_project.Edits.Current.Tables["LongitudinalZones"].Rows.First()), "Count", CellValue.FromNumber(10))).Status);

        private void DeleteFirst(string table) => Assert.Equal(EditStatus.Written, _project.Edits.Submit(
            new EditBatch("Delete").DeleteRow(table, Ref(_project.Edits.Current.Tables[table].Rows.First()))).Status);

        [Fact]
        public void Schedule_keeps_the_four_blocks()
        {
            Open();
            Assert.Equal(("Bar schedule", "Output", (int?)4), (Schedule.Title, Schedule.Section, Schedule.Count));
            Assert.Null(Schedule.OpensWithTab);
            Assert.Empty(Schedule.Banners);
            Assert.Equal(("rebarx.calculate", CurrentText, StatusTone.Neutral), (Calculate.Id, Calculate.Text, Calculate.Tone));
            var blocks = Blocks;
            Assert.Equal(new[] { "Summary", "Bar bending schedule", "Mass by bar size", "Mass by pile type" }, blocks.Select(b => b.Title));
            for (int i = 0; i < 4; i++) Assert.Same(_project.Results.Sheets.Sheets.Single().Blocks[i], blocks[i]);
            Assert.Equal(new[] { "P1-01", "P1-02", "P1-03", "P1-04" }, blocks[1].Table.Rows.Select(r => r[1].Text));
            Assert.Equal(new[] { 1849.6, 681.8, 40.7, 227.9 }, blocks[1].Table.Rows.Select(r => r.Last().Number));
            Assert.Equal(new[] { ("H12", 722.5), ("H20", 227.9), ("H25", 1849.6) }, blocks[2].Table.Rows.Select(r => (r[0].Text, r[1].Number)));
            Assert.Equal(2800, blocks[2].Table.TotalRow[1].Number);
            var row = Assert.Single(blocks[3].Table.Rows);
            Assert.Equal(("P1", 4d, 700d, 2800d), (row[0].Text, row[1].Number, row[2].Number, row[3].Number));
        }

        [Theory]
        [InlineData("01-simple-pile")]
        [InlineData("11-four-sections")]
        [InlineData("12-three-types")]
        [InlineData("16-bundled-bars")]
        [InlineData("18-all-in-metres")]
        [InlineData("21-pairs-change-size")]
        public void Schedule_mass_matches_the_drawn_sheet_for_all_piles(string name)
        {
            Open(name);
            var types = ((RebarXProject)_project.Work).Read.Schedule.Types;
            var rows = Blocks[3].Table.Rows;
            Assert.NotEmpty(types);
            Assert.Equal(types.Count, rows.Count);
            foreach (var type in types)
            {
                var row = Assert.Single(rows, r => r[0].Text == type.Mark);
                Assert.Equal(CellValue.FromNumber(BbsMasses.SummaryOf(type).Total.Kg), row[3]);
            }
        }

        [Fact]
        public void Schedule_of_three_types()
        {
            Open("12-three-types");
            Assert.Equal(12, Schedule.Count);
            Assert.Equal(6554.4, Blocks[2].Table.TotalRow[1].Number);
            Assert.Equal(new[] { 2800d, 1908.1, 1846.3 }, Blocks[3].Table.Rows.Select(r => r[3].Number));
        }

        [Fact]
        public void Schedule_keeps_explanations_when_no_bars_remain()
        {
            Open("18-all-in-metres");
            Assert.Equal(1, Schedule.Count);
            Assert.Equal("P1 is written without its spiral and rings: Z-02.", Blocks[0].Lines[1]);
            Assert.Equal("Total written", Blocks[2].Table.TotalRow[0].Text);
            Assert.Equal(189.6, Blocks[2].Table.TotalRow[1].Number);
            Assert.Equal("Z-02", Blocks[3].Table.Rows.Single()[4].Text);
            DeleteFirst("LongitudinalZones");
            Assert.True(Calculate.Place.Press());
            Assert.Equal(0, Schedule.Count);
            Assert.Equal(new[] { "Summary", "Mass by pile type" }, Blocks.Select(b => b.Title));
            Assert.Equal("P1 is not written: Z-02.", Blocks[0].Lines[1]);
            var row = Blocks[1].Table.Rows.Single();
            Assert.Equal(("P1", 4d, CellValue.Empty), (row[0].Text, row[1].Number, row[3]));
        }

        [Theory]
        [InlineData("status")]
        [InlineData("banner")]
        [InlineData("save")]
        public async Task Schedule_reopened_after_a_zone_edit(string source)
        {
            Open();
            var old = Blocks;
            var going = new List<string>();
            _pages.Going += place => going.Add(place.PageOrTabId);
            _pages.Body("cage");
            ChangeCount();
            Assert.Same(old[1], Blocks[1]);
            Assert.DoesNotContain("schedule", _events);
            Assert.Equal(ChangedText, Calculate.Text);
            var warning = Assert.Single(Schedule.Banners);
            Assert.Equal(("rebarx.schedule.old", BannerKind.Warning, true), (warning.Id, warning.Kind, warning.Stays));
            Assert.Equal("The inputs changed since this schedule was calculated.", warning.Text);
            if (source == "save") await _projects.SaveAsync(_project);
            else Assert.True((source == "status" ? Calculate.Place : Button(Assert.Single(warning.Actions))).Press());
            Assert.Equal(source == "status" ? new[] { "rebarx.drawing" } : Array.Empty<string>(), going);
            Assert.Single(_events.Where(e => e == "schedule"));
            Assert.Empty(Schedule.Banners);
            Assert.Equal(CurrentText, Calculate.Text);
            Assert.Equal(1541.3, Blocks[1].Table.Rows.First().Last().Number);
            Assert.Equal(2491.7, Blocks[2].Table.TotalRow[1].Number);
        }

        [Fact]
        public void Schedule_stays_old_until_both_changes_are_undone()
        {
            Open();
            Edit();
            Assert.Single(Schedule.Banners);
            ChangeCount();
            _project.Edits.Undo();
            Assert.Single(Schedule.Banners);
            Assert.Equal(ChangedText, Calculate.Text);
            _project.Edits.Undo();
            Assert.Empty(Schedule.Banners);
            Assert.Equal(CurrentText, Calculate.Text);
            Assert.DoesNotContain("schedule", _events);
        }

        [Fact]
        public async Task Schedule_start_and_saved_empty_project()
        {
            Open(null);
            Assert.Null(Schedule.Count);
            Assert.Equal(ChangedText, Calculate.Text);
            var start = Assert.IsType<StartBody>(_pages.Body("schedule"));
            Assert.Equal("No bar schedule yet.", start.Title);
            Assert.Equal("RebarX works it out from the pile types and their zones.", start.Text);
            var button = Button(Assert.Single(start.Actions));
            Assert.Equal("No pile types yet.", button.ReasonText);
            Assert.False(Calculate.Place.Press());
            await _projects.SaveAsAsync(_project, Path.Combine(_folder, "new.xlsx"), false);
            Assert.Equal(0, Schedule.Count);
            Assert.Empty(Schedule.Banners);
            Assert.Equal(ChangedText, Calculate.Text);
            Assert.False(button.Press());
            var types = _project.Edits.Current.Tables["PileTypes"];
            _project.Edits.Submit(new EditBatch("Add").InsertRow("PileTypes", 0,
                new Dictionary<string, CellValue> { [types.Headers[0]] = CellValue.FromText("P1") }));
            Assert.IsType<StartBody>(_pages.Body("schedule"));
            Assert.Empty(Schedule.Banners);
            _pages.Going += _ => _events.Add("went");
            Assert.True(button.Press());
            Assert.DoesNotContain("went", _events);
            Assert.NotEmpty(Blocks);
        }

        [Fact]
        public void Schedule_can_clear_the_last_type()
        {
            Open();
            DeleteFirst("PileTypes");
            Assert.Equal(4, Schedule.Count);
            Assert.Single(Schedule.Banners);
            Assert.True(Calculate.Place.Press());
            Assert.Equal(0, Schedule.Count);
            Assert.IsType<StartBody>(_pages.Body("schedule"));
            Assert.Empty(Schedule.Banners);
            Assert.False(Calculate.Place.Press());
        }

        [Fact]
        public void Schedule_failure_keeps_results_and_success_clears_it()
        {
            Open();
            _pages.Dispose();
            var failure = new InvalidOperationException();
            bool fail = true;
            using var work = new RebarXProject(_project, this, () => fail ? throw failure : DateTimeOffset.Now);
            _pages = _owner.CreatePages(_project, work);
            _pages.Going += place => _events.Add(place.PageOrTabId);
            var old = Blocks;
            Assert.True(Calculate.Place.Press());
            Assert.Equal("schedule", Assert.Single(_events));
            Assert.Same(failure, Assert.Single(_errors));
            Assert.Same(old[1], Blocks[1]);
            var banner = Assert.Single(Schedule.Banners);
            Assert.Equal(("rebarx.schedule.failed", BannerKind.Warning, false, OpenProject.NotWorkedOut),
                (banner.Id, banner.Kind, banner.Stays, banner.Text));
            fail = false;
            Assert.True(Calculate.Place.Press());
            Assert.Empty(Schedule.Banners);
            _pages.StatusChanged += () => _events.Add("status");
            _pages.BodyChanged += _events.Add;
            _pages.Dispose();
            _events.Clear();
            work.Calculate();
            Assert.False(Calculate.Place.Press());
            Assert.Empty(_events);
        }

        // The product of a project whose clock throws while a test says so: a save works its results out by it too.
        private bool _clockFails;

        private Projects ProjectsOf(mbi.platform.modules.IProduct product) =>
            new Projects(new[] { product }, new mbi.project.file.ProjectFiles(), new Sha256(), this, this, () => DateTimeOffset.Now, TimeSpan.Zero);

        private Projects OpenWithTheClock()
        {
            Open();
            _pages.Dispose();
            var projects = ProjectsOf(new RebarXProduct(() => _clockFails ? throw new InvalidOperationException() : DateTimeOffset.Now, RebarX.Tests.SheetFontOfWindows.Read));
            _project = projects.OpenAsync(_project.Path).Result.Project;
            _pages = _owner.CreatePages(_project, _project.Work);
            return projects;
        }

        [Fact]
        public async Task An_old_schedule_whose_calculation_failed_says_both_until_one_succeeds()
        {
            using var projects = OpenWithTheClock();
            var old = Blocks;
            void SaysBoth()
            {
                Assert.Equal(new[] { "rebarx.schedule.old", "rebarx.schedule.failed" }, Schedule.Banners.Select(b => b.Id));
                Assert.Equal(ChangedText, Calculate.Text);
                Assert.Same(old[1], Blocks[1]);
            }
            ChangeCount();
            _clockFails = true;
            Assert.True(Calculate.Place.Press());
            SaysBoth();
            Edit();
            SaysBoth();
            Assert.Equal(FileProblem.None, (await projects.SaveAsync(_project)).Problem);
            SaysBoth();
            _clockFails = false;
            Assert.Equal(FileProblem.None, (await projects.SaveAsync(_project)).Problem);
            Assert.Empty(Schedule.Banners);
            Assert.Equal(CurrentText, Calculate.Text);
            Assert.Equal(2491.7, Blocks[2].Table.TotalRow[1].Number);
        }

        // A save that joins another program's change works the schedule out in a project of its own, so only the edits tell of it.
        [Fact]
        public async Task Schedule_of_a_joined_save_comes_with_the_tables()
        {
            Open();
            using var others = ProjectsOf(_owner.Product);
            var (mine, my) = (_project, _pages);
            _project = (await others.OpenAsync(mine.Path)).Project;
            ChangeCount();
            Assert.Equal(FileProblem.None, (await others.SaveAsync(_project)).Problem);
            (_project, _pages) = (mine, my);
            Edit();
            Assert.Equal(FileProblem.None, (await _projects.SaveAsync(_project)).Problem);
            _events.Clear();
            Assert.NotNull(_project.TakeIn());
            Assert.Single(_events, id => id == "schedule");
            Assert.Empty(Schedule.Banners);
            Assert.Equal(CurrentText, Calculate.Text);
            Assert.Equal(2491.7, Blocks[2].Table.TotalRow[1].Number);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_failed_calculation_is_told_first_and_goes_nowhere_once_closed(bool close)
        {
            using var projects = OpenWithTheClock();
            _pages.Going += place => _events.Add(place.PageOrTabId);
            _pages.StatusChanged += () =>
            {
                _events.Add("banners " + Schedule.Banners.Count);
                if (close) _pages.Dispose();
            };
            _clockFails = true;
            Assert.True(Calculate.Place.Press());
            Assert.Equal(close ? new[] { "banners 1" } : new[] { "banners 1", "schedule" }, _events);
        }

        [Fact]
        public void An_edit_after_calculate_leaves_the_schedule_as_it_is()
        {
            Open();
            ChangeCount();
            Assert.True(Calculate.Place.Press());
            Assert.Equal(4, Blocks.Count);
            _events.Clear();
            Edit();
            Assert.DoesNotContain("schedule", _events);
        }

        private ResultsBody ScheduleBody => Assert.IsType<ResultsBody>(_pages.Body("schedule"));

        // The window draws a Copy button over that table alone, and the other tables of the page have none.
        [Theory]
        [InlineData("01-simple-pile")]
        [InlineData("11-four-sections")]
        [InlineData("12-three-types")]
        [InlineData("16-bundled-bars")]
        [InlineData("18-all-in-metres")]
        [InlineData("21-pairs-change-size")]
        public void The_Copy_button_stands_over_the_bar_bending_schedule_alone(string name)
        {
            Open(name);
            string table = Assert.Single(Blocks, b => b.Title == "Bar bending schedule").Table.Name;
            Assert.Equal(BbsSchedule.TableName, table);
            Assert.Equal(table, ScheduleBody.Copy);
            Assert.Equal(new[] { "Mass by bar size", "Mass by pile type" },
                Blocks.Where(b => b.Table != null && b.Table.Name != table).Select(b => b.Title));
        }

        // An old schedule can be copied as well: the page names its table still, and the banner says that it is old.
        [Fact]
        public void An_old_schedule_keeps_its_Copy_button()
        {
            Open();
            var old = Blocks;
            ChangeCount();
            Assert.Same(old[1], Blocks[1]);
            Assert.Equal(old[1].Table.Name, ScheduleBody.Copy);
            string warning = "The inputs changed since this schedule was calculated.";
            Assert.Equal(warning, Assert.Single(Schedule.Banners).Text);
            Assert.True(Calculate.Place.Press());
            Assert.Equal(BbsSchedule.TableName, ScheduleBody.Copy);
            Assert.NotSame(old[1], Blocks[1]);
        }

        // Where no bar is written, the page shows no schedule to copy and names none. A name that no table has is refused, as
        // Excel's tables are named.
        [Fact]
        public void No_Copy_button_where_the_page_shows_no_schedule()
        {
            Open("18-all-in-metres");
            Assert.Equal(BbsSchedule.TableName, ScheduleBody.Copy);
            DeleteFirst("LongitudinalZones");
            Assert.True(Calculate.Place.Press());
            var body = ScheduleBody;
            Assert.Equal(new[] { "Summary", "Mass by pile type" }, body.Blocks.Select(b => b.Title));
            Assert.Null(body.Copy);
            Assert.Throws<ArgumentException>(() => new ResultsBody(body.Blocks, BbsSchedule.TableName));
            // Whatever its case, a table's name is its own.
            var columns = new[] { new ResultColumn("Member", ResultColumnKind.Text) };
            var table = new ResultTable(BbsSchedule.TableName, columns, Array.Empty<CellValue[]>());
            var named = new ResultsBody(new[] { new ResultBlock("End", table: table) }, "rebarx_bbs");
            Assert.Equal("rebarx_bbs", named.Copy);
        }
    }
}
