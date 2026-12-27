using System;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.projects;
using mbi.window.core;
using mbi.window.pages;
using Platform.Tests.ProjectList;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>The start page and the page of the projects (#1956, section 7, pictures 01, 03, 12, 18 and 19): New, Open, and the list. Held to the real list of projects.</summary>
    public sealed class ProjectsPageTests : IDisposable
    {
        private Rig _rig;
        private MadeUpWindow _window;
        private ProjectPlaces _places;
        private Action _timePasses;

        public ProjectsPageTests() => Program(null);

        private void Program(Rig before)
        {
            _rig = new Rig(before);
            _window = new MadeUpWindow();
            _places = new ProjectPlaces(_rig.Projects, _window) { Later = (time, action) => _timePasses = action };
        }

        public void Dispose()
        {
            _places.Dispose();
            _rig.Projects.Dispose();
        }

        private static void Press(PageAction action) => Assert.True(new ButtonSlot(ButtonScope.PerProduct, action.Id, action.Glyph, action.Action).Press(), action.Label);

        // The list tells of an opening first, unless the file is open here already, and the answer comes last.
        private void Open(string path, int posts = 2)
        {
            _window.ToOpen.Enqueue(path);
            _window.RunAfter(() => Press(_places.Open), posts);
        }

        private string Says => string.Join(" / ", _places.Banners.Select(b => b.Text));

        [Fact]
        public void With_no_project_the_page_says_how_to_begin()
        {
            StartBody start = _places.Start;
            Assert.Equal(("Start or open a project", null, "Each project is saved as one .xlsx file. Anything else you add to that file is not kept."), (start.Title, start.Text, start.Notice));
            Assert.Equal(new[] { ("New project", true), ("Open…", false) }, start.Actions.Select(a => (a.Label, a.IsMain)));
            Assert.Equal((new ButtonShortcut(ConsoleKey.N, ConsoleModifiers.Control), new ButtonShortcut(ConsoleKey.O, ConsoleModifiers.Control)), (_places.New.Action.Shortcut, _places.Open.Action.Shortcut));
            Assert.Empty(_places.Rows);

            Press(start.Actions[0]);
            Assert.Null(_places.Start);
            Assert.Equal((_places.All.Single().Project, "Project 1"), (_window.Shown, _places.All.Single().Title));
            Press(_places.New);
            Assert.Equal((_places.All[1].Project, "Project 2"), (_window.Shown, _places.All[1].Title));
        }

        [Fact]
        public void The_list_has_a_row_for_each_project()
        {
            _rig.Files.Put(Rig.TowerA);
            Open(Rig.TowerA);
            Press(_places.New);
            _places.All[0].Project.Add("P9");
            _window.Run();
            Assert.Equal(new[] { "Project", "Product", "File", "State" }, ProjectRow.Headers);
            Assert.Equal(new[] { "Tower A|PileX|" + Rig.TowerA + "|Unsaved changes", "Project 1|PileX||Not saved yet" }, _places.Rows.Select(r => string.Join("|", r.Cells)));
            Assert.Equal(_places.All.Select(a => a.Project.Key), _places.Rows.Select(r => r.Key));

            _places.Rows[0].Show();
            Assert.Same(_places.All[0].Project, _window.Shown);
            Press(_places.Rows[1].Close);
            Assert.Equal("Tower A", _places.Rows.Single().Cells[0]);
            Assert.Equal("Tower A / Pile types", _places.TitleOf(_places.All[0].Project, "Pile types"));
        }

        [Fact]
        public void A_product_that_cannot_begin_a_project_is_told_and_nothing_breaks()
        {
            _rig.PileX.Opening = () => throw new InvalidOperationException("No table.");
            Press(_places.New);
            Assert.Equal(("A new PileX project could not be made. The reason is in the Log Viewer.", 1), (Says, _window.ShownProjects));
            Assert.Contains(_rig.Logged, l => l.Contains("No table."));
            Assert.NotNull(_places.Start);

            Press(_places.New);
            Assert.Equal(("", "Project 1"), (Says, _places.All.Single().Title));
        }

        [Fact]
        public void A_file_is_opened_and_shown_and_one_that_is_open_is_shown_again()
        {
            _rig.Files.Put(Rig.TowerA);
            Open(Rig.TowerA);
            OpenProject one = _places.All.Single().Project;
            Assert.Same(one, _window.Shown);
            Press(_places.New);
            _window.Run();
            Open(Rig.TowerA, 1);
            Assert.Equal((one, 2), (_window.Shown, _places.All.Count));
        }

        [Fact]
        public void No_file_named_opens_nothing()
        {
            Open(null, 0);
            Assert.Equal((null, 0, ""), (_window.Shown, _window.ShownProjects, Says));
        }

        [Fact]
        public void A_file_that_is_no_project_says_why_until_another_one_opens()
        {
            Open(@"C:\Jobs\Budget.xlsx");
            Assert.Equal(("It is gone.", BannerKind.Warning, 1), (Says, _places.Banners.Single().Kind, _window.ShownProjects));
            _rig.Files.Put(Rig.TowerA);
            Open(Rig.TowerA);
            Assert.Equal("", Says);

            Open(@"C:\Jobs\Budget.xlsx");
            _places.Dismiss(ProjectPlaces.NotOpenedId);
            Assert.Equal("", Says);
        }

        [Fact]
        public void A_file_that_takes_long_says_so_and_another_one_can_be_opened_meanwhile()
        {
            _rig.Files.Put(Rig.TowerA);
            _rig.Files.Put(Rig.Ramp);
            var held = _rig.Files.HeldOpening = new TaskCompletionSource<bool>();
            _window.ToOpen.Enqueue(Rig.TowerA);
            Press(_places.Open);
            Assert.Equal("", Says);
            _timePasses();
            _window.Run();
            Assert.Equal(("'Tower A.xlsx' takes long to open. It is shown once it is read.", BannerKind.Info), (Says, _places.Banners.Single().Kind));

            _rig.Files.HeldOpening = null;
            Open(Rig.Ramp);
            Assert.Equal("Ramp", _places.All.Single().Title);
            _window.RunAfter(() => held.SetResult(true), 2);
            Assert.Equal(("", 2, "Tower A"), (Says, _places.All.Count, _window.Shown.Name));
        }

        [Fact]
        public void A_file_that_was_quick_says_nothing()
        {
            _rig.Files.Put(Rig.TowerA);
            var held = _rig.Files.HeldOpening = new TaskCompletionSource<bool>();
            _window.ToOpen.Enqueue(Rig.TowerA);
            Press(_places.Open);
            _window.RunAfter(() => held.SetResult(true), 2);
            _timePasses();
            _window.Run();
            Assert.Equal("", Says);
        }

        // The program ends with unsaved work in so many projects, and another one begins.
        private void ProgramEnds(params string[] paths)
        {
            foreach (string path in paths) _rig.Opened(path).Add("P9");
            _rig.CopyTimePasses();
            Program(_rig);
        }

        [Fact]
        public void The_work_that_comes_back_is_shown_as_the_window_begins()
        {
            ProgramEnds(Rig.TowerA, Rig.Ramp);
            _window.RunAfter(_places.Begin, 3);
            Assert.Equal(2, _places.All.Count);
            Assert.Same(_places.All[0].Project, _window.Shown);

            // Once.
            _window.Shown = null;
            _places.All[0].Project.Add("P10");
            _rig.Projects.New(_rig.PileX);
            _window.Run();
            Assert.Null(_window.Shown);
        }

        [Fact]
        public void It_takes_no_ones_place_that_was_opened_before_it()
        {
            ProgramEnds(Rig.TowerA);
            Press(_places.New);
            OpenProject mine = _window.Shown;
            _window.RunAfter(_places.Begin, 2);
            Assert.Equal((2, mine), (_places.All.Count, _window.Shown));
        }

        [Fact]
        public void With_nothing_to_come_back_the_page_stays()
        {
            _window.RunAfter(_places.Begin, 1);
            Assert.Null(_window.Shown);
            Press(_places.New);
            _window.Shown = null;
            _window.Run();
            Assert.Null(_window.Shown);
        }

        [Fact]
        public void As_the_window_closes_every_project_does()
        {
            Press(_places.New);
            Press(_places.New);
            bool? closed = null;
            _places.CloseAll(isClosed => closed = isClosed);
            Assert.True(closed);
            Assert.NotNull(_places.Start);
        }
    }
}
