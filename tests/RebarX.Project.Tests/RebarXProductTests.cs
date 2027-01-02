using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RebarX.Tests;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.project.file;
using mbi.rebarx.core;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;
using static mbi.rebarx.ui.RebarXTables;

namespace RebarX.Project.Tests
{
    /// <summary>
    /// RebarX as a product (#2337): a workbook opened as a project, with the real reader and no Excel. Each file is written to a folder of the
    /// test's own.
    /// </summary>
    public sealed class RebarXProductTests : IDisposable
    {
        private const string Simple = "01-simple-pile.xlsx", Three = "12-three-types.xlsx";

        private static readonly DateTimeOffset Opened = new DateTimeOffset(2026, 12, 27, 9, 30, 0, TimeSpan.FromHours(3));

        private readonly string _folder = Path.Combine(Path.GetTempPath(), "RebarXProductTests-" + Guid.NewGuid().ToString("N"));
        private readonly List<string> _logged = new List<string>();
        private readonly RebarXProduct _product = new RebarXProduct(() => Opened, SheetFontOfWindows.Read);
        private readonly Sha256 _hasher = new Sha256();
        private readonly Projects _projects;

        public RebarXProductTests()
        {
            Directory.CreateDirectory(_folder);
            _projects = NewProjects();
        }

        private Projects NewProjects() => new Projects(new IProduct[] { _product }, new ProjectFiles(), _hasher, new AtOnce(), new Log(_logged), () => Opened, TimeSpan.Zero);

        public void Dispose()
        {
            _projects.Dispose();
            Directory.Delete(_folder, true);
        }

        private string FileOf(string name)
        {
            string path = Path.Combine(_folder, name);
            using (Stream from = typeof(RebarXProductTests).Assembly.GetManifestResourceStream("Cases/" + name))
            using (Stream to = File.Create(path)) from.CopyTo(to);
            return path;
        }

        private OpenProject Open(string name) => OpenPath(FileOf(name));

        private OpenProject OpenPath(string path)
        {
            ProjectOpened opened = Press(path);
            Assert.Equal((FileProblem.None, null, false), (opened.Problem, opened.Reason, opened.WasOpen));
            return opened.Project;
        }

        private ProjectOpened Press(string path) => _projects.OpenAsync(path).Result;

        private static RebarXProject Of(OpenProject project) => (RebarXProject)project.Work;

        private static IReadOnlyList<RowSnapshot> Piles(OpenProject project) => project.Edits.Current.Tables[PileTables.Piles].Rows;

        private static void Type(OpenProject project, double easting)
        {
            RowSnapshot first = Piles(project)[0];
            Assert.Equal(EditStatus.Written, project.Edits.Submit(new EditBatch("Type").Set(PileTables.Piles, new RowRef(first.Key, first.SheetRow), "Easting", CellValue.FromNumber(easting))).Status);
        }

        private static void AddPile(OpenProject project, string type = null)
        {
            TableSnapshot piles = project.Edits.Current.Tables[PileTables.Piles];
            var pile = new Dictionary<string, CellValue> { [HeaderOf(PileTables.Piles, PileTables.Pile)] = CellValue.FromText("P-99") };
            if (type != null) pile[HeaderOf(PileTables.Piles, PileTables.Type)] = CellValue.FromText(type);
            EditTicket ticket = project.Edits.Submit(new EditBatch("Add").InsertRow(PileTables.Piles, piles.BodyRowCount, pile));
            Assert.Equal((EditStatus.Written, "P-99"), (ticket.Status, Piles(project).Last().Key));
        }

        public static IEnumerable<object[]> Cases() => typeof(RebarXProductTests).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith("Cases/", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal).Select(n => new object[] { n.Substring("Cases/".Length) });

