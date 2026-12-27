using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.projects;
using Xunit;

namespace Platform.Tests.ProjectList
{
    /// <summary>
    /// Rows that get names others had, and what a save that joined knows of them after it (#1956, section 4.3): types and piles numbered anew, and a
    /// zone put in at the top. The other program changes the file twice, and its second change finds its row.
    /// </summary>
    public class SaveJoinNamesTests
    {
        private const string Types = "P1 600 150; P2 700 200", Zones = "P1 1 10; P1 2 20; P2 1 30", Piles = "K1 P1 -1; K2 P1 -2; K3 P2 -3";
        private readonly PileX _product = new PileX(format: ProjectQuestionTests.Format);
        private readonly Rig _rig;
        private OpenProject _project;

        public SaveJoinNamesTests()
        {
            _rig = new Rig(_product);
            Excel();
            _project = _rig.Opened();
        }

        private void Excel(string types = Types, string zones = Zones, string piles = Piles, string questions = null) =>
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(new[]
            {
                ProjectJoinTests.Table("types", types, "Type", "Diameter", "Pitch"), ProjectJoinTests.Table("zones", zones, "Type", "No.", "Length"), ProjectJoinTests.Table("piles", piles, "Mark", "Type", "Level"),
            }, new string[0], new UnreadCell[0], null, questions, false);

        // Excel changes text in what the file holds now.
        private void Excel(int table, string from, string to)
        {
            ProjectFileRead file = _rig.Files.Files[Rig.TowerA];
            string[] t = file.Tables.Select(Rows).ToArray();
            Assert.Contains(from, t[table]);
            t[table] = t[table].Replace(from, to);
            Excel(t[0], t[1], t[2], file.OpenQuestions);
        }

        private Task<ProjectFileSaved> Save() => _rig.Projects.SaveAsync(_project);
        private static string Rows(TableContent table) => string.Join("; ", table.Rows.Select(r => string.Join(" ", r.Select(c => c.IsBlank ? "_" : c.ToString()))));
        private static string Told(ProjectNews news) => news == null ? null : Joins.Text(news.Notes).TrimEnd('\n');
        private void Good(Task<ProjectFileSaved> save) => Assert.Equal(FileProblem.None, save.Result.Problem);
        private string TakeIn() => Told(_project.TakeIn());

        private void Release(params Task[] saves)
        {
            while (!saves.All(s => s.IsCompleted))
            {
                Assert.True(SpinWait.SpinUntil(() => _rig.Files.HeldSaves.Count > 0 || saves.All(s => s.IsCompleted), 10000), "Nothing goes on.");

                // One that is held as these end is the next save's: that begins only once they have ended.
                if (saves.All(s => s.IsCompleted)) return;
                _rig.Files.HeldSaves.Dequeue().SetResult(null);
            }
        }

        // A type and all that names it, as the window's pages rename it.
        private void Type(string from, string to) => _project.Do(b =>
        {
            b.Set("types", _project.Row("types", from), "Type", CellValue.FromText(to));
            foreach (string table in new[] { "zones", "piles" })
                foreach (RowSnapshot row in _project.Edits.Current.Tables[table].Rows.Where(r => r["Type"].ToString() == from)) b.Set(table, new RowRef(row.Key, row.SheetRow), "Type", CellValue.FromText(to));
        });

