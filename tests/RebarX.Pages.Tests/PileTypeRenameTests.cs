using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.projects;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.window.pages;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        private string[] TypeNames(string table) =>
            _project.Edits.Current.Tables[table].Rows.Select(r => r["Type"].Text).ToArray();

        [Theory]
        [InlineData("P9")]
        [InlineData("p3")]
        public void Window_rename_follows_every_reference_and_back(string name)
        {
            Open("12-three-types");
            Cage.Choice.Choose("P3");
            var tables = ZoneIds.Concat(new[] { "Piles", "PileTypes" }).ToArray();
            foreach (var table in tables.Where(t => t != "PileTypes"))
            {
                var row = _project.Edits.Current.Tables[table].Rows.First(r => r["Type"].Text == "P3");
                Write(new EditBatch("Spacing").Set(table, Ref(row), "Type", CellValue.FromText(" p3 ")));
            }
            var before = tables.ToDictionary(t => t, TypeNames);
            using var types = Session();
            int id = types.Rows.Last();
            var headers = new[] { "Pile count", "Mass", "Checks" };
            var results = headers.Select(h => Cell(types, h, id).Text).ToArray();
            void Check(bool renamed)
            {
                Assert.Equal(renamed ? name : "P3", Cage.Choice.Chosen);
                foreach (var table in tables)
                    Assert.Equal(before[table].Select(t => renamed && (t == "P3" || t == " p3 ") ? name : t), TypeNames(table));
                Assert.Equal(results, headers.Select(h => Cell(types, h, id).Text));
            }
            types.Type(1, id, "Type", name);
            Check(true);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Check(false);
            Assert.Equal(EditStatus.Written, _project.Edits.Redo().Status);
            Check(true);
        }

        [Fact]
        public void A_copy_named_after_its_source_was_renamed_finds_the_same_zones()
        {
            Open("12-three-types");
            using var types = Session();
            int source = types.Rows.Last();
            int copy = types.Add();
            types.Type(1, source, "Type", "P9");
            types.Type(2, copy, "Type", "P4");
            foreach (string table in ZoneIds)
            {
                Assert.Empty(ZonesFor(table, "P3"));
                Assert.Single(ZonesFor(table, "P9"));
                Assert.Single(ZonesFor(table, "P4"));
            }
            Assert.Contains(_pages.Content.Page("pile-types").Banners, b => b.Text.StartsWith("P4 starts with P9"));
        }

        [Fact]
        public void Window_rename_never_combines_two_cages_even_with_different_zone_numbers()
        {
            Open("12-three-types");
            Rename("P2", "P8");
            var row = ZonesFor("LongitudinalZones", "P2").Single();
            Write(new EditBatch("Number").Set("LongitudinalZones", Ref(row), "No.", CellValue.FromNumber(99)));
            foreach (var table in new[] { "SpiralZones", "RingZones" })
                Write(new EditBatch("Delete").DeleteRow(table, Ref(ZonesFor(table, "P2").Single())));
            using var types = Session();
            types.Type(1, types.Rows.First(), "Type", "P2");
            Assert.Equal(CellState.Refused, Cell(types, "Type").State);
            Assert.Equal("There are still zones named P2 in Longitudinal zones, from an earlier type. Type another name.", types.States[types.Rows.First()].Reason ?? Cell(types, "Type").Reason);
            Assert.Single(ZonesFor("LongitudinalZones", "P2"));
            Assert.Single(ZonesFor("LongitudinalZones", "P1"));
        }

        [Fact]
        public void Window_rename_keeps_four_piles_and_their_mass()
        {
            Open();
            using var types = Session();
            types.Type(1, types.Rows.First(), "Type", "P9");
            Assert.Equal("4", Cell(types, "Pile count").Text);
            Results(types, "700.0", "2800.0", "OK");
        }

        [Theory]
        [InlineData("P2", "P1")]
        [InlineData("P7", "P8")]
        public void Window_rename_paste_uses_each_original_name(string first, string second)
        {
            Open("12-three-types");
            var before = ZoneIds.Append("Piles").ToDictionary(t => t, TypeNames);
            using var types = Session();
            types.Paste(1, types.Rows.Take(2).ToArray(), new[] { "Type" }, new CopiedText(first + "\n" + second, null, false, false));
            foreach (var table in before)
                Assert.Equal(table.Value.Select(t => t == "P1" ? first : t == "P2" ? second : t), TypeNames(table.Key));
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            foreach (var table in before) Assert.Equal(table.Value, TypeNames(table.Key));
        }

        [Theory]
        [InlineData("clear")]
        [InlineData("fill")]
        [InlineData("duplicate")]
        [InlineData("blank")]
        public void Window_rename_empty_or_repeated_names_move_nothing(string how)
        {
            Open("12-three-types");
            var before = ZoneIds.Append("Piles").ToDictionary(t => t, TypeNames);
            using var types = Session();
            if (how == "clear") types.Clear(1, types.Rows.Select(id => (id, "Type")).ToArray());
            else if (how == "fill") types.Fill(1, types.Rows, new[] { "Type" });
            else types.Type(1, types.Rows.First(), "Type", how == "blank" ? "" : " p2 ");
            Assert.Equal(new[] { "P1", "P2", "P3" }, TypeNames("PileTypes"));
            foreach (var table in before) Assert.Equal(table.Value, TypeNames(table.Key));
        }

        [Theory]
        [InlineData("P9")]
        [InlineData("p3")]
        public void Window_rename_keeps_draft_and_refused_zone_value(string name)
        {
            Open("12-three-types");
            Cage.Choice.Choose("P3");
            using var zones = Zones(0);
            int row = zones.Rows.First();
            zones.Type(1, row, "Length", "abc");
            zones.Draft(-1, "Length", "11.");
            using var types = Session();
            types.Type(1, types.Rows.Last(), "Type", name);
            Assert.Equal("11.", zones.Open.Text);
            Assert.Equal(name, zones.DraftChoiceOf(-1));
            Assert.Contains(row, zones.Rows);
            Assert.Equal(CellState.Refused, Cell(zones, "Length", row).State);
            Assert.Equal("abc", Cell(zones, "Length", row).Text);
            zones.Type(2, -1, "Length", "1150");
            Assert.Equal(name, _project.Edits.Current.Tables["LongitudinalZones"].Rows.Single(r => r["Length"].Number == 1150)["Type"].Text);
        }

        [Fact]
        public async Task Renaming_P3_keeps_the_refused_spiral_reachable_until_corrected_and_saved()
        {
            Open("12-three-types");
            Cage.Choice.Choose("P3");
            using var zones = Zones(1);
            int row = Assert.Single(zones.Rows);
            zones.Type(1, row, "Length", "ab");
            using var types = Session();
            types.Type(1, types.Rows.Last(), "Type", "P9");
            Assert.Contains("ab", zones.WhyNotFinished);
            Assert.Equal("P9", Cage.Choice.Chosen);
            Assert.Equal("ab", Cell(zones, "Length", row).Text);
            zones.Type(2, row, "Length", "8900");
            Assert.Null(zones.WhyNotFinished);
            Assert.Equal(FileProblem.None, (await _projects.SaveAsync(_project)).Problem);
            using var other = ProjectsOf(_owner.Product);
            var saved = (await other.OpenAsync(_project.Path)).Project;
            Assert.Equal(8900, saved.Edits.Current.Tables["SpiralZones"].Rows.Single(r => r["Type"].Text == "P9")["Length"].Number);
        }

        [Fact]
        public async Task A_file_join_takes_in_only_the_rename_the_file_made()
        {
            Open("12-three-types");
            var before = ZoneIds.Append("Piles").ToDictionary(t => t, TypeNames);
            using var other = ProjectsOf(_owner.Product);
            var file = (await other.OpenAsync(_project.Path)).Project;
            var row = file.Edits.Current.Tables["PileTypes"].Rows.Last();
            var edit = new EditBatch("Rename").Set("PileTypes", Ref(row), "Type", CellValue.FromText("P9"));
            Assert.Equal(EditStatus.Written, file.Edits.Submit(edit).Status);
            Assert.Equal(FileProblem.None, (await other.SaveAsync(file)).Problem);
            Change("PileTypes", "Diameter", CellValue.FromNumber(1100));
            Assert.Equal(FileProblem.None, (await _projects.SaveAsync(_project)).Problem);
            Assert.NotNull(_project.TakeIn());
            Assert.Contains("P9", TypeNames("PileTypes"));
            foreach (var table in before) Assert.Equal(table.Value, TypeNames(table.Key));
        }

        // The tables are told of it together, so no page ever sees the new name without its zones.
        [Fact]
        public void Window_rename_never_says_that_the_type_has_no_bars()
        {
            Open("12-three-types");
            using var types = Session();
            var said = new List<string>();
            void Look() => said.AddRange(_pages.Content.Page("pile-types").Banners.Select(b => b.Text));
            _project.Edits.ModelChanged += (s, e) => Look();
            _pages.StatusChanged += Look;
            types.Type(1, types.Rows.Last(), "Type", "P9");
            _project.Edits.Undo();
            _project.Edits.Redo();
            Assert.Empty(said);
        }

        [Fact]
        public void Window_rename_does_not_take_zones_from_an_empty_name()
        {
            Open("12-three-types");
            using var types = Session();
            types.Type(1, -1, "Diameter", "1200");
            var before = ZoneIds.Append("Piles").ToDictionary(t => t, TypeNames);
            types.Type(2, -1, "Type", "P9");
            Assert.Contains("P9", TypeNames("PileTypes"));
            foreach (var table in before) Assert.Equal(table.Value, TypeNames(table.Key));
        }

        [Fact]
        public void Outside_window_rename_and_undo_do_not_rewrite_references()
        {
            Open("12-three-types");
            var before = ZoneIds.Append("Piles").ToDictionary(t => t, TypeNames);
            Rename("P3", "P9");
            foreach (var table in before) Assert.Equal(table.Value, TypeNames(table.Key));
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            foreach (var table in before) Assert.Equal(table.Value, TypeNames(table.Key));
        }
    }
}