        // All that RebarX does with a project, with no workbook, no window and no dispatcher (#1956, task 11): what is worked out of the file that was
        // saved is what was worked out of the tables it was saved from.
        [Theory]
        [MemberData(nameof(Cases))]
        public void A_case_is_edited_checked_worked_out_saved_and_opened_again(string name)
        {
            OpenProject project = Open(name);
            string asOpened = Whole(project);
            Type(project, 1234.5);
            project.Check();
            Assert.Equal((ProjectState.UnsavedChanges, 1234.5), (project.State, Piles(project)[0]["Easting"].Number));
            Assert.Equal(FileProblem.None, _projects.SaveAsync(project).Result.Problem);
            string saved = Whole(project), path = project.Path;
            Assert.NotEqual(asOpened, saved);
            (string expected, string found) = Findings(project);
            Assert.Equal(expected, found);
            _projects.Close(project);

            OpenProject again = OpenPath(path);
            Assert.NotSame(project, again);
            Assert.Equal((ProjectState.Saved, saved), (again.State, Whole(again)));
            Assert.Empty(_logged);
        }

        [Fact]
        public void Old_case_opens_with_blank_title_fields()
        {
            var settings = Open(Three).Edits.Current.Tables[PileTables.Settings];
            var row = Assert.Single(settings.Rows);
            foreach (string header in new[] { "Drawing number prefix", "Document type", "Drawing title", "Scale" })
            {
                Assert.DoesNotContain(settings.Problems, problem => problem.Header == header);
                Assert.True(row[header].IsBlank);
            }
            Assert.Empty(_logged);
        }

        [Fact]
        public void The_open_schedule_includes_both_mass_totals()
        {
            OpenProject project = Open(Simple);
            RebarXProject work = Of(project);
            Assert.Same(project.Results, work.Results);
            Assert.True(work.IsUpToDate);
            var blocks = work.Results.Sheets.Sheets.Single().Blocks;
            Assert.Equal(new[] { "Summary", "Bar bending schedule", "Mass by bar size", "Mass by pile type" }, blocks.Select(b => b.Title));
            Assert.NotEmpty(blocks[0].Lines);
            Assert.Null(blocks[0].Table);
            Assert.Equal(new[] { 4, 3, 1 }, blocks.Skip(1).Select(b => b.Table.Rows.Count));
            Assert.Equal(("Total", 2800d), (blocks[2].Table.TotalRow[0].Text, blocks[2].Table.TotalRow[1].Number));
            Assert.Equal(("Total", 2800d), (blocks[3].Table.TotalRow[0].Text, blocks[3].Table.TotalRow[3].Number));
        }

        [Fact]
        public void Undo_restores_the_inputs_of_the_same_results()
        {
            OpenProject project = Open(Simple);
            RebarXProject work = Of(project);
            var original = work.Results;
            Type(project, 1234);
            Assert.Same(original, work.Results);
            Assert.False(work.IsUpToDate);
            project.Edits.Undo();
            Assert.True(work.IsUpToDate);
            Assert.Same(original, work.Results);
        }

        // A page asks at each drawing of it, so the tables are not hashed again until one of them changed.
        [Fact]
        public void The_fingerprint_is_worked_out_once_for_each_state_of_the_tables()
        {
            OpenProject project = Open(Simple);
            RebarXProject work = Of(project);
            int hashed = _hasher.Count;
            Assert.True(work.IsUpToDate);
            Assert.Equal(hashed, _hasher.Count);

            Type(project, 1234);
            Assert.False(work.IsUpToDate);
            hashed = _hasher.Count;
            Assert.False(work.IsUpToDate);
            Assert.Equal(hashed, _hasher.Count);

            // Read all tables once for the forms. Calculate should hash only the BBS it made.
            Assert.NotNull(work.Read);
            Assert.Equal(hashed + 1, _hasher.Count);
            hashed = _hasher.Count;
            Assert.Null(work.Calculate());
            Assert.True(work.IsUpToDate);
            Assert.Equal(hashed + 1, _hasher.Count);
        }

        [Fact]
        public void Results_replaced_without_a_local_calculation_are_current()
        {
            OpenProject project = Open(Simple);
            var work = Of(project);
            int calls = 0;
            work.Calculated += () => calls++;
            Type(project, 1234);
            Assert.False(work.IsUpToDate);
            using (var other = _product.Open(project, new Log(_logged)))
                Assert.Null(other.Calculate());
            Assert.Equal(0, calls);
            Assert.Same(project.Results, work.Results);
            Assert.True(work.IsUpToDate);
        }

