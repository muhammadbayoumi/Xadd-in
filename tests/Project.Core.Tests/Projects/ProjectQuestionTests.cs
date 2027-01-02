using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.ProjectList
{
    /// <summary>
    /// The questions about a row that is gone from the file and was changed here (#1956, section 4.1): asked by a join, answered, undone, and
    /// kept in the file. A project is written as text, as in <see cref="ProjectJoinTests"/>.
    /// </summary>
    public class ProjectQuestionTests
    {
        internal static readonly ProjectFormat Format = new ProjectFormat("PileX", 1, new[]
        {
            Schema("types", new[] { "Type" }, "Type", "Diameter", "Pitch"), Schema("zones", new[] { "Type", "No." }, "Type", "No.", "Length"), Schema("piles", new[] { "Mark" }, "Mark", "Type", "Level"),
        }, links: new[] { new KeyLink("zones", "Type", "types"), new KeyLink("piles", "Type", "types") });

        private const string Types = "P1 600 150; P2 700 200", Zones = "P1 1 10; P1 2 20; P2 1 30", Piles = "K1 P1 -1; K2 P1 -2; K3 P2 -3";

        // As Excel leaves it where P1 was renamed P9 there.
        private const string Types9 = "P9 600 150; P2 700 200", Zones9 = "P9 1 10; P9 2 20; P2 1 30", Piles9 = "K1 P9 -1; K2 P9 -2; K3 P2 -3";

        private readonly Rig _rig = new Rig(new PileX(format: Format));

        private static TableSchema Schema(string id, string[] keys, params string[] headers) => new TableSchema(id, "PileX_" + id, keys,
            headers.Select(h => new ColumnSpec(h, keys.Contains(h) && h != "No." || h == "Type" ? ColumnType.Text : ColumnType.Number, required: keys.Contains(h))).ToArray(), new TableSheetLayout(id));

        private static IReadOnlyList<TableContent> Tables(string types = Types, string zones = Zones, string piles = Piles) => new[]
        {
            ProjectJoinTests.Table("types", types, "Type", "Diameter", "Pitch"), ProjectJoinTests.Table("zones", zones, "Type", "No.", "Length"), ProjectJoinTests.Table("piles", piles, "Mark", "Type", "Level"),
        };

        private static QuestionTables Of(IEnumerable<TableContent> tables) => new QuestionTables(Format, Sha256Hasher.Instance, tables);

        /// <summary>Opens a project of a file that holds these tables and these questions.</summary>
        private OpenProject Open(IReadOnlyList<TableContent> tables = null, string questions = null, string readOnly = null)
        {
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(tables ?? Tables(), new string[0], new UnreadCell[0], readOnly, questions, false);
            OpenProject open = _rig.Projects.All.SingleOrDefault();
            if (open != null) _rig.Projects.Close(open);
            return _rig.Opened();
        }

        /// <summary>
        /// Another program saved the file meanwhile, and this window saves: the two are joined, as a save will do it, and what comes of it is
        /// written and opened again.
        /// </summary>
        private OpenProject Save(OpenProject project, IReadOnlyList<TableContent> there, string questions = null, bool isKept = true)
        {
            ProjectFileRead file = _rig.Files.Files[Rig.TowerA];
            IReadOnlyList<TableContent> now = Now(project);
            Joined joined = ProjectJoin.Of(Format.Tables, Format.Links, file.Tables, now, there, project.NamesSinceFile);
            QuestionTables tables = Of(joined.Tables);
            IReadOnlyList<ProjectQuestion> after = OpenQuestions.After(tables, joined.Notes, Of(file.Tables), Of(there), QuestionText.Read(file.OpenQuestions, Of(file.Tables), out _), project.Questions,
                QuestionText.Read(isKept ? file.OpenQuestions : questions, Of(there), out _), project.NamesSinceFile);
            return Open(joined.Tables, QuestionText.Of(after, tables));
        }

        private static IReadOnlyList<TableContent> Now(OpenProject project) => project.Tables.TableIds.Select(project.Tables.ContentOf).ToList();

        private static string Rows(OpenProject project, string id) => string.Join("; ", project.Tables.ContentOf(id).Rows.Select(r => string.Join(" ", r.Select(c => c.IsBlank ? "_" : c.ToString()))));

        private static string All(OpenProject project) => Rows(project, "types") + " | " + Rows(project, "zones") + " | " + Rows(project, "piles");

        // Each question as "P1 {P9}", with a star where the user can say that the one is the other.
        private static string Asked(OpenProject project) => string.Join("; ", project.Questions.Select(q => (q.TableId == "types" ? "" : q.TableId + " ") + q.Key + " {" + string.Join(",", q.News) + "}" + (q.CanRename ? "*" : "")));

        private static string Told(IReadOnlyList<JoinNote> notes) => Joins.Text(notes).TrimEnd('\n');

        // P1's pitch is changed here, and in Excel P1 is P9.
        private OpenProject Renamed(string types = Types9, string zones = Zones9, string piles = Piles9)
        {
            OpenProject project = Open();
            project.Set("types", "P1", "Pitch", 160);
            return Save(project, Tables(types, zones, piles));
        }

        [Theory]
        [InlineData(Types9, Zones9, Piles9, "P1 {P9}*")]
        [InlineData("P2 700 200", "P2 1 30", "K3 P2 -3", "P1 {}")]
        [InlineData(Types9 + "; P8 800 1", Zones9, Piles9, "P1 {P9,P8}")]
        [InlineData(Types + "; P9 1 1", Zones, Piles, "")]
        public void A_row_that_is_gone_there_and_was_changed_here_is_asked_about_with_the_rows_that_are_new(string types, string zones, string piles, string asked)
        {
            OpenProject project = Renamed(types, zones, piles);
            Assert.Equal((asked, ProjectState.Saved), (Asked(project), project.State));
        }

        [Fact]
        public void A_row_nobody_changed_here_is_not_asked_about() => Assert.Equal("", Asked(Save(Open(), Tables(Types9, Zones9, Piles9))));

        [Theory]
        [InlineData(Zones)]
        [InlineData(Zones9)]
        public void With_nothing_changed_here_the_names_stand_as_Excel_left_them(string zones)
        {
            OpenProject project = Save(Open(), Tables(Types9, zones));
            Assert.Equal(("", Types9 + " | " + zones + " | " + Piles), (Asked(project), All(project)));
        }

        private static void RenameAndUndo(OpenProject project, IEnumerable<TableContent> expected, string told = "")
        {
            Assert.Equal("P1 {P9}*", Asked(project));
            IReadOnlyList<TableContent> before = Now(project);
            Assert.Equal(EditStatus.Written, project.Rename(project.Questions.Single(), out IReadOnlyList<JoinNote> notes).Status);
            Assert.Equal(Joins.Text(expected), Joins.Text(Now(project)));
            Assert.Equal(("", told), (Asked(project), Told(notes)));

            project.Edits.Undo();
            Assert.Equal("P1 {P9}*", Asked(project));
            foreach (TableContent table in before) Assert.True(table.HoldsWhat(project.Tables.ContentOf(table.TableId)), table.TableId);
        }

        [Theory]
        [InlineData(Zones, "types")]
        [InlineData(Zones, "piles")]
        [InlineData(Zones, "zones")]
        [InlineData(Zones9, "types")]
        [InlineData(Zones9, "piles")]
        [InlineData(Zones9, "zones")]
        public void The_zones_go_to_the_new_name_whether_or_not_Excel_renamed_them_too(string there, string changed)
        {
            OpenProject project = Open();
            if (changed == "types") project.Set("types", "P1", "Diameter", 620);
            if (changed == "piles") project.Set("piles", "K1", "Level", -5);
            if (changed == "zones") project.Set("zones", "P1\u001F2", "Length", 25);

            project = Save(project, Tables(Types9, there));
            RenameAndUndo(project, Tables(changed == "types" ? "P9 620 150; P2 700 200" : Types9,
                changed == "zones" ? "P9 1 10; P9 2 25; P2 1 30" : Zones9, changed == "piles" ? "K1 P9 -5; K2 P9 -2; K3 P2 -3" : Piles9));
        }

        private const string LongerZones9 = "P9 1 10; P9 2 99; P2 1 30";

        [Theory]
        [InlineData(LongerZones9, "L P1 1 40", "L P9 1 40", "PartsTaken bands P9")]
        [InlineData(Zones9, "", "L P9 1 40", "PartsTaken bands P9")]
        [InlineData("P9 1 10; P2 1 30", "", "L P9 1 40", "PartsTaken zones P9\nPartsTaken bands P9")]
        [InlineData(Zones9, "", "L P9 _ 40", "PartsTaken bands P9", "L P1 _ 40")]
        [InlineData(Zones, "L P9 _ 40", "L P9 _ 40", "PartsTaken zones P9", "L P1 _ 40")]
        [InlineData(Zones, "L P9 1 40", "L P9 1 40", "PartsTaken zones P9")]
        [InlineData(Zones, "L P1 1 40", "L P9 1 40", "")]
        [InlineData(Zones + "; P9 _ 50", "L P1 1 40", "L P9 1 40", "PartsTaken zones P9\nPartsTaken bands P9", "L P1 1 40", "P2 1 30; P9 _ 50")]
        [InlineData(Zones + "; P9 _ 50", "L P1 _ 40", "L P9 _ 40", "PartsTaken zones P9\nPartsTaken bands P9", "L P1 _ 40", "P2 1 30; P9 _ 50")]
        [InlineData(Zones9, "", "L P9 1 40", "", "", null, true)]
        [InlineData("P9 1 10; P2 1 30; P9 2 20", "L P9 1 40", "L P9 1 40", "")]
        [InlineData(LongerZones9, "l P9 1 45", "l P9 1 45", "")]
        [InlineData(LongerZones9, "R P9 1 45", "R P9 1 45", "PartsTaken bands P9")]
        [InlineData(LongerZones9, "L P9 2 45", "L P9 2 45", "PartsTaken bands P9")]
        public void Each_table_of_parts_follows_the_rename_on_its_own(string zones, string bands, string expected, string told, string before = "L P1 1 40", string expectedZones = null, bool isAddedHere = false)
        {
            var format = new ProjectFormat("PileX", 1, Format.Tables.Append(Schema("bands", new[] { "Side", "Type", "No." }, "Side", "Type", "No.", "Width")).ToList(),
                links: Format.Links.Append(new KeyLink("bands", "Type", "types")).ToList());
            TableContent[] WithBands(IReadOnlyList<TableContent> tables, string rows) =>
                tables.Append(ProjectJoinTests.Table("bands", rows, "Side", "Type", "No.", "Width")).ToArray();
            var rig = new Rig(new PileX(format: format));
            rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(WithBands(Tables(), before), new string[0], new UnreadCell[0], null, null, false);
            OpenProject project = rig.Opened();
            project.Set("types", "P1", "Pitch", 160);
            if (isAddedHere) project.Do(b => b.InsertRow("bands", 0, new Dictionary<string, CellValue> { ["Side"] = CellValue.FromText("L"), ["Type"] = CellValue.FromText("P1"), ["No."] = CellValue.FromNumber(1), ["Width"] = CellValue.FromNumber(40) }));
            var book = new ExcelLike(format, WithBands(Tables(Types9, zones, Piles9), bands));
            Assert.Equal(WriteOutcome.Written, project.Meet(book, null).Outcome);
            RenameAndUndo(project, WithBands(Tables("P9 600 160; P2 700 200", expectedZones ?? zones.Replace("P1", "P9"), Piles9), expected), told);
        }

        [Theory]
        [InlineData("P1 1 10; P1 2 20; P1 3 30", "P1 1 10; P9 2 20; P1 3 30", "P9 2 20")]
        [InlineData("P1 1 10; P1 2 20", "P9 1 10; P9 3 30", "P9 1 10; P9 3 30")]
        [InlineData("P1 1 10; P1 1 20", "P9 1 10", "P9 1 10")]
        [InlineData("P1 1 10; P1 _ 20", "P1 1 10; P9 _ 20", "P9 _ 20")]
        [InlineData("P1 1 10; P1 _ 50", "P9 1 10", "P9 1 10")]
        [InlineData("P1 _ 10; P1 _ 20", "P9 _ 10", "P9 _ 10")]
        [InlineData("P1 1 10; P1 1 20", "P9 1 10; P9 2 30", "P9 1 10; P9 2 30")]
        public void A_missing_zone_is_told_once_without_calling_its_cells_changes_here(string before, string there, string left)
        {
            OpenProject project = Open(Tables(zones: before));
            project.Set("types", "P1", "Pitch", 160);
            project = Save(project, Tables(Types9, there));
            RenameAndUndo(project, Tables("P9 600 160; P2 700 200", left, Piles9), "PartsTaken zones P9");
        }

        [Theory]
        [InlineData("P1 _ 10", "P9 _ 10")]
        [InlineData("P1 _ 10", "P9 _ 99")]
        [InlineData("P1 1 10; P1 _ 20", "P9 1 10; P9 _ 20")]
        [InlineData("P1 _ 10", "P9 _ 10; P9 _ 20")]
        public void A_zone_without_a_number_already_under_the_new_name_is_not_added_again(string before, string there)
        {
            OpenProject project = Open(Tables(zones: before));
            project.Set("types", "P1", "Pitch", 160);
            project = Save(project, Tables(Types9, there, Piles9));
            RenameAndUndo(project, Tables("P9 600 160; P2 700 200", there, Piles9));
        }

        [Theory]
        [InlineData("P1\u001F1", "P9 1 12; P9 _ 20")]
        [InlineData("", "P9 1 10; P9 _ 12")]
        public void A_changed_length_goes_over_once_even_with_a_zone_without_a_number(string key, string expected)
        {
            OpenProject project = Open(Tables(zones: "P1 1 10; P1 _ 20"));
            project.Set("zones", key, "Length", 12);
            project = Save(project, Tables(Types9, "P9 1 10; P9 _ 20", Piles9));
            RenameAndUndo(project, Tables(Types9, expected, Piles9));
        }

        [Fact]
        public void With_the_number_column_deleted_each_length_stands_once()
        {
            OpenProject project = Open(Tables(zones: "P1 1 10; P1 2 20"));
            project.Set("types", "P1", "Pitch", 160);
            TableContent[] there = Tables(Types9, piles: Piles9).ToArray();
            there[1] = ProjectJoinTests.Table("zones", "P9 10; P9 20", "Type", "Length");
            project = Save(project, there);
            TableContent[] expected = Tables("P9 600 160; P2 700 200", piles: Piles9).ToArray();
            expected[1] = there[1];
            RenameAndUndo(project, expected);
        }

        [Fact]
        public void Renamed_only_in_types_the_zones_follow_with_or_without_a_number()
        {
            const string zones = "P1 1 10; P1 _ 50";
            OpenProject project = Open(Tables(zones: zones));
            project.Set("types", "P1", "Pitch", 160);
            project = Save(project, Tables(Types9, zones));
            RenameAndUndo(project, Tables("P9 600 160; P2 700 200", "P9 1 10; P9 _ 50", Piles9));
        }

        [Theory]
        [InlineData("P1 1 10", "P9 _ 10", Piles9, "P9 _ 10")]
        [InlineData("P1 1 10; P1 2 20", "P9 1 10; P9 _ 20", Piles9, "P9 1 10; P9 _ 20")]
        [InlineData(Zones, Zones + "; P9 _ 99", Piles, "P2 1 30; P9 _ 99")]
        public void A_zone_without_a_number_stands_and_the_missing_numbers_are_told(string before, string there, string piles, string left)
        {
            OpenProject project = Open(Tables(zones: before));
            project.Set("types", "P1", "Pitch", 160);
            project = Save(project, Tables(Types9, there, piles));
            RenameAndUndo(project, Tables("P9 600 160; P2 700 200", left, Piles9), "PartsTaken zones P9");
        }

        [Fact]
        public void Zones_of_the_new_type_that_go_because_the_kept_ones_were_deleted_as_doubled_are_told()
        {
            OpenProject project = Open();
            project.Set("types", "P1", "Pitch", 160);
            project = Save(project, Tables(Types9, Zones9, Piles9));
            project.Do(b => b.DeleteRow("zones", project.Row("zones", "P1\u001F1")).DeleteRow("zones", project.Row("zones", "P1\u001F2")));
            RenameAndUndo(project, Tables("P9 600 160; P2 700 200", "P2 1 30", Piles9), "PartsTaken zones P9");
        }

        [Fact]
        public void A_zone_number_can_be_text_or_a_number_and_compares_as_a_key()
        {
            TableContent[] before = Tables(zones: "P1 1 10; P1 A 20; P1 3 30; P1 B 40").ToArray();
            before[1] = new TableContent("zones", "PileX_zones", 4, before[1].Headers, before[1].Rows.Select(r => r.Select(c => c.Text == "B" ? CellValue.FromText(" B ") : c).ToArray()));
            OpenProject project = Open(before);
            project.Set("types", "P1", "Pitch", 160);
            TableContent[] there = Tables(Types9).ToArray();
            there[1] = new TableContent("zones", "PileX_zones", 4, there[1].Headers, new[]
            {
                new[] { CellValue.FromText("P9"), CellValue.FromText("1"), CellValue.FromNumber(11) },
                new[] { CellValue.FromText("P9"), CellValue.FromText(" a "), CellValue.FromNumber(22) },
                new[] { CellValue.FromText("P9"), CellValue.FromNumber(3.0000000000000004), CellValue.FromNumber(33) },
                new[] { CellValue.FromText("P9"), CellValue.FromText("b"), CellValue.FromNumber(44) },
            });
            project = Save(project, there);
            TableContent[] expected = Tables("P9 600 160; P2 700 200", piles: Piles9).ToArray();
            expected[1] = there[1];
            RenameAndUndo(project, expected);
        }

        [Fact]
        public void Twenty_zones_follow_the_name_also_with_spaces_and_another_case()
        {
            string zones = string.Join("; ", Enumerable.Range(1, 20).Select(i => "P1 " + i + " " + (10 * i)));
            OpenProject project = Open(Tables(zones: zones));
            project.Set("types", "P1", "Pitch", 160);
            project = Save(project, Tables(Types9, zones));
            project.Set("zones", "P1\u001F1", "Type", " p1 ");
            RenameAndUndo(project, Tables("P9 600 160; P2 700 200", zones.Replace("P1", "P9"), Piles9));
        }

        [Fact]
        public void A_formula_that_still_names_the_old_type_is_told_when_the_zones_are_written()
        {
            OpenProject project = Renamed(zones: Zones, piles: Piles);
            var book = new ExcelLike(Format, Now(project));
            book.Works("zones", "P1\u001F1", "Type", r => CellValue.FromText("P1"));
            Assert.Equal(WriteOutcome.Written, project.Meet(book, _rig.Files.Files[Rig.TowerA].OpenQuestions).Outcome);
            project.Rename(project.Questions.Single(), out IReadOnlyList<JoinNote> notes);
            Assert.Equal(Zones9, Rows(project, "zones"));
            Assert.Empty(notes);

            JoinNote note = project.WriteTo(book).News.Notes.Single();
            Assert.Equal((JoinNoteKind.FormulaStands, "zones", "Type", "P9", "P1"), (note.Kind, note.TableId, note.Cells.Single().Header, note.Cells.Single().Here.Text, note.Cells.Single().There.Text));
            Assert.True(book.HasFormula("zones", "P1\u001F1", "Type"));
            Assert.Equal(0, book.WrittenOver);
        }

        [Fact]
        public void A_question_saved_with_names_alone_cannot_move_or_drop_zones()
        {
            OpenProject project = Saved(Open(Tables(Types + "; P9 600 150"), "1|types|P1|1|P9|"));
            Assert.Equal("P1 {P9}", Asked(project));
            Assert.Null(project.Rename(project.Questions.Single(), out IReadOnlyList<JoinNote> notes));
            Assert.Empty(notes);
            Assert.Equal(Types + "; P9 600 150 | " + Zones + " | " + Piles, All(project));
        }

        [Fact]
        public void The_kept_row_takes_the_new_name_with_what_was_changed_here_in_one_step_of_Undo()
        {
            OpenProject project = Renamed();
            const string both = "P9 600 150; P1 600 160; P2 700 200 | P9 1 10; P9 2 20; P1 1 10; P1 2 20; P2 1 30 | " + Piles9;
            Assert.Equal(both, All(project));

            Assert.Equal(EditStatus.Written, project.Rename(project.Questions.Single(), out IReadOnlyList<JoinNote> notes).Status);
            const string one = "P9 600 160; P2 700 200 | " + Zones9 + " | " + Piles9;
            Assert.Equal((one, "", "", "P1 is now P9", ProjectState.UnsavedChanges), (All(project), Asked(project), Told(notes), project.Edits.UndoDescription, project.State));

            project.Edits.Undo();
            Assert.Equal((both, "P1 {P9}*", ProjectState.Saved), (All(project), Asked(project), project.State));
            project.Edits.Redo();
            Assert.Equal((one, ""), (All(project), Asked(project)));
        }

        [Fact]
        public void What_still_names_the_kept_row_names_the_new_one()
        {
            OpenProject project = Open();
            project.Set("piles", "K3", "Type", "P1");
            project = Save(project, Tables(Types9, Zones9, Piles9));
            Assert.Equal(("K1 P9 -1; K2 P9 -2; K3 P1 -3", "P1 {P9}*"), (Rows(project, "piles"), Asked(project)));
            project.Rename(project.Questions.Single(), out _);
            Assert.Equal("P9 600 150; P2 700 200 | " + Zones9 + " | K1 P9 -1; K2 P9 -2; K3 P9 -3", All(project));
        }

        // The zones as they were: "1 10; 2 20".
        [Theory]
        [InlineData("P1 1 10; P1 2 25; P2 1 30", Zones9, "P9 1 10; P9 2 25; P2 1 30", "")]
        [InlineData("P1 1 10; P1 2 20; P1 3 5; P2 1 30", Zones9, "P9 1 10; P9 2 20; P9 3 5; P2 1 30", "")]
        [InlineData("P2 1 30", Zones9, "P2 1 30", "PartsTaken zones P9")]
        [InlineData(Zones, "P9 1 10; P9 2 99; P2 1 30", "P9 1 10; P9 2 99; P2 1 30", "")]
        [InlineData("P1 1 10; P1 2 25; P2 1 30", "P9 1 10; P9 2 99; P2 1 30", "P9 1 10; P9 2 99; P2 1 30", "PartsTaken zones P9 [zones P1/2 Length ht 25|99]")]
        [InlineData("P1 1 10; P1 2 25; P2 1 30", "P9 1 10; P2 1 30", "P9 1 10; P2 1 30", "PartsTaken zones P9 [zones P1/2 Length ht 25|]")]
        [InlineData("P1 1 10; P1 2 25; P2 1 30", "P9 1 10; P9 2 25; P2 1 30", "P9 1 10; P9 2 25; P2 1 30", "")]
        public void The_zones_come_whole_from_the_side_that_changed_them_and_from_the_other_program_where_both_did(string here, string there, string zones, string told)
        {
            // The pitch too, so that the type counts as changed here where its zones were not.
            OpenProject project = Open(Tables());
            project.Set("types", "P1", "Pitch", 160);
            project.Do(b =>
            {
                foreach (RowSnapshot row in project.Edits.Current.Tables["zones"].Rows.Where(r => r["Type"].Text == "P1")) b.DeleteRow("zones", new RowRef(row.Key, row.SheetRow));
                foreach (IReadOnlyList<CellValue> row in Tables(zones: here)[1].Rows.Where(r => r[0].Text == "P1")) b.InsertRow("zones", 0, new Dictionary<string, CellValue> { ["Type"] = row[0], ["No."] = row[1], ["Length"] = row[2] });
            });
            project = Save(project, Tables(Types9, there, Piles9));
            Assert.Equal("P1 {P9}*", Asked(project));

            project.Rename(project.Questions.Single(), out IReadOnlyList<JoinNote> notes);
            Assert.Equal((zones, "P9 600 160; P2 700 200", told), (Rows(project, "zones"), Rows(project, "types"), Told(notes)));
        }

        [Fact]
        public void A_cell_both_changed_has_the_other_programs_value_and_both_are_told()
        {
            OpenProject project = Open();
            project.Set("types", "P1", "Diameter", 620);
            project.Set("types", "P1", "Pitch", 160);
            project = Save(project, Tables("P9 650 150; P2 700 200", Zones9, Piles9));
            project.Rename(project.Questions.Single(), out IReadOnlyList<JoinNote> notes);
            Assert.Equal(("P9 650 160; P2 700 200", "CellsTaken types P9 [types P1 Diameter ht 620|650]"), (Rows(project, "types"), Told(notes)));
        }

        [Fact]
        public void What_is_changed_in_the_kept_row_later_goes_with_it_also_a_value_that_is_cleared()
        {
            OpenProject project = Renamed();
            project.Set("types", "P1", "Diameter", null);
            project.Set("zones", "P1\u001F2", "Length", 25);
            Assert.Equal("P1 {P9}*", Asked(project));

            // Saved and opened again in between.
            project = Save(project, Now(Open(Now(project), QuestionText.Of(project.Questions, Of(Now(project))))));
            project.Rename(project.Questions.Single(), out IReadOnlyList<JoinNote> notes);
            Assert.Equal(("P9 _ 160; P2 700 200", "P9 1 10; P9 2 25; P2 1 30", ""), (Rows(project, "types"), Rows(project, "zones"), Told(notes)));
        }

        [Fact]
        public void Keeping_both_changes_no_value_and_Undo_asks_again()
        {
            OpenProject project = Renamed();
            string all = All(project);
            _rig.Told = 0;
            Assert.Equal(EditStatus.Written, project.Keep(project.Questions.Single()).Status);
            Assert.Equal((all, "", ProjectState.UnsavedChanges, true, "Keep P1", 1), (All(project), Asked(project), project.State, project.HasUnsavedWork, project.Edits.UndoDescription, _rig.Told));

            project.Edits.Undo();
            Assert.Equal((all, "P1 {P9}*", ProjectState.Saved, "Keep P1"), (All(project), Asked(project), project.State, project.Edits.RedoDescription));
            project.Edits.Redo();
            Assert.Equal(("", ProjectState.UnsavedChanges), (Asked(project), project.State));

            // The answer reaches the file.
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(project).Result.Problem);
            Assert.Equal((null, ProjectState.Saved), (_rig.Files.Saves.Last().Content.OpenQuestions, project.State));
            project.Edits.Undo();
            Assert.Equal(("P1 {P9}*", ProjectState.UnsavedChanges), (Asked(project), project.State));
        }

        [Fact]
        public void An_answer_between_edits_is_undone_in_its_turn_and_an_edit_after_an_Undo_clears_its_Redo()
        {
            OpenProject project = Renamed();
            project.Set("types", "P2", "Pitch", 1);
            project.Keep(project.Questions.Single());
            project.Set("types", "P2", "Pitch", 2);
            project.Edits.Undo();
            Assert.Equal(("", "Keep P1"), (Asked(project), project.Edits.UndoDescription));
            project.Edits.Undo();
            Assert.Equal("P1 {P9}*", Asked(project));
            project.Set("types", "P2", "Pitch", 3);
            Assert.False(project.Edits.CanRedo);

            // And so does an answer.
            project.Edits.Undo();
            Assert.True(project.Edits.CanRedo);
            project.Keep(project.Questions.Single());
            Assert.False(project.Edits.CanRedo);
        }

        [Fact]
        public void Deleting_the_kept_row_ends_the_question_and_Undo_brings_it_back()
        {
            OpenProject project = Renamed();
            project.Delete("P1");
            Assert.Equal("", Asked(project));
            project.Edits.Undo();
            Assert.Equal("P1 {P9}*", Asked(project));

            // Another row of its name is not it.
            project.Delete("P1");
            project.Add("P1");
            Assert.Equal("", Asked(project));
        }

        [Fact]
        public void The_names_in_a_question_follow_the_window()
        {
            OpenProject project = Renamed();
            project.Rename("P9", "P8");
            project.Rename("P1", "P7");
            Assert.Equal("P7 {P8}*", Asked(project));
            project.Rename(project.Questions.Single(), out _);
            Assert.Equal("P8 600 160; P2 700 200", Rows(project, "types"));
            for (int i = 0; i < 3; i++) project.Edits.Undo();
            Assert.Equal("P1 {P9}*", Asked(project));

            // The new row is deleted: with none left there is nothing to say but that P1 was kept.
            project.Delete("P9");
            Assert.Equal("P1 {}", Asked(project));
            project.Edits.Undo();
            Assert.Equal("P1 {P9}*", Asked(project));
        }

        [Fact]
        public void While_two_rows_share_a_name_the_question_waits_and_nobody_can_say_which_is_which()
        {
            OpenProject project = Open(Tables("P1 600 160; P1 1 1; P9 600 150"), "1|types|P1|1|P9|");
            Assert.Equal("P1 {P9}", Asked(project));

            project = Renamed();
            project = Open(Now(project).Select(t => t.TableId == "types" ? Tables("P1 600 160; P9 600 150; P9 1 1; P2 700 200")[0] : t).ToArray(), _rig.Files.Files[Rig.TowerA].OpenQuestions);
            Assert.Equal("P1 {P9}", Asked(project));
            project.Do(b => b.DeleteRow("types", new RowRef("P9", 7)));
            Assert.Null(project.Rename(project.Questions.Single(), out _));
        }

        [Fact]
        public void A_question_that_changed_since_it_was_shown_is_not_answered()
        {
            OpenProject project = Renamed();
            ProjectQuestion shown = project.Questions.Single();
            project.Rename("P9", "P8");
            Assert.Null(project.Keep(shown));
            Assert.Null(project.Rename(shown, out _));
            project.Keep(project.Questions.Single());
            project.Edits.Undo();
            shown = project.Questions.Single();
            project.Keep(shown);
            Assert.Null(project.Keep(shown));
            Assert.Throws<ArgumentNullException>(() => project.Keep(null));
        }

        [Fact]
        public void A_project_that_only_shows_its_file_takes_no_answer()
        {
            string questions = QuestionText.Of(Renamed().Questions, Of(_rig.Files.Files[Rig.TowerA].Tables));
            OpenProject project = Open(_rig.Files.Files[Rig.TowerA].Tables, questions, "A newer version wrote it.");
            Assert.Equal("P1 {P9}*", Asked(project));
            Assert.Equal((EditRefusal.ReadOnly, EditRefusal.ReadOnly), (project.Keep(project.Questions.Single()).Refusal, project.Rename(project.Questions.Single(), out _).Refusal));
            Assert.Equal("P1 {P9}*", Asked(project));
        }

        // The question is in the file, and the file was changed by another program before it is opened again.
        [Theory]
        [InlineData("P1 600 160; P9 600 150; P2 700 200", Zones + "; P9 1 10; P9 2 20", "P1 {P9}*")]
        [InlineData("P2 700 200; P9 999 150; P1 600 160", "P9 1 10; P9 2 20; " + Zones, "P1 {P9}*")]
        [InlineData("P1 600 161; P9 600 150; P2 700 200", Zones + "; P9 1 10; P9 2 20", "P1 {P9}")]
        [InlineData("P1 600 160; P9 600 150; P2 700 200", "P1 1 10; P1 2 21; P2 1 30; P9 1 10; P9 2 20", "P1 {P9}")]
        [InlineData("P1 600 160; P9 600 150; P2 700 200", "P1 1 10; P2 1 30; P9 1 10; P9 2 20", "P1 {P9}")]
        [InlineData("P1 600 160; P2 700 200", Zones, "P1 {}")]
        [InlineData("P9 600 150; P2 700 200", Zones9, "")]
        public void Opened_again_a_question_goes_by_what_the_file_holds_by_then(string types, string zones, string asked)
        {
            string questions = QuestionText.Of(Renamed().Questions, Of(_rig.Files.Files[Rig.TowerA].Tables));
            OpenProject project = Open(Tables(types, zones, Piles9), questions);
            Assert.Equal((asked, ProjectState.Saved), (Asked(project), project.State));

            // For good: a change that is put back later does not bring the answer back.
            string again = QuestionText.Of(project.Questions, Of(Now(project)));
            project = Open(Now(Renamed()), again);
            Assert.Equal(asked, Asked(project));
        }

        [Fact]
        public void A_question_answered_here_is_not_asked_again_by_a_file_that_still_has_it()
        {
            OpenProject project = Renamed();
            IReadOnlyList<TableContent> file = _rig.Files.Files[Rig.TowerA].Tables;
            project.Keep(project.Questions.Single());
            Assert.Equal("", Asked(Save(project, file)));

            project = Renamed();
            project.Rename(project.Questions.Single(), out _);
            project = Save(project, Tables("P1 600 160; P9 600 150; P2 750 200", Rows(project, "zones") + "; P1 1 10; P1 2 20", Piles9));
            Assert.Equal(("P9 600 160; P2 750 200", ""), (Rows(project, "types"), Asked(project)));
        }

        [Fact]
        public void A_question_another_window_answered_is_not_asked_here_and_one_it_asked_is()
        {
            OpenProject project = Renamed();
            project.Set("types", "P2", "Pitch", 1);
            Assert.Equal("", Asked(Save(project, _rig.Files.Files[Rig.TowerA].Tables, null, false)));

            // Asked there about P2, which has another name here.
            project = Open();
            project.Rename("P2", "P5");
            IReadOnlyList<TableContent> there = Tables("P1 600 150; P2 710 200; P4 700 200", Zones + "; P4 1 30");
            string questions = QuestionText.Of(new[] { new ProjectQuestion("types", "P2", new[] { "P4" }, Of(Tables()).CellsOf("types", "P2"), Of(Tables()).PartsOf("types", "P2")) }, Of(there));
            project = Save(project, there, questions, false);
            Assert.Equal(("P1 600 150; P5 710 200; P4 700 200", "P5 {P4}*"), (Rows(project, "types"), Asked(project)));
            project.Rename(project.Questions.Single(), out _);
            Assert.Equal("P1 600 150; P4 710 200", Rows(project, "types"));
        }

        // The question about P1 and P9 is open, and something else is changed here. Then the file was changed again.
        [Theory]
        [InlineData("P1 600 160; P8 600 150; P2 700 200", "P1 {P8}*")]
        [InlineData("P1 600 160; P2 700 200", "P1 {}")]
        [InlineData("P1 600 160; P9 600 150; P2 700 200; P7 1 1", "P1 {P9}*")]
        [InlineData("P1 999 160; P9 600 150; P2 700 200", "P1 {P9}")]
        [InlineData("P9 600 150; P2 700 200", "")]
        public void Each_join_brings_the_names_of_a_question_up_to_date(string types, string asked)
        {
            OpenProject project = Renamed();
            project.Set("piles", "K3", "Level", -9);
            Assert.Equal(asked, Asked(Save(project, Tables(types, Rows(project, "zones"), Piles9))));
        }

        [Fact]
        public void A_kept_row_that_goes_there_once_more_is_asked_about_from_the_version_that_had_it()
        {
            // P1 has pitch 160 in the file by now. Its diameter is changed here, and in Excel it is P7.
            OpenProject project = Renamed();
            project.Set("types", "P1", "Diameter", 640);
            project = Save(project, Tables("P7 600 170; P2 700 200", "P7 1 10; P7 2 20; P2 1 30", Piles9.Replace("P9", "P7")));
            Assert.Equal(("P7 600 170; P1 640 160; P2 700 200", "P1 {P7}*"), (Rows(project, "types"), Asked(project)));

            // The pitch was the file's by then, so only Excel changed it since.
            project.Rename(project.Questions.Single(), out IReadOnlyList<JoinNote> notes);
            Assert.Equal(("P7 640 170; P2 700 200", ""), (Rows(project, "types"), Told(notes)));
        }

        [Fact]
        public void A_sheet_that_is_gone_there_and_columns_in_another_order_leave_a_question_as_it_is()
        {
            OpenProject project = Renamed();
            IReadOnlyList<TableContent> file = _rig.Files.Files[Rig.TowerA].Tables;
            string questions = _rig.Files.Files[Rig.TowerA].OpenQuestions;
            project.Set("piles", "K3", "Level", -9);
            Assert.Equal("P1 {P9}*", Asked(Save(project, file.Skip(1).ToArray())));

            TableContent[] turned = file.Select(t => new TableContent(t.TableId, t.ExcelName, t.HeaderRow, t.Headers.Reverse().ToList(), t.Rows.Select(r => (IReadOnlyList<CellValue>)r.Reverse().ToList()))).ToArray();
            Assert.Equal("P1 {P9}*", Asked(Open(turned, questions)));
        }

        // What the first reads found.
        [Theory]
        [InlineData("P9 600 150; P2 700 200", Zones9, "P9 640 160; P2 700 200", "")]
        [InlineData("P9 600 170; P2 700 200", Zones9, "P9 640 170; P2 700 200", "CellsTaken types P9 [types P1 Pitch ht 160|170]")]
        public void What_was_typed_before_the_question_goes_over_also_where_the_kept_row_is_deleted_there_once_more(string types, string zones, string joined, string told)
        {
            OpenProject project = Renamed();
            project.Set("types", "P1", "Diameter", 640);
            project = Save(project, Tables(types, zones, Piles9));
            Assert.Equal("P1 {P9}*", Asked(project));
            project.Rename(project.Questions.Single(), out IReadOnlyList<JoinNote> notes);
            Assert.Equal((joined, told), (Rows(project, "types"), Told(notes)));
        }

        [Fact]
        public void The_button_does_not_come_back_with_a_second_deletion_there()
        {
            foreach ((string there, string asked) in new[] { ("P9 600 150", "P1 {P9}"), ("P7 1 1", "P1 {P7}"), ("P9 600 150; P7 1 1", "P1 {P9,P7}") })
            {
                OpenProject project = Open(Tables("P1 700 160; P9 600 150"), "1|types|P1|1|P9|");
                project.Set("types", "P1", "Pitch", 170);
                Assert.Equal(asked, Asked(Save(project, Tables(there))));
            }
        }

        [Fact]
        public void A_new_row_renamed_there_again_is_named_by_its_name_there_also_where_it_was_changed_here()
        {
            OpenProject project = Renamed();
            project.Set("types", "P9", "Diameter", 700);
            project = Save(project, Tables("P1 600 160; P8 600 150; P2 700 200", Rows(project, "zones").Replace("P9", "P8"), Piles9.Replace("P9", "P8")));
            Assert.Equal("P1 {P8}*; P9 {P8}*", Asked(project));

            // Whichever is answered first, both have their changes in the one row that is left.
            project.Rename(project.Questions[1], out _);
            project.Rename(project.Questions.Single(), out IReadOnlyList<JoinNote> notes);
            Assert.Equal(("P8 700 160; P2 700 200", ""), (Rows(project, "types"), Told(notes)));
            project.Edits.Undo();
            project.Edits.Undo();
            project.Rename(project.Questions[0], out _);
            project.Rename(project.Questions.Single(), out notes);
            Assert.Equal(("P8 700 160; P2 700 200", ""), (Rows(project, "types"), Told(notes)));
        }

        [Fact]
        public void A_new_row_deleted_here_makes_no_room_for_another_one()
        {
            OpenProject project = Renamed();
            project.Delete("P9");
            Assert.Equal("P1 {}", Asked(Save(project, Tables("P1 600 160; P9 600 150; P2 700 200; P7 900 250", Zones + "; P9 1 10; P9 2 20", Piles9))));
        }

        [Theory]
        [InlineData("P1 600 160; P1 900 250; P9 600 150", 6, "P1 {P9}")]
        [InlineData("P1 600 160; P9 600 150; P9 900 250", 7, "P1 {P9}")]
        public void A_repeated_name_put_right_leaves_the_question_and_nobody_can_say_which_row_it_means(string types, int deleted, string asked)
        {
            OpenProject project = Open(Tables(types), "1|types|P1|1|P9|");
            project.Do(b => b.DeleteRow("types", new RowRef(types.Contains("P1 9") ? "P1" : "P9", deleted)));
            Assert.Equal(asked, Asked(project));
        }

        // What the second reads found.
        [Fact]
        public void The_row_that_is_left_of_a_repeated_name_keeps_the_question_under_a_new_name()
        {
            OpenProject project = Open(Tables("P1 600 160; P1 900 250; P9 600 150"), "1|types|P1|1|P9|");
            project.Do(b => b.DeleteRow("types", new RowRef("P1", 6)));
            project.Rename("P1", "P5");
            Assert.Equal("P5 {P9}", Asked(project));
            project.Edits.Undo();
            Assert.Equal("P1 {P9}", Asked(project));

            // Of two that share it, the one that has it still.
            project.Edits.Undo();
            project.Do(b => b.Set("types", new RowRef("P1", 5), "Type", CellValue.FromText("P5")));
            Assert.Equal("P1 {P9}", Asked(project));
        }

        [Fact]
        public void Another_windows_answer_counts_also_where_the_name_is_repeated()
        {
            const string types = "P1 600 160; P1 900 250; P9 600 150; P2 1 1";
            OpenProject project = Open(Tables(types), "1|types|P1|1|P9|");
            project.Set("types", "P2", "Pitch", 5);
            Assert.Equal("", Asked(Save(project, Tables(types), null, false)));
        }

        // P1's question ends as P1 is deleted here. P2 takes the name, and P2's own question goes by P2's names.
        [Fact]
        public void A_name_given_on_does_not_take_the_question_of_the_row_that_had_it()
        {
            OpenProject project = Open(Tables("P1 600 160; P9 600 150; P2 700 210; P8 700 200", ""), "1|types|P1|1|P9|\n1|types|P2|1|P8|");
            project.Delete("P1");
            project.Rename("P2", "P1");
            Assert.Equal("P1 {P8}", Asked(project));

            // Another window has answered P1's, not P2's.
            Assert.Equal("P1 {P8}", Asked(Save(project, Tables("P1 600 160; P9 600 150; P2 700 210; P8 700 200", ""), "1|types|P2|1|P8|", false)));
        }

        [Fact]
        public void A_new_row_renamed_there_after_an_answer_that_is_undone_is_named_and_one_that_went_before_makes_no_room()
        {
            OpenProject project = Renamed();
            project.Keep(project.Questions.Single());
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(project).Result.Problem);
            project.Edits.Undo();
            Assert.Equal("P1 {P8}*", Asked(Save(project, Tables("P8 600 150; P1 600 160; P2 700 200", Rows(project, "zones").Replace("P9", "P8"), Piles9.Replace("P9", "P8")))));

            project = Open(Tables("P1 600 160; P2 700 200"), "1|types|P1|1|P9|");
            project.Set("types", "P2", "Pitch", 5);
            Assert.Equal("P1 {}", Asked(Save(project, Tables("P1 600 160; P2 700 200; P8 900 250"))));
        }

        [Fact]
        public void With_both_rows_of_a_repeated_name_deleted_the_question_has_ended()
        {
            OpenProject project = Open(Tables("P1 600 160; P9 600 150; P1 900 250"), "1|types|P1|1|P9|");
            project.Do(b => b.DeleteRow("types", new RowRef("P1", 5)).DeleteRow("types", new RowRef("P1", 7)));
            Assert.Equal("", Asked(project));
            project.Edits.Undo();
            Assert.Equal("P1 {P9}", Asked(project));
        }

        // Why no more is needed than to look at the names a file brings.
        [Fact]
        public void The_window_gives_no_row_the_name_of_another()
        {
            OpenProject project = Renamed();
            Assert.Equal(EditStatus.Refused, project.Edits.Submit(new EditBatch("Rename").Set("types", project.Row("types", "P2"), "Type", CellValue.FromText("P1"))).Status);
        }

        [Fact]
        public void A_name_another_window_added_to_the_question_joins_it()
        {
            OpenProject project = Renamed();
            project.Set("types", "P2", "Pitch", 1);
            Assert.Equal("P1 {P9,P8}", Asked(Save(project, Tables("P9 600 150; P1 600 160; P2 700 200; P8 1 1", Rows(project, "zones"), Piles9), "1|types|P1|2|P9|P8|", false)));
        }

        [Fact]
        public void A_column_that_is_not_the_products_is_told_and_not_written()
        {
            OpenProject project = Open(Tables().Select(t => t.TableId != "types" ? t : ProjectJoinTests.Table("types", "P1 600 150 mine; P9 600 150 _", "Type", "Diameter", "Pitch", "Mine")).ToArray());
            var notes = new List<JoinNote>();
            QuestionTables now = Of(Now(project));
            var row = new Dictionary<string, CellValue>(StringComparer.OrdinalIgnoreCase) { ["Diameter"] = CellValue.FromNumber(600), ["Pitch"] = CellValue.FromNumber(150) };
            EditBatch batch = OpenQuestions.Renamed(now, new ProjectQuestion("types", "P1", new[] { "P9" }, row, now.PartsOf("types", "P1")), notes);
            Assert.Equal(("CellsTaken types P9 [types P1 Mine ht mine|]", false), (Told(notes), batch.Sets.Any(s => s.Header == "Mine")));
            Assert.Equal(EditStatus.Written, project.Edits.Submit(batch).Status);
        }

        [Fact]
        public void New_rows_that_several_questions_name_are_written_once()
        {
            QuestionTables tables = Of(Tables("P1 1 1; P2 1 1; P9 1 1", "", "K1 P1 1; K2 P1 1; K3 P1 1; K7 P1 1; K8 P1 1"));
            ProjectQuestion Q(string id, string key, params string[] news) => new ProjectQuestion(id, key, news, null, null);
            string text = QuestionText.Of(new[] { Q("types", "P1", "P9"), Q("types", "P2", "P9"), Q("piles", "K1", "K7", "K8"), Q("piles", "K2", "K7", "K8"), Q("piles", "K3", "K8", "K7") }, tables);
            Assert.Equal("1|types|P1|1|P9|\n1|types|P2|=|\n1|piles|K1|2|K7|K8|\n1|piles|K2|=|\n1|piles|K3|2|K8|K7|", text);
            Assert.Equal("P9 P9 K7,K8 K7,K8 K8,K7", string.Join(" ", QuestionText.Read(text, tables, out _).Select(q => string.Join(",", q.News))));

            // Also after a line whose own row is gone.
            Assert.Equal("P9", QuestionText.Read(text, Of(Tables("P2 1 1; P9 1 1", "", "")), out _).Single().News.Single());
        }

        [Fact]
        public void A_pile_whose_type_was_renamed_here_goes_by_the_types_new_name()
        {
            OpenProject project = Open();
            project.Do(b => b.Set("types", project.Row("types", "P1"), "Type", CellValue.FromText("P5")).Set("piles", project.Row("piles", "K2"), "Type", CellValue.FromText("P5")).Set("piles", project.Row("piles", "K1"), "Type", CellValue.FromText("P2")));
            project = Save(project, Tables(piles: "K9 P1 -1; K2 P1 -2; K3 P2 -3"));
            Assert.Equal(("K9 P5 -1; K1 P2 -1; K2 P5 -2; K3 P2 -3", "piles K1 {K9}*"), (Rows(project, "piles"), Asked(project)));

            // Renamed once more while the question waits.
            project.Do(b => b.Set("types", project.Row("types", "P5"), "Type", CellValue.FromText("P6")).Set("piles", project.Row("piles", "K9"), "Type", CellValue.FromText("P6")).Set("piles", project.Row("piles", "K2"), "Type", CellValue.FromText("P6")));
            project.Rename(project.Questions.Single(), out IReadOnlyList<JoinNote> notes);
            Assert.Equal(("K9 P2 -1; K2 P6 -2; K3 P2 -3", ""), (Rows(project, "piles"), Told(notes)));
        }

        [Fact]
        public void A_zone_typed_before_the_question_goes_over_after_a_second_deletion_there()
        {
            OpenProject project = Open();
            project.Set("zones", "P1\u001F2", "Length", 25);
            project = Save(project, Tables(Types9, Zones9, Piles9));
            project.Set("piles", "K3", "Type", "P1");
            project = Save(project, Tables(Types9, Zones9, Piles9));
            project.Rename(project.Questions.Single(), out IReadOnlyList<JoinNote> notes);
            Assert.Equal((Types9, "P9 1 10; P9 2 25; P2 1 30", ""), (Rows(project, "types"), Rows(project, "zones"), Told(notes)));
        }

        // A save of today's kind, onto a file nobody changed, and the file opened again.
        private OpenProject Saved(OpenProject project)
        {
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(project).Result.Problem);
            Assert.Equal(ProjectState.Saved, project.State);
            _rig.Projects.Close(project);
            return _rig.Opened();
        }

        [Fact]
        public void A_save_writes_the_questions_that_wait_with_the_names_and_the_row_of_that_moment()
        {
            OpenProject project = Open();
            project.Set("types", "P1", "Pitch", 160);
            project.Set("piles", "K3", "Level", -9);
            project = Save(project, Tables(Types9, Zones9, "K1 P9 -1; K2 P9 -2; K7 P2 -3"));

            // One of two is answered. The row of the other is changed, and then renamed.
            project.Keep(project.Questions[1]);
            project = Saved(project);
            Assert.Equal("P1 {P9}*", Asked(project));
            project.Set("types", "P1", "Diameter", 640);
            project = Saved(project);
            Assert.Equal("P1 {P9}*", Asked(project));
            project.Rename("P1", "P7");
            project = Saved(project);
            Assert.Equal("P7 {P9}*", Asked(project));

            // Changed in Excel, saved here with nothing done to it, and changed back in Excel: the button is gone for good.
            IReadOnlyList<TableContent> file = _rig.Files.Files[Rig.TowerA].Tables;
            string questions = _rig.Files.Files[Rig.TowerA].OpenQuestions;
            project = Open(file.Select(t => t.TableId == "types" ? Tables("P9 600 150; P7 999 160; P2 700 200")[0] : t).ToArray(), questions);
            Saved(project);
            Assert.Equal("P7 {P9}", Asked(Open(file, _rig.Files.Files[Rig.TowerA].OpenQuestions)));
        }

        [Fact]
        public void An_answer_undone_after_a_save_leaves_the_button_only_where_the_row_was_not_changed_there()
        {
            foreach ((string types, string asked) in new[] { ("P9 600 150; P1 600 160; P2 700 200", "P1 {P9}*"), ("P9 600 150; P1 999 160; P2 700 200", "P1 {P9}") })
            {
                OpenProject project = Renamed();
                project.Keep(project.Questions.Single());
                Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(project).Result.Problem);
                project.Edits.Undo();
                Assert.Equal(asked, Asked(Save(project, Tables(types, Rows(project, "zones"), Piles9))));
            }
        }

        [Fact]
        public void Whoever_hears_of_an_answer_finds_its_step()
        {
            OpenProject project = Renamed();
            var heard = new List<(bool, bool, string)>();
            _rig.Projects.Changed += () => heard.Add((project.Edits.CanUndo, project.Edits.CanRedo, project.Edits.UndoDescription));
            project.Keep(project.Questions.Single());
            project.Edits.Undo();
            project.Edits.Redo();
            Assert.Equal(new[] { (true, false, "Keep P1"), (false, true, null), (true, false, "Keep P1") }, heard);
        }

        [Fact]
        public void Sixty_piles_renamed_at_once_are_asked_about_in_a_text_that_Excel_keeps()
        {
            string Many(string letter, int level) => string.Join("; ", Enumerable.Range(101, 60).Select(i => letter + i + " P2 " + level));
            OpenProject project = Open(Tables(piles: Many("K", -1)));
            project.Do(b =>
            {
                foreach (RowSnapshot row in project.Edits.Current.Tables["piles"].Rows) b.Set("piles", new RowRef(row.Key, row.SheetRow), "Level", CellValue.FromNumber(-2));
            });
            project = Save(project, Tables(piles: Many("A", -1)));
            string text = _rig.Files.Files[Rig.TowerA].OpenQuestions;
            Assert.True(text.Length <= QuestionText.Most, text.Length.ToString());
            Assert.Equal((60, true), (project.Questions.Count, project.Questions.All(q => q.News.Count == 60)));
        }

        [Fact]
        public void A_number_read_back_one_bit_off_is_no_change_of_the_row()
        {
            double diameter = 0.1 + 0.2;
            QuestionTables With(double value) => Of(Tables().Select(t => t.TableId != "types" ? t : new TableContent("types", "PileX_types", 4, new[] { "Type", "Diameter" }, new[] { new[] { CellValue.FromText("P1"), CellValue.FromNumber(value) } })));
            Assert.Equal(With(diameter).Fingerprint("types", "P1"), With(BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(diameter) + 1)).Fingerprint("types", "P1"));
            Assert.NotEqual(With(diameter).Fingerprint("types", "P1"), With(0.3001).Fingerprint("types", "P1"));
        }

        [Fact]
        public void The_new_rows_have_their_names_of_here_where_another_window_asked_and_the_old_ones_where_a_rename_is_taken_back()
        {
            // Asked there about P1, with P2 among the names, which is P5 here.
            OpenProject project = Open();
            project.Rename("P2", "P5");
            Assert.Equal("P1 {P5}", Asked(Save(project, Tables(), "1|types|P1|1|P2|", false)));

            // P9 is P5 here, and there a P5 of its own came.
            project = Renamed();
            project.Rename("P9", "P5");
            project = Save(project, Tables("P9 600 150; P1 600 160; P2 700 200; P5 1 1", Rows(project, "zones").Replace("P5", "P9"), Piles9));
            Assert.Equal(("P9 600 150; P1 600 160; P2 700 200; P5 1 1", "P1 {P9}*"), (Rows(project, "types"), Asked(project)));
        }

        [Fact]
        public void A_question_takes_the_old_names_back_with_the_rows()
        {
            // P1 is P5 here. There a P5 of its own came, so P5 is P1 again.
            OpenProject project = Renamed();
            project.Rename("P1", "P5");
            project = Save(project, Tables("P1 600 160; P9 600 150; P2 700 200; P5 1 1", Rows(project, "zones").Replace("P5", "P1"), Piles9));
            Assert.Equal(("P1 600 160; P9 600 150; P2 700 200; P5 1 1", "P1 {P9}*"), (Rows(project, "types"), Asked(project)));
        }

        [Fact]
        public void A_pile_renamed_there_is_asked_about_too()
        {
            OpenProject project = Open();
            project.Set("piles", "K1", "Level", -9);
            project = Save(project, Tables(piles: "K1a P1 -1; K2 P1 -2; K3 P2 -3"));
            Assert.Equal("piles K1 {K1a}*", Asked(project));
            project.Rename(project.Questions.Single(), out _);
            Assert.Equal("K1a P1 -9; K2 P1 -2; K3 P2 -3", Rows(project, "piles"));
        }

        [Fact]
        public void Several_are_asked_in_the_order_they_came()
        {
            OpenProject project = Open();
            project.Set("types", "P1", "Pitch", 160);
            project.Set("piles", "K3", "Level", -9);
            project = Save(project, Tables(Types9, Zones9, "K1 P9 -1; K2 P9 -2; K7 P2 -3"));
            Assert.Equal("P1 {P9}*; piles K3 {K7}*", Asked(project));
            project.Keep(project.Questions[0]);
            Assert.Equal("piles K3 {K7}*", Asked(project));
        }

        [Fact]
        public void Every_value_comes_back_from_the_text_whatever_is_in_it()
        {
            var row = new Dictionary<string, CellValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["Diameter"] = CellValue.FromNumber(0.1 + 0.2), ["Pitch"] = CellValue.FromText("a|b\\c\r\n\u0001 سؤال 😀 \uFFFF"), ["Mine"] = CellValue.FromBoolean(true), ["Not"] = CellValue.FromBoolean(false), ["Err"] = CellValue.FromError(2042),
            };
            QuestionTables tables = Of(Tables("P|1 600 160; P\\9 1 1"));
            string text = QuestionText.Of(new[] { new ProjectQuestion("types", "P|1", new[] { "P\\9" }, row, new Dictionary<string, string> { ["zones"] = "ab" }) }, tables);
            Assert.True(text.All(c => c >= ' ' && c < '\uFFFE' && !char.IsSurrogate(c)));
            ProjectQuestion back = QuestionText.Read(text, tables, out bool isWhole).Single();
            Assert.Equal((true, "types", "P|1", "P\\9", "ab"), (isWhole, back.TableId, back.Key, back.News.Single(), back.Parts["zones"]));
            Assert.Equal(row.OrderBy(c => c.Key), back.Row.OrderBy(c => c.Key));
        }

        [Theory]
        [InlineData("P1 or P9?")]
        [InlineData("2|types|P1|1|P9|")]
        [InlineData("1|types|P1|1|")]
        [InlineData("1|types|P1|=|")]
        [InlineData("1|types|P1|x|P9|")]
        [InlineData("1|walls|P1|1|P9|")]
        [InlineData("1|types||1|P9|")]
        [InlineData("1|types|P1|9999999|P9|")]
        [InlineData("1|types|P\\1|1|P9|")]
        [InlineData("1|types|P1|1|P9|left|")]
        [InlineData("1|types|P1|1|P9|left|1|zones|")]
        [InlineData("1|types|P1|1|P9|left|0|Pitch|")]
        [InlineData("1|types|P1|1|P9|left|0|Pitch|x1|")]
        [InlineData("1|types|P1|1|P9|left|0|Pitch|nNaN|")]
        [InlineData("1|types|P1|1|P9|left|0|Pitch|n1|Pitch|n2|")]
        public void A_line_that_is_no_question_is_left_out_and_logged(string line)
        {
            OpenProject project = Open(Tables("P1 600 160; P9 600 150"), line + "\n1|types|P9|0|");
            Assert.Equal("P9 {}", Asked(project));
            Assert.Contains(_rig.Logged, m => m.Contains("question"));
        }

        [Theory]
        [InlineData("walls", "Type", "types")]
        [InlineData("piles", "Kind", "types")]
        [InlineData("piles", "Type", "walls")]
        [InlineData("piles", "Type", "zones")]
        public void A_link_that_leads_nowhere_is_refused(string tableId, string header, string target) =>
            Assert.Throws<ArgumentException>(() => new ProjectFormat("PileX", 1, Format.Tables, links: new[] { new KeyLink(tableId, header, target) }));

        [Fact]
        public void A_link_to_a_table_whose_own_name_is_a_link_is_refused() =>
            Assert.Throws<ArgumentException>(() => new ProjectFormat("PileX", 1, Format.Tables, links: new[] { new KeyLink("types", "Type", "piles"), new KeyLink("piles", "Type", "types") }));

        [Fact]
        public void A_text_Excel_may_not_keep_whole_is_written_with_names_alone()
        {
            string types = string.Join("; ", Enumerable.Range(1, 200).Select(i => "P" + i + " 600 150"));
            QuestionTables tables = Of(Tables(types, "", ""));
            string text = QuestionText.Of(Enumerable.Range(1, 100).Select(i => new ProjectQuestion("types", "P" + i, new[] { "P" + (i + 100) }, tables.CellsOf("types", "P" + i), tables.PartsOf("types", "P" + i))).ToList(), tables);
            IReadOnlyList<ProjectQuestion> back = QuestionText.Read(text, tables, out bool isWhole);
            Assert.True(isWhole && text.Length <= QuestionText.Most, text.Length.ToString());
            Assert.Equal((100, true, false), (back.Count, back[0].CanRename, back[99].CanRename));
        }
    }
}
