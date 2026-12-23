using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>A name typed twice or left blank is one line, not the table's and the core's (#1851).</summary>
    public class KeyFaultsTests
    {
        private static readonly object[] Type = { "P1", 1200, 75, 18000, null }, NoType = { null, 1200, 75, 18000, null };

        private static object[] Pile(string name) => Sheet.Row(name, "P1", 1000, 2000, -2.5, -20.5);

        // Each fault, the table it is in, and the one title that tells it.
        public static IEnumerable<object[]> Faults() => new[]
        {
            new object[] { PileTables.Types, new[] { Type, Type }, "Type P1 is on rows 5, 6 of Pile types." },
            new object[] { PileTables.Types, new[] { Type, NoType, NoType }, "Rows 6, 7 of Pile types have no Type." },
            new object[] { PileTables.Piles, new[] { Pile("A1"), Pile("a1"), Pile("A2") }, "Pile A1 is on rows 5, 6 of Piles." },
            new object[] { PileTables.Piles, new[] { Pile("A1"), Pile(null) }, "Row 6 of Piles has no Pile name." },
            new object[] { PileTables.Caps, new[] { Sheet.Row("PC1", 1500), Sheet.Row("PC2", 1500), Sheet.Row("PC2", 1800) }, "Cap PC2 is on rows 6, 7 of Pile caps." },
            new object[] { PileTables.Caps, new[] { Sheet.Row(null, 1500), Sheet.Row("PC1", 1500) }, "Row 5 of Pile caps has no Cap name." },
            new object[] { PileTables.Piles, Enumerable.Range(0, 7).Select(i => Pile("A1")).ToArray(), "Pile A1 is on rows 5, 6, 7, 8, 9 and 2 more of Piles." },
        };

        [Theory]
        [MemberData(nameof(Faults))]
        public void The_window_lists_one_error_for_it(string table, object[][] rows, string title)
        {
            WorkbookSnapshot workbook = FindingWordsTests.Workbook(new KeyValuePair<string, object[][]>(table, rows));

            // As the validator joins them: RebarX's finding takes the place of the table's own of the same key.
            List<Finding> core = RebarXFindings.Of(workbook, CancellationToken.None).Findings.ToList();
            List<Finding> shown = TableFindings.Of(workbook, RebarXContent.SectionOf).Where(own => core.All(f => f.Key != own.Key)).Concat(core).ToList();

            Finding one = Assert.Single(shown, f => f.Title == title);
            Assert.Equal(Severity.Error, one.Severity);
            Assert.Empty(one.Blocks);
            Assert.Equal(RebarXContent.SectionOf(table), one.SectionId);
            Assert.Contains(" Correct", " " + one.Detail.Replace("Change the mark", "Correct").Replace("Type its mark", "Correct"));
            Assert.DoesNotContain(shown, f => f.Title.Contains("The key '") || f.Title.Contains("has no key") || TellsAName(f.RuleId));
        }

        [Theory]
        [MemberData(nameof(Faults))]
        public void The_BBS_sheet_lists_it_without_the_tables_message(string table, object[][] rows, string title)
        {
            IReadOnlyList<string> lines = BbsSummary.Lines(BbsSchedule.Of(PileInput.Read(FindingWordsTests.Workbook(new KeyValuePair<string, object[][]>(table, rows)))));

            Assert.DoesNotContain(lines, l => l.Contains("The key '") || l.Contains("has no key"));
            if (title.Contains(" is on rows ")) Assert.Single(lines, l => l.Contains(title.TrimEnd('.')));
            else Assert.Equal(rows.Count(r => r[0] == null), lines.Count(l => l.Contains("has no name") || l.Contains(" has no Type") || l.Contains(" has no Cap name")));
        }

        [Fact]
        public void A_fault_only_the_table_finds_keeps_the_tables_words()
        {
            // A zone numbered twice, and a pile whose name is an Excel error, which the core reads as blank.
            WorkbookSnapshot zones = FindingWordsTests.Workbook(new KeyValuePair<string, object[][]>(PileTables.Longitudinal,
                new[] { Sheet.Row("P1", 1, 9000, 20, 25), Sheet.Row("P1", 1, 9000, 20, 25) }));
            Assert.DoesNotContain(RebarXFindings.Of(zones, CancellationToken.None).Findings, f => f.RuleId == TableRuleIds.DuplicateKey);
            Assert.Contains(BbsSummary.Lines(BbsSchedule.Of(PileInput.Read(zones))), l => l.Contains("The key 'P1 / 1' is also on row 6"));

            WorkbookSnapshot error = FindingWordsTests.Workbook(new KeyValuePair<string, object[][]>(PileTables.Piles,
                new[] { Pile("A1"), Sheet.Row(CellValue.FromError(2042), "P1", 1000, 2000, -2.5, -20.5) }));
            Assert.Contains(RebarXFindings.Of(error, CancellationToken.None).Findings, f => f.RuleId == PileRules.PileWithoutMark && f.Severity == Severity.Warning);
        }

        private static bool TellsAName(string rule) => new[]
        {
            PileRules.TypeMarkRepeated, PileRules.TypeWithoutMark, PileRules.PileMarkRepeated, PileRules.PileWithoutMark,
            PileRules.CapNameRepeated, PileRules.CapWithoutName,
        }.Contains(rule);
    }
}
