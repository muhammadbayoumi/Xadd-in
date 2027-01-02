using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using RebarX.Tests;
using mbi.platform;
using mbi.rebarx.ui.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.project.file;
using mbi.rebarx.pages;
using RebarXPages = mbi.rebarx.ui.RebarXPages;
using mbi.rebarx.project;
using mbi.window.core;
using mbi.window.pages;
using RebarX.UI.Tests;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests : IDisposable, IModuleLog, IValidationScheduler
    {
        private readonly string _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
        private readonly IPagedProduct _owner;
        private readonly Projects _projects;
        private OpenProject _project;
        private bool _holdChecks;
        private IProductPages _pages;
        private readonly List<string> _events = new List<string>();

        public RebarXProductPagesTests()
        {
            _owner = new RebarXPaged(this, SheetFontOfWindows.Read, _export);
            _projects = new Projects(new[] { _owner.Product }, new ProjectFiles(), new Sha256(), this, this, () => DateTimeOffset.Now, TimeSpan.Zero);
        }

        private void Open(string name = "01-simple-pile", bool holdChecks = false)
        {
            _holdChecks = holdChecks;
            if (name == null) _project = _projects.New(_owner.Product);
            else
            {
                string path = Path.Combine(_folder, name + ".xlsx");
                using (var from = GetType().Assembly.GetManifestResourceStream("Cases/" + name + ".xlsx"))
                using (var to = File.Create(path)) from.CopyTo(to);
                _project = _projects.OpenAsync(path).Result.Project;
            }
            _holdChecks = false;
            _pages = _owner.CreatePages(_project, _project.Work);
            _pages.StatusChanged += () => _events.Add("count " + _pages.Content.Page("piles").Count);
            _pages.BodyChanged += _events.Add;
        }

        [Fact]
        public void Every_input_table_names_the_column_help_tab()
        {
            Open("12-three-types");
            foreach (var page in _pages.Content.Groups.SelectMany(g => g.Elements).SelectMany(e => e.Pages))
            {
                _pages.Opened(page.Id);
                if (_pages.Body(page.Id) is not TablesBody body) continue;
                foreach (var part in body.Tables)
                {
                    Assert.Equal(RebarXTabs.HelpId, part.About);
                    var table = part.Schema.TableId;
                    using var session = new TableSession(_project.Edits, part, new EditNumbers(),
                        System.Globalization.NumberFormatInfo.InvariantInfo);
                    foreach (var header in session.Headers)
                    {
                        page.Selection.Select(new PageSelection(table, "new", null, header), SelectionSource.Page);
                        var help = Assert.IsType<FactsBody>(_pages.Body(part.About));
                        Assert.Equal("About · " + header, help.Title);
                        Assert.False(string.IsNullOrWhiteSpace(Assert.Single(help.Sections[0].Facts).Value));
                    }
                }
            }
        }

        private readonly ExportProbe _export = new ExportProbe();

        private sealed class ExportProbe : mbi.rebarx.pages.ISheetExport
        {
            public TaskCompletionSource<FolderResult> Finish = new TaskCompletionSource<FolderResult>();
            public TaskCompletionSource<string> Saving;
            public System.Threading.CancellationToken Token;
            public int Calls;
            public bool Apart;
            public Task<FolderResult> Folder(mbi.rebarx.ui.RebarXSheets sheets, string mark, string projectName, bool apart,
                Action<string> progress, System.Threading.CancellationToken stop)
            {
                Token = stop;
                Calls++;
                Apart = apart;
                Mark = mark;
                Written = sheets;
                progress("12 of 123 files");
                return Finish.Task;
            }
            public Action Expire;
            /// <summary>What happens while the dialog is open, and what was saved; null for a cancel.</summary>
            public Func<string> Dialog = () => "Saved example.pdf.";
            /// <summary>Each export that was asked for: true for CAD.</summary>
            public readonly List<bool> Runs = new List<bool>();
            /// <summary>The time of each status line.</summary>
            public readonly List<Time> Times = new List<Time>();
            public mbi.rebarx.ui.RebarXSheets Written;
            public string Mark;
            private readonly System.Collections.Concurrent.BlockingCollection<Action> _posted =
                new System.Collections.Concurrent.BlockingCollection<Action>();
            public void OnWindow(Action action) => _posted.Add(action);
            public void Complete(FolderResult result)
            {
                Finish.SetResult(result);
                FinishOnWindow();
            }
            public void FinishOnWindow()
            {
                Assert.True(_posted.TryTake(out var action, 10000));
                action();
            }
            public bool Disabled, RefuseSecond;
            public bool Can(mbi.rebarx.ui.RebarXSheets sheets, string mark) => !Disabled && sheets?.SheetOf(mark, out _) != null && !(RefuseSecond && mark == "P2");
            public string WhyNot(mbi.rebarx.ui.RebarXSheets sheets, string mark)
            {
                if (sheets == null) return null;
                sheets.SheetOf(mark, out var reason);
                return reason;
            }

            public Task<string> Run(bool cad, mbi.rebarx.ui.RebarXSheets sheets, string mark, string projectName,
                Action<string> progress, System.Threading.CancellationToken stop)
            {
                Assert.False(stop.IsCancellationRequested);
                Assert.Equal("12-three-types", projectName);
                Written = sheets;
                Mark = mark;
                Token = stop;
                Runs.Add(cad);
                return Saving?.Task ?? Task.FromResult(Dialog());
            }

            public IDisposable After(int milliseconds, Action action)
            {
                Assert.Equal(4000, milliseconds);
                Expire = action;
                var time = new Time();
                Times.Add(time);
                return time;
            }

            public sealed class Time : IDisposable
            {
                public bool IsStopped;
                public void Dispose() => IsStopped = true;
            }
        }

        private static ButtonSlot SlotOf(PageAction a) => new ButtonSlot(ButtonScope.PerProduct, a.Id, null, a.Action);

        [Fact]
        public void One_type_has_no_all_types_and_an_old_project_joins()
        {
            Open();
            _ = Sheets;
            var export = _pages.Content.Page("drawing").Export;
            Assert.Equal("Export P1", export.Label);
            Assert.Equal(new[] { "Export P1", "Export PDF", "Export CAD (DWG + DXF)" }, export.Alternatives.Select(a => a.Label));
            Assert.True(SlotOf(export).Press());
            Assert.Equal("P1", _export.Mark);
            Assert.False(_export.Apart);
            _export.Complete(new FolderResult(9, "Out", "", ""));
            Assert.Equal("Saved 9 files to Out.", _pages.Content.StatusItems.Last().Text);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Folder_blocks_repeat_presses_and_cancels_on_stop_or_disposal(bool close)
        {
            Open("12-three-types");
            Sheets.Choice.Choose("P2");
            _ = Sheets;
            var export = _pages.Content.Page("drawing").Export;
            Assert.Equal(new[] { "Export P2", "Export all pile types", "Export PDF", "Export CAD (DWG + DXF)" },
                export.Alternatives.Select(a => a.Label));
            Assert.True(SlotOf(export.Alternatives[1]).Press());
            Assert.Null(_export.Mark);
            Assert.Equal("An export is running. Wait until it finishes, or select Stop.", Pdf().ReasonText);
            Assert.False(SlotOf(export).Press());
            Assert.All(export.Alternatives, a => Assert.False(SlotOf(a).Press()));
            Assert.Equal(1, _export.Calls);
            Assert.Contains(_pages.Content.StatusItems, i => i.Text == "12 of 123 files");
            if (close) _pages.Dispose();
            else Assert.True(_pages.Content.StatusItems.Single(i => i.Text == "Stop").Place.Press());
            if (!close) Assert.Equal("The export is stopping.", _pages.Content.Status("rebarx.stop").Place.ReasonText);
            Assert.True(_export.Token.IsCancellationRequested);
            _export.Complete(new FolderResult(123, "Out", "", ""));
            // Files that took their places before the Stop are told; a closed window is told nothing.
            Assert.Equal(!close, _pages.Content.StatusItems.Any(i => i.Text == "Saved 123 files to Out."));
        }

        [Fact]
        public void Calculate_and_switching_projects_keep_the_export_with_its_original_read()
        {
            Open("12-three-types");
            Change("Settings", "PDF files", CellValue.FromText("One file for each sheet"));
            using var talk = SettingsWindow(out var sent, out var say);
            say(OpenPage("drawing"));
            Assert.Contains("Export all pile types", sent.Last(m => m.StartsWith("{\"t\":\"frame\"")));
            Assert.True(SlotOf(_pages.Content.Page("drawing").Export).Press());
            Assert.True(_export.Apart);
            var original = _export.Written;
            Edit();
            Assert.True(Calculate.Place.Press());
            var other = _projects.New(_owner.Product);
            using var pages = _owner.CreatePages(other, other.Work);
            talk.Add(new mbi.window.web.FrameProject(other, pages, Array.Empty<string>()));
            Assert.True(talk.Show(other.Key));
            Assert.False(_export.Token.IsCancellationRequested);
            Assert.Same(original, _export.Written);
            _export.Complete(new FolderResult(9, "Out", "", ""));
            Assert.Null(pages.Content.Status("rebarx.saved"));
            Assert.Equal("Saved 9 files to Out.", _pages.Content.Status("rebarx.saved").Text);
        }

        [Fact]
        public void A_long_mark_is_short_only_on_the_button()
        {
            Open();
            const string mark = "North foundation pile 123456789";
            Change("PileTypes", "Type", CellValue.FromText(mark));
            _ = Sheets;
            var export = _pages.Content.Page("drawing").Export;
            Assert.EndsWith("…", export.Label);
            Assert.Equal("Export " + mark, export.Alternatives[0].Label);
        }

        [Fact]
        public void Folder_details_are_readable_above_the_drawing()
        {
            Open();
            _ = Sheets;
            var page = _pages.Content.Page("drawing");
            Assert.True(SlotOf(page.Export).Press());
            const string details = "1 file is still in the folder.";
            _export.Complete(new FolderResult(9, "Out", "", details));
            Assert.Equal("Saved 9 files to Out.", _pages.Content.Status("rebarx.saved").Text);
            Assert.Contains(page.Banners, b => b.Text == details);
            Assert.Equal(ButtonState.Active, SlotOf(page.Export).State);
        }

        [Theory]
        [InlineData(9, false)]
        [InlineData(9, true)]
        [InlineData(0, true)]
        public void Folder_notice_has_the_right_tone_and_stays_closed(int count, bool skip)
        {
            string skipped = skip ? "RebarX skipped P2." : "";
            string kept = count > 0 ? "1 file is still in the folder." : "";
            string details = string.Join(Environment.NewLine, new[] { skipped, kept }.Where(s => s.Length > 0));
            var result = new FolderResult(count, "Out", skipped, kept);
            Open("12-three-types");
            _ = Sheets;
            WindowPage Page() => _pages.Content.Page("drawing");
            Assert.True(SlotOf(Page().Export.Alternatives[1]).Press());
            _export.Complete(result);
            Assert.Equal(count > 0 ? "Saved 9 files to Out." : null, _pages.Content.Status("rebarx.saved")?.Text);
            var notice = Assert.Single(Page().Banners, b => b.Text == details);
            Assert.Equal(skip ? BannerKind.Warning : BannerKind.Info, notice.Kind);
            void Cancelled()
            {
                _export.Finish = new TaskCompletionSource<FolderResult>();
                Assert.True(SlotOf(Page().Export).Press());
                _export.Complete(new FolderResult(0, "Out", "", ""));
            }
            // A cancelled export keeps the notice of the one before, until the user closes it.
            Cancelled();
            Assert.Contains(Page().Banners, b => b.Text == details);
            Assert.True(Page().Close(notice.Id));
            Cancelled();
            _pages.Opened("piles");
            _pages.Opened("drawing");
            _ = Sheets;
            Assert.DoesNotContain(Page().Banners, b => b.Id == notice.Id);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Redrawing(bool refuse)
        {
            Open("12-three-types");
            using var session = Session();
            session.Delete(1, new[] { session.Rows.Last() });
            _export.RefuseSecond = refuse;
            Sheets.Choice.Choose("P2");
            Assert.Equal("P2", Sheets.Choice.Chosen);
            var sheets = ((RebarXProductPages)_pages).Sheets;
            Assert.Equal(2, sheets.Schedule.Types.Count);
            Assert.Equal(!refuse, Pdf().State == ButtonState.Active);
            int made = sheets.Made;
            for (int i = 0; i < 10; i++) _ = Sheets;
            Assert.Equal(made, sheets.Made);
        }

        [Fact]
        public void CancelAfterFolder()
        {
            Open();
            _ = Sheets;
            Assert.True(SlotOf(_pages.Content.Page("drawing").Export).Press());
            _export.Complete(new FolderResult(0, "Bridge", "", ""));
            Assert.Equal("Nothing was exported. The files in Bridge are unchanged.", _pages.Content.Status("rebarx.saved")?.Text);
        }

        private void PressAndWait(ButtonSlot slot)
        {
            int before = _export.Runs.Count;
            Assert.True(slot.Press());
            if (_export.Runs.Count != before) _export.FinishOnWindow();
            WaitForExport(slot);
        }

        private static void WaitForExport(ButtonSlot slot) => Assert.True(slot.Running.Task.Wait(TimeSpan.FromSeconds(10)));

        private ButtonSlot Pdf()
        {
            var pdf = _pages.Content.Page("drawing").Export.Alternatives.Single(a => a.Label == "Export PDF");
            Assert.NotNull(pdf);
            Assert.Equal("Export PDF", pdf.Label);
            Assert.Equal("Export CAD (DWG + DXF)", _pages.Content.Page("drawing").Export.Alternatives.Last().Label);
            Assert.True(pdf.Action.RunsInBackground);
            return new ButtonSlot(ButtonScope.PerProduct, pdf.Id, "file", pdf.Action);
        }

        [Fact]
        public void Export_checks_in_the_pane_make_no_sheet()
        {
            Open();
            foreach (var id in new[] { "pile-types", "cage", "piles" }) Assert.Null(_pages.Content.Page(id).Export);
            var pdf = Pdf();
            for (int i = 0; i < 2; i++)
            {
                Assert.Single(Drawing.Views);
                _ = pdf.State;
                _ = pdf.ReasonText;
                Assert.Equal(0, ((RebarXProductPages)_pages).Sheets.Made);
                Edit();
            }
        }

        private ButtonSlot Cad()
        {
            var cad = _pages.Content.Page("drawing").Export.Alternatives.Last();
            return new ButtonSlot(ButtonScope.PerProduct, cad.Id, "file", cad.Action);
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void Save_job_survives_edits_and_stops_with_the_project(bool cad, bool close)
        {
            Open("12-three-types");
            _ = Sheets;
            var menu = _pages.Content.Page("drawing").Export;
            var press = cad ? Cad() : Pdf();
            _export.Saving = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Assert.True(press.Press());
            var original = _export.Written;
            Assert.Equal("Preparing files…", _pages.Content.Status("rebarx.progress")?.Text);
            Edit();
            _ = Sheets;
            Assert.NotSame(original.Read, ((RebarXProductPages)_pages).Sheets.Read);
            Assert.False(SlotOf(menu).Press());
            Assert.All(menu.Alternatives, a => Assert.False(SlotOf(a).Press()));
            Assert.Equal(new[] { cad }, _export.Runs);
            Assert.Same(original, _export.Written);
            if (close) _pages.Dispose();
            else Assert.True(_pages.Content.Status("rebarx.stop").Place.Press());
            Assert.True(_export.Token.IsCancellationRequested);
            _export.Saving.SetResult("Saved example.");
            _export.FinishOnWindow();
            WaitForExport(press);
            Assert.Equal(close ? null : "Saved example.", _pages.Content.Status("rebarx.saved")?.Text);
            Assert.Equal(close ? ButtonState.Inactive : ButtonState.Active, press.State);
            Assert.Equal(close ? 0 : 1, _export.Times.Count);
        }

        [Fact]
        public void Export_takes_no_press_while_it_asks_and_takes_one_after_a_cancel()
        {
            Open("12-three-types");
            _ = Sheets;
            var told = new List<WindowContent>();
            _pages.ContentChanged += () => told.Add(_pages.Content);
            _export.Dialog = () =>
            {
                Assert.False(Pdf().Press());
                Assert.False(Cad().Press());
                return null;
            };
            PressAndWait(Pdf());
            Assert.Equal(2, told.Count);
            Assert.Equal("Preparing files…", told[0].Status("rebarx.progress").Text);
            Assert.Null(told[1].Status("rebarx.progress"));
            Assert.All(told, c => Assert.Null(c.Status("rebarx.saved")));
            Assert.Empty(_export.Times);
            _export.Dialog = () => "Saved example.dwg.";
            PressAndWait(Cad());
            Assert.Equal(new[] { false, true }, _export.Runs);
        }

        [Fact]
        public void A_window_closed_under_the_dialog_is_not_alive()
        {
            Open("12-three-types");
            _ = Sheets;
            _export.Dialog = () =>
            {
                _pages.Dispose();
                Assert.True(_export.Token.IsCancellationRequested);
                return null;
            };
            PressAndWait(Pdf());
            Assert.False(Pdf().Press());
            Assert.Single(_export.Runs);
        }

        [Fact]
        public void An_edit_at_the_press_that_stops_the_type_asks_nothing_and_the_page_says_why()
        {
            Open("12-three-types");
            Sheets.Choice.Choose("P1");
            _ = Sheets;
            Change("PileTypes", "Diameter", CellValue.FromNumber(100));
            PressAndWait(Pdf());
            Assert.Empty(_export.Runs);
            Assert.Null(Sheets.Shown.Sheet);
            Assert.StartsWith("P1 isn't drawn: ", Sheets.Shown.WhyNone);
            Assert.Equal(Sheets.Shown.WhyNone, Pdf().ReasonText);
            Assert.False(Pdf().Press());
        }

        [Fact]
        public void Export_says_why_where_nothing_can_be_read()
        {
            Open();
            ((RebarXProject)_project.Work).Core.Make = (_, _) => throw new InvalidOperationException();
            Edit();
            _ = Sheets;
            Assert.False(Pdf().Press());
            Assert.Equal("RebarX could not draw the pile types. The log has the cause.", Pdf().ReasonText);
        }

        [Fact]
        public void A_second_export_stops_the_time_of_the_first()
        {
            Open("12-three-types");
            _ = Sheets;
            PressAndWait(Pdf());
            Assert.False(Assert.Single(_export.Times).IsStopped);
            PressAndWait(Pdf());
            Assert.Equal(new[] { true, false }, _export.Times.Select(time => time.IsStopped));
        }

        /// <summary>A type that the drawings leave out: the button gives the page's own reason, and the writer is not asked.</summary>
        [Fact]
        public void Export_of_a_type_that_is_not_drawn_gives_the_reason_of_the_page()
        {
            Open("12-three-types");
            string mark = Sheets.Choice.Chosen;
            Assert.Equal(ButtonState.Active, Pdf().State);
            var row = _project.Edits.Current.Tables[mbi.rebarx.core.PileTables.Types].Rows.Single(r => r.Key == mark);
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(new EditBatch("Type").Set(mbi.rebarx.core.PileTables.Types,
                new RowRef(row.Key, row.SheetRow), "Diameter", CellValue.FromNumber(0))).Status);
            string reason = Sheets.Shown.WhyNone;
            Assert.Equal(mark + " isn't drawn: needs a valid Diameter, Cover and Cage length. Issues says what to change.", reason);
            Assert.Equal(reason, Pdf().ReasonText);
            Assert.False(Pdf().Press());
            Assert.Null(_export.Written);
            var export = _pages.Content.Page("drawing").Export;
            Assert.Equal(reason, SlotOf(export).ReasonText);
            Assert.True(SlotOf(export.Alternatives.Single(a => a.Label == "Export all pile types")).Press());
            Assert.Null(_export.Mark);
            _export.Complete(null);
            // With no type left to draw, the project's export is off too, for the same reason.
            foreach (var other in _project.Edits.Current.Tables[mbi.rebarx.core.PileTables.Types].Rows.Where(r => r.Key != mark).ToArray())
                Assert.Equal(EditStatus.Written, _project.Edits.Submit(new EditBatch("Type").Set(mbi.rebarx.core.PileTables.Types,
                    new RowRef(other.Key, other.SheetRow), "Diameter", CellValue.FromNumber(0))).Status);
            reason = Sheets.Shown.WhyNone;
            var all = SlotOf(_pages.Content.Page("drawing").Export.Alternatives.Single(a => a.Label == "Export all pile types"));
            Assert.Equal(reason, all.ReasonText);
            Assert.False(all.Press());
        }

        [Fact]
        public void Export_explains_a_type_whose_sheet_does_not_compose()
        {
            Open("13-wrong-input");
            var reason = Sheets.Shown.WhyNone;
            Assert.NotEmpty(reason);
            Assert.Equal(reason, Pdf().ReasonText);
            Assert.False(Pdf().Press());
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Export_uses_the_edit_at_press_and_keeps_the_pages_when_the_status_changes(bool close)
        {
            Open("12-three-types");
            Sheets.Choice.Choose("P3");
            Assert.Equal("P3", Sheets.Choice.Chosen);
            var original = _pages.Content;
            var changes = new List<WindowContent>();
            _pages.ContentChanged += () => changes.Add(_pages.Content);
            var pdf = Pdf();
            Assert.Equal(ButtonState.Active, pdf.State);
            Edit();
            PressAndWait(pdf);
            Assert.Equal("P3", _export.Mark);
            Assert.Same(((RebarXProject)_project.Work).Read, _export.Written.Read);
            Assert.Same(((RebarXProductPages)_pages).Sheets, _export.Written);
            Assert.Equal(2, changes.Count);
            Assert.Equal(new[] { "rebarx.calculate", "rebarx.progress", "rebarx.stop", "rebarx.issues" }, changes[0].StatusItems.Select(i => i.Id));
            Assert.Equal(new[] { "rebarx.calculate", "rebarx.issues", "rebarx.saved" }, changes[1].StatusItems.Select(i => i.Id));
            Assert.Equal("Saved example.pdf.", changes[1].StatusItems.Last().Text);
            if (close)
            {
                _pages.Dispose();
                Assert.True(Assert.Single(_export.Times).IsStopped);
            }
            _export.Expire();
            Assert.Equal(close ? 2 : 3, changes.Count);
            if (!close) Assert.Equal(original.StatusItems, _pages.Content.StatusItems);
            Assert.All(changes, content => Assert.Same(original.Page("drawing"), content.Page("drawing")));
        }

        private DrawingBody Drawing => Assert.IsType<DrawingBody>(_pages.Body("rebarx.drawing"));

        private DrawingBody Sheets => Assert.IsType<DrawingBody>(_pages.Body("drawing"));

        [Fact]
        public void Drawing_opens_on_the_main_sheet_and_refreshes_after_an_edit()
        {
            Open();
            var page = _pages.Content.Page("drawing");
            Assert.NotNull(page);
            Assert.Equal(("Drawing", "Output"), (page.Title, page.Section));
            Assert.Null(page.Count);
            Assert.Null(page.OpensWithTab);
            Assert.Single(Drawing.Views);
            Edit();
            Assert.Single(Drawing.Views);
            Assert.Equal(0, ((RebarXProductPages)_pages).Sheets.Made);
            Assert.Equal(new[] { "Sheet 1", "Sheet 2" }, Sheets.Views.Select(v => v.Title));
            Assert.Equal("Sheet 1", Sheets.Shown.Title);
            Assert.Equal("P1", Sheets.Choice.Chosen);
            var sheet = Sheets.Shown.Sheet;
            Assert.NotNull(sheet);
            Assert.Equal(2, ((RebarXProductPages)_pages).Sheets.Made);
            Sheets.Show("Schedule");
            Assert.Equal("Sheet 2", Sheets.Shown.Title);
            Sheets.Show("Elevation");
            Assert.Same(sheet, Sheets.Shown.Sheet);
            Edit();
            Assert.NotSame(sheet, Sheets.Shown.Sheet);
        }

        [Fact]
        public void The_sections_sheet_is_a_press_away()
        {
            Open("11-four-sections");
            Assert.Equal(new[] { "Sheet 1", "Sheet 2", "Sheet 3" }, Sheets.Views.Select(v => v.Title));
            Assert.Equal("Schedule", Sheets.Views.Last().Id);
            _events.Clear();
            Sheets.Show(Sheets.Views[1].Id);
            Assert.Equal("Sheet 2", Sheets.Shown.Title);
            Assert.NotNull(Sheets.Shown.Sheet);
            Assert.Equal("drawing", Assert.Single(_events));
        }

        [Fact]
        public void Choosing_on_the_sheet_also_chooses_on_Cage_and_the_pane()
        {
            Open("12-three-types");
            var first = Sheets.Shown.Sheet;
            Assert.Equal(2, ((RebarXProductPages)_pages).Sheets.Made);
            Sheets.Choice.Choose("P3");
            Assert.Contains("drawing", _events);
            Assert.Equal("P3", Cage.Choice.Chosen);
            Assert.Equal("P3", Drawing.Choice.Chosen);
            Assert.Equal("P3", Sheets.Choice.Chosen);
            Sheets.Choice.Choose("P1");
            Assert.Same(first, Sheets.Shown.Sheet);
        }

        [Fact]
        public void Omitted_types_lead_to_rows_on_the_page_and_issues_in_the_pane()
        {
            Open("13-wrong-input");
            var source = mbi.rebarx.ui.RebarXSheets.Of(((RebarXProject)_project.Work).Read);
            Assert.Null(source.SheetOf("P1", out var why));
            Assert.Equal(why, Sheets.Shown.WhyNone);
            Change("PileTypes", "Diameter", CellValue.FromNumber(0));
            var omitted = mbi.rebarx.ui.RebarXSheets.Of(((RebarXProject)_project.Work).Read).Drawings.LeftOut;
            Assert.NotEmpty(omitted);
            Assert.IsType<FindingsBody>(_pages.Body("rebarx.issues"));
            foreach (var type in omitted)
            {
                var text = PileDrawingBodies.NotDrawnText(type);
                Sheets.Choice.Choose(type.Mark);
                var body = Sheets;
                var place = body.Notes.Single(n => n.Text == body.Shown.WhyNone).GoTo();
                Assert.Equal("pile-types", place.PageOrTabId);
                Assert.Equal(TableEntities.Row("PileTypes", type.Mark), place.Entity);
                if (PileDrawingBodies.HasIssues(type))
                    Assert.Equal("rebarx.issues", Drawing.Notes.Single(n => n.Text == text).GoTo().PageOrTabId);
            }
        }

        [Fact]
        public void Diameter_100_gives_the_reason_in_place_of_the_sheet()
        {
            Open();
            Change("PileTypes", "Diameter", CellValue.FromNumber(100));
            Assert.Null(Sheets.Shown.Sheet);
            Assert.False(string.IsNullOrEmpty(Sheets.Shown.WhyNone));
            Assert.Contains("P1", Sheets.Shown.WhyNone);
        }

        private PageSelection ZoneCell(string table, int index)
        {
            var row = _project.Edits.Current.Tables[table].Rows[index];
            return new PageSelection(table, row.Key, row.SheetRow, "Length");
        }

        [Fact]
        public void Moving_on_Cage_and_leaving_it_updates_only_the_drawing()
        {
            Open("05-two-spiral-pitches");
            _pages.Opened("cage");
            var channel = _pages.Content.Page("cage").Selection;
            channel.Select(ZoneCell("SpiralZones", 0), SelectionSource.Page);
            var first = Drawing;
            _events.Clear();
            channel.Select(ZoneCell("SpiralZones", 1), SelectionSource.Page);
            Assert.Equal("rebarx.drawing", Assert.Single(_events, e => e != "rebarx.details" && e != "rebarx.help"));
            Assert.NotEmpty(Drawing.Marked);
            Assert.NotEqual(first.Marked.ToArray(), Drawing.Marked.ToArray());
            Assert.Same(first.MainPart.Scene, Drawing.MainPart.Scene);
            _events.Clear();
            _pages.Opened("pile-types");
            SelectType("P1");
            // The frame is told too, since the menu's Open this type's cage goes by the row (#2501).
            Assert.Equal("rebarx.drawing", Assert.Single(_events, e => !e.StartsWith("count") && e != "rebarx.details" && e != "rebarx.help"));
            Assert.Empty(Drawing.Marked);
            Assert.Null(Drawing.Picked(first.Marked.First()));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Picking_a_bar_after_a_type_change_shows_its_type_before_returning_the_zone(bool previousBody)
        {
            Open("12-three-types");
            _pages.Opened("cage");
            var cell = ZoneCell("LongitudinalZones", 0);
            _pages.Content.Page("cage").Selection.Select(cell, SelectionSource.Page);
            var first = Drawing;
            var bar = Assert.Single(first.Marked);
            Cage.Choice.Choose("P2");
            Assert.Empty(Drawing.Marked);
            _events.Clear();
            var place = (previousBody ? first : Drawing).Picked(bar);
            Assert.Equal("P1", Cage.Choice.Chosen);
            Assert.Equal("P1", Drawing.Choice.Chosen);
            Assert.Equal(new[] { "cage", "rebarx.drawing" }, _events);
            Assert.Equal(TableEntities.Row(cell.TableId, cell.Key), place.Entity);
        }

        [Fact]
        public void A_spiral_press_returns_the_zone_row_and_leaves_the_column_to_the_window()
        {
            Open("05-two-spiral-pitches");
            var first = ZoneCell("SpiralZones", 0);
            var second = ZoneCell("SpiralZones", 1);
            var sheets = mbi.rebarx.ui.RebarXSheets.Of(((RebarXProject)_project.Work).Read, this);
            var bodies = new PileDrawingBodies();
            DrawingBody At(PageSelection cell) => RebarXTabs.Drawing(sheets, "P1", _ => { }, cage: cell, bodies: bodies);
            var before = At(first);
            var after = At(second);
            Assert.True(sheets.Read.TryZone(second.TableId, 1, out _, out var zone));
            Assert.NotEmpty(after.Marked);
            Assert.Equal(zone.Marks, after.Marked.Select(e => e.Key));
            Assert.NotEqual(before.Marked.ToArray(), after.Marked.ToArray());
            for (int i = 0; i < before.Shown.Parts.Count; i++)
            {
                Assert.Same(before.Shown.Parts[i].Scene, after.Shown.Parts[i].Scene);
                Assert.Same(before.Shown.Parts[i].Viewport, after.Shown.Parts[i].Viewport);
            }
            var bar = after.Marked.First();
            Assert.Equal(PileEntities.Bar, bar.Kind);
            var place = before.Picked(bar);
            Assert.Equal("cage", place.PageOrTabId);
            Assert.Equal(TableEntities.Row(second.TableId, second.Key), place.Entity);
            Assert.Null(after.Picked(new EntityRef(PileEntities.Type, "P1")));
            Assert.Null(after.Picked(default));
            Assert.Null(after.Picked(new EntityRef(PileEntities.Bar, "unknown")));
            Assert.Empty(At(new PageSelection(second.TableId, null, 999)).Marked);
            SelectType("P1");
            Assert.Empty(Drawing.Marked);
            Assert.Null(Drawing.Picked(bar));
        }

        [Fact]
        public void All_seven_rings_share_one_mark_and_go_to_the_first_zone()
        {
            Open("06-two-ring-zones");
            var sheets = mbi.rebarx.ui.RebarXSheets.Of(((RebarXProject)_project.Work).Read, this);
            var body = RebarXTabs.Drawing(sheets, "P1", _ => { }, cage: ZoneCell("RingZones", 1));
            var ring = Assert.Single(body.Marked);
            Assert.Equal(new EntityRef(PileEntities.Bar, "P1-04"), ring);
            Assert.Equal(TableEntities.Row("RingZones", ZoneCell("RingZones", 0).Key), body.Picked(ring).Entity);
        }

        [Fact]
        public void A_longitudinal_bar_ending_at_the_boundary_is_only_in_the_upper_zone()
        {
            Open("03-fewer-bars-below");
            var sheets = mbi.rebarx.ui.RebarXSheets.Of(((RebarXProject)_project.Work).Read, this);
            DrawingBody At(int index) => RebarXTabs.Drawing(sheets, "P1", _ => { }, cage: ZoneCell("LongitudinalZones", index));
            var top = At(0);
            var bottom = At(1);
            Assert.Equal(2, top.Marked.Count);
            var through = Assert.Single(bottom.Marked);
            Assert.Contains(through, top.Marked);
            Assert.Equal(TableEntities.Row("LongitudinalZones", ZoneCell("LongitudinalZones", 0).Key), bottom.Picked(through).Entity);
        }
        private TableSnapshot Piles => _project.Edits.Current.Tables["Piles"];
        private void Edit(string column = "Easting")
        {
            var row = Piles.Rows.First();
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(new EditBatch("Type").Set("Piles",
                new RowRef(row.Key, row.SheetRow), column, CellValue.FromNumber(1005))).Status);
        }

        private static ButtonSlot Slot(PageAction action) =>
            new ButtonSlot(ButtonScope.Fixed, action.Id, action.Glyph, action.Action);

        [Fact]
        public void From_an_empty_cage_to_the_first_type_and_back_to_its_first_zone()
        {
            Open(null);
            var types = _pages.Content.Page("pile-types");
            var cage = _pages.Content.Page("cage");
            Assert.Equal(PageState.Empty, cage.State);
            Assert.Contains("a type comes first", cage.EmptyDetail);
            PagePlace to = null;
            _pages.Going += place => to = place;
            Assert.Equal("Add pile type", cage.EmptyAction?.Label);
            Assert.True(Slot(cage.EmptyAction).Press());
            Assert.Equal(("pile-types", "PileTypes"), (to.PageOrTabId, to.NewRowOf));
            using var session = Session();
            session.Type(1, -1, "Type", "P1");
            session.Type(2, -1, "Diameter", "1200");
            Assert.Empty(types.Banners);
            session.Type(3, -1, "Cage length", "18000");
            var banner = Assert.Single(types.Banners);
            Assert.Equal("P1 has no bars yet. Type its zones in Cage (Ctrl+Enter).", banner.Text);
            var go = Assert.Single(banner.Actions);
            Assert.Equal("Go to Cage", go.Label);
            Assert.True(Slot(go).Press());
            Assert.Equal(("cage", "LongitudinalZones", "P1"), (to.PageOrTabId, to.NewRowOf, Cage.Choice.Chosen));
            using var zones = new TableSession(_project.Edits, Cage.Tables.First(), new EditNumbers(),
                System.Globalization.NumberFormatInfo.InvariantInfo, _project.Findings);
            zones.Type(4, -2, "Length", "18000");
            Assert.Empty(types.Banners);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_lead_and_copy_banners_close_independently(bool closeLead)
        {
            Open(null);
            using var session = Session();
            var page = _pages.Content.Page("pile-types");
            session.Type(1, -1, "Type", "P1");
            session.Type(2, -1, "Diameter", "1200");
            session.Type(3, -1, "Cage length", "18000");
            var lead = Assert.Single(page.Banners);
            page.Show(new PageBanner("rebarx.copied-zones", "Copied", BannerKind.Info));
            Assert.Equal(2, page.Banners.Count);
            Assert.True(page.Close(closeLead ? lead.Id : "rebarx.copied-zones"));
            session.Type(4, -1, "Diameter", "1300");
            Assert.Equal(closeLead ? "Copied" : lead.Text, Assert.Single(page.Banners).Text);
            session.Type(5, -2, "Type", "P2");
            Assert.Equal(!closeLead, page.Banners.Any(b => b.Id == lead.Id));
        }

        [Fact]
        public void The_action_uses_the_ready_type_only_on_an_empty_line()
        {
            Open(null);
            var page = _pages.Content.Page("pile-types");
            var action = Assert.Single(page.OtherActions);
            Assert.Equal("Open this type's cage", action.Label);
            var button = Slot(action);
            Assert.Equal(ConsoleKey.Enter, button.Shortcut.Key);
            Assert.Equal(ConsoleModifiers.Control, button.Shortcut.Modifiers);
            var trips = new List<string>();
            _pages.Going += place => trips.Add(Cage.Choice.Chosen);
            button.Press();
            Assert.Empty(trips);
            using var session = Session();
            session.Type(1, -1, "Type", "P1");
            session.Type(2, -1, "Diameter", "1200");
            session.Type(3, -1, "Cage length", "18000");
            Assert.True(button.Press());
            session.Type(4, -2, "Diameter", "1000");
            page.Selection.Select(new PageSelection("PileTypes", null, session.SheetRowOf(-2)), SelectionSource.Page);
            Assert.False(button.Press());
            Assert.Equal("This row has no name yet.", button.ReasonText);
            session.Type(5, -2, "Type", "102");
            SelectType("102");
            Cage.Choice.Choose("P1");
            Assert.True(button.Press());
            Assert.Equal(new[] { "P1", "102" }, trips);
        }

        [Fact]
        public void The_menu_opens_the_first_cell_of_the_selected_types_first_zone()
        {
            Open("12-three-types");
            SelectType("P2");
            Cage.Choice.Choose("P1");
            PagePlace to = null;
            _pages.Going += place => to = place;
            Assert.True(Slot(Assert.Single(_pages.Content.Page("pile-types").OtherActions)).Press());
            Assert.Equal(("cage", "P2"), (to.PageOrTabId, Cage.Choice.Chosen));
            Assert.Equal(mbi.platform.TableEntities.Cell("LongitudinalZones", ZonesFor("LongitudinalZones", "P2").First().Key, "Type"), to.Entity);
        }

        // A row written whole at once: nothing is copied for it, as a row that is named in the table copies the zones of the one before.
        private void WholeType(string name)
        {
            var types = _project.Edits.Current.Tables["PileTypes"];
            Write(new EditBatch("Add").InsertRow("PileTypes", types.BodyRowCount, new Dictionary<string, CellValue>
            {
                ["Type"] = CellValue.FromText(name), ["Diameter"] = CellValue.FromNumber(1200), ["Cage length"] = CellValue.FromNumber(18000)
            }));
        }

        [Fact]
        public void A_type_with_no_longitudinal_zone_goes_to_the_new_row_beside_other_types_zones()
        {
            Open("12-three-types");
            WholeType("P4");
            SelectType("P4");
            PagePlace to = null;
            _pages.Going += place => to = place;
            Assert.True(Slot(Assert.Single(_pages.Content.Page("pile-types").OtherActions)).Press());
            Assert.Equal(("cage", "LongitudinalZones", "P4"), (to.PageOrTabId, to.NewRowOf, Cage.Choice.Chosen));
        }

        [Fact]
        public void A_read_only_project_is_not_led_to_its_cage()
        {
            Open(null);
            WholeType("P1");
            Assert.Single(_pages.Content.Page("pile-types").Banners);
            _project.Edits.ReadOnly = true;
            using var pages = _owner.CreatePages(_project, _project.Work);
            Assert.Empty(pages.Content.Page("pile-types").Banners);
        }

        [Fact]
        public void The_banner_follows_the_name_of_the_ready_type()
        {
            Open(null);
            WholeType("P1");
            Rename("P1", "P9");
            var banner = Assert.Single(_pages.Content.Page("pile-types").Banners);
            Assert.StartsWith("P9 has no bars yet.", banner.Text);
            Assert.True(Slot(Assert.Single(banner.Actions)).Press());
            Assert.Equal("P9", Cage.Choice.Chosen);
        }

        // The menu's row is on or off by the row of the cursor, so the frame is drawn again when it moves.
        [Fact]
        public void The_frame_is_told_when_the_cursor_moves_on_pile_types_alone()
        {
            Open("12-three-types");
            SelectType("P1");
            _events.Clear();
            SelectType("P3");
            Assert.Single(_events, e => e.StartsWith("count"));
            _events.Clear();
            _pages.Content.Page("piles").Selection.Select(PileCell("P-08"), SelectionSource.Page);
            Assert.DoesNotContain(_events, e => e.StartsWith("count"));
        }

        [Fact]
        public void After_the_banner_opens_cage_another_cell_of_the_same_row_selects_its_type_again()
        {
            Open(null);
            _pages.Opened("pile-types");
            using var session = Session();
            session.Type(1, -1, "Type", "P1");
            session.Type(2, -1, "Diameter", "1200");
            session.Type(3, -1, "Cage length", "18000");
            session.Type(4, -2, "Type", "P2");
            SelectType("P2");
            Assert.Equal("P2", Cage.Choice.Chosen);
            var banner = Assert.Single(_pages.Content.Page("pile-types").Banners);
            Assert.True(Slot(Assert.Single(banner.Actions)).Press());
            _pages.Opened("cage");
            Assert.Equal("P1", Cage.Choice.Chosen);
            _pages.Opened("pile-types");
            SelectType("P2", column: "Diameter");
            Assert.Equal("P2", Cage.Choice.Chosen);
            Assert.Equal("P2", Drawing.Choice.Chosen);
        }

        [Fact]
        public void Removed_type_points_to_the_first_affected_pile_until_undo_or_close()
        {
            Open("12-three-types");
            Change("Piles", "Type", CellValue.FromText("P9"));
            using var session = Session();
            var page = _pages.Content.Page("pile-types");
            session.Delete(1, new[] { session.Rows.Last() });
            var banner = Assert.Single(page.Banners);
            Assert.Equal("P3 is removed. 2 piles in Piles still use it. Give them another type.", banner.Text);
            var go = Assert.Single(banner.Actions);
            Assert.Equal("Go to Piles", go.Label);
            PagePlace to = null;
            _pages.Going += place => to = place;
            Assert.True(Slot(go).Press());
            Assert.Equal(("piles", TableEntities.Cell("Piles", "P-09", "Type")), (to.PageOrTabId, to.Entity));
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Empty(page.Banners);
            Assert.Equal(EditStatus.Written, _project.Edits.Redo().Status);
            Assert.True(page.Close(Assert.Single(page.Banners).Id));
            Change("Piles", "Easting", CellValue.FromNumber(1010));
            Assert.Empty(page.Banners);
        }

        [Theory]
        [InlineData(1, 0, null)]
        [InlineData(1, 1, "P3 is removed. 1 pile in Piles still uses it. Give it another type.")]
        [InlineData(2, 1, "2 types are removed. 1 pile in Piles still uses one of them. Give it another type.")]
        [InlineData(3, 5, "3 types are removed. 5 piles in Piles still use them. Give them other types.")]
        public void Removed_types_report_only_piles_that_lost_a_type(int types, int piles, string expected)
        {
            Open("12-three-types");
            var batch = new EditBatch("Keep the last piles");
            foreach (var row in Piles.Rows.Reverse().Skip(piles))
                batch.DeleteRow("Piles", Ref(row));
            Write(batch);
            using var session = Session();
            session.Delete(1, session.Rows.Reverse().Take(types).ToArray());
            Assert.Equal(expected, _pages.Content.Page("pile-types").Banners.SingleOrDefault()?.Text);
        }

        [Fact]
        public void Removed_type_gives_way_to_the_next_copy()
        {
            Open("12-three-types");
            using var session = Session();
            session.Delete(1, new[] { session.Rows.Last() });
            session.Type(2, session.Add(), "Type", "P4");
            Assert.StartsWith("P4 starts with P2", Assert.Single(_pages.Content.Page("pile-types").Banners).Text);
        }

        [Theory]
        [InlineData("")]
        [InlineData(" p1 ")]
        public void Removed_type_without_a_unique_name_says_nothing(string name)
        {
            Open();
            var page = _pages.Content.Page("pile-types");
            var core = ((RebarXProject)_project.Work).Core;
            var banner = new PileTypesBody.RemovalBanner();
            var before = Sheet.Read(mbi.rebarx.ui.RebarXTables.PileTypes, Sheet.Row(name, 800), Sheet.Row("P1"));
            banner.Check(page, before, false, core, null);
            banner.Check(page, _project.Edits.Current.Tables["PileTypes"], true, core, null);
            Assert.Empty(page.Banners);
        }

        [Fact]
        public void Removed_type_replaces_the_previous_notice()
        {
            Open("12-three-types");
            using var session = Session();
            session.Delete(1, new[] { session.Rows.Last() });
            session.Delete(2, new[] { session.Rows.Last() });
            Assert.Equal("P2 is removed. 4 piles in Piles still use it. Give them another type.",
                Assert.Single(_pages.Content.Page("pile-types").Banners).Text);
        }

        [Fact]
        public void Removed_type_whose_first_pile_has_no_name_still_leads_to_Piles()
        {
            Open("12-three-types");
            Write(new EditBatch("No name").InsertRow("Piles", 0, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P3") }));
            using var session = Session();
            session.Delete(1, new[] { session.Rows.Last() });
            var go = Assert.Single(Assert.Single(_pages.Content.Page("pile-types").Banners).Actions);
            PagePlace to = null;
            _pages.Going += place => to = place;
            Assert.True(Slot(go).Press());
            Assert.Equal("piles", to.PageOrTabId);
        }

        [Fact]
        public void Removing_an_unused_type_leaves_the_notice_of_a_used_one()
        {
            Open("12-three-types");
            using var session = Session();
            session.Type(1, session.Add(), "Type", "P8");
            session.Delete(2, new[] { session.Rows.ElementAt(1) });
            string text = Assert.Single(_pages.Content.Page("pile-types").Banners).Text;
            Assert.StartsWith("P2 is removed.", text);
            session.Delete(3, new[] { session.Rows.Last() });
            Assert.Equal(text, Assert.Single(_pages.Content.Page("pile-types").Banners).Text);
        }

        [Fact]
        public void Removed_type_does_not_end_the_lead_to_Cage()
        {
            Open("12-three-types");
            var none = new EditBatch("No zones");
            foreach (var id in ZoneIds)
                foreach (var row in _project.Edits.Current.Tables[id].Rows.Reverse()) none.DeleteRow(id, Ref(row));
            Write(none);
            var page = _pages.Content.Page("pile-types");
            Assert.Contains(page.Banners, b => b.Id == mbi.rebarx.ui.RebarXWords.CageNextId);
            using var session = Session();
            session.Delete(1, new[] { session.Rows.Last() });
            Assert.Contains(page.Banners, b => b.Id == mbi.rebarx.ui.RebarXWords.RemovedTypesId);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal(mbi.rebarx.ui.RebarXWords.CageNextId, Assert.Single(page.Banners).Id);
        }

        [Fact]
        public void Undone_new_type_that_a_pile_names_says_so()
        {
            Open("12-three-types");
            Change("Piles", "Type", CellValue.FromText("P4"));
            using var session = Session();
            session.Type(1, session.Add(), "Type", "P4");
            while (_project.Edits.Current.Tables["PileTypes"].Rows.Count > 3) Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal("P4 is removed. 1 pile in Piles still uses it. Give it another type.",
                Assert.Single(_pages.Content.Page("pile-types").Banners).Text);
        }

        [Fact]
        public void Only_a_written_copy_announces_its_source()
        {
            Open("12-three-types");
            using var session = Session();
            var page = _pages.Content.Page("pile-types");
            int id = session.Add();
            session.Type(1, id, "Diameter", "1300");
            Assert.Empty(page.Banners);
            session.Type(2, id, "Type", "P4");
            var banner = Assert.Single(page.Banners);
            Assert.Equal("P4 starts with P3's bars and zones. Change them in Cage.", banner.Text);
            Assert.Equal(BannerKind.Info, banner.Kind);
            Assert.Empty(banner.Actions);
            Assert.True(page.Close(banner.Id));
            session.Type(3, session.Add(), "Type", "P5");
            Assert.StartsWith("P5 starts with P4", Assert.Single(page.Banners).Text);
            session.Type(4, -1, "Type", "P6");
            Assert.Empty(page.Banners);
        }

        [Fact]
        public void Pile_types_opens_first_with_drawing()
        {
            Open();
            var group = Assert.Single(_pages.Content.Groups);
            Assert.Equal(("RebarX", "rebarx"), (group.Title, group.Glyph));
            var pages = Assert.Single(group.Elements).Pages;
            var work = (RebarXProject)_project.Work;
            var offered = new ProductPage[] { new PileTypesPage(work), new CagePage(work, this, _ => { }), new PilesPage(work), new PileCapsPage(), new TitleBlockPage() };
            Assert.Equal(offered.Where(p => p.Offered).Select(p => p.Id).Concat(new[] { "schedule", "drawing", "settings" }), pages.Select(p => p.Id));
            var types = pages.First();
            Assert.Equal(("pile-types", "Input", (int?)1, "rebarx.drawing"), (types.Id, types.Section, types.Count, types.OpensWithTab));
            var page = pages.Single(p => p.Id == "piles");
            Assert.Equal(("piles", "Input", (int?)4, "rebarx.drawing"), (page.Id, page.Section, page.Count, page.OpensWithTab));
            Assert.Equal(new[] { "Drawing", "Properties", "Help", "Issues" }, _pages.Content.Tabs.Select(t => t.Title));
            Assert.Single(Assert.IsType<TablesBody>(_pages.Body("piles")).Tables);
            Assert.Throws<ArgumentException>(() => _pages.Body("rebarx.plan"));
            Assert.Equal(new[] { "Plan", "Elevation", "Sections", "Head and toe" },
                Drawing.Shown.Parts.Select(part => part.GroupTitle).Distinct());
            _pages.Opened("piles");
            Assert.Equal(Drawing.Shown.Parts[0].Group, Drawing.FirstGroup);
            Assert.StartsWith("Elevation", Drawing.MainPart.Caption);
            Assert.True(Drawing.Shown.Parts.Count >= 2);
        }

        [Fact]
        public void Only_a_table_of_a_page_of_this_window_has_a_place()
        {
            Open();
            Assert.Equal("piles", _pages.PlaceOf("Piles", Piles.Rows.First()).PageOrTabId);
            Assert.Equal("pile-types", _pages.PlaceOf("PileTypes", null).PageOrTabId);
            foreach (var schema in mbi.rebarx.ui.RebarXTables.All)
            {
                var id = RebarXPages.SectionOf(schema.TableId);
                var expected = id == null ? null : _pages.Content.Page(id)?.Id;
                Assert.Equal(expected, _pages.PlaceOf(schema.TableId, null)?.PageOrTabId);
            }
            Assert.Null(_pages.PlaceOf("unknown", null));
        }

        [Fact]
        public void Only_a_move_replaces_the_plan()
        {
            Open();
            var before = Drawing.Shown.Parts[0].Scene;
            Edit();
            Assert.Equal(new[] { "count 4", "rebarx.drawing", "drawing", "rebarx.details", "rebarx.help", "pile-types", "cage" }, _events);
            var moved = Drawing.Shown.Parts[0].Scene;
            Assert.NotSame(before, moved);
            Edit("Cut-off");
            Assert.Same(moved, Drawing.Shown.Parts[0].Scene);
        }

        // The sheets are made once for a reading of the tables, and again for the next one.
        [Fact]
        public void The_drawing_is_made_anew_after_an_edit_and_only_then()
        {
            Open();
            var before = Drawing.MainPart.Scene;
            Assert.Same(before, Drawing.MainPart.Scene);
            mbi.platform.drawing.Viewport[] Ends() => Drawing.Shown.Parts.Where(p => p.Group == "ends").Select(p => p.Viewport).ToArray();
            var ends = Ends();
            Assert.Equal(2, ends.Length);
            Assert.All(ends.Zip(Ends(), (a, b) => (a, b)), pair => Assert.Same(pair.a, pair.b));
            Edit("Cut-off");
            Assert.NotSame(before, Drawing.MainPart.Scene);
            Assert.All(ends.Zip(Ends(), (a, b) => (a, b)), pair => Assert.NotSame(pair.a, pair.b));
            Change("PileCaps", "Thickness", CellValue.FromNumber(1700));
            Assert.Contains(Ends()[0].Scene.Layers.SelectMany(l => l.Primitives).OfType<mbi.platform.drawing.Dimension>(), d => d.Text == "1700");
        }

        [Theory]
        [InlineData("pile-types")]
        [InlineData("cage")]
        [InlineData("pile-caps")]
        [InlineData("title-block")]
        public void The_tab_opens_at_the_pages_own_drawing(string page)
        {
            Open();
            _pages.Opened(page);
            foreach (var (next, group) in new[] { ("piles", "plan"), (page, "elevation") })
            {
                _events.Clear();
                _pages.Opened(next);
                Assert.Single(_events, e => e == "rebarx.drawing");
                Assert.Equal(group, Drawing.FirstGroup);
            }
        }

        [Fact]
        public void A_pile_of_another_type_tells_the_tab_once_and_is_marked_at_the_press()
        {
            Open("12-three-types");
            _pages.Opened("piles");
            var rows = new[] { "P1", "P2" }.Select(type => Piles.Rows.First(r => r["Type"].Text == type)).ToArray();
            var channel = _pages.Content.Page("piles").Selection;
            void Select(RowSnapshot row) => channel.Select(new PageSelection("Piles", row.Key, row.SheetRow), SelectionSource.Page);
            Select(rows[0]);
            _events.Clear();
            Select(rows[1]);
            Assert.Single(_events, e => e == "rebarx.drawing");
            // Before the cursor lands, the mark is on the pile pressed, and first: a crowded plan names the first.
            var pressed = TableEntities.Row("Piles", rows[0].Key);
            Assert.Equal("piles", Drawing.Picked(pressed).PageOrTabId);
            Assert.Equal(pressed, Drawing.Marked.First());
            _pages.Opened("cage");
            _pages.Content.Page("cage").Selection.Select(ZoneCell("LongitudinalZones", 0), SelectionSource.Page);
            Assert.Equal(pressed.Kind, Drawing.Marked.First().Kind);
            Assert.True(Drawing.Marked.Count > 1);
        }

        [Fact]
        public void The_types_lines_come_before_the_plans()
        {
            Open("12-three-types");
            Change("PileTypes", "Diameter", CellValue.FromNumber(0));
            Change("Piles", "Easting", CellValue.Empty);
            Assert.Equal(new[] { "Not drawn", "Not on the plan" }, Drawing.Notes.Select(n => n.Text.Split(':')[0]));
            Assert.Equal(new[] { "rebarx.issues", "piles" }, Drawing.Notes.Select(n => n.GoTo().PageOrTabId));
        }

        [Fact]
        public void Status_has_the_new_count()
        {
            Open();
            _project.Edits.Submit(new EditBatch("Add").InsertRow("Piles", Piles.BodyRowCount,
                new Dictionary<string, CellValue> { [Piles.Headers[0]] = CellValue.FromText("P-99") }));
            Assert.Equal("count 5", _events.First());
        }

        [Fact]
        public void The_choice_survives_an_edit()
        {
            Open("12-three-types");
            Assert.Equal("P1", Drawing.Choice.Chosen);
            Drawing.Choice.Choose("P3");
            Assert.Equal(new[] { "cage", "rebarx.drawing" }, _events);
            Edit();
            Assert.Equal("P3", Drawing.Choice.Chosen);
        }

        [Fact]
        public void Opening_piles_marks_the_first_pile_without_changing_the_drawing()
        {
            Open("12-three-types");
            Drawing.Choice.Choose("P3");
            var channel = _pages.Content.Page("piles").Selection;
            var row = Piles.Rows.First();
            var cell = new PageSelection("Piles", row.Key, row.SheetRow, "Easting");
            channel.Select(cell, SelectionSource.Opened);
            Assert.EndsWith("/" + row.Key, Assert.Single(Drawing.Marked).ToString());
            Assert.Equal("P3", Drawing.Choice.Chosen);
            Edit();
            Assert.Equal("P3", Drawing.Choice.Chosen);
            channel.Select(cell, SelectionSource.Page);
            Assert.Equal("P1", Drawing.Choice.Chosen);
        }

        private void SelectType(string mark, SelectionSource source = SelectionSource.Page, string column = "Type")
        {
            var row = _project.Edits.Current.Tables["PileTypes"].Rows.Single(r => r.Key == mark);
            _pages.Content.Page("pile-types").Selection.Select(new PageSelection("PileTypes", row.Key, row.SheetRow, column), source);
        }

        [Theory]
        [InlineData(true, "P1")]
        [InlineData(false, "P3")]
        public void An_edit_follows_only_the_last_selection(bool typesLast, string expected)
        {
            Open("12-three-types");
            if (!typesLast) SelectType("P1");
            var pile = Piles.Rows.First(r => r["Type"].ToString() == "P3");
            _pages.Content.Page("piles").Selection.Select(new PageSelection("Piles", pile.Key, pile.SheetRow, "Type"), SelectionSource.Page);
            if (typesLast) SelectType("P1");
            Change("PileTypes", "Diameter", CellValue.FromNumber(1250));
            Assert.Equal(expected, Drawing.Choice.Chosen);
        }

        // Piles picks from the names of types and caps, so it is told again when one of them changes, and not for a zone.
        [Theory]
        [InlineData("PileTypes", "Diameter", true)]
        [InlineData("PileCaps", "Thickness", true)]
        [InlineData("RingZones", "Length", false)]
        public void Piles_is_told_again_when_its_lists_can_have_changed(string table, string column, bool told)
        {
            Open();
            Change(table, column, CellValue.FromNumber(1250));
            Assert.Equal(told, _events.Contains("piles"));
        }

        private FactsBody Details => Assert.IsType<FactsBody>(_pages.Body("rebarx.details"));
        private FactsBody Help => Assert.IsType<FactsBody>(_pages.Body("rebarx.help"));
        private FindingsBody Issues => Assert.IsType<FindingsBody>(_pages.Body("rebarx.issues"));

        [Fact]
        public void Every_page_has_words_for_both_tabs()
        {
            Open();
            foreach (var page in _pages.Content.Groups.SelectMany(g => g.Elements).SelectMany(e => e.Pages))
            {
                _pages.Opened(page.Id);
                Assert.True(Details.None != null || Details.Sections.Count > 0, page.Id);
                bool table = new[] { "pile-types", "cage", "piles", "pile-caps", "title-block", "settings" }.Contains(page.Id);
                Assert.Equal(table ? null : "Open Pile types, Cage, Piles, Pile caps or Title block to read about its columns.", Help.None);
            }
        }

        [Fact]
        public void Only_an_opened_page_and_the_open_cursor_change_both_tabs()
        {
            Open();
            _pages.Opened("cage");
            Assert.Equal(new[] { "rebarx.details", "rebarx.help", "rebarx.drawing" }, _events);
            _events.Clear();
            _pages.Opened("cage");
            _pages.Body("cage");
            _ = Drawing;
            _ = Issues;
            Assert.Empty(_events);
            var cage = _pages.Content.Page("cage").Selection;
            cage.Select(ZoneCell("SpiralZones", 0), SelectionSource.Page);
            Assert.Contains("rebarx.details", _events);
            Assert.Contains("rebarx.help", _events);
            Assert.Equal("Spiral zone 1 · P1", Details.Title);
            Assert.Equal("About · Length", Help.Title);
            var before = Details.Sections.SelectMany(s => s.Facts).Select(f => f.Value).ToArray();
            Change("SpiralZones", "Pitch", CellValue.FromNumber(125));
            Assert.Contains("rebarx.details", _events);
            Assert.NotEqual(before, Details.Sections.SelectMany(s => s.Facts).Select(f => f.Value).ToArray());
            cage.Select(ZoneCell("RingZones", 0), SelectionSource.Page);
            Assert.Equal("Ring zone 1 · P1", Details.Title);
            _events.Clear();
            _pages.Content.Page("piles").Selection.Select(PileCell("P-01"), SelectionSource.Page);
            Assert.DoesNotContain("rebarx.details", _events);
            Assert.DoesNotContain("rebarx.help", _events);
            _pages.Opened("piles");
            Assert.Equal("Pile P-01", Details.Title);
            Assert.Equal("About · Easting", Help.Title);
            _pages.Opened("cage");
            Assert.Equal("Ring zone 1 · P1", Details.Title);
            _pages.Opened("pile-types");
            Assert.Equal("Select a pile type to see its properties.", Details.None);
            Assert.StartsWith("About · ", Help.Title);
            _pages.Opened("drawing");
            Assert.Equal("Open Pile types, Cage, Piles, Pile caps or Title block to read about its columns.", Help.None);
            Assert.Equal("Select a row in Pile types, Cage, Piles, Pile caps, or Title block to see its properties.", Details.None);
        }

        [Theory]
        [InlineData("01-simple-pile", 33, 0)]
        [InlineData("13-wrong-input", 35, 0)]
        [InlineData("16-bundled-bars", 36, 3)]
        public void Status_counts_only_errors_and_warnings_and_opens_issues(string file, int warnings, int infos)
        {
            Open(file, holdChecks: true);
            var item = _pages.Content.StatusItems.Last();
            Assert.Equal(new[] { "rebarx.calculate", "rebarx.issues" }, _pages.Content.StatusItems.Select(i => i.Id));
            Assert.Equal(("rebarx.issues", "rebarx.issues"), (item.Id, item.OpensTab));
            Assert.Equal(("Checking for issues…", StatusTone.Neutral), (item.Text, item.Tone));
            _project.Check();
            Assert.Equal((warnings + " warnings", StatusTone.Warning), (item.Text, item.Tone));
            var ordered = mbi.platform.window.FindingRows.Ordered(_project.Findings.Current);
            Assert.Equal(infos, ordered.Count(f => f.Severity == Severity.Info));
            Assert.All(ordered.Skip(warnings), f => Assert.Equal(Severity.Info, f.Severity));
            if (file == "13-wrong-input")
            {
                var first = ordered.First();
                Assert.Equal("P1's cage is 9 mm long, shorter than the pile is wide, 1,200 mm.", first.Title);
                var place = Issues.GoTo(first);
                Assert.Equal("pile-types", place.PageOrTabId);
                Assert.Equal(TableEntities.Cell("PileTypes", "P1", "Cage length"), place.Entity);
            }
            Assert.Single(_events);
            Edit();
            _events.Clear();
            _project.Check();
            Assert.Empty(_events);
        }

        [Fact]
        public void Issues_use_the_windows_pages_and_the_subjects_own_cell()
        {
            Open("12-three-types");
            var body = Issues;
            Finding At(EntityRef cell) => new Finding("Z-09", Severity.Warning, "Title", null, null, new[] { cell }, null, null);
            var settings = mbi.rebarx.ui.RebarXTables.Settings.TableId;
            Assert.True(body.Options.CanGoTo(At(TableEntities.Table(settings))));
            Assert.True(body.GoTo(At(TableEntities.Column(settings, "Missing column"))).Entity.IsEmpty);
            Assert.Equal(TableEntities.Column(settings, "Cover"), body.GoTo(At(TableEntities.Cell(settings, "", "Cover"))).Entity);
            var cell = TableEntities.Cell("RingZones", "p3\u001F1", "Spacing");
            var issue = At(cell);
            Assert.True(body.Options.CanGoTo(issue));
            var place = body.GoTo(issue);
            Assert.Equal(("cage", cell), (place.PageOrTabId, place.Entity));
            Assert.Equal("P3", Drawing.Choice.Chosen);
            Assert.Equal("cage", body.GoTo(At(TableEntities.Row("RingZones", "gone"))).PageOrTabId);
            var batch = new EditBatch("Delete types");
            foreach (var row in _project.Edits.Current.Tables["PileTypes"].Rows.Reverse())
                batch.DeleteRow("PileTypes", Ref(row));
            Write(batch);
            Assert.Equal("Cage shows its zones once Pile types holds a type. Add one, then choose the issue again.",
                body.Unreached(issue, mbi.platform.window.TableGoTo.NotThisTable));
        }

        [Fact]
        public void The_pane_opens_the_collision_and_the_page_keeps_the_type()
        {
            Open("12-three-types");
            var row = _project.Edits.Current.Tables["PileTypes"].Rows.Single(r => r.Key == "P2");
            Write(new EditBatch("Type").Set("PileTypes", Ref(row), "Cover", CellValue.FromNumber(450)));
            _project.Check();
            const string text = "Not drawn: P2 (bars run into each other)";
            var place = Drawing.Notes.Single(n => n.Text == text).GoTo();
            Assert.Equal("rebarx.issues", place.PageOrTabId);
            Assert.Equal("P2 has no room for its cage: its bars run into each other.", place.Finding.Title);
            Sheets.Choice.Choose("P2");
            const string reason = "P2 isn't drawn: its bars run into each other. Issues says what to change.";
            Assert.Equal(reason, Sheets.Shown.WhyNone);
            Assert.Equal(TableEntities.Row("PileTypes", "P2"), Sheets.Notes.Single(n => n.Text == reason).GoTo().Entity);
            Sheets.Choice.Choose("P3");
            Assert.NotNull(Sheets.Shown.Sheet);
            Assert.DoesNotContain(Sheets.Notes, n => n.Text.Contains("drawn"));
        }

        [Fact]
        public void Two_missing_sizes_open_the_first_in_list_order()
        {
            Open();
            Change("PileTypes", "Diameter", CellValue.FromNumber(0));
            Change("PileTypes", "Cage length", CellValue.FromNumber(0));
            _project.Check();
            var sizes = mbi.platform.window.FindingRows.Ordered(_project.Findings.Current)
                .Where(mbi.rebarx.ui.RebarXIssues.WhatStops("P1").ElementAt(1)).ToArray();
            Assert.Equal(2, sizes.Length);
            var note = Drawing.Notes.Single(n => n.Text.StartsWith("Not drawn: P1"));
            Assert.Same(sizes[0], note.GoTo().Finding);
        }

        private PageSelection PileCell(string name)
        {
            var row = Piles.Rows.Single(r => r.Key == name);
            return new PageSelection("Piles", row.Key, row.SheetRow, "Easting");
        }

        // The window keeps each page's cursor, and tells nothing when Piles is opened again at the same cell.
        [Fact]
        public void The_plan_marks_the_pile_again_after_a_visit_to_types()
        {
            Open("12-three-types");
            var piles = _pages.Content.Page("piles").Selection;
            piles.Select(PileCell("P-08"), SelectionSource.Page);
            SelectType("P1", SelectionSource.Opened);
            SelectType("P3");
            Assert.False(piles.Select(PileCell("P-08"), SelectionSource.Page));
            Assert.EndsWith("/P-08", Assert.Single(Drawing.Marked).ToString());
            Edit();
            Assert.EndsWith("/P-08", Assert.Single(Drawing.Marked).ToString());
            Assert.Equal("P3", Drawing.Choice.Chosen);
        }

        // RebarX hears of an edit before the window has told it the row's new place (#2627).
        [Fact]
        public void A_chosen_drawing_stays_when_a_pile_above_is_deleted()
        {
            Open("12-three-types");
            var piles = _pages.Content.Page("piles").Selection;
            piles.Select(PileCell("P-08"), SelectionSource.Page);
            Drawing.Choice.Choose("P1");
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(new EditBatch("Delete").DeleteRow("Piles", Ref(Piles.Rows.First()))).Status);
            Assert.Equal("P1", Drawing.Choice.Chosen);
            piles.Select(PileCell("P-08"), SelectionSource.Page);
            Assert.Equal("P1", Drawing.Choice.Chosen);
            Assert.EndsWith("/P-08", Assert.Single(Drawing.Marked).ToString());
        }

        [Fact]
        public void The_drawing_follows_the_pile_s_own_type_and_waits_for_its_new_name()
        {
            Open("12-three-types");
            var piles = _pages.Content.Page("piles").Selection;
            piles.Select(PileCell("P-08"), SelectionSource.Page);
            void Set(params (string Column, string Text)[] values)
            {
                var row = Ref(Piles.Rows.Single(r => r.SheetRow == piles.Current.SheetRow));
                var batch = new EditBatch("Type");
                foreach (var (column, text) in values) batch.Set("Piles", row, column, CellValue.FromText(text));
                Assert.Equal(EditStatus.Written, _project.Edits.Submit(batch).Status);
            }
            Set(("Type", "P3"));
            Assert.Equal("P3", Drawing.Choice.Chosen);
            Set(("Pile", "P-88"), ("Type", "P1"));
            Assert.Equal("P3", Drawing.Choice.Chosen);
            piles.Select(PileCell("P-88"), SelectionSource.Page);
            Assert.Equal("P1", Drawing.Choice.Chosen);
        }

        [Fact]
        public void Opening_types_leaves_the_drawing_until_the_cell_is_pressed()
        {
            Open("12-three-types");
            Drawing.Choice.Choose("P3");
            SelectType("P1", SelectionSource.Opened);
            Assert.Equal("P3", Drawing.Choice.Chosen);
            Edit();
            Assert.Equal("P3", Drawing.Choice.Chosen);
            SelectType("P1");
            Assert.Equal("P1", Drawing.Choice.Chosen);
            SelectType("P2");
            Drawing.Choice.Choose("P3");
            SelectType("P2", column: "Diameter");
            Assert.Equal("P3", Drawing.Choice.Chosen);
        }

        [Fact]
        public void A_plan_without_types_keeps_the_other_three_places()
        {
            Open(null);
            Write(new EditBatch("Pile").InsertRow("Piles", 0, new Dictionary<string, CellValue>
            {
                ["Pile"] = CellValue.FromText("A"), ["Easting"] = CellValue.FromNumber(1), ["Northing"] = CellValue.FromNumber(2)
            }));
            var parts = Drawing.Shown.Parts;
            Assert.Equal(4, parts.Count);
            Assert.NotNull(parts[0].Scene);
            Assert.All(parts.Skip(1), part => Assert.Equal("Nothing to draw yet.", part.Words));
        }

        [Fact]
        public void Empty_project()
        {
            Open(null);
            Assert.Empty(Drawing.Shown.Parts);
            Assert.Equal("Nothing to draw yet.", Drawing.Shown.WhyNone);
        }

        [Fact]
        public void Failed_core()
        {
            Open();
            ((RebarXProject)_project.Work).Core.Make = (_, _) => throw new InvalidOperationException();
            Edit();
            const string failure = "RebarX could not draw the pile types. The log has the cause.";
            Assert.Equal(failure, Drawing.Shown.WhyNone);
            Assert.Equal(failure, CageLine().Line.Last().Words);
            Assert.Contains("RebarX could not work out the results (InvalidOperationException).", _warnings);
        }

        [Fact]
        public void Typing_sets_and_clears_the_row()
        {
            Open();
            var work = (RebarXProject)_project.Work;
            _pages.Typing(new TypedRow("Piles", 3));
            Assert.Equal(("Piles", 3), (work.Typed.TableId, work.Typed.SheetRow));
            _pages.Typing(null);
            Assert.Null(work.Typed);
        }

        [Fact]
        public void The_mark_goes_with_a_pile_that_gets_another_name_and_ends_with_the_pages()
        {
            Open();
            var channel = _pages.Content.Page("piles").Selection;
            var row = Piles.Rows.First();
            channel.Select(new PageSelection("Piles", row.Key, row.SheetRow, "Easting"), SelectionSource.Page);
            string marked = Assert.Single(Drawing.Marked).ToString();
            Assert.EndsWith("/" + row.Key, marked);
            _project.Edits.Submit(new EditBatch("Rename").Set("Piles", new RowRef(row.Key, row.SheetRow), Piles.Headers[0], CellValue.FromText("P-77")));
            Assert.EndsWith("/P-77", Assert.Single(Drawing.Marked).ToString());
            _pages.Dispose();
            _events.Clear();
            channel.Select(null, SelectionSource.Page);
            Assert.Empty(_events);
        }

        [Fact]
        public void Disposal_stops_notifications()
        {
            Open(holdChecks: true);
            _pages.Dispose();
            Edit();
            _project.Check();
            Assert.Empty(_events);
        }

        public void Dispose()
        {
            _pages?.Dispose();
            _projects.Dispose();
            Directory.Delete(_folder, true);
        }

        public IDisposable After(TimeSpan delay, Action action) => null;
        public Task<T> Background<T>(Func<Task<T>> work) => _holdChecks && typeof(T) == typeof(FindingSet) ? new TaskCompletionSource<T>().Task : work();
        public void Info(string message) { }
        private readonly List<string> _warnings = new List<string>();
        public void Warning(string message) => _warnings.Add(message);
        public void Error(string message, Exception exception) => _errors.Add(exception);
    }
}
