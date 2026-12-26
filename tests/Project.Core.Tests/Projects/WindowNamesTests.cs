using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using Xunit;

namespace Platform.Tests.ProjectList
{
    /// <summary>The names the window gave since the file was last read or written, which a join follows (#1956, section 4.1).</summary>
    public class WindowNamesTests
    {
        private readonly Rig _rig = new Rig();

        [Fact]
        public void A_rename_is_recorded_followed_and_taken_back()
        {
            OpenProject project = _rig.Opened();
            Assert.Equal("", project.Renames());

            project.Rename("P1", "P9");
            Assert.Equal("P1>P9", project.Renames());

            project.Rename("P9", "P10");
            Assert.Equal("P1>P10", project.Renames());

            project.Edits.Undo();
            Assert.Equal("P1>P9", project.Renames());

            project.Edits.Undo();
            Assert.Equal("", project.Renames());

            project.Edits.Redo();
            Assert.Equal("P1>P9", project.Renames());

            project.Rename("P9", "P1");
            Assert.Equal("", project.Renames());
        }

        [Fact]
        public void Two_rows_can_take_each_others_names_and_a_chain_of_names_moves_together()
        {
            OpenProject project = _rig.Opened();
            project.Do(b => b.Set("types", project.Row("types", "P1"), "Type", CellValue.FromText("P2")).Set("types", project.Row("types", "P2"), "Type", CellValue.FromText("P1")));
            Assert.Equal("P1>P2,P2>P1", project.Renames());

            project.Edits.Undo();
            project.Do(b => b.Set("types", project.Row("types", "P1"), "Type", CellValue.FromText("P2")).Set("types", project.Row("types", "P2"), "Type", CellValue.FromText("P3")));
            Assert.Equal("P1>P2,P2>P3", project.Renames());
        }

        [Fact]
        public void A_row_added_here_has_no_name_in_the_file_whatever_it_is_called()
        {
            OpenProject project = _rig.Opened();
            project.Add("P5");
            project.Rename("P5", "P6");
            Assert.Equal("", project.Renames());

            // Also where it takes the name a row of the file had.
            project.Rename("P1", "P9");
            project.Add("P1");
            project.Rename("P1", "P7");
            Assert.Equal("P1>P9", project.Renames());
        }

        [Fact]
        public void A_name_goes_with_its_row_and_comes_back_only_with_the_same_row()
        {
            OpenProject project = _rig.Opened();
            project.Rename("P1", "P9");
            project.Delete("P9");
            Assert.Equal("", project.Renames());

            project.Edits.Undo();
            Assert.Equal("P1>P9", project.Renames());

            // Another row under the same name is not the one that went.
            project.Delete("P9");
            project.Add("P9", 1200);
            Assert.Equal("", project.Renames());

            // Neither is a row typed again, then renamed.
            project.Delete("P2");
            project.Add("P2", 1500);
            project.Rename("P2", "P8");
            Assert.Equal("", project.Renames());
        }

        // Two rows alike but for their names, each renamed P9 and deleted in turn.
        [Fact]
        public void Of_two_rows_that_went_under_one_name_the_last_comes_back_first()
        {
            OpenProject project = _rig.Opened();
            project.Set("types", "P2", "Diameter", 600);
            project.Rename("P1", "P9");
            project.Delete("P9");
            project.Rename("P2", "P9");
            project.Delete("P9");
            project.Edits.Undo();
            Assert.Equal("P2>P9", project.Renames());
        }

        [Fact]
        public void A_row_deleted_and_brought_back_can_be_renamed_as_before()
        {
            OpenProject project = _rig.Opened();
            project.Delete("P1");
            project.Edits.Undo();
            project.Rename("P1", "P9");
            Assert.Equal("P1>P9", project.Renames());
        }

