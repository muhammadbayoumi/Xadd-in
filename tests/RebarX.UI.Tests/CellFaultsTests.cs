using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>A cell left blank or of the wrong kind is one line, the table's cause and then the core's effect (#334).</summary>
    public class CellFaultsTests
    {
        // Each cell of the example workbook's first row that both checks find wrong, and the one line that tells it.
        public static IEnumerable<object[]> Faults() => new[]
        {
            new object[] { PileTables.Types, PileTables.Diameter, null, "Diameter is empty, so P1 isn't drawn.", "Type it in Pile types." },
            new object[] { PileTables.Types, PileTables.CageLength, null, "Cage length is empty, so P1 isn't drawn.", "Type it in Pile types." },
            new object[] { PileTables.Types, PileTables.Diameter, "abc", "Diameter needs a number, not the text 'abc', so P1 isn't drawn.", "Correct it in Pile types." },
            new object[] { PileTables.Types, PileTables.Cover, "abc", "Cover needs a number, not the text 'abc'; 75 mm is used.", "Correct it in Pile types." },
            new object[] { PileTables.Types, PileTables.PileCount, "abc", "Pile count needs a number, not the text 'abc'.",
                           "P1 takes its number of piles from Piles; if no pile names it, it has no totals. Correct Pile count in Pile types." },
            new object[] { PileTables.Longitudinal, RebarXTables.Length, null, "Length is empty, so P1's main bars are left out.", "Type it in Longitudinal zones." },
            new object[] { PileTables.Longitudinal, PileTables.Count, null, "Count is empty, so P1's main bars are left out.", "Type it in Longitudinal zones." },
            new object[] { PileTables.Spiral, PileTables.Pitch, null, "Pitch is empty, so P1's spiral is left out.", "Type it in Spiral zones." },
            new object[] { PileTables.Rings, PileTables.Spacing, null, "Spacing is empty, so P1's rings are left out.", "Type it in Ring zones." },
            new object[] { PileTables.Caps, PileTables.Thickness, null, "Thickness is empty.", "Type it in Pile caps." },
            new object[] { PileTables.Settings, PileTables.StockLength, null, "Stock length is empty; 12,000 mm is used.", "Type it in Settings." },
            new object[] { PileTables.Settings, PileTables.BarShapeReference, "Another",
                           "Bar shape reference must be one of BS 8666:2020, BS 8666:2005, not the text 'Another'; BS 8666:2020 is used.", "Correct it in Settings." },
        };

        [Theory]
        [MemberData(nameof(Faults))]
        public void The_window_lists_one_error_for_it(string table, string column, object typed, string title, string detail)
        {
            Finding one = Assert.Single(Shown(FindingWordsTests.Workbook(FindingWordsTests.Put(table, 0, column, typed))),
                                        f => f.Subjects.Contains(TableEntities.Cell(table, KeyOf(table), RebarXTables.HeaderOf(table, column)))
                                             && f.Severity != Severity.Info && f.RuleId != PileRules.TypedCountDiffers);

            Assert.Equal((Severity.Error, title, detail), (one.Severity, one.Title, one.Detail));
            Assert.Equal(RebarXContent.SectionOf(table), one.SectionId);
            Assert.Empty(one.Blocks);
        }

        [Theory]
        [MemberData(nameof(Faults))]
        public void The_BBS_sheet_says_it_once(string table, string column, object typed, string title, string detail)
        {
            IReadOnlyList<string> lines = BbsSummary.Lines(BbsSchedule.Of(PileInput.Read(FindingWordsTests.Workbook(FindingWordsTests.Put(table, 0, column, typed)))));

            string header = RebarXTables.HeaderOf(table, column), line = Assert.Single(lines, l => l.Contains(title));
            Assert.EndsWith(": " + title + " " + detail.TrimEnd('.'), line);
            Assert.DoesNotContain(lines, l => l.Contains("'" + header + "' ") || l.Contains(header + " is blank or not a number"));
        }

        // A Settings cell that may be blank and holds no number is read as blank (#1661): the core has nothing to say of a blank,
        // so the line is the table's cause and what a blank cell takes. The example gives no grades: laps of 48d, and 60d from 20 mm.
        public static IEnumerable<object[]> Unread() => new[]
        {
            new object[] { PileTables.LapLongitudinal, "; the code's lap is used.", "A blank cell takes 48d to 19 mm, 60d from 20 mm. " },
            new object[] { PileTables.LapSpiral, "; the code's lap is used.", "A blank cell takes 48d to 19 mm, 60d from 20 mm. " },
            new object[] { PileTables.LapRing, "; 48d is used.", "It is what a blank cell takes. " },
            new object[] { PileTables.Embedment, "; none is used.", "It is what a blank cell takes. " },
            new object[] { PileTables.MaxLiftedCageLength, "; the stock length is used.", "It is what a blank cell takes. " },
            new object[] { PileTables.SpiralIntoCapLength, "; it is not used.", "Spiral into the pile cap is off. " },
            new object[] { PileTables.MaxAggregateSize, "; none is used.", "It is what a blank cell takes. " },
            new object[] { PileTables.Cover, "; it is not used.", "No pile type takes it now; one with no Cover of its own would be left out. " },
            new object[] { PileTables.BottomCover, "; a pile type with none of its own takes 75 mm.", "It is what a blank cell takes. " },
            new object[] { PileTables.BarsPastZoneChangeLength, "; it is not used.", "Bars past zone change is not Typed length. " },
        };

        [Theory]
        [MemberData(nameof(Unread))]
        public void A_Settings_cell_read_as_blank_says_what_is_used(string column, string effect, string why)
        {
            string header = RebarXTables.HeaderOf(PileTables.Settings, column);
            foreach ((object typed, string cause) in new (object, string)[] { ("40d", " needs a number, not the text '40d'"), (Sheet.Error(2042), " holds the error #N/A") })
            {
                WorkbookSnapshot workbook = FindingWordsTests.Workbook(FindingWordsTests.Put(PileTables.Settings, 0, column, typed));
                string title = header + cause + effect, detail = why + "Correct it in Settings.";

                Finding one = Assert.Single(Shown(workbook), f => f.Subjects.Contains(TableEntities.Cell(PileTables.Settings, "", header)) && CellFaults.IsOnAValue(f));
                Assert.Equal((Severity.Error, title, detail), (one.Severity, one.Title, one.Detail));
                Assert.Equal(RebarXContent.SectionOf(PileTables.Settings), one.SectionId);
                Assert.Empty(one.Blocks);

                BbsSchedule bbs = BbsSchedule.Of(PileInput.Read(workbook));
                Assert.EndsWith(": " + title + " " + detail.TrimEnd('.'), Assert.Single(BbsSummary.Lines(bbs), l => l.Contains(header + cause)));
                Assert.DoesNotContain(BbsSummary.Lines(bbs), l => l.Contains("'" + header + "' "));

                // As said: the bars are those of a blank cell.
                PileSchedule blank = PileSchedule.Build(PileInput.Read(FindingWordsTests.Workbook(FindingWordsTests.Put(PileTables.Settings, 0, column, null))).Project);
                Func<PileSchedule, IEnumerable<string>> bars = s => s.Types.SelectMany(t => t.Bars).Select(b => b.Mark + " " + b.Bar + " " + b.Length + " " + b.Total);
                Assert.NotEmpty(bars(blank));
                Assert.Equal(bars(blank), bars(bbs.Schedule));
            }
        }

        /// <summary>Text in Bar projection gives zero even when it looks like a length with a unit.</summary>
        [Theory]
        [InlineData("40d")]
        [InlineData("750 mm")]
        public void Projection_text_names_the_entry_and_explains_zero_once(string typed)
        {
            WorkbookSnapshot workbook = FindingWordsTests.Workbook(FindingWordsTests.Put(PileTables.Settings, 0, PileTables.Projection, typed));
            string title = "Bar projection needs a number. The text '" + typed + "' gives no projection (0 mm).";
            const string detail = "Only an empty cell takes the development length. Enter a number in Bar projection and choose d or mm in Bar projection unit in Settings.";
            Finding one = Assert.Single(Shown(workbook), f => f.Subjects.Contains(TableEntities.Cell(PileTables.Settings, "", "Bar projection")) && CellFaults.IsOnAValue(f));
            Assert.Equal((Severity.Warning, title, detail), (one.Severity, one.Title, one.Detail));
            Assert.Empty(one.Blocks);
            BbsSchedule bbs = BbsSchedule.Of(PileInput.Read(workbook));
            Assert.EndsWith(": " + title + " " + detail.TrimEnd('.'), Assert.Single(BbsSummary.Lines(bbs), l => l.Contains("no projection (0 mm)")));
            Assert.Equal(0, bbs.Schedule.Types.Single().Placements.Where(b => b.Role == BarRole.Longitudinal).Min(b => b.From));
        }

        // An error in Bar projection is read as 0, and not as a blank, which takes the development length.
        [Fact]
        public void A_projection_that_holds_an_error_does_not_pass_for_a_blank()
        {
            Func<object, WorkbookSnapshot> with = typed => FindingWordsTests.Workbook(FindingWordsTests.Put(PileTables.Settings, 0, PileTables.Projection, typed));
            Finding one = Assert.Single(Shown(with(Sheet.Error(2042))), f => f.Title.StartsWith("Bar projection", StringComparison.Ordinal) && CellFaults.IsOnAValue(f));
            Assert.Equal(("Bar projection holds the error #N/A; no projection (0 mm) is used.",
                          "Only an empty cell takes the development length. Correct it in Settings."), (one.Title, one.Detail));

            Func<object, double> top = typed => PileSchedule.Build(PileInput.Read(with(typed)).Project).Types.Single().Placements.Where(b => b.Role == BarRole.Longitudinal).Min(b => b.From);
            Assert.Equal(0, top(Sheet.Error(2042)));
            Assert.True(top(null) < 0);
        }

        // What the line on a Cover says: with a Cover of its own a type is drawn, and with none it is left out.
        [Fact]
        public void A_type_with_no_cover_is_left_out_where_Settings_has_no_number()
        {
            Func<object, PileTypeSchedule> type = own => PileSchedule.Build(PileInput.Read(FindingWordsTests.Workbook(
                FindingWordsTests.Put(PileTables.Settings, 0, PileTables.Cover, "abc"), FindingWordsTests.Put(PileTables.Types, 0, PileTables.Cover, own))).Project).Types.Single();
            Assert.NotEmpty(type(75).Bars);
            Assert.Empty(type(null).Bars);
        }

        // The laps follow the project's grades, as a blank cell's do, and a bar projection keeps the words of its own column.
        [Fact]
        public void The_laps_named_are_the_project_s_own_and_a_projection_keeps_its_own_warning()
        {
            var grades = new LapGrades("B500B", null);
            string small = grades.LapInBars(BarRole.Longitudinal, 19).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            Assert.NotEqual("48", small);
            object[] row = Example.SettingsRow();
            List<string> columns = RebarXTables.CoreColumns(PileTables.Settings).ToList();
            Array.Resize(ref row, columns.Count);
            row[columns.IndexOf(PileTables.LapLongitudinal)] = "x";
            row[columns.IndexOf(PileTables.SteelGrade)] = "B500B";
            row[columns.IndexOf(PileTables.Projection)] = "40d";
            List<Finding> shown = Shown(FindingWordsTests.Workbook(new KeyValuePair<string, object[][]>(PileTables.Settings, new[] { row })));

            Assert.StartsWith("A blank cell takes " + small + "d", Assert.Single(shown, f => f.Title.StartsWith("Longitudinal lap needs", StringComparison.Ordinal)).Detail);
            Assert.Equal(Severity.Warning, Assert.Single(shown, f => f.Title.Contains("gives no projection (0 mm)")).Severity);
        }

        // A blank Type, which the core tells as V-04 and a zone's table as a missing key.
        [Theory]
        [InlineData(PileTables.Piles, "pile", "Piles")]
        [InlineData(PileTables.Spiral, "zone", "Spiral zones")]
        public void A_blank_Type_is_one_line_too(string table, string row, string where)
        {
            WorkbookSnapshot workbook = FindingWordsTests.Workbook(FindingWordsTests.Put(table, 0, PileTables.Type, null));
            string title = "Type is empty, so the " + row + " is left out.";

            Finding one = Assert.Single(Shown(workbook), f => f.Subjects.Any(s => TableEntities.TryRead(s, out string t, out _, out string h) && t == table && h == "Type"));
            Assert.Equal((Severity.Error, title, "Type it in " + where + "."), (one.Severity, one.Title, one.Detail));

            string line = Assert.Single(BbsSummary.Lines(BbsSchedule.Of(PileInput.Read(workbook))), l => l.Contains("Type is empty") || l.Contains("has no Type"));
            Assert.EndsWith(": " + title + " Type it in " + where, line);
        }

        // A size left blank still says the type is not drawn for want of it, though the finding is the table's rule now.
        [Fact]
        public void It_is_still_on_the_size_or_the_cover_of_its_type()
        {
            Finding size = Assert.Single(Shown(FindingWordsTests.Workbook(FindingWordsTests.Put(PileTables.Types, 0, PileTables.Diameter, null))),
                                         f => f.RuleId == TableRuleIds.MissingValue);
            Assert.True(RebarXFindings.IsOnASizeOf(size, "P1"));
            Assert.False(RebarXFindings.IsOnASizeOf(size, "P2"));

            Finding cover = Assert.Single(Shown(FindingWordsTests.Workbook(FindingWordsTests.Put(PileTables.Types, 0, PileTables.Cover, "abc"))),
                                          f => f.RuleId == TableRuleIds.WrongType);
            Assert.True(RebarXFindings.IsOnTheCoverOf(cover, "P1"));
        }

        // Two rows of one key share a cell's place: where each is blank they are one line, and where one holds a wrong value
        // of its own both are told.
        [Fact]
        public void Rows_that_share_a_key_lose_no_fault()
        {
            object[] blank = { "P1", 1, 10000, null, 25 }, wrong = { "P1", 1, 8000, 5000, 25 };
            Func<object[], object[], List<Finding>> onCount = (first, second) =>
                Shown(FindingWordsTests.Workbook(new KeyValuePair<string, object[][]>(PileTables.Longitudinal, new[] { first, second })))
                    .Where(f => f.Subjects.Any(s => TableEntities.TryRead(s, out _, out _, out string header) && header == "Count")).ToList();

            Finding both = Assert.Single(onCount(blank, blank));
            Assert.StartsWith("Count is empty, so P1's main bars are left out.", both.Title);
            Assert.Equal("Type it in Longitudinal zones. Also on row 6.", both.Detail);

            foreach (List<Finding> two in new[] { onCount(blank, wrong), onCount(wrong, blank) })
            {
                Assert.Contains(two, f => f.RuleId == TableRuleIds.MissingValue);
                Assert.Contains(two, f => (f.Title + f.Detail).Contains("5,000"));
            }
        }

        /// <summary>The default height is used for text when cap steel is enabled.</summary>
        [Fact]
        public void Cap_height_text_when_enabled()
        {
            var fields = RebarXTables.CoreColumns(PileTables.Settings).ToList();
            var row = Example.SettingsRow();
            Array.Resize(ref row, fields.Count);
            row[fields.IndexOf(PileTables.BottomCover)] = 0;
            row[fields.IndexOf(PileTables.Projection)] = 40;
            row[fields.IndexOf(PileTables.SpiralIntoCap)] = true;
            row[fields.IndexOf(PileTables.SpiralIntoCapLength)] = "500 mm";
            var book = Example.Workbook(Example.Settings(row));
            var finding = Assert.Single(Shown(book), f => f.Subjects.Contains(TableEntities.Cell(PileTables.Settings, "", "Spiral height in the pile cap")));
            Assert.Contains("the default height is used", finding.Title);
            Assert.True(double.IsNaN(PileInput.Read(book).Project.Preferences.SpiralIntoCapLength));

            var noZone = Example.Workbook(Example.Settings(row), Sheet.Read(RebarXTables.SpiralZones));
            var zone = Assert.Single(Shown(noZone), f => f.RuleId == PileRules.CapTies);
            Assert.Contains("No spiral is made", zone.Detail);
            Assert.Contains(TableEntities.Cell(PileTables.Settings, "", "Spiral into the pile cap"), zone.Subjects);
        }

        /// <summary>A malformed box leaves cap steel off and identifies the cell.</summary>
        [Fact]
        public void Cap_box_rejects_text()
        {
            var book = FindingWordsTests.Workbook(FindingWordsTests.Put(PileTables.Settings, 0, PileTables.SpiralIntoCap, "maybe"));
            Assert.False(PileInput.Read(book).Project.Preferences.SpiralIntoCap);
            var finding = Assert.Single(Shown(book), f => f.Subjects.Contains(TableEntities.Cell(PileTables.Settings, "", "Spiral into the pile cap")));
            Assert.Contains("maybe", finding.Title);
        }

        // As the validator joins them: RebarX's finding takes the place of the table's own of the same key.
        private static List<Finding> Shown(WorkbookSnapshot workbook)
        {
            List<Finding> core = RebarXFindings.Of(workbook, CancellationToken.None).Findings.ToList();
            return TableFindings.Of(workbook, RebarXContent.SectionOf).Where(own => core.All(f => f.Key != own.Key)).Concat(core).ToList();
        }

        private static string KeyOf(string table) => Example.Table(table).Rows[0].Key;
    }
}