        [Fact]
        public void The_schedule_depends_on_settings_but_not_parties()
        {
            OpenProject project = Open(Simple);
            var work = Of(project);
            var party = project.Edits.Current.Tables[PileTables.Parties].Rows.First();
            Assert.Equal(EditStatus.Written, project.Edits.Submit(new EditBatch("Address").Set(PileTables.Parties,
                new RowRef(party.Key, party.SheetRow), PileTables.Address, CellValue.FromText("Here"))).Status);
            Assert.True(work.IsUpToDate);
            var settings = project.Edits.Current.Tables[RebarXTables.Settings.TableId].Rows.Single();
            Assert.Equal(EditStatus.Written, project.Edits.Submit(new EditBatch("Drawn by").Set(RebarXTables.Settings.TableId,
                new RowRef(settings.Key, settings.SheetRow), RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.DrawnBy), CellValue.FromText("Changed"))).Status);
            Assert.False(work.IsUpToDate);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Calculate_announces_the_new_results_before_returning(bool save)
        {
            OpenProject project = Open(Simple);
            var work = Of(project);
            var original = work.Results;
            Type(project, 1234);
            var seen = new List<ProjectFileResults>();
            Thread caller = Thread.CurrentThread;
            work.Calculated += () =>
            {
                Assert.Same(caller, Thread.CurrentThread);
                seen.Add(work.Results);
            };
            if (save)
            {
                var saving = _projects.SaveAsync(project);
                Assert.Single(seen);
                Assert.Equal(FileProblem.None, saving.Result.Problem);
            }
            else Assert.Null(work.Calculate());
            Assert.NotSame(original, work.Results);
            Assert.Same(work.Results, Assert.Single(seen));
            Assert.True(work.IsUpToDate);
        }

        [Fact]
        public void There_are_21_cases() => Assert.Equal(21, Cases().Count());

        // Every table, the bar schedule and the findings, in words.
        private static string Whole(OpenProject project)
        {
            string Rows(IReadOnlyList<string> headers, IReadOnlyList<RowSnapshot> rows) => string.Join("\n", rows.Select(r => string.Join(" | ", headers.Select(h => r[h].ToString()))));
            ReadResult schedule = project.ReadResults(BbsTable.Schema);
            Assert.True(schedule.Found, schedule.Detail);
            return string.Join("\n\n", RebarXTables.All.Select(t => project.Edits.Current.Tables[t.TableId]).Select(t => t.TableId + "\n" + Rows(t.Headers, t.Rows))
                .Concat(new[] { Rows(schedule.Snapshot.Headers, schedule.Snapshot.Rows), Findings(project).Found }));
        }

        [Theory]
        [InlineData(Simple, 4)]
        [InlineData(Three, 10)]
        public void A_workbook_opens_as_a_project(string name, int piles)
        {
            OpenProject project = Open(name);
            Assert.Equal((Path.GetFileNameWithoutExtension(name), ProjectState.Saved, false), (project.Name, project.State, project.HasUnsavedWork));
            Assert.Equal(piles, Piles(project).Count);
            Assert.Equal(10, project.Edits.Current.Tables.Count);
            if (name == Simple) Assert.Equal(1000, Piles(project)[0]["Easting"].Number);
            Assert.Empty(_logged);
        }

        // The core finds nothing in the two workbooks as they are, so each is also made wrong: a pile of no type, which the table and the core both find, and
        // one of a type that is not there, which only the core does.
        [Theory]
        [InlineData(Simple)]
        [InlineData(Three)]
        public void Its_findings_are_those_of_RebarX_and_of_the_tables(string name)
        {
            OpenProject project = Open(name);
            (string expected, string found) = Findings(project);
            Assert.Equal(expected, found);
            int asOpened = found.Split('\n').Length;

            RowSnapshot first = Piles(project)[0];
            AddPile(project);
            Assert.Equal(EditStatus.Written, project.Edits.Submit(new EditBatch("Wrong").Set(PileTables.Piles, new RowRef(first.Key, first.SheetRow), "Type", CellValue.FromText("Nowhere"))).Status);
            project.Check();
            (expected, found) = Findings(project);
            Assert.Equal(expected, found);
            Assert.True(found.Split('\n').Length >= asOpened + 2, found);
        }