        // The row that had the name goes in the same step as another one takes it.
        [Fact]
        public void A_row_that_takes_the_name_of_one_deleted_with_it_is_the_renamed_one()
        {
            OpenProject project = _rig.Opened();
            project.Do(b => b.DeleteRow("types", project.Row("types", "P1")).Set("types", project.Row("types", "P2"), "Type", CellValue.FromText("P1")));
            Assert.Equal("P2>P1", project.Renames());

            project.Edits.Undo();
            Assert.Equal(("P1,P2", ""), (project.Types(), project.Renames()));
            project.Rename("P1", "P4");
            Assert.Equal("P1>P4", project.Renames());
        }

        // EditService names a rename for a row it finds changed in its place. That is a guess, and another type can stand there.
        [Fact]
        public void A_rename_that_a_read_guessed_is_not_recorded()
        {
            OpenProject project = _rig.Opened();
            var guessed = new List<KeyChange>();
            project.Edits.ModelChanged += (sender, change) => guessed.AddRange(change.Rekeyed);

            TableContent types = project.Tables.ContentOf("types");
            project.Tables.Put(new TableContent("types", types.ExcelName, types.HeaderRow, types.Headers, types.Rows.Select(r => r[0].Text == "P1" ? new[] { CellValue.FromText("P9") }.Concat(r.Skip(1)).ToArray() : r)));
            project.Edits.MarkChanged(ChangeOrigin.Manual, "types");
            project.Edits.ReadChanged();

            Assert.Equal(("P1", "P9"), guessed.Select(g => (g.OldKey, g.NewKey)).Single());
            Assert.Equal("", project.Renames());

            // And the window's own rename of that row after it is of a row the file does not have.
            project.Rename("P9", "P3");
            Assert.Equal("", project.Renames());
        }

        [Fact]
        public void Every_table_has_its_own_names()
        {
            _rig.Files.Put(Rig.TowerA, piles: new[] { "K1", "K2" });
            OpenProject project = _rig.Opened();
            project.Rename("K1", "P1", "piles");
            project.Rename("P1", "K1");
            Assert.Equal(("K1>P1", "P1>K1", ""), (project.Renames("piles"), project.Renames(), project.Renames("settings")));
        }

        [Fact]
        public void A_blank_or_repeated_name_names_no_row()
        {
            _rig.Files.Put(Rig.TowerA, new[] { "P1", "P1", "P2", "" });
            OpenProject project = _rig.Opened();
            RowRef second = project.Edits.Current.Tables["types"].Rows.Where(r => r.Key == "P1").Select(r => new RowRef(r.Key, r.SheetRow)).Last();
            project.Do(b => b.Set("types", second, "Type", CellValue.FromText("P9")));
            project.Do(b => b.Set("types", project.Row("types", ""), "Type", CellValue.FromText("P7")));
            Assert.Equal(("P1,P9,P2,P7", ""), (project.Types(), project.Renames()));
        }

        [Fact]
        public void A_name_shared_for_a_while_goes_back_to_the_row_that_had_it()
        {
            _rig.Files.Put(Rig.TowerA, new[] { "P1", "P1", "P2" });
            OpenProject project = _rig.Opened();
            RowSnapshot first = project.Edits.Current.Tables["types"].Rows[0];
            project.Do(b => b.Set("types", new RowRef(first.Key, first.SheetRow), "Type", CellValue.FromText("P9")));
            _rig.Projects.SaveAsync(project).Wait();
            project.Edits.Undo();
            project.Edits.Redo();
            Assert.Equal(("P9,P1,P2", ProjectState.Saved, ""), (project.Types(), project.State, project.Renames()));
        }

        // A numbered table: a row goes, and those below it take the numbers above them in the same step.
        [Fact]
        public void An_added_row_that_takes_a_deleted_rows_number_is_not_that_row()
        {
            _rig.Files.Put(Rig.TowerA, new[] { "1", "2" });
            OpenProject project = _rig.Opened();
            project.Add("3");
            foreach ((string gone, string next) in new[] { ("2", "3"), ("1", "2") })
                project.Do(b => { b.DeletesFirst = true; b.DeleteRow("types", project.Row("types", gone)).Set("types", project.Row("types", next), "Type", CellValue.FromText(gone)); });
            Assert.Equal((900.0, ""), (project.Edits.Current.Tables["types"].Rows.Single()["Diameter"].Number, project.Renames()));
        }

