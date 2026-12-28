using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.core;
using mbi.window.pages;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        private TableSnapshot Caps => _project.Edits.Current.Tables["PileCaps"];

        private TableSession CapSession()
        {
            var part = Assert.Single(Assert.IsType<TablesBody>(_pages.Body("pile-caps")).Tables);
            Assert.Same(RebarXTables.PileCaps, part.Schema);
            return new TableSession(_project.Edits, part, new EditNumbers(), NumberFormatInfo.InvariantInfo, _project.Findings);
        }

        [Fact]
        public void Pile_caps_follows_Piles_without_switching_tabs()
        {
            Open();
            var pages = _pages.Content.Groups.Single().Elements.Single().Pages;
            var page = pages.SkipWhile(p => p.Id != "piles").Skip(1).First();
            Assert.Equal(("pile-caps", "Pile caps", (int?)1), (page.Id, page.Title, page.Count));
            Assert.Null(page.OpensWithTab);
            using var caps = CapSession();
            Assert.Equal("PC1", Cell(caps, "Cap").Text);
            Assert.Equal(Assert.Single(Caps.Rows).SheetRow, caps.SheetRowOf(caps.Rows.First()));
        }

        [Fact]
        public void Selecting_a_cap_keeps_the_chosen_drawing()
        {
            Open("12-three-types");
            Drawing.Choice.Choose("P3");
            var row = Caps.Rows.First();
            _pages.Content.Page("pile-caps").Selection.Select(
                new PageSelection("PileCaps", row.Key, row.SheetRow, "Thickness"), SelectionSource.Opened);
            Assert.Equal("P3", Drawing.Choice.Chosen);
        }

        [Fact]
        public void Renaming_a_cap_changes_the_list_and_leaves_piles_as_typed()
        {
            Open();
            var batch = new EditBatch("Rename").Set("PileCaps", Ref(Caps.Rows.Single()), "Cap", CellValue.FromText("C1"));
            foreach (var row in Piles.Rows) batch.Set("Piles", Ref(row), "Cap", CellValue.FromText("C1"));
            Write(batch);
            using var caps = CapSession();
            _events.Clear();
            caps.Type(1, caps.Rows.First(), "Cap", "C9");
            Assert.Contains("piles", _events);
            var piles = Assert.Single(Assert.IsType<TablesBody>(_pages.Body("piles")).Tables);
            var list = piles.Lists.Single(l => l.Header == "Cap");
            Assert.Equal(new[] { "C9" }, list.Items);
            using var session = new TableSession(_project.Edits, piles, new EditNumbers(), NumberFormatInfo.InvariantInfo, _project.Findings);
            Assert.All(session.Rows, row =>
            {
                var cap = Cell(session, "Cap", row);
                Assert.Equal("C1", cap.Text);
                Assert.Contains("C1 is not a pile cap in Pile caps.", cap.Mark.Message);
            });
        }

        [Fact]
        public void Typing_thickness_refreshes_the_drawing_and_undo_has_a_page()
        {
            Open("14-thin-cap");
            using var caps = CapSession();
            using var types = Session();
            var work = (RebarXProject)_project.Work;
            Assert.Contains(work.Read.Schedule.Issues, i => i.RuleId == "C-05");
            Results(types, "700.0", "2800.0", "2 warnings");
            var before = Drawing.Shown.Parts.First().Scene;
            var original = Caps.Rows.Single()["Thickness"];
            caps.Type(1, caps.Rows.First(), "Thickness", "1,500.00");
            Assert.Equal(CellValue.FromNumber(1500), Caps.Rows.Single()["Thickness"]);
            Assert.Contains("pile-types", _events);
            Assert.DoesNotContain(work.Read.Schedule.Issues, i => i.RuleId == "C-05");
            Results(types, "700.0", "2800.0", "1 warning");
            Assert.Contains("rebarx.drawing", _events);
            Assert.NotSame(before, Drawing.Shown.Parts.First().Scene);
            _pages.Content.Page("piles").Selection.Select(new PageSelection("Piles", Piles.Rows.First().Key,
                Piles.Rows.First().SheetRow, "Cap"), SelectionSource.Opened);
            _project.Edits.Undo();
            Assert.Equal(original, Caps.Rows.Single()["Thickness"]);
            Assert.Equal("pile-caps", _pages.PlaceOf("PileCaps", Caps.Rows.Single()).PageOrTabId);
        }

        [Fact]
        public void Empty_caps_have_no_values_to_copy()
        {
            Open(null);
            using var caps = CapSession();
            Assert.Equal(0, _pages.Content.Page("pile-caps").Count);
            var added = caps.Add();
            Assert.All(caps.CellsOf(added), cell => Assert.Empty(cell.Opens));
        }

        [Fact]
        public void Two_thicknesses_name_the_one_drawn()
        {
            Open();
            Write(new EditBatch("Add").InsertRow("PileCaps", Caps.BodyRowCount,
                new Dictionary<string, CellValue> { ["Cap"] = CellValue.FromText("C2"), ["Thickness"] = CellValue.FromNumber(1800) }));
            Assert.Equal(2, _pages.Content.Page("pile-caps").Count);
            Change("Piles", "Cap", CellValue.FromText("C2"));
            var issue = Assert.Single(((RebarXProject)_project.Work).Read.Schedule.Issues, i => i.RuleId == "C-04");
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out _, out var detail));
            Assert.Contains("The drawings show 1,500 mm", detail);
        }

        [Fact]
        public void Add_copies_thickness_only()
        {
            Open();
            using var caps = CapSession();
            var thickness = Cell(caps, "Thickness").Text;
            Assert.NotEmpty(thickness);
            var added = caps.Add();
            Assert.Equal("", Cell(caps, "Cap", added).Text);
            Assert.Equal(thickness, Cell(caps, "Thickness", added).Text);
        }
    }
}