        // The checks run on another thread, while the user types on.
        [Fact]
        public async Task The_checks_are_of_the_tables_they_were_given_and_stop_when_they_are_told_to()
        {
            OpenProject project = Open(Simple);
            WorkbookSnapshot given = project.Edits.Current;
            AddPile(project);
            Assert.Empty((await project.Work.ValidateAsync(given, default)).Findings);
            Assert.Contains((await project.Work.ValidateAsync(project.Edits.Current, default)).Findings, f => f.RuleId != PileRules.RingGapsDiffer);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => project.Work.ValidateAsync(given, new CancellationToken(true)));
        }

        private static (string Expected, string Found) Findings(OpenProject project)
        {
            var expected = TableFindings.Of(project.Edits.Current, RebarXSections.SectionOf).ToDictionary(f => f.Key);
            foreach (Finding finding in RebarXFindings.Of(project.Edits.Current, default).Findings) expected[finding.Key] = finding;
            Assert.False(project.Findings.Current.ChecksFailed);
            string Lines(IEnumerable<Finding> findings) => string.Join("\n", findings.Select(Line).OrderBy(l => l, StringComparer.Ordinal));
            return (Lines(expected.Values), Lines(project.Findings.Current.Findings));
        }

        /// <summary>Calculate preserves the types' order in the workbook.</summary>
        [Fact]
        public void Calculate_saves_the_form()
        {
            var project = Open(Three);
            Assert.Null(project.Work.Calculate());
            Assert.Equal(new[] { "P1 bar schedule", "P2 bar schedule", "P3 bar schedule" }, project.Results.Sheets.Printed.Select(s => s.Name));
#if NET8_0
            Assert.Equal(FileProblem.None, _projects.SaveAsync(project).Result.Problem);
            using var file = System.IO.Compression.ZipFile.OpenRead(Path.Combine(_folder, Three));
            using var reader = new StreamReader(file.GetEntry("xl/workbook.xml").Open());
            Assert.Contains("P1 bar schedule", reader.ReadToEnd());
#endif
        }

        private static string Line(Finding finding) => finding.Severity + " " + finding.SectionId + " " + finding.Key + ": " + finding.Title + " " + finding.Detail;

        [Theory]
        [InlineData(Simple, 0)]
        [InlineData(Three, 12)]
        public void Its_bar_schedule_is_worked_out_as_it_opens(string name, int rows)
        {
            OpenProject project = Open(name);
            ReadResult read = project.ReadResults(BbsTable.Schema);
            Assert.True(read.Found, read.Detail);

            ResultTable expected = BbsSchedule.Of(PileInput.Read(project.Edits.Current)).Table;
            Assert.Equal(expected.Rows.Select(r => r.ToArray()), read.Snapshot.Rows.Select(r => BbsSchedule.Columns.Select(c => r[c.Header]).ToArray()));
            if (rows > 0) Assert.Equal(rows, read.Snapshot.Rows.Count);
        }

        [Fact]
        public void The_schedule_says_whose_it_is_when_it_was_worked_out_and_from_which_tables()
        {
            var given = new List<(ResultSheetSet Sheets, string Fingerprint)>();
            OpenProject project = Open(Simple);
            var kept = new Kept(project, given);
            using (IProductProject work = _product.Open(kept, new Log(_logged)))
            {
                Assert.Null(work.Calculate());
                ResultStamp stamp = given.Single().Sheets.Stamp;
                Assert.Equal("P1 bar schedule", Assert.Single(given.Single().Sheets.Printed).Name);
                Assert.Equal(("01-simple-pile", Opened), (stamp.WorkbookName, stamp.Calculated));

                // Of the seven pile tables: a change in Settings of the sheet's own words changes no schedule.
                string before = given.Single().Fingerprint;
                Type(project, 7);
                work.Calculate();
                Assert.NotEqual(before, given[1].Fingerprint);
                var seven = new WorkbookSnapshot(RebarXTables.BbsTables.Select(t => project.Edits.Current.Tables[t.TableId]), 0, new Sha256());
                Assert.Equal(seven.Fingerprint, given[1].Fingerprint);
                Assert.NotEqual(project.Edits.Current.Fingerprint, given[1].Fingerprint);
            }
        }

