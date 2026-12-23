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

        // As the validator joins them: RebarX's finding takes the place of the table's own of the same key.
        private static List<Finding> Shown(WorkbookSnapshot workbook)
        {
            List<Finding> core = RebarXFindings.Of(workbook, CancellationToken.None).Findings.ToList();
            return TableFindings.Of(workbook, RebarXContent.SectionOf).Where(own => core.All(f => f.Key != own.Key)).Concat(core).ToList();
        }

        private static string KeyOf(string table) => Example.Table(table).Rows[0].Key;
    }
}