        // P2 is P3 and P1 is P2 here, as after a new type in front. Then Excel changes the file's P2.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Types_numbered_anew(bool hasCome)
        {
            Type("P2", "P3");
            Type("P1", "P2");
            if (hasCome) Excel(piles: Piles.Replace("K3 P2 -3", "K3 P2 -33"));
            Good(Save());
            TakeIn();
            Assert.Equal(ProjectState.Saved, _project.State);
            Excel(0, "P2 600 150", "P2 611 150");
            _project.Set("piles", "K1", "Level", -9);
            Good(Save());
            TakeIn();
            Assert.Equal("P2 611 150; P3 700 200", Rows(_project.Tables.ContentOf("types")));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Piles_numbered_anew(bool hasCome)
        {
            _project.Rename("K3", "K4", "piles");
            _project.Rename("K2", "K3", "piles");
            if (hasCome) Excel("P1 600 150; P2 700 205");
            Good(Save());
            TakeIn();
            Excel(2, "K3 P1 -2", "K3 P1 -22");
            _project.Set("types", "P1", "Pitch", 155);
            Good(Save());
            TakeIn();
            Assert.Equal("K1 P1 -1; K3 P1 -22; K4 P2 -3", Rows(_project.Tables.ContentOf("piles")));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_zone_put_in_at_the_top(bool hasCome)
        {
            _project.Do(b => b.Set("zones", _project.Row("zones", "P1\u001F1"), "No.", CellValue.FromNumber(2)).Set("zones", _project.Row("zones", "P1\u001F2"), "No.", CellValue.FromNumber(3))
                .InsertRow("zones", 0, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1"), ["No."] = CellValue.FromNumber(1), ["Length"] = CellValue.FromNumber(5) }));
            if (hasCome) Excel(piles: Piles.Replace("K3 P2 -3", "K3 P2 -33"));
            Good(Save());
            TakeIn();
            Excel(1, "P1 1 5", "P1 1 6");
            _project.Set("piles", "K1", "Level", -9);
            Good(Save());
            string told = TakeIn();
            Assert.Equal("P1 1 6; P1 2 10; P1 3 20; P2 1 30", Rows(_project.Tables.ContentOf("zones")));
            Assert.DoesNotContain("PartsTaken", told);
        }

        // The same with the second save on its way already, and Excel in between.
        [Fact]
        public void Types_numbered_anew_and_two_saves_on_their_way()
        {
            Type("P2", "P3");
            Type("P1", "P2");
            Excel(piles: Piles.Replace("K3 P2 -3", "K3 P2 -33"));
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> first = Save();
            _project.Set("piles", "K1", "Level", -9);
            Task<ProjectFileSaved> second = Save();
            Release(first);
            Excel(0, "P2 600 150", "P2 611 150");
            Release(second);
            Good(second);
            TakeIn();
            Assert.Equal(("P2 611 150; P3 700 200", ProjectState.Saved), (Rows(_project.Tables.ContentOf("types")), _project.State));
        }

        // P2 is P8 here and gone in Excel, so both renames go back and P2 stays. Then each side changes another cell of it.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_row_kept_under_its_old_name_is_known_at_the_next_join(bool isRenamed)
        {
            if (isRenamed) { Type("P1", "P9"); Type("P2", "P8"); }
            else _project.Set("types", "P2", "Pitch", 201);
            Excel("P1 600 150", "P1 1 10; P1 2 20", "K1 P1 -1; K2 P1 -2");
            Good(Save());
            TakeIn();
            Excel(0, "P2 700", "P2 705");
            _project.Set("types", "P2", "Pitch", 220);
            Good(Save());
            string told = TakeIn();
            Assert.Equal("P1 600 150; P2 705 220", Rows(_project.Tables.ContentOf("types")));
            Assert.DoesNotContain("CellsTaken", told);
        }

        // As Types_numbered_anew and Piles_numbered_anew, and then Excel takes the row out.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_pile_that_Excel_deletes_after_the_piles_were_numbered_anew(bool hasCome)
        {
            _project.Rename("K3", "K4", "piles");
            _project.Rename("K2", "K3", "piles");
            if (hasCome) Excel("P1 600 150; P2 700 205");
            Good(Save());
            TakeIn();
            Excel(2, "; K3 P1 -2", "");
            _project.Set("types", "P1", "Pitch", 155);
            Good(Save());
            TakeIn();
            Assert.Equal("K1 P1 -1; K4 P2 -3", Rows(_project.Tables.ContentOf("piles")));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_type_that_Excel_deletes_after_the_types_were_numbered_anew(bool hasCome)
        {
            Type("P2", "P3");
            Type("P1", "P2");
            if (hasCome) Excel(piles: Piles.Replace("K3 P2 -3", "K3 P2 -33"));
            Good(Save());
            TakeIn();
            Excel("P3 700 200", "P3 1 30", "K3 P3 -33");
            _project.Set("types", "P3", "Pitch", 205);
            Good(Save());
            TakeIn();
            Assert.Equal("P3 700 205", Rows(_project.Tables.ContentOf("types")));
        }

        // Both put a zone in at the top of P1. Excel's zones stand, and they are what both know from there on, not the ones that were here.
        [Fact]
        public void A_zone_put_in_at_the_top_on_both_sides()
        {
            _project.Do(b => b.Set("zones", _project.Row("zones", "P1\u001F1"), "No.", CellValue.FromNumber(2)).Set("zones", _project.Row("zones", "P1\u001F2"), "No.", CellValue.FromNumber(3))
                .InsertRow("zones", 0, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1"), ["No."] = CellValue.FromNumber(1), ["Length"] = CellValue.FromNumber(5) }));
            Excel(zones: "P1 1 7; P1 2 10; P1 3 20; P2 1 30");
            Good(Save());
            Assert.Contains("PartsTaken", TakeIn());
            Excel(1, "P1 1 7", "P1 1 8");
            _project.Set("piles", "K1", "Level", -9);
            Good(Save());
            TakeIn();
            Assert.Equal("P1 1 8; P1 2 10; P1 3 20; P2 1 30", Rows(_project.Tables.ContentOf("zones")));
        }

        // P1 is P9 here and its first zone is out. The join takes the name back, and zone 1 is the file's zone 2 all the same.
        [Fact]
        public void A_zone_taken_out_of_a_type_whose_rename_is_taken_back()
        {
            Type("P1", "P9");
            Excel(Types + "; P9 1 1");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = Save();
            _project.Do(b => b.DeleteRow("zones", _project.Row("zones", "P9\u001F1")).Set("zones", _project.Row("zones", "P9\u001F2"), "No.", CellValue.FromNumber(1)));
            Release(save);
            _rig.Files.Holds = false;
            TakeIn();
            Assert.Equal("P1 1 20; P2 1 30", Rows(_project.Tables.ContentOf("zones")));
            Assert.Equal(("P1\u001F1", 2), (_project.NamesSinceFile("zones")["P1\u001F2"], _project.NamesSinceFile("zones").Count));
        }

        // P2 is P8 here and gone in Excel, so it is P2 again. Two saves join, one behind the other, Excel takes it out both times, and it stays, since it
        // was changed here. A new name given after them is known as one.
        [Fact]
        public void A_row_with_its_old_name_after_two_joins_is_known_as_it_gets_a_new_one()
        {
            Type("P2", "P8");
            Excel("P1 600 150", "P1 1 10; P1 2 20", "K1 P1 -1; K2 P1 -2");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> first = Save();
            _project.Set("types", "P8", "Pitch", 205);
            Task<ProjectFileSaved> second = Save();
            Release(first);
            Excel(0, "; P2 700 200", "");
            Release(second);
            Good(second);
            TakeIn();
            Assert.Equal("P1 600 150; P2 700 205", Rows(_project.Tables.ContentOf("types")));
            Assert.Equal(new[] { "P1>P1", "P2>P2" }, _project.NamesSinceFile("types").Select(n => n.Key + ">" + n.Value).OrderBy(n => n, StringComparer.Ordinal));
            Type("P2", "P5");
            Assert.Equal("P2>P5", string.Join(" ", _project.RenamedSinceFile("types").Select(n => n.Key + ">" + n.Value)));
        }

        // What a first save brought, and a second one, each after names of the window's own, with a third row that only the window has.
        [Fact]
        public void Numbered_anew_between_two_saves_that_both_join()
        {
            _rig.Files.Holds = true;
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K5"), ["Type"] = CellValue.FromText("P2"), ["Level"] = CellValue.FromNumber(-5) }));
            Excel("P1 600 150; P2 700 205");
            Task<ProjectFileSaved> first = Save();
            _project.Rename("K5", "K6", "piles");
            _project.Rename("K3", "K5", "piles");
            Task<ProjectFileSaved> second = Save();
            Release(first);
            Excel(2, "K5 P2 -5", "K5 P2 -55");
            Release(second);
            Good(second);
            TakeIn();
            Assert.Equal("K1 P1 -1; K2 P1 -2; K5 P2 -3; K6 P2 -55", Rows(_project.Tables.ContentOf("piles")));
            _rig.Files.Holds = false;
            Excel(2, "K5 P2 -3", "K5 P2 -33");
            _project.Set("types", "P1", "Pitch", 155);
            Good(Save());
            TakeIn();
            Assert.Equal("K1 P1 -1; K2 P1 -2; K5 P2 -33; K6 P2 -55", Rows(_project.Tables.ContentOf("piles")));
        }

        private void Ask()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel("P9 600 150; P2 700 200", Zones.Replace("P1", "P9"), Piles.Replace("P1", "P9"));
            Good(Save());
            TakeIn();
            Assert.True(_project.Questions.Single().CanRename);
        }

        [Theory]
        [InlineData("kept")]
        [InlineData("deleted")]
        public void A_question_that_an_Undo_brought_back_goes_through_the_next_join_and_is_answered_once(string how)
        {
            Ask();
            if (how == "kept") _project.Keep(_project.Questions.Single());
            else _project.Do(b => b.DeleteRow("types", _project.Row("types", "P1")));
            Excel(0, "P2 700", "P2 710");
            Good(Save());
            TakeIn();
            _project.Edits.Undo();
            Assert.Single(_project.Questions);
            Excel(0, "P2 710", "P2 720");
            Good(Save());
            TakeIn();
            Assert.Single(_project.Questions);
            Assert.NotNull(_project.Keep(_project.Questions.Single()));
            Assert.Empty(_project.Questions);
        }
    }
}