        [Fact]
        public void It_opens_while_Excel_holds_the_file()
        {
            string path = FileOf(Simple);
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read)) Assert.Equal(4, Piles(OpenPath(path)).Count);
        }

        [Fact]
        public void What_is_typed_stays_in_the_project_until_it_is_closed_and_never_reaches_the_file()
        {
            string path = FileOf(Simple);
            byte[] bytes = File.ReadAllBytes(path);
            DateTime written = File.GetLastWriteTimeUtc(path);
            OpenProject project = OpenPath(path);
            Type(project, 123.456);
            Assert.Equal((ProjectState.UnsavedChanges, true), (project.State, project.HasUnsavedWork));

            // A second press on the same file.
            ProjectOpened again = Press(path);
            Assert.Same(project, again.Project);
            Assert.Equal((true, 123.456), (again.WasOpen, Piles(again.Project)[0]["Easting"].Number));

            project.Edits.Undo();
            Assert.Equal((false, 1000.0), (project.HasUnsavedWork, Piles(project)[0]["Easting"].Number));

            Type(project, 123.456);
            _projects.Close(project);
            OpenProject anew = OpenPath(path);
            Assert.NotSame(project, anew);
            Assert.Equal((false, 1000.0), (anew.HasUnsavedWork, Piles(anew)[0]["Easting"].Number));
            Assert.Equal(bytes, File.ReadAllBytes(path));
            Assert.Equal(written, File.GetLastWriteTimeUtc(path));
        }

        [Fact]
        public void A_new_project_has_no_pile_and_one_row_of_settings()
        {
            OpenProject project = _projects.New(_product);
            Assert.Equal(("Project 1", ProjectState.NotSavedYet), (project.Name, project.State));
            Assert.Null(Of(project).Results);
            Assert.False(Of(project).IsUpToDate);
            Assert.Empty(Piles(project));
            RowSnapshot settings = project.Edits.Current.Tables[RebarXTables.Settings.TableId].Rows.Single();
            foreach (KeyValuePair<string, CellValue> cell in RebarXTables.StartingSettingsRow()) Assert.Equal(cell.Value, settings[cell.Key]);
            Assert.Null(project.Work.Calculate());
            Assert.True(project.ReadResults(BbsTable.Schema).Found);
            Assert.True(Of(project).IsUpToDate);
            var tables = Of(project).Results.Sheets.Sheets.Single().Tables.ToList();
            Assert.Equal(3, tables.Count);
            Assert.All(tables, table => Assert.Empty(table.Rows));
        }

        [Fact]
        public void A_pile_being_typed_is_not_told_what_it_lacks_until_it_is_left()
        {
            OpenProject project = Open(Simple);
            HashSet<string> before = Told(project);
            AddPile(project);

            Of(project).Typed = new TypedRow(PileTables.Piles, Piles(project).Last().SheetRow);
            project.Check();
            Assert.Empty(Told(project).Except(before));
            Assert.Equal(Of(project).Typed, Of(project).Read.Typed);

            Of(project).Typed = null;
            project.Check();
            Assert.Contains("Error Type is empty, so the pile is left out.", Told(project).Except(before));
            Assert.Null(Of(project).Read.Typed);
        }

        private static HashSet<string> Told(OpenProject project) =>
            new HashSet<string>(project.Findings.Current.Findings.Where(f => f.Severity == Severity.Error || f.Severity == Severity.Warning).Select(f => f.Severity + " " + f.Title));

        [Fact]
        public void The_core_runs_once_for_each_state_of_the_tables()
        {
            OpenProject project = Open(Simple);
            RebarXProject work = Of(project);
            int runs = 0;
            Func<IReadOnlyDictionary<TableSchema, ReadResult>, IContentHasher, RebarXRead> make = work.Core.Make;
            work.Core.Make = (reads, hasher) =>
            {
                runs++;
                return make(reads, hasher);
            };
            Type(project, 1);
            RebarXRead read = work.Read;
            Assert.NotNull(read);
            Assert.Same(read, work.Read);
            Assert.Same(project.Edits.Current.Tables[PileTables.Piles], work.ReadOf(RebarXTables.All.Single(t => t.TableId == PileTables.Piles)).Snapshot);
            Assert.Same(read, work.Read);

            Type(project, 2);
            Assert.NotSame(read, work.Read);
            Assert.Equal((2, 2.0), (runs, work.Read.Snapshot.Tables[PileTables.Piles].Rows[0]["Easting"].Number));
        }

        [Fact]
        public void Where_the_core_fails_there_is_no_read_and_the_log_says_so_once()
        {
            OpenProject project = Open(Simple);
            RebarXProject work = Of(project);
            work.Core.Make = (reads, hasher) => throw new InvalidOperationException();
            Type(project, 1);
            Assert.Null(work.Read);
            Assert.Null(work.Read);
            Assert.Single(_logged, m => m.Contains("could not work out the results"));

            // The tables are there all the same.
            Assert.True(work.ReadOf(RebarXTables.PileTypes).Found);
        }

        [Fact]
        public void A_table_that_is_none_of_the_projects_is_missing()
        {
            ReadResult read = Of(Open(Simple)).ReadOf(BbsTable.Schema);
            Assert.Equal((false, WriteOutcome.Missing), (read.Found, read.Outcome));
            Assert.Contains(BbsSchedule.TableName, read.Detail);
        }

        [Fact]
        public void The_product_is_RebarX_with_one_format_and_its_pages()
        {
            Assert.Equal(("rebarx", "RebarX", "rebarx"), (_product.Id, _product.Name, _product.Glyph));
            Assert.Same(_product.Format, _product.Format);
            Assert.Equal(("RebarX", 1), (_product.Format.Product, _product.Format.Version));
            Assert.Equal(RebarXTables.All, _product.Format.Tables);
            Assert.Equal(RebarXSections.SectionOf(PileTables.Piles), _product.SectionOf(PileTables.Piles));
            Assert.Throws<ArgumentNullException>(() => new RebarXProduct(null, SheetFontOfWindows.Read));
            Assert.Throws<ArgumentNullException>(() => new RebarXProduct(() => Opened, null));
        }

        [Fact]
        public void Only_zones_and_piles_name_a_pile_type_and_only_piles_name_a_cap()
        {
            var links = Open(Simple).Product.Format.Links;
            Assert.Equal(5, links.Count);
            foreach (string table in new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings, PileTables.Piles })
                Assert.Contains(links, l => l.TableId == table && l.Header == HeaderOf(table, PileTables.Type) && l.TargetTableId == PileTables.Types);
            Assert.Contains(links, l => l.TableId == PileTables.Piles && l.Header == HeaderOf(PileTables.Piles, PileTables.Cap) && l.TargetTableId == PileTables.Caps);
            Assert.DoesNotContain(links, l => l.TableId == PileTables.References);
        }

        private static EditBatch Set(OpenProject project, string table, string column, CellValue value)
        {
            RowSnapshot row = Assert.Single(project.Edits.Current.Tables[table].Rows);
            return new EditBatch("Change").Set(table, new RowRef(row.Key, row.SheetRow), HeaderOf(table, column), value);
        }

        private static void Rename(OpenProject project)
        {
            EditBatch batch = Set(project, PileTables.Types, PileTables.Type, CellValue.FromText("P9"));
            Assert.Null(PileTypeRenames.AddTo(batch, id => project.Edits.Current.Tables[id]));
            Assert.Equal(EditStatus.Written, project.Edits.Submit(batch).Status);
        }

        // Another program saves the same file first. The window takes in the joined rows after its own save.
        private void SaveWith(OpenProject here, Action<OpenProject> changeThere)
        {
            using var other = NewProjects();
            ProjectOpened there = other.OpenAsync(here.Path).Result;
            Assert.Equal(FileProblem.None, there.Problem);
            changeThere(there.Project);
            Assert.Equal(FileProblem.None, other.SaveAsync(there.Project).Result.Problem);
            Assert.Equal(FileProblem.None, _projects.SaveAsync(here).Result.Problem);
            here.TakeIn();
        }

        private static void TypesAndZones(OpenProject project, params string[] types)
        {
            foreach (string table in new[] { PileTables.Types, PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings })
            {
                string header = HeaderOf(table, PileTables.Type);
                Assert.Equal(types, project.Edits.Current.Tables[table].Rows.Select(r => r[header].Text).OrderBy(t => t));
            }
        }

        private static void AskedAboutP1(OpenProject project)
        {
            ProjectQuestion question = Assert.Single(project.Questions);
            Assert.Equal((PileTables.Types, "P1", "P9", true), (question.TableId, question.Key, Assert.Single(question.News), question.CanRename));
            TypesAndZones(project, "P1", "P9");
        }

        private static void ChangePitch(OpenProject project) =>
            Assert.Equal(EditStatus.Written, project.Edits.Submit(Set(project, PileTables.Spiral, PileTables.Pitch, CellValue.FromNumber(123))).Status);

        private static double Pitch(OpenProject project, string type) => project.Edits.Current.Tables[PileTables.Spiral].Rows
            .Single(r => r[HeaderOf(PileTables.Spiral, PileTables.Type)].Text == type)[HeaderOf(PileTables.Spiral, PileTables.Pitch)].Number;

        [Fact]
        public void A_spiral_changed_here_keeps_P1_and_its_zones_beside_P9()
        {
            OpenProject project = Open(Simple);
            ChangePitch(project);
            SaveWith(project, Rename);
            AskedAboutP1(project);
            Assert.Equal((123d, 150d), (Pitch(project, "P1"), Pitch(project, "P9")));
        }

        [Fact]
        public void A_pile_changed_here_keeps_its_Easting_under_P9_and_asks_about_P1()
        {
            OpenProject project = Open(Simple);
            string mark = Piles(project)[0].Key;
            Type(project, 1234.5);
            SaveWith(project, Rename);
            AskedAboutP1(project);
            RowSnapshot pile = Piles(project).Single(r => r.Key == mark);
            Assert.Equal(("P9", 1234.5), (pile[HeaderOf(PileTables.Piles, PileTables.Type)].Text, pile[HeaderOf(PileTables.Piles, PileTables.X)].Number));
        }

        [Fact]
        public void A_diameter_changed_here_keeps_P1_with_all_its_zones_beside_P9()
        {
            OpenProject project = Open(Simple);
            Assert.Equal(EditStatus.Written, project.Edits.Submit(Set(project, PileTables.Types, PileTables.Diameter, CellValue.FromNumber(1300))).Status);
            SaveWith(project, Rename);
            AskedAboutP1(project);
            var type = project.Edits.Current.Tables[PileTables.Types].Rows.Single(r => r.Key == "P1");
            Assert.Equal(1300, type[HeaderOf(PileTables.Types, PileTables.Diameter)].Number);
        }

        [Fact]
        public void Answering_that_P1_is_P9_takes_the_new_pitch_to_P9()
        {
            OpenProject project = Open(Simple);
            ChangePitch(project);
            SaveWith(project, Rename);
            Assert.Equal(EditStatus.Written, project.Rename(Assert.Single(project.Questions), out _).Status);
            Assert.Empty(project.Questions);
            TypesAndZones(project, "P9");
            Assert.Equal(123, Pitch(project, "P9"));
        }

        // As one renames in a sheet: the name in Pile types, and only the tables one thinks of.
        private static void RenameOnly(OpenProject project, params string[] tables)
        {
            foreach (string table in tables)
                Assert.Equal(EditStatus.Written, project.Edits.Submit(Set(project, table, PileTables.Type, CellValue.FromText("P9"))).Status);
        }

        [Theory]
        [InlineData(PileTables.Piles)]
        [InlineData(PileTables.Types)]
        [InlineData(PileTables.Spiral)]
        public void The_zones_that_the_other_program_left_under_P1_go_to_P9_with_the_answer(string changed)
        {
            OpenProject project = Open(Simple);
            if (changed == PileTables.Piles) Type(project, 5);
            else if (changed == PileTables.Types) Assert.Equal(EditStatus.Written, project.Edits.Submit(Set(project, PileTables.Types, PileTables.Diameter, CellValue.FromNumber(1300))).Status);
            else ChangePitch(project);
            SaveWith(project, there => RenameOnly(there, PileTables.Types));
            Assert.Equal(EditStatus.Written, project.Rename(Assert.Single(project.Questions), out IReadOnlyList<JoinNote> notes).Status);
            Assert.Empty(notes);
            TypesAndZones(project, "P9");
            Assert.Equal(changed == PileTables.Spiral ? 123 : 150, Pitch(project, "P9"));
            Assert.All(Piles(project), pile => Assert.Equal("P9", pile[HeaderOf(PileTables.Piles, PileTables.Type)].Text));
        }

        [Fact]
        public void Rings_the_other_program_left_under_P1_go_to_P9_and_the_user_is_asked_to_check_them()
        {
            OpenProject project = Open(Simple);
            Type(project, 5);
            SaveWith(project, there => RenameOnly(there, PileTables.Types, PileTables.Longitudinal, PileTables.Spiral));
            Assert.Equal(EditStatus.Written, project.Rename(Assert.Single(project.Questions), out IReadOnlyList<JoinNote> notes).Status);
            TypesAndZones(project, "P9");
            JoinNote note = Assert.Single(notes);
            Assert.Equal((JoinNoteKind.PartsTaken, PileTables.Rings, "P9", 0), (note.Kind, note.TableId, note.Key, note.Cells.Count));
            Assert.Equal(150, Pitch(project, "P9"));
        }

        [Fact]
        public void Renaming_P1_to_P9_here_moves_a_pile_added_there()
        {
            OpenProject project = Open(Simple);
            Rename(project);
            SaveWith(project, there => AddPile(there, "P1"));
            Assert.Equal("P9", Piles(project).Single(r => r.Key == "P-99")[HeaderOf(PileTables.Piles, PileTables.Type)].Text);
        }

        [Fact]
        public void With_no_change_here_only_P9_remains_and_nothing_is_asked()
        {
            OpenProject project = Open(Simple);
            SaveWith(project, Rename);
            Assert.Empty(project.Questions);
            TypesAndZones(project, "P9");
            Assert.All(Piles(project), pile => Assert.Equal("P9", pile[HeaderOf(PileTables.Piles, PileTables.Type)].Text));
        }

        // A project that keeps what it is given, on the tables of another.
        private sealed class Kept : IProject
        {
            private readonly OpenProject _project;
            private readonly List<(ResultSheetSet, string)> _given;

            internal Kept(OpenProject project, List<(ResultSheetSet, string)> given)
            {
                _project = project;
                _given = given;
            }

            public string Key => _project.Key;
            public string Name => _project.Name;
            public EditService Edits => _project.Edits;
            public IContentHasher Hasher => _project.Hasher;
            public IFindingsView Findings => _project.Findings;
            public string ReadOnlyReason => null;
            public void Check() => _project.Check();
            public ProjectFileResults Results => _project.Results;
            public ReadResult ReadResults(TableSchema schema) => _project.ReadResults(schema);

            public ResultSheetsWrite WriteResults(ResultSheetSet results, string inputFingerprint)
            {
                _given.Add((results, inputFingerprint));
                return _project.WriteResults(results, inputFingerprint);
            }
        }

        private sealed class Sha256 : IContentHasher
        {
            internal int Count { get; private set; }

            public string Sha256Hex(string text)
            {
                Count++;
                using (SHA256 hash = SHA256.Create()) return string.Concat(hash.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
            }
        }

        // The background's work runs where it is asked, so a test needs no wait. No change is waited out: the tests ask for the checks.
        private sealed class AtOnce : IValidationScheduler, IDisposable
        {
            public IDisposable After(TimeSpan delay, Action action) => this;

            public Task<T> Background<T>(Func<Task<T>> work) => work();

            public void Dispose()
            {
            }
        }

        private sealed class Log : IModuleLog
        {
            private readonly List<string> _lines;

            internal Log(List<string> lines) => _lines = lines;

            public void Info(string message)
            {
            }

            public void Warning(string message) => _lines.Add(message);

            public void Error(string message, Exception exception) => _lines.Add(message + " " + exception);
        }
    }
}
