using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using mbi.platform.drawing;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.project.file;
using mbi.rebarx.core;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>The same project choices apply to Checks, the summary and the exported warnings.</summary>
    public class WarningChoicesTests
    {
        private static TableSnapshot Settings(object value, string owner = null)
        {
            object[] cells = Example.Rows()[PileTables.Settings][0];
            Array.Resize(ref cells, RebarXTables.Settings.Columns.Count);
            cells[RebarXTables.Settings.Columns.ToList().IndexOf(RebarXTables.LegalOwnerSpec)] = owner;
            cells[RebarXTables.Settings.Columns.ToList().IndexOf(RebarXTables.Settings.FindColumn("Warning choices"))] = value;
            return Sheet.Read(RebarXTables.Settings, cells);
        }

        [Fact]
        public void Numeric_prefix_and_error_in_title()
        {
            var cells = RebarXTables.Settings.Columns.Select(c => c.Header == "Drawing number prefix" ? (object)2912
                : c.Header == "Drawing title" ? Sheet.Error(2042) : null).ToArray();
            var settings = Sheet.Read(RebarXTables.Settings, cells);
            Assert.Contains(settings.Problems, p => p.Header == "Drawing title");
            var input = PileInput.Read(Example.Workbook(settings));
            Assert.Equal("2912-01-A", RebarXSheets.TitleOf(input).DrawingNumber("P1", 1, "A"));
            Assert.Equal("PILE TYPE P1", RebarXSheets.TitleOf(input).DrawingTitle("P1"));
        }

        [Fact]
        public void Settings_before_the_title_fields_read_without_warnings()
        {
            var headers = RebarXTables.Settings.Columns.TakeWhile(c => c.Header != "Drawing number prefix")
                .Select(c => (object)c.Header).ToArray();
            var cells = Example.Rows()[PileTables.Settings][0];
            Array.Resize(ref cells, headers.Length);
            cells[headers.Length - 1] = "P-06 off";
            var settings = Sheet.ReadUnder(RebarXTables.Settings, headers, cells);
            Assert.Empty(settings.Problems);
            Assert.Equal("P-06 off", PileInput.Read(Example.Workbook(settings)).Warnings.Text);
        }

        // With 15 equal gaps over 17,925 mm, the only warning is P1's typed count.
        private static RebarXRead Read(object value, int bars = 20, TableSnapshot settings = null, TableSnapshot types = null,
                                       TableSnapshot piles = null, int spacing = 1195)
        {
            var book = Example.Workbook(settings ?? Settings(value),
                types ?? Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 3)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 10000, bars, 25), Sheet.Row("P1", 2, 8000, 10, 25)),
                Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 18000, 20, spacing)),
                piles ?? Example.Table(PileTables.Piles));
            return RebarXRead.Of(RebarXTables.All.ToDictionary(t => t, t => ReadResult.Of(book.Tables[t.TableId])), TextHasher.Instance);
        }

        /// <summary>The export and Issues use the same switch and count the rule once.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void MissingCharactersOnWarningsPage(bool on)
        {
            var cells = RebarXTables.Settings.Columns.Select(c => c.Header == "Project" || c.Header == "Drawn by"
                ? (object)"A\U0001D11E" : c.Header == "Warning choices" && !on ? "V-08 off" : null).ToArray();
            var read = Read(null, settings: Sheet.Read(RebarXTables.Settings, cells));
            var page = Page(read);
            Assert.Equal(on ? 2 : 0, page.Types.SelectMany(t => t.Findings).Count(f => f.RuleId == "V-08"));
            var pdf = WarningsPdf.Write(page, "", RebarXIssues.Place, SheetFont.Read(out _));
            Assert.Equal(on ? 2 : 0, Drawing.CadSheetText.FromPdf(pdf).Count(line => line.Contains("U+1D11E")));
            Assert.Equal(on ? 0 : 1, read.TurnedOff);
            Assert.Equal(on ? 2 : 0, RebarXFindings.Of(read.Input, read.Schedule).Count(f => f.Finding.RuleId == "V-08"));
        }

        /// <summary>The same key plan is printed on A1 and omitted on A3.</summary>
        [Fact]
        public async System.Threading.Tasks.Task LayoutTablePrintsLettersEvenWhenKeyPlanHidden()
        {
            var sample = await Drawing.ProjectPaperTests.TwoTypes();
            var piles = Sheet.Read(RebarXTables.Piles, Sheet.Row("P\U0001D11E", "P1", 1000, 2000, -2, -11.1, null, "PC1"),
                Sheet.Row("A2", "P2", 1004, 2000, -2, -11.1, null, "PC1"));
            var read = RebarXRead.Of(RebarXTables.All.ToDictionary(t => t,
                t => ReadResult.Of(t == RebarXTables.Piles ? piles : sample.Snapshot.Tables[t.TableId])), TextHasher.Instance);
            foreach (var size in new[] { SheetSize.A1, SheetSize.A3 })
            {
                var sheets = RebarXSheets.Of(read, size: size);
                Assert.Empty(sheets.NoSheets());
                bool visible = sheets.Columns.Values.Any(c => c.Placed.Any(p => p.Box.Id == "keyplan"));
                Assert.Equal(size == SheetSize.A1, visible);
                var warnings = ProjectWarnings.Of(size, read, sheets.Drawings.LeftOut);
                Assert.Contains(warnings.Types.SelectMany(t => t.Findings), f => f.RuleId == "V-08");
            }
        }

        /// <summary>Turning off P-04 leaves the layout disclosure in place.</summary>
        [Fact]
        public void LayoutWhenCountOff()
        {
            var read = Read("P-04 off", piles: Sheet.Read(RebarXTables.Piles,
                Sheet.Row("A", "P1", 1, 2), Sheet.Row("B", "P1")));
            var shown = RebarXFindings.Of(read.Input, read.Schedule);
            Assert.DoesNotContain(shown, w => w.Finding.RuleId == "P-04");
            Assert.Contains(shown, w => w.Finding.RuleId == "Layout position" && w.Finding.Title.Contains("B"));
        }

        /// <summary>An invalid diameter is already explained by the core rule on that cell.</summary>
        [Fact]
        public void DiameterReportedOnce()
        {
            var read = Read(null, types: Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", -1, 75, 18000, 3)));
            var shown = RebarXFindings.Of(read.Input, read.Schedule);
            Assert.Contains(shown, w => w.Finding.RuleId == PileRules.ValueImpossible);
            Assert.DoesNotContain(shown, w => w.Finding.RuleId == "Layout diameter");
        }

        private static ProjectWarnings Page(RebarXRead read) => ProjectWarnings.Of(SheetSize.A1, read, Array.Empty<PileLeftOut>());
        private static IReadOnlyList<string> Lines(RebarXRead read) => BbsSummary.Lines(BbsSchedule.Of(read.Input));
        private static IEnumerable<Issue> Issues(RebarXRead read) => RebarXFindings.Of(read.Input, read.Schedule).SelectMany(f => f.Issues);

        /// <summary>Unrecognized entries and absent settings keep the warning in each report.</summary>
        [Theory]
        [InlineData(null)]
        [InlineData("hello")]
        [InlineData("P-06 off, P-06 on")]
        [InlineData("X-99 off, P-06 maybe")]
        [InlineData("error")]
        [InlineData("missing")]
        [InlineData("empty")]
        public void The_recommended_warning_shows(string value)
        {
            TableSnapshot settings = null;
            if (value == "missing")
            {
                var headers = RebarXTables.Settings.Columns.TakeWhile(c => c.Header != "Warning choices").Select(c => (object)c.Header).ToArray();
                settings = Sheet.ReadUnder(RebarXTables.Settings, headers, Example.Rows()[PileTables.Settings][0]);
                Assert.Empty(settings.Problems);
            }
            if (value == "empty") settings = Sheet.Read(RebarXTables.Settings);
            var read = Read(value == "error" ? Sheet.Error(2042) : (object)value, settings: settings);
            Assert.Equal(0, read.TurnedOff);
            Assert.Contains(Issues(read), i => i.RuleId == "P-06");
            Assert.Contains(Page(read).Types.SelectMany(t => t.Findings), f => f.RuleId == "P-06");
            Assert.Contains(Lines(read), l => l.Contains("Piles has 24"));
            Assert.DoesNotContain(Lines(read), l => l.Contains("turned off"));
        }

        /// <summary>One fewer warning in the findings, Checks and export.</summary>
        [Fact]
        public void The_count_warning_disappears_everywhere()
        {
            var before = Read(null);
            var read = Read("P-06 off");
            before.Findings("P1", out _, out int was, out _);
            read.Findings("P1", out _, out int now, out _);
            Assert.Equal((1, 0), (was, now));
            Assert.DoesNotContain(Issues(read), i => i.RuleId == "P-06");
            Assert.Equal(1, read.TurnedOff);
            Assert.Equal(1, Page(before).Warnings);
            var page = Page(read);
            Assert.Empty(page.Types);
            Assert.False(page.IsEmpty);
            Assert.Equal("1 warning turned off in Settings", page.Count);
        }

        /// <summary>The disclosure follows the new counts and replaces the cell's warning.</summary>
        [Fact]
        public void The_summary_counts_only_visible_issues()
        {
            Assert.Equal("Errors 0 \u00B7 Warnings 1 \u00B7 Info 2", Lines(Read(null))[0]);
            var lines = Lines(Read("P-06 off"));
            Assert.Equal("Errors 0 \u00B7 Warnings 0 \u00B7 Info 2", lines[0]);
            Assert.Equal("1 warning is turned off in Settings.", lines[1]);
            Assert.DoesNotContain(lines, l => l.Contains("Piles has 24"));
        }

        /// <summary>A disclosure by itself still saves a PDF and reaches the status line.</summary>
        [Fact]
        public void The_export_keeps_the_disclosure_alone()
        {
            using var export = new ExportTests();
            export.CheckTurnedOff(Read("P-06 off").Snapshot);
        }

        /// <summary>Two occurrences of the same warning count once.</summary>
        [Fact]
        public void Rules_are_counted_once()
        {
            var piles = Example.Rows()[PileTables.Piles];
            piles[0][1] = "P2";
            var read = Read("P-06 off", types: Sheet.Read(RebarXTables.PileTypes,
                Sheet.Row("P1", 1200, 75, 18000, 3), Sheet.Row("P2", 1200, 75, 18000, 3)),
                piles: Sheet.Read(RebarXTables.Piles, piles));
            Assert.Equal(2, read.Schedule.Issues.Count(i => i.RuleId == "P-06"));
            Assert.Equal(1, read.TurnedOff);
        }

        /// <summary>Choices change the snapshot but leave every issue, mass and placement in the schedule.</summary>
        [Fact]
        public void Two_rules_can_be_hidden_without_changing_the_schedule()
        {
            var before = Read(null, 32);
            var read = Read(" p-06   OFF ,S-01 off", 32);
            Assert.Equal(2, read.TurnedOff);
            Assert.DoesNotContain(Issues(read), i => i.RuleId == "S-01" || i.RuleId == "P-06");
            Assert.Equal("2 warnings are turned off in Settings.", Lines(read)[1]);
            Assert.EndsWith("2 warnings turned off in Settings", Page(read).Count);
            Assert.NotEqual(before.Snapshot.Fingerprint, read.Snapshot.Fingerprint);
            Assert.Equal(before.Schedule.KgTotal, read.Schedule.KgTotal);
            Assert.Equivalent(before.Schedule.Issues, read.Schedule.Issues, strict: true);
            Assert.Equivalent(before.Schedule.Types.Single().Placements, read.Schedule.Types.Single().Placements, strict: true);
        }

        /// <summary>A cutting notice is an Info.</summary>
        [Fact]
        public void Hidden_info_is_not_counted_as_a_warning()
        {
            var read = Read("K-06 off");
            Assert.Contains(Issues(Read(null)), i => i.RuleId == "K-06");
            Assert.DoesNotContain(Issues(read), i => i.RuleId == "K-06");
            Assert.Equal(0, read.TurnedOff);
            Assert.EndsWith("Info 1", Lines(read)[0]);
            Assert.Equal(BbsSummary.Complete, Lines(read)[1]);
        }

        /// <summary>Bars that touch still stop the drawing.</summary>
        [Fact]
        public void Spacing_errors_stay()
        {
            var read = Read("S-01 off", 150);
            Assert.Contains(Issues(read), i => i.RuleId == "S-01" && i.Severity == IssueSeverity.Error);
            Assert.False(PileScenes.DrawnOf(read.Schedule)("P1"));
        }

        /// <summary>The Length cells cannot type an overlap, so supply the core's error directly.</summary>
        [Fact]
        public void Overlap_errors_stay()
        {
            var error = (Issue)typeof(Issue).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic).Single()
                .Invoke(new object[] { "Z-01", IssueSeverity.Error, null, null, new Dictionary<string, string> { ["problem"] = "overlap" } });
            Assert.Same(error, Assert.Single(Read("Z-01 off").Input.Warnings.Shown(new[] { error })));
        }

        /// <summary>A repeated mark keeps its table wording.</summary>
        [Fact]
        public void A_repeated_mark_stays()
        {
            var types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 3), Sheet.Row("P1", 900, 75, 18000, 3));
            var read = Read("V-03 off", types: types);
            Assert.Equal(0, read.TurnedOff);
            Assert.Contains(Issues(read), i => i.RuleId == "V-03");
            Assert.Equal(Lines(Read(null, types: types)), Lines(read));
        }

        /// <summary>The table's own problem remains in the export and summary.</summary>
        [Fact]
        public void The_legal_owner_warning_stays()
        {
            var read = Read(null, settings: Settings("P-06 off", "Unknown"));
            var page = Page(read);
            Assert.Equal("1 warning, 1 warning turned off in Settings", page.Count);
            Assert.EndsWith("the sheets print no legal owner.", Assert.Single(page.Types.SelectMany(t => t.Findings)).Title);
            Assert.Contains(Lines(read), l => l.Contains("the sheets print no legal owner"));
        }

        [Theory]
        [InlineData(null, false)]
        [InlineData("Z-12 off", false)]
        [InlineData("Z-12 on", true)]
        [InlineData("Z-09 off, Z-12 on", false)]
        public void The_project_requests_last_gaps_only_when_enabled(string cell, bool enabled)
        {
            var read = Read(cell, spacing: 2000);
            Assert.Equal(enabled, read.Schedule.Issues.Any(i => i.RuleId == "Z-12"));
            Assert.Equal(0, read.TurnedOff);
        }

        [Fact]
        public async System.Threading.Tasks.Task Case_workbooks_have_no_extra_warning_or_disclosure()
        {
            for (int n = 1; n <= 27; n++)
            {
                var book = await Drawing.SheetTextFitTests.Book(n);
                var read = RebarXRead.Of(RebarXTables.All.ToDictionary(t => t,
                    t => ReadResult.Of(book.Tables[t.TableId])), TextHasher.Instance);
                Assert.False(read.Input.Project.Preferences.EveryRingGap);
                Assert.DoesNotContain(read.Schedule.Issues, i => i.RuleId == "Z-12");
                Assert.Equal(0, read.TurnedOff);
                Assert.DoesNotContain(Lines(read), line => line.Contains("turned off"));
            }
        }

        [Fact]
        public void Last_gaps_do_not_count_as_turned_off()
        {
            var read = Read("P-06 off, Z-12 off", spacing: 2000);
            Assert.Equal("1 warning turned off in Settings", Page(read).Count);
            Assert.Equal("P-06 off", read.Input.Warnings.Text);
            var choices = read.Input.Warnings.With("Z-12", true);
            Assert.Equal("P-06 off, Z-12 on", choices.Text);
            Assert.Equal("P-06 off", choices.With("Z-12", false).Text);
        }

        /// <summary>Each constant belongs to exactly one approved group.</summary>
        [Fact]
        public void Every_rule_has_a_place()
        {
            var rules = typeof(PileRules).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue());
            Assert.Equal("V-01 V-02 V-03 V-04 Z-02 Z-05 Z-08 F-01 K-01 K-07 K-08 P-01 P-02 C-01 C-02 C-03 C-06".Split(' '),
                         WarningChoices.AlwaysOn);
            Assert.Equal(47, WarningChoices.Switchable.Count);
            Assert.Equal(new[] { "Z-12" }, WarningChoices.OffByDefault);
            Assert.Equal(rules.Concat(new[] { "V-08" }).OrderBy(r => r), WarningChoices.AlwaysOn.Concat(WarningChoices.Switchable)
                .Concat(WarningChoices.OffByDefault).OrderBy(r => r));
        }

        /// <summary>Write changes in rule order and keep unfamiliar entries.</summary>
        [Fact]
        public void The_cell_keeps_only_changes_and_unknown_entries()
        {
            var choices = WarningChoices.Of(CellValue.Empty).With("P-06", false);
            Assert.Empty(choices.With("P-06", true).Text);
            Assert.Throws<ArgumentException>(() => choices.With("V-03", false));
            var typed = WarningChoices.Of(CellValue.FromText("X-99 off, P-06 off, V-03 off, P-06 Maybe"));
            Assert.Equal("S-01 off, P-06 off, X-99 off, P-06 Maybe", typed.With("S-01", false).Text);
        }

        /// <summary>Project files keep the choice across reopening.</summary>
        [Fact]
        public void Choices_survive_reopening()
        {
            var host = new NoHost();
            var product = new RebarXProduct(() => DateTimeOffset.Now, SheetFontFile.Read);
            using var projects = new Projects(new[] { product }, new ProjectFiles(), TextHasher.Instance, host, host, () => DateTimeOffset.Now, TimeSpan.Zero);
            string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                var project = projects.New(product);
                var row = project.Edits.Current.Tables[PileTables.Settings].Rows.Single();
                Assert.True(row["Warning choices"].IsBlank);
                Assert.True(row["Note choices"].IsBlank);
                var edit = new EditBatch("Settings");
                var values = new Dictionary<string, string>
                {
                    ["Warning choices"] = "P-06 off", ["Note choices"] = "N-05 off", ["Drawing number prefix"] = "ABC-ST",
                    ["Document type"] = "رسم & تفاصيل", ["Drawing title"] = "TENSION & COMPRESSION", ["Scale"] = "1:50"
                };
                foreach (var pair in values)
                    edit.Set(PileTables.Settings, new RowRef(row.Key, row.SheetRow), pair.Key, CellValue.FromText(pair.Value));
                Assert.Equal(EditStatus.Written, project.Edits.Submit(edit).Status);
                string saved = Path.Combine(folder, "saved.xlsx");
                Assert.Equal(FileProblem.None, projects.SaveAsAsync(project, saved, false).Result.Problem);
                projects.Close(project);
                var book = projects.OpenAsync(saved).Result.Project.Edits.Current;
                Assert.Equal("P-06 off", PileInput.Read(book).Warnings.Text);
                Assert.False(PileInput.Read(book).NoteChoices.IsOn("N-05"));
                foreach (var pair in values)
                    Assert.Equal(CellValue.FromText(pair.Value), book.Tables[PileTables.Settings].Rows.Single()[pair.Key]);
            }
            finally { Directory.Delete(folder, true); }
        }
    }
}
