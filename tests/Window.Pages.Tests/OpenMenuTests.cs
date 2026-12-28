using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using mbi.platform.projects;
using mbi.window.core;
using mbi.window.pages;
using Platform.Tests.ProjectList;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>The workbooks open in Excel in the menu of Open, and which project the product's button there shows (#1956, sections 4.5 and 8, task 14).</summary>
    public sealed class OpenMenuTests : IDisposable
    {
        private const string Third = @"C:\Jobs\Pier 3.xlsx";

        private readonly Rig _rig = new Rig();
        private readonly MadeUpWindow _window = new MadeUpWindow();
        private readonly MadeUpExcel _excel;
        private readonly ProjectPlaces _places;

        public OpenMenuTests()
        {
            _excel = new MadeUpExcel(_rig.PileX.Format, _rig.Files);
            _places = new ProjectPlaces(_rig.Projects, _window, _excel);
            foreach (string path in new[] { Rig.TowerA, Rig.Ramp, Third }) _rig.Files.Put(path);
        }

        public void Dispose()
        {
            _places.Dispose();
            _rig.Projects.Dispose();
        }

        private string[] Lines() => _places.OpenLines().Select(l => l.Label).ToArray();

        private static ButtonSlot Slot(PageAction line) => new ButtonSlot(ButtonScope.PerProduct, line.Id, null, line.Action);

        // Presses a line, and waits until as many projects are open.
        private void Press(string label, int projects)
        {
            Assert.True(Slot(_places.OpenLines().Single(l => l.Label == label)).Press());
            Until(projects);
        }

        private void Until(int projects) => Assert.True(SpinWait.SpinUntil(() => { _window.Run(); return _places.All.Count == projects && _window.Shown != null; }, TimeSpan.FromSeconds(20)));

        private string[] Files => _places.All.Select(a => a.Project.Path).ToArray();

        [Fact]
        public void The_menu_lists_each_workbook_with_tables_of_a_product_here()
        {
            Assert.Equal(new[] { "Project file…" }, Lines());
            _excel.Opens(Rig.TowerA);
            Assert.Equal(new[] { "Project file…", "Tower A.xlsx" }, Lines());
            _excel.Opens(Rig.Ramp);
            Assert.Equal(new[] { "Project file…", "Tower A.xlsx", "Ramp.xlsx", "Both workbooks open in Excel" }, Lines());

            // Another workbook of the user's is none of ours, and does not count.
            MadeUpExcel.Book other = _excel.Opens(Third);
            other.OtherTables = new[] { "Prices", "Table1" };
            Assert.Equal(new[] { "Project file…", "Tower A.xlsx", "Ramp.xlsx", "Both workbooks open in Excel" }, Lines());

            // One table is enough, whatever its letters.
            other.OtherTables = new[] { "Prices", "PILEX_PILES" };
            Assert.Equal(new[] { "Project file…", "Tower A.xlsx", "Ramp.xlsx", "Pier 3.xlsx", "All 3 workbooks open in Excel" }, Lines());
            Assert.Equal(5, _places.OpenLines().Select(l => l.Id).Distinct().Count());
        }

        [Fact]
        public void A_line_says_so_where_no_open_workbook_is_a_project()
        {
            _excel.Makes().OtherTables = new[] { "Table1" };
            Assert.Equal(new[] { "Project file…", "No PileX project is open in Excel" }, Lines());
            _excel.Opens(Rig.TowerA).OtherTables = new string[0];
            Assert.Equal(new[] { "Project file…", "No PileX project is open in Excel" }, Lines());
            ButtonSlot none = Slot(_places.OpenLines().Last());
            Assert.False(none.Press());
            Assert.Equal("No workbook that is open in Excel holds PileX tables.", none.ReasonText);
            Assert.Empty(_places.All);
        }

        // Such as a new workbook with a sheet of a project copied into it.
        [Fact]
        public void A_workbook_that_has_no_file_here_says_so_in_the_menu_and_at_a_press()
        {
            const string why = "A workbook open in Excel holds PileX tables, but its file is not on this computer. Save it in a folder here, then open it.";
            _excel.InFront = _excel.Makes();
            Assert.Equal(new[] { "Project file…", "A project in Excel has no file here" }, Lines());
            Assert.Equal(why, Slot(_places.OpenLines().Last()).ReasonText);
            _excel.Opens(Rig.Ramp);
            Assert.Equal(new[] { "Project file…", "Ramp.xlsx", "A project in Excel has no file here" }, Lines());

            int told = 0;
            _places.Changed += () => told++;
            _places.Pressed();
            _places.Pressed();
            Assert.Equal((why, 2, 2, 0), (_places.Banners.Single().Text, _window.ShownProjects, told, _places.All.Count));

            // It goes once the user opens another.
            Press("Ramp.xlsx", 1);
            Assert.Empty(_places.Banners);
        }

        // While a cell is typed in there, Excel may not say what a workbook holds. That is not "none".
        [Fact]
        public void While_Excel_is_busy_the_menu_says_that_instead()
        {
            _excel.Opens(Rig.TowerA).NamesNothing = true;
            Assert.Equal(new[] { "Project file…", "Excel is busy" }, Lines());
            _excel.Opens(Rig.Ramp);
            Assert.Equal(new[] { "Project file…", "Ramp.xlsx", "Excel is busy" }, Lines());

            // A project with no file here is told of beside that: it needs another thing of the user.
            _excel.Makes();
            Assert.Equal(new[] { "Project file…", "Ramp.xlsx", "A project in Excel has no file here", "Excel is busy" }, Lines());
            Assert.Equal(4, _places.OpenLines().Select(l => l.Id).Distinct().Count());
            _excel.InFront = (MadeUpExcel.Book)_excel.Find(Rig.TowerA);
            _places.Pressed();
            Assert.Equal((1, 0), (_window.ShownProjects, _places.All.Count));
        }

        // It tells of some of its workbooks, or of none.
        [Fact]
        public void A_list_that_is_not_whole_is_never_told_as_none()
        {
            _excel.TellsNotAll = true;
            Assert.Equal(new[] { "Project file…", "Excel is busy" }, Lines());
            _excel.Makes().OtherTables = new[] { "Table1" };
            Assert.Equal(new[] { "Project file…", "Excel is busy" }, Lines());
        }

        // Its file holds none yet, though the menu lists it: "holds no tables" would be wrong to the user, who sees them there.
        [Fact]
        public void Tables_that_are_only_in_Excel_yet_ask_for_a_save_there()
        {
            _excel.Opens(Rig.TowerA);
            _rig.Files.OpeningProblem = FileProblem.NoTables;
            Assert.True(Slot(_places.OpenLines()[1]).Press());
            Assert.True(SpinWait.SpinUntil(() => { _window.Run(); return _places.Banners.Count == 1; }, TimeSpan.FromSeconds(20)));
            Assert.Equal("The PileX tables of 'Tower A.xlsx' are not saved in its file yet. Save it in Excel, then open it here.", _places.Banners.Single().Text);
        }

        // A CAD program has no workbooks: Open asks for a file by itself.
        [Fact]
        public void Without_a_spreadsheet_program_there_is_no_menu()
        {
            using (var places = new ProjectPlaces(_rig.Projects, new MadeUpWindow())) Assert.Null(places.OpenLines());
        }

        [Fact]
        public void A_line_opens_its_workbooks_project_with_what_it_holds()
        {
            _excel.Opens(Rig.TowerA).Sheets.Type("types", "P1", "Diameter", 777);
            _excel.Opens(Rig.Ramp);
            Press("Tower A.xlsx", 1);
            Assert.Equal(new[] { Rig.TowerA }, Files);
            Assert.True(SpinWait.SpinUntil(() => { _window.Run(); return _places.All[0].Project.Edits.Current.Tables["types"].Rows.Any(r => r["Diameter"].Number == 777); }, TimeSpan.FromSeconds(20)));

            // It is not opened twice, and the other one comes with it.
            Press("Both workbooks open in Excel", 2);
            Assert.Equal(new[] { Rig.Ramp, Rig.TowerA }, Files.OrderBy(f => f));
        }

        [Fact]
        public void The_first_line_asks_for_a_file()
        {
            _window.ToOpen.Enqueue(Rig.Ramp);
            Press("Project file…", 1);
            Assert.Equal(new[] { Rig.Ramp }, Files);
        }

        // ---- The product's button in Excel

        [Fact]
        public void A_press_in_a_projects_workbook_shows_that_project()
        {
            _excel.Opens(Rig.TowerA);
            _excel.InFront = _excel.Opens(Rig.Ramp);
            _places.Pressed();
            Until(1);
            Assert.Equal((Rig.Ramp, Rig.Ramp), (Files.Single(), _window.Shown.Path));

            _excel.InFront = (MadeUpExcel.Book)_excel.Find(Rig.TowerA);
            _places.Pressed();
            Until(2);
            Assert.True(SpinWait.SpinUntil(() => { _window.Run(); return _window.Shown.Path == Rig.TowerA; }, TimeSpan.FromSeconds(20)));

            // It is in the list by now: it only comes to the front.
            _excel.InFront = (MadeUpExcel.Book)_excel.Find(Rig.Ramp);
            _places.Pressed();
            Assert.True(SpinWait.SpinUntil(() => { _window.Run(); return _window.Shown.Path == Rig.Ramp; }, TimeSpan.FromSeconds(20)));
            Assert.Equal(2, _places.All.Count);
        }

        // "You can go on meanwhile": the user did, and has another project in front by the time the slow one is there.
        [Theory]
        [InlineData("press")]
        [InlineData("new")]
        [InlineData("menu")]
        public void What_was_asked_for_last_stays_in_front(string how)
        {
            var late = new Queue<Action>();
            _places.Later = (time, action) => late.Enqueue(action);
            _excel.Opens(Rig.TowerA);
            var held = _rig.Files.HeldOpening = new System.Threading.Tasks.TaskCompletionSource<bool>();
            Assert.True(Slot(_places.OpenLines()[1]).Press());
            _rig.Files.HeldOpening = null;
            _excel.InFront = _excel.Opens(Rig.Ramp);
            if (how == "press") _places.Pressed();
            else if (how == "new") Assert.True(Slot(_places.New).Press());
            else Assert.True(Slot(_places.OpenLines()[2]).Press());
            Until(1);
            OpenProject shown = _window.Shown;
            int shows = _window.Shows;

            late.Dequeue()();
            _window.Run();
            Assert.Contains(_places.Banners, b => b.Text.Contains("takes long to open"));
            held.SetResult(true);
            Settle(2);
            Assert.Equal((shown, shows, 0), (_window.Shown, _window.Shows, _window.ShownProjects));
        }

        // Until so many are open and no file is on its way: the list is told of a project a moment before its opening ends.
        private void Settle(int projects) =>
            Assert.True(SpinWait.SpinUntil(() => { _window.Run(); return _places.All.Count == projects && _places.Banners.Count == 0; }, TimeSpan.FromSeconds(20)));

        // Pressed again while it is on its way: the page that says so shows, though the first press is not the last one any more.
        [Fact]
        public void A_slow_file_that_is_pressed_twice_is_told_of_once_and_shown()
        {
            var late = new Queue<Action>();
            _places.Later = (time, action) => late.Enqueue(action);
            _window.ToOpen.Enqueue(Rig.Ramp);
            Press("Project file…", 1);
            _excel.InFront = _excel.Opens(Rig.TowerA);
            var held = _rig.Files.HeldOpening = new System.Threading.Tasks.TaskCompletionSource<bool>();
            _places.Pressed();
            _places.Pressed();
            while (late.Count > 0) late.Dequeue()();
            _window.Run();
            Assert.Equal((1, 1), (_places.Banners.Count, _window.ShownProjects));
            held.SetResult(true);
            Settle(2);
            Assert.True(SpinWait.SpinUntil(() => { _window.Run(); return _window.Shown.Path == Rig.TowerA; }, TimeSpan.FromSeconds(20)));
        }

        // In any other workbook, or with none, the window shows what it showed last. That workbook is not opened, and nothing is written into it.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_press_anywhere_else_shows_what_was_there(bool hasWorkbook)
        {
            if (hasWorkbook)
            {
                _excel.InFront = _excel.Opens(Third);
                _excel.InFront.OtherTables = new[] { "Prices" };
            }
            _places.Pressed();
            _window.Run();
            Assert.Equal((1, 0), (_window.ShownProjects, _places.All.Count));

            _window.ToOpen.Enqueue(Rig.TowerA);
            Press("Project file…", 1);
            int shows = _window.Shows, pages = _window.ShownProjects;
            _places.Pressed();
            _window.Run();
            Assert.Equal((shows, pages, Rig.TowerA), (_window.Shows, _window.ShownProjects, _window.Shown.Path));
            if (hasWorkbook) Assert.Equal((0, 0), (_excel.InFront.Saves, _excel.InFront.Asked));
        }
    }
}
