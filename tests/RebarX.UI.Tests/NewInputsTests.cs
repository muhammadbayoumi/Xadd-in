using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.project.file;
using mbi.rebarx.project;
using mbi.rebarx.ui.results;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// #1132's 18 inputs, from the workbook to the core: what each cell gives, what a blank one takes, and the one switch that
    /// leaves the 16 no output reads out of a release (<see cref="RebarXTables.ShowsUnreadInputs"/>; the owner's «Developer
    /// build first (Recommended)», -7983077358). The suite runs with every input; <see cref="UnreadInputs.InARelease"/> runs
    /// a test without them. How the columns look is pinned by TableDefinitionTests and PageBodyTests.
    /// </summary>
    public class NewInputsTests
    {
        /// <summary>Case 01, including the schedule lines added per pile and the cell to correct.</summary>
        [Theory]
        [InlineData(false, null, 40, 0, 0, null)]
        [InlineData(false, 500, 40, 0, 0, null)]
        [InlineData(false, -5, 40, 0, 0, "V-01")]
        [InlineData(true, null, 40, 2, 5650, null)]
        [InlineData(true, 500, 40, 1, 8275, null)]
        [InlineData(true, 1200, 40, 2, 5650, "C-06")]
        [InlineData(true, -5, 40, 2, 5650, "V-01")]
        [InlineData(true, null, 0, 0, 0, "C-06")]
        public void Cap_steel_in_case_one(bool on, int? height, int projection, int stock, int cut, string rule)
        {
            const string box = "Spiral into the pile cap", length = "Spiral height in the pile cap";
            var host = new NoHost();
            using var projects = new Projects(new[] { new RebarXProduct(() => DateTimeOffset.Now, SheetFontFile.Read) },
                new ProjectFiles(), TextHasher.Instance, host, host, () => DateTimeOffset.Now, TimeSpan.Zero);
            string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                string file = Path.Combine(folder, "case.xlsx");
                using (var source = GetType().Assembly.GetManifestResourceStream("Cases/01-simple-pile.xlsx"))
                using (var target = File.Create(file)) source.CopyTo(target);
                var project = projects.OpenAsync(file).Result.Project;
                var original = project.Edits.Current;
                Assert.True(PileInput.Read(original).Project.Preferences.TransverseBelowHead);
                var row = original.Tables[PileTables.Settings].Rows.Single();
                object Cell(string header, bool enabled)
                {
                    if (header == box) return enabled;
                    if (header == length) return height;
                    if (header == "Bar projection") return projection;
                    var value = row[header];
                    if (value.Kind == CellKind.Number) return value.Number;
                    if (value.Kind == CellKind.Boolean) return value.Boolean;
                    return value.IsBlank ? null : value.Text;
                }
                WorkbookSnapshot WithSettings(bool enabled)
                {
                    var settings = Sheet.Read(RebarXTables.Settings, RebarXTables.Settings.Columns.Select(c => Cell(c.Header, enabled)).ToArray());
                    return Sheet.Workbook(original.Tables.Values.Select(t => t.TableId == PileTables.Settings ? settings : t).ToArray());
                }
                var book = WithSettings(on);
                var legacy = PileSchedule.Build(PileInput.Read(original).Project);
                Assert.Equal(75, legacy.Types.Single().Rings.First().At);
                Assert.Equal(75, legacy.Types.Single().Placements.First(p => p.Role == BarRole.Spiral).From);
                Assert.DoesNotContain(legacy.Issues, i => i.RuleId == PileRules.TransverseAtHead);
                var before = PileSchedule.Build(PileInput.Read(projection == 0 ? WithSettings(false) : original).Project).Types.Single().Bars;
                var type = PileSchedule.Build(PileInput.Read(book).Project).Types.Single();
                var extra = type.Placements.Where(p => p.InCap).Select(p => p.Bar).Distinct().ToArray();
                Assert.Equal(before.Select(b => (b.Bar, b.Length, b.PerPile)), type.Bars.Except(extra).Select(b => (b.Bar, b.Length, b.PerPile)));
                if (stock == 0) Assert.Empty(extra);
                else
                {
                    Assert.Equal(3, extra.Length);
                    Assert.Contains(extra, b => b.Bar == 12 && b.Length == 12000 && b.PerPile == stock);
                    Assert.Contains(extra, b => b.Bar == 12 && b.Length == cut && b.PerPile == 1);
                    Assert.Contains(extra, b => b.Bar == 20 && b.PerPile == 1);
                }
                // The case's last ring gap, which its bottom ring shortens, is told with or without the cap's spiral (#2470).
                Assert.Single(RebarXFindings.Of(book, default).Findings, f => f.RuleId == PileRules.RingGapsDiffer);
                var findings = RebarXFindings.Of(book, default).Findings.Where(f => f.RuleId != PileRules.RingGapsDiffer).ToList();
                if (rule == null) Assert.Empty(findings);
                else
                {
                    var finding = Assert.Single(findings);
                    Assert.Equal(rule, finding.RuleId);
                    Assert.Contains(TableEntities.Cell(PileTables.Settings, "", projection == 0 ? box : length), finding.Subjects);
                    if (rule == "V-01")
                    {
                        Assert.Equal(Severity.Warning, finding.Severity);
                        Assert.Equal("Spiral height in the pile cap is −5 mm; " + (on ? "the default height is used, as for a blank cell." : "it is not used."), finding.Title);
                        Assert.Equal(!on, finding.Detail.StartsWith("Spiral into the pile cap is off. It must be ", StringComparison.Ordinal));
                    }
                }
            }
            finally { Directory.Delete(folder, true); }
        }

        /// <summary>A new project saves both values in the project file.</summary>
        [Fact]
        public void Cap_settings_survive_reopening()
        {
            var host = new NoHost();
            var product = new RebarXProduct(() => DateTimeOffset.Now, SheetFontFile.Read);
            using var projects = new Projects(new[] { product }, new ProjectFiles(), TextHasher.Instance, host, host, () => DateTimeOffset.Now, TimeSpan.Zero);
            string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                var project = projects.New(product);
                var row = project.Edits.Current.Tables[PileTables.Settings].Rows.Single();
                const string head = "Spiral and rings 75 mm from head";
                Assert.True(row[head].Boolean);
                var at = new RowRef(row.Key, row.SheetRow);
                Assert.Equal(EditStatus.Written, project.Edits.Submit(new EditBatch("Cap")
                    .Set(PileTables.Settings, at, head, CellValue.FromBoolean(false))
                    .Set(PileTables.Settings, at, "Spiral into the pile cap", CellValue.FromBoolean(true))
                    .Set(PileTables.Settings, at, "Spiral height in the pile cap", CellValue.FromNumber(500))).Status);
                string saved = Path.Combine(folder, "saved.xlsx");
                Assert.Equal(FileProblem.None, projects.SaveAsAsync(project, saved, false).Result.Problem);
                projects.Close(project);
                var opened = PileInput.Read(projects.OpenAsync(saved).Result.Project.Edits.Current).Project.Preferences;
                Assert.False(opened.TransverseBelowHead);
                Assert.True(opened.SpiralIntoCap);
                Assert.Equal(500, opened.SpiralIntoCapLength);
            }
            finally { Directory.Delete(folder, true); }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Drawing_settings_survive_saving_and_switching_profiles(bool legacy)
        {
            var host = new NoHost();
            var product = new RebarXProduct(() => DateTimeOffset.Now, SheetFontFile.Read);
            using var projects = new Projects(new[] { product }, new ProjectFiles(), TextHasher.Instance, host, host, () => DateTimeOffset.Now, TimeSpan.Zero);
            string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                string sourceFile = Path.Combine(folder, "older.xlsx");
                if (legacy)
                {
                    using (var source = GetType().Assembly.GetManifestResourceStream("Cases/01-simple-pile.xlsx"))
                    using (var target = File.Create(sourceFile)) source.CopyTo(target);
                    var original = (await projects.OpenAsync(sourceFile)).Project;
                    Assert.Equal(SectionProfile.Standard, PileInput.Read(original.Edits.Current).Project.Preferences.Sections.Profile);
                    var tables = original.FileAsOpened.Tables.ToArray();
                    projects.Close(original);
                    // Existing tables keep their physical columns. Simulate the user appending just the 17 new headers in Excel.
                    int index = Array.FindIndex(tables, t => t.TableId == PileTables.Settings);
                    TableContent old = tables[index];
                    string[] added = RebarXTables.Settings.Columns.Select(c => c.Header).SkipWhile(h => h != "Section profile")
                        .TakeWhile(h => h != "Elevation profile").ToArray();
                    Assert.Equal(17, added.Length);
                    Assert.Empty(added.Intersect(old.Headers));
                    tables[index] = new TableContent(old.TableId, old.ExcelName, old.HeaderRow, old.Headers.Concat(added).ToArray(),
                        old.Rows.Select(r => r.Concat(Enumerable.Repeat(CellValue.Empty, added.Length)).ToArray()).ToArray());
                    sourceFile = Path.Combine(folder, "extended.xlsx");
                    File.WriteAllBytes(sourceFile, ProjectFileWriter.Write(product.Format, new ProjectFileContent(tables)));
                }
                var project = legacy ? (await projects.OpenAsync(sourceFile)).Project : projects.New(product);
                var row = project.Edits.Current.Tables[PileTables.Settings].Rows.Single();
                var at = new RowRef(row.Key, row.SheetRow);
                if (!legacy) Assert.Equal("Standard", row["Section profile"].Text);
                Assert.Equal(SectionProfile.Standard, PileInput.Read(project.Edits.Current).Project.Preferences.Sections.Profile);
                Assert.Equal(RingLabelMode.Grouped, PileInput.Read(project.Edits.Current).Project.Preferences.Elevation.RingLabels);
                Assert.Equal(EditStatus.Written, project.Edits.Submit(new EditBatch("Choose custom annotations")
                    .Set(PileTables.Settings, at, "Section profile", CellValue.FromText("Custom"))
                    .Set(PileTables.Settings, at, "Section cover", CellValue.FromBoolean(false))
                    .Set(PileTables.Settings, at, "Main bar leader", CellValue.FromBoolean(true))).Status);
                Assert.Equal(EditStatus.Written, project.Edits.Submit(new EditBatch("Show standard annotations")
                    .Set(PileTables.Settings, at, "Section profile", CellValue.FromText("Standard"))).Status);
                if (!legacy)
                {
                    Assert.Equal("B - Group matching zones", row["Ring labels"].Text);
                    Assert.Equal(EditStatus.Written, project.Edits.Submit(new EditBatch("Save custom elevation choices")
                        .Set(PileTables.Settings, at, "Elevation profile", CellValue.FromText("Custom"))
                        .Set(PileTables.Settings, at, "Ring labels", CellValue.FromText("C - Ring table"))
                        .Set(PileTables.Settings, at, "Elevation main leader", CellValue.FromBoolean(true))
                        .Set(PileTables.Settings, at, "Elevation ring leader", CellValue.FromBoolean(false))).Status);
                    Assert.Equal(EditStatus.Written, project.Edits.Submit(new EditBatch("Show standard elevation")
                        .Set(PileTables.Settings, at, "Elevation profile", CellValue.FromText("Standard"))).Status);
                }
                string saved = Path.Combine(folder, "saved.xlsx");
                Assert.Equal(FileProblem.None, (await projects.SaveAsAsync(project, saved, false)).Problem);
                projects.Close(project);
                var reopened = (await projects.OpenAsync(saved)).Project;
                SectionOptions Settings() => PileInput.Read(reopened.Edits.Current).Project.Preferences.Sections;
                Assert.True(Settings().Cover);
                Assert.False(Settings().MainLeader);
                row = reopened.Edits.Current.Tables[PileTables.Settings].Rows.Single();
                Assert.Equal(EditStatus.Written, reopened.Edits.Submit(new EditBatch("Restore custom annotations")
                    .Set(PileTables.Settings, new RowRef(row.Key, row.SheetRow), "Section profile", CellValue.FromText("Custom"))).Status);
                Assert.False(Settings().Cover);
                Assert.True(Settings().MainLeader);
                ElevationOptions Elevation() => PileInput.Read(reopened.Edits.Current).Project.Preferences.Elevation;
                Assert.Equal(legacy ? RingLabelMode.Grouped : RingLabelMode.Table, Elevation().RingLabels);
                Assert.True(Elevation().RingLeader);
                Assert.False(Elevation().MainLeader);
                if (!legacy)
                {
                    Assert.Equal(EditStatus.Written, reopened.Edits.Submit(new EditBatch("Restore custom elevation")
                        .Set(PileTables.Settings, new RowRef(row.Key, row.SheetRow), "Elevation profile", CellValue.FromText("Custom"))).Status);
                    Assert.Equal(RingLabelMode.Table, Elevation().RingLabels);
                    Assert.False(Elevation().RingLeader);
                    Assert.True(Elevation().MainLeader);
                }
            }
            finally { Directory.Delete(folder, true); }
        }

        [Theory]
        [InlineData(null, null, ElevationProfile.Standard, RingLabelMode.Grouped, false, true)]
        [InlineData("Standard", "A - One label per zone", ElevationProfile.Standard, RingLabelMode.PerZone, false, true)]
        [InlineData("Detailed", "B - Group matching zones", ElevationProfile.Detailed, RingLabelMode.Grouped, true, true)]
        [InlineData("Minimal", "C - Ring table", ElevationProfile.Minimal, RingLabelMode.Table, false, false)]
        [InlineData("Custom", null, ElevationProfile.Custom, RingLabelMode.Grouped, false, true)]
        [InlineData("invalid", "C - Ring table", ElevationProfile.Standard, RingLabelMode.Table, false, true)]
        [InlineData("Detailed", "invalid", ElevationProfile.Detailed, RingLabelMode.Grouped, true, true)]
        public void Elevation_choices_reach_each_type_without_changing_the_bars(string choice, string labels,
            ElevationProfile profile, RingLabelMode mode, bool main, bool transverse)
        {
            object[] cells = Example.Rows()[PileTables.Settings][0];
            var headers = RebarXTables.Settings.Columns.Select(c => c.Header).ToList();
            Array.Resize(ref cells, headers.Count);
            cells[headers.IndexOf("Elevation profile")] = choice;
            cells[headers.IndexOf("Ring labels")] = labels;
            var table = Example.Settings(cells);
            if (choice == "invalid" || labels == "invalid")
                Assert.True(Assert.Single(table.Problems).IsWarning);
            else Assert.Empty(table.Problems);
            var input = PileInput.Read(Example.Workbook(table));
            var schedule = PileSchedule.Build(input.Project);
            Assert.Equal(Example.ModelKgTotal, schedule.KgTotal, 6);
            var options = input.Project.Preferences.Elevation;
            Assert.NotEmpty(schedule.Types);
            Assert.All(schedule.Types, t => Assert.Same(options, t.Elevation));
            Assert.Equal(profile, options.Profile);
            Assert.Equal(mode, options.RingLabels);
            Assert.Equal(main, options.MainLeader);
            Assert.Equal(main, options.Bundles);
            Assert.Equal(transverse, options.SpiralLeader);
            Assert.Equal(transverse, options.RingLeader);
        }

        [Fact]
        public void Custom_elevation_switches_are_independent_of_each_other_and_the_section()
        {
            string[] headers = { "Elevation main leader", "Elevation bundles", "Elevation spiral leader", "Elevation ring leader" };
            for (int i = 0; i < headers.Length; i++)
            {
                var values = headers.ToDictionary(h => h, h => (object)(h == headers[i]));
                values["Elevation profile"] = "Custom";
                var prefs = ReadSettings(values);
                var e = prefs.Elevation;
                Assert.Equal(headers.Select(h => h == headers[i]), new[] { e.MainLeader, e.Bundles, e.SpiralLeader, e.RingLeader });
                Assert.Equal(SectionProfile.Standard, prefs.Sections.Profile);
            }
        }

        [Theory]
        [InlineData(null, SectionProfile.Standard, true, false)]
        [InlineData("bad", SectionProfile.Standard, true, false)]
        [InlineData("Standard", SectionProfile.Standard, true, false)]
        [InlineData("Minimal", SectionProfile.Minimal, false, false)]
        [InlineData("Detailed", SectionProfile.Detailed, true, true)]
        [InlineData("Custom", SectionProfile.Custom, true, false)]
        public void Section_profile_defaults_reach_the_drawing_without_changing_the_bars(string choice, SectionProfile profile, bool counts, bool leaders)
        {
            object[] values = Example.Rows()[PileTables.Settings][0];
            Array.Resize(ref values, RebarXTables.Settings.Columns.Count);
            values[RebarXTables.Settings.Columns.Select(c => c.Header).ToList().IndexOf("Section profile")] = choice;
            var input = PileInput.Read(Example.Workbook(Example.Settings(values)));
            var schedule = PileSchedule.Build(input.Project);
            Assert.Equal(Example.ModelKgTotal, schedule.KgTotal, 6);
            var options = input.Project.Preferences.Sections;
            Assert.NotEmpty(schedule.Types);
            Assert.All(schedule.Types, t => Assert.Same(options, t.Sections));
            Assert.Equal(profile, options.Profile);
            Assert.Equal(counts, options.Counts);
            Assert.All(new[] { options.MainLeader, options.SpiralLeader, options.RingLeader }, flag => Assert.Equal(leaders, flag));
            Assert.All(new[] { options.PileDiameter, options.Cover, options.SpiralDetail, options.SpiralDiameter, options.Pitch,
                options.Stock, options.Lap, options.Cuts, options.EndTurns, options.RingDetail, options.RingDimensions, options.RingText },
                flag => Assert.True(flag));
        }

        [Fact]
        public void Each_custom_setting_controls_its_own_part_of_the_section()
        {
            var keys = new Dictionary<string, Func<SectionOptions, bool>>
            {
                ["Section diameter"] = s => s.PileDiameter,
                ["Section cover"] = s => s.Cover,
                ["Bar counts at centre"] = s => s.Counts,
                ["Main bar leader"] = s => s.MainLeader,
                ["Spiral leader"] = s => s.SpiralLeader,
                ["Ring leader"] = s => s.RingLeader,
                ["Spiral detail"] = s => s.SpiralDetail,
                ["Spiral outside diameter"] = s => s.SpiralDiameter,
                ["Pitch and axial rise"] = s => s.Pitch,
                ["Stock length and turns"] = s => s.Stock,
                ["Spiral lap on detail"] = s => s.Lap,
                ["Cuts per cage"] = s => s.Cuts,
                ["End turns on detail"] = s => s.EndTurns,
                ["Ring detail"] = s => s.RingDetail,
                ["Ring diameter and lap length"] = s => s.RingDimensions,
                ["Ring count and length"] = s => s.RingText,
            };
            foreach (var key in keys)
            {
                var values = keys.ToDictionary(k => k.Key, k => (object)true);
                values["Section profile"] = "Custom";
                values[key.Key] = false;
                var options = ReadSettings(values).Sections;
                Assert.Equal(SectionProfile.Custom, options.Profile);
                Assert.False(key.Value(options), key.Key);
                if (key.Key == "Spiral detail")
                    Assert.False(options.SpiralDiameter || options.Pitch || options.Stock || options.Lap || options.Cuts || options.EndTurns);
                else if (key.Key == "Ring detail")
                    Assert.False(options.RingDimensions || options.RingText);
                else
                    Assert.All(keys.Where(pair => pair.Key != key.Key), other => Assert.True(other.Value(options), other.Key));
            }
        }

        // The 16 headers the switch covers, written here and not taken from the code under test.
        private static readonly string[] Covered =
        {
            "Settings CSL tube diameter", "Settings CSL tube projection", "Settings Minimum spacers per level",
            "Settings Maximum spacer level spacing", "Settings Over-casting", "Settings Position tolerance",
            "Settings Verticality tolerance", "Settings Slump", "Settings Piling method", "Settings Pile tests",
            "Settings Test pile title", "Settings Setting-out piles", "Settings Coordinate grid",
            "PileTypes CSL tube count", "PileTypes Test pile", "Piles Platform",
        };

        // Every column's header as a Developer build writes it in a workbook, in order: a release makes its own list shorter.
        private static readonly string[] TypeHeaders =
            { "Type", "Diameter", "Cover", "Cage length", "Pile count", "Bottom cover", "CSL tube count", "Test pile" };

        private static readonly string[] PileHeaders =
            { "Pile", "Type", "Easting", "Northing", "Cut-off", "Toe", "Platform", "On key plan", "Cap" };

        // ---- Every input reaches the core ----

        [Fact]
        public void Each_Settings_cell_reaches_the_core_as_its_own_value()
        {
            PilePreferences read = ReadSettings(new Dictionary<string, object>
            {
                ["CSL tube diameter"] = 60, ["CSL tube projection"] = 1100, ["Minimum spacers per level"] = 5,
                ["Maximum spacer level spacing"] = 2500, ["Over-casting"] = 900, ["Position tolerance"] = 80,
                ["Verticality tolerance"] = 100, ["Concrete grade"] = " C40/50 ", ["Slump"] = "180 mm", ["Piling method"] = "Tremie",
                ["Pile tests"] = "CSL on every pile", ["Steel grade"] = "B500C", ["Test pile title"] = "PILE TYPE <type> (TEST PILE)",
                ["Setting-out piles"] = "Type", ["Coordinate grid"] = "WGS 84 / UTM zone 38N",
                ["Maximum lifted cage length"] = 9000, ["Spiral at a cage joint"] = "Closing turns",
                ["Full stock bars"] = "From bottom",
            });

            Assert.Equal(new double[] { 60, 1100, 5, 2500, 900, 80, 100 },
                         new[] { read.CslTubeDiameter, read.CslAboveCutOff, read.SpacerFewest, read.SpacerSpacing, read.OverCasting,
                                 read.PositionTolerance, read.VerticalityTolerance });
            Assert.Equal(new[] { "C40/50", "180 mm", "Tremie", "CSL on every pile", "B500C" },
                         new[] { read.ConcreteGrade, read.Slump, read.ConcreteMethod, read.ConcreteTests, read.SteelGrade });
            Assert.Equal((TestPileTitle.PileTypeTestPile, SettingOutPiles.Type, CoordinateGrid.Wgs84UtmZone38N),
                         (read.TestPileTitle, read.SettingOutPiles, read.CoordinateGrid));
            Assert.Equal((9000, SpiralAtCageJoint.ClosingTurns), (read.MaxLiftedCageLength, read.SpiralAtCageJoint));     // #1222
            Assert.Equal(FullStockBars.FromBottom, read.FullStockBars);
        }

        [Theory]
        [InlineData("Lap", SpiralAtCageJoint.Lap)]
        [InlineData("Closing turns", SpiralAtCageJoint.ClosingTurns)]
        [InlineData("Lap and closing turns", SpiralAtCageJoint.LapAndClosingTurns)]
        public void The_joint_choice_is_independent_of_the_two_pile_ends(string choice, SpiralAtCageJoint joint)
        {
            foreach (var ends in new[] { ("None", SpiralEndTurns.None), ("One and a half", SpiralEndTurns.OneAndAHalf) })
            {
                var read = ReadSettings(new Dictionary<string, object>
                {
                    ["Spiral at a cage joint"] = choice, ["Spiral end turns"] = ends.Item1
                });
                Assert.Equal((joint, ends.Item2), (read.SpiralAtCageJoint, read.SpiralEndTurns));
            }
        }

        [Fact]
        public void A_blank_Settings_cell_takes_what_a_new_project_starts_with()
        {
            PilePreferences read = ReadSettings(new Dictionary<string, object>());

            Assert.Equal(new double[] { 50, 1000, 4, 2400, 1000, 75, 75 },
                         new[] { read.CslTubeDiameterOrDefault, read.CslAboveCutOffOrDefault, read.SpacerFewestOrDefault,
                                 read.SpacerSpacingOrDefault, read.OverCastingOrDefault, read.PositionToleranceOrDefault,
                                 read.VerticalityToleranceOrDefault });
            Assert.All(new[] { read.ConcreteGrade, read.Slump, read.ConcreteMethod, read.ConcreteTests, read.SteelGrade }, Assert.Empty);
        }

        [Fact]
        public void A_types_tubes_and_test_pile_and_a_piles_platform_reach_the_core()
        {
            PileProject project = PileInput.Read(Sheet.Workbook(
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, null, 18000, null, null, 6, "Yes"), Sheet.Row("P2", 900, null, 14000),
                           Sheet.Row("P3", 900, null, 14000, null, null, 0, "perhaps")),
                Sheet.Read(RebarXTables.Piles, Sheet.Row("A1", "P1", 0, 0, -2.5, -20.575, 0.5), Sheet.Row("A2", "P1", 0, 5, -2.5, -20.575)))).Project;

            Assert.Equal(new double?[] { 6, null, 0 }, project.Types.Select(t => t.CslTubes));
            Assert.Equal(new[] { TestPile.Yes, TestPile.No }, project.Types.Take(2).Select(t => t.TestPile));
            // A mistyped one is no choice, which the core refuses, never a No.
            Assert.False(Enum.IsDefined(typeof(TestPile), project.Types[2].TestPile));
            Assert.Equal(new double?[] { 0.5, null }, project.Piles.Select(p => p.Platform));
        }

        [Fact]
        public void A_blank_CSL_tube_count_shows_the_cores_count_for_the_Diameter()
        {
            TableSnapshot read = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200), Sheet.Row("P2", 1500), Sheet.Row("P3", 600),
                                            Sheet.Row("P4", 3000), Sheet.Row("P5", null), Sheet.Row("P6", "wide"), Sheet.Row("P7", -5), Sheet.Row("P8", 1e9));
            var editor = new TableEditor(RebarXTables.PileTypes, TableEditorColours.For(WindowTheme.Contrast()));
            editor.Bind(read);
            BlankFallback count = RebarXDerived.TypeFallbacks(null, null).Single(f => f.Header == "CSL tube count");

            // One tube per 300 mm, 4 to 8; none where the Diameter is no diameter.
            Assert.Equal(new[] { N(4), N(5), N(4), N(8), CellValue.Empty, CellValue.Empty, CellValue.Empty, CellValue.Empty },
                         editor.EditorRows.Select(count.Value));
            Assert.Equal(FallbackKind.Derived, count.Kind);
        }

        // ---- The grades and the laps ----

        [Fact]
        public void A_new_projects_H25_laps_2025_mm() => NewProjectsH25();

        [Fact]
        public void A_new_projects_H25_laps_2025_mm_in_a_release_too() => UnreadInputs.InARelease(NewProjectsH25);

        // #1527's spec, -7987799346: B500B and no concrete grade give 81 bar diameters from 20 mm, and 65 under it.
        private static void NewProjectsH25()
        {
            IReadOnlyDictionary<string, CellValue> start = RebarXTables.StartingSettingsRow();
            object[] settings = RebarXTables.Settings.Columns.Select(c => Value2(start[c.Header])).ToArray();
            PileProject project = PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.Settings, settings),
                                                                  Sheet.Read(RebarXTables.Piles))).Project;

            List<CageLineLap> laps = PileSchedule.Build(project).Types.Single().Lines.SelectMany(l => l.Laps).ToList();
            Assert.NotEmpty(laps);
            Assert.All(laps, lap => Assert.Equal((25d, 2025d), (lap.Bar, Math.Round(lap.Length, 6))));
            Assert.Equal(65, project.Preferences.LapInBars(BarRole.Longitudinal, 16));
        }

        [Fact]
        public void The_laps_Sources_name_the_lap_of_the_grades_the_row_holds()
        {
            RecordRow[] laps = Rows().Where(r => r.Header.EndsWith(" lap", StringComparison.Ordinal)).ToArray();
            Assert.Equal(new[] { "Longitudinal lap", "Spiral lap", "Ring lap" }, laps.Select(r => r.Header));
            string[] Said(string steel, string concrete) => laps.Select(r => r.SourceOf(
                header => CellValue.FromText(header == "Steel grade" ? steel : header == "Concrete grade" ? concrete : "another"))).ToArray();

            Assert.Equal(new[]
            {
                "ACI 318-25 §25.4.2.3, §25.5.2.1 Class B (f'c 30, fy 500): blank = 65d to 19 mm, 81d from 20 mm",
                "ACI 318-25 §13.4.4.1.1(e) Class B, min. 48d §25.7.3.6 (f'c 30, fy 500): blank = 65d to 19 mm, 81d from 20 mm",
                "Not from the code: blank = 65d, as a spiral under 20 mm; a welded ring takes its weld",
            }, Said("B500B", ""));
            Assert.Contains("(f'c 25, fy 500): blank = 72d to 19 mm, 88d from 20 mm", Said("B500B", "C25/30")[0]);
            // With no grade, today's words, which the page also shows before it has a row.
            Assert.Equal(laps.Select(r => r.Source), Said("", ""));
        }

        // ---- The switch ----

        /// <summary>
        /// With nothing else deciding, as in the shipped add-in, a release leaves the inputs out and a Developer build shows
        /// them: this build's own answer, read where the tables read it.
        /// </summary>
        [Fact]
        public void The_build_decides_the_switch() => UnreadInputs.AsBuilt(Built);

        private static void Built()
        {
            Assert.False(AppContext.TryGetSwitch(RebarXTables.UnreadInputsSwitch, out _));
#if DEBUG
            Assert.True(RebarXTables.ShowsUnreadInputs);
#else
            Assert.False(RebarXTables.ShowsUnreadInputs);
#endif
        }

        [Fact]
        public void With_the_switch_on_the_tables_and_Settings_hold_all_eighteen()
        {
            Assert.True(RebarXTables.ShowsUnreadInputs);
            Assert.Empty(Covered.Concat(new[] { "Settings Steel grade", "Settings Concrete grade" }).Except(AllHeaders()));
        }

        [Fact]
        public void A_release_leaves_out_the_sixteen_and_shows_both_grades() => UnreadInputs.InARelease(LeftOut);

        private static void LeftOut()
        {
            Assert.False(RebarXTables.ShowsUnreadInputs);
            Assert.Empty(Covered.Intersect(AllHeaders()));
            Assert.Equal(new[] { "Settings Concrete grade", "Settings Steel grade" },
                         AllHeaders().Where(h => h.EndsWith(" grade", StringComparison.Ordinal)));
            // The schedule reads both of #1222's, so no switch covers them.
            Assert.Empty(new[] { "Settings Maximum lifted cage length", "Settings Spiral at a cage joint" }.Except(AllHeaders()));
            // The new project's row, the record's rows, and the sheets' descriptions: none names a column that is not there.
            string[] words = Covered.Select(c => c.Substring(c.IndexOf(' ') + 1)).ToArray();
            Assert.Empty(RebarXTables.StartingSettingsRow().Keys.Intersect(words));
            Assert.Equal(RebarXTables.Settings.Columns.Select(c => c.Header).OrderBy(h => h, StringComparer.Ordinal),
                         Rows().SelectMany(r => new[] { r.Header, r.UnitHeader }).Where(h => h != null).OrderBy(h => h, StringComparer.Ordinal));
            foreach (TableSchema table in RebarXTables.All)
                Assert.DoesNotContain(words.Concat(new[] { "CSL", "1:N" }), w => table.Layout.Description.Contains(w));
            // Pile types' italic values: the count has no column to stand in.
            Assert.Equal(new[] { "Cover", "Bottom cover", "Pile count" }, RebarXDerived.TypeFallbacks(null, null).Select(f => f.Header));
        }

        [Fact]
        public void A_release_reads_a_Developer_builds_workbook_as_if_the_sixteen_were_not_there() => UnreadInputs.InARelease(DeveloperWorkbook);

        // Each of the sixteen holds a value the core would refuse. A release shows none of them, so it must neither read one,
        // nor say anything of it, nor fail on it.
        private static void DeveloperWorkbook()
        {
            string[] settingsHeaders = RebarXTables.Settings.Columns.Select(c => c.Header)
                .Concat(Covered.Where(c => c.StartsWith("Settings ", StringComparison.Ordinal)).Select(c => c.Substring(9))).ToArray();
            object[] settingsRow = Example.Rows()[PileTables.Settings][0];
            settingsRow = settingsRow.Concat(Enumerable.Repeat<object>(null, RebarXTables.Settings.Columns.Count - settingsRow.Length))
                                     .Concat(Enumerable.Repeat<object>("wrong", settingsHeaders.Length - RebarXTables.Settings.Columns.Count)).ToArray();
            WorkbookSnapshot developers = Example.Workbook(
                Sheet.ReadUnder(RebarXTables.Settings, settingsHeaders, settingsRow),
                Sheet.ReadUnder(RebarXTables.PileTypes, TypeHeaders, Sheet.Row("P1", 1200, 75, 18000, null, null, "wrong", "wrong")),
                Sheet.ReadUnder(RebarXTables.Piles, PileHeaders, Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.575, "wrong", null, "PC1")));
            WorkbookSnapshot own = Example.Workbook(
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000)),
                Sheet.Read(RebarXTables.Piles, Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.575, null, "PC1")));

            PileInput read = PileInput.Read(developers);
            Assert.All(read.Tables.Values, table => Assert.Empty(table.Problems));
            PileSchedule schedule = PileSchedule.Build(read.Project);
            Assert.Equal(Show.Schedule(PileSchedule.Build(PileInput.Read(own).Project)), Show.Schedule(schedule));
            // Every cell the core cites is found, and so is the row of one it might cite.
            Assert.All(schedule.Issues.SelectMany(i => i.Cells), cell => read.Find(cell));
            InputCell row = read.Find(new SourceRef(PileTables.Types, 0, PileTables.CslTubes));
            Assert.Equal(("P1", (string)null), (row.Key, row.Header));
        }

        // ---- Helpers ----

        private static PilePreferences ReadSettings(Dictionary<string, object> cells)
        {
            object[] headers = RebarXTables.Settings.Columns.Select(c => (object)c.Header).ToArray();
            Assert.Empty(cells.Keys.Except(headers.Cast<string>()));
            object[] row = headers.Select(h => cells.TryGetValue((string)h, out object cell) ? cell : null).ToArray();
            return PileInput.Read(Sheet.Workbook(Sheet.Read(RebarXTables.Settings, row))).Project.Preferences;
        }

        private static List<string> AllHeaders() =>
            RebarXTables.All.SelectMany(t => t.Columns.Select(c => t.TableId + " " + c.Header)).ToList();

        // Settings' rows that are columns.
        private static IEnumerable<RecordRow> Rows() => RebarXSettings.Sections.SelectMany(s => s.Rows).Where(r => !r.IsFixed);

        private static object Value2(CellValue value) =>
            value.Kind == CellKind.Number ? value.Number : value.Kind == CellKind.Boolean ? value.Boolean : value.IsBlank ? null : (object)value.Text;

        private static CellValue N(double value) => CellValue.FromNumber(value);
    }
}