        // Every row has a number of its own that no step changes, so a wrong name shows, whatever happened before it.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void No_history_gives_a_row_the_name_of_another(bool repeated)
        {
            string[] names = { "P1", "P2", "P3", "P4", "P5" };
            int recorded = 0;
            for (int seed = 0; seed < 500; seed++)
            {
                var random = new Random(seed);
                var rig = new Rig();
                rig.Files.Put(Rig.TowerA, Enumerable.Range(0, 4).Select(i => repeated ? names[random.Next(3)] : names[i]).ToArray());
                OpenProject project = rig.Opened();
                int number = 5000;
                var history = new List<string> { project.Types() };
                Dictionary<string, double> file = Numbers(project);
                for (int step = 0; step < 14; step++)
                {
                    int kind = random.Next(10);
                    if (kind < 2 && project.Edits.CanUndo) project.Edits.Undo();
                    else if (kind == 2 && project.Edits.CanRedo) project.Edits.Redo();
                    else if (kind == 3)
                    {
                        rig.Projects.SaveAsync(project).Wait();
                        file = Numbers(project);
                    }
                    else
                    {
                        // Up to two renames and a deletion, or two renames and a new row; one that a rule of the tables refuses changes nothing.
                        IReadOnlyList<RowSnapshot> rows = project.Edits.Current.Tables["types"].Rows;
                        List<RowRef> any = rows.OrderBy(_ => random.Next()).Select(r => new RowRef(r.Key, r.SheetRow)).ToList();
                        int renamed = random.Next(3);
                        var batch = new EditBatch("A gesture") { DeletesFirst = random.Next(2) == 0 };
                        foreach (RowRef row in any.Take(renamed)) batch.Set("types", row, "Type", CellValue.FromText(names[random.Next(5)]));
                        if (random.Next(3) == 0) foreach (RowRef row in any.Skip(renamed).Take(1)) batch.DeleteRow("types", row);
                        else if (random.Next(3) == 0)
                            batch.InsertRow("types", random.Next(rows.Count + 1), new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText(names[random.Next(5)]), ["Diameter"] = CellValue.FromNumber(++number) });
                        project.Edits.Submit(batch);
                    }
                    history.Add(kind + ": " + project.Types() + " [" + project.Renames() + "]");
                    Dictionary<string, double> now = Numbers(project);
                    foreach (KeyValuePair<string, string> rename in project.RenamedSinceFile("types"))
                    {
                        recorded++;
                        Assert.True(file.ContainsKey(rename.Key) && now.ContainsKey(rename.Value) && file[rename.Key] == now[rename.Value], "seed " + seed + "\n" + string.Join("\n", history));
                    }
                }
            }
            Assert.True(recorded > 500, "Only " + recorded + " renames were recorded, so little was looked at.");
        }

        private static Dictionary<string, double> Numbers(OpenProject project) => project.Edits.Current.Tables["types"].Rows.GroupBy(r => r.Key, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single()["Diameter"].Number, StringComparer.OrdinalIgnoreCase);

        [Fact]
        public void A_save_begins_the_names_anew_from_the_moment_it_was_asked()
        {
            OpenProject project = _rig.Opened();
            project.Rename("P1", "P9");
            _rig.Files.Holds = true;
            var save = _rig.Projects.SaveAsync(project);
            project.Rename("P9", "P10");
            project.Rename("P2", "P3");
            Assert.Equal("P1>P10,P2>P3", project.Renames());

            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.Equal(FileProblem.None, save.Result.Problem);
            Assert.Equal("P2>P3,P9>P10", project.Renames());

            // A save that failed leaves them since the file was last written.
            save = _rig.Projects.SaveAsync(project);
            project.Rename("P10", "P11");
            _rig.Files.HeldSaves.Dequeue().SetResult(new ProjectFileSaved(FileProblem.DiskFull, "Full.", null, null, null));
            Assert.Equal(FileProblem.DiskFull, save.Result.Problem);
            Assert.Equal("P2>P3,P9>P11", project.Renames());
        }
    }
}
