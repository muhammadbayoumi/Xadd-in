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
    /// <summary>A name typed twice or left blank is one line, not the table's and the core's (#1851).</summary>
    public class KeyFaultsTests
    {
        private static readonly object[] Type = { "P1", 1200, 75, 18000, null }, NoType = { null, 1200, 75, 18000, null };

        private static object[] Pile(string name) => Sheet.Row(name, "P1", 1000, 2000, -2.5, -20.575);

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
                new[] { Pile("A1"), Sheet.Row(CellValue.FromError(2042), "P1", 1000, 2000, -2.5, -20.575) }));
            Assert.Contains(RebarXFindings.Of(error, CancellationToken.None).Findings, f => f.RuleId == PileRules.PileWithoutMark && f.Severity == Severity.Warning);
        }

        // Piles pasted before their names: rows of two types in turn, which share the one blank name.
        [Theory]
        [InlineData(6)]
        [InlineData(3000)]
        public void Many_piles_with_no_name_say_it_once(int count)
        {
            object[][] rows = Enumerable.Range(0, count).Select(i => Sheet.Row(null, i % 2 == 0 ? "P1" : "P2", 1000, 2000, -2.5, -20.575)).ToArray();
            WorkbookSnapshot workbook = FindingWordsTests.Workbook(
                new KeyValuePair<string, object[][]>(PileTables.Types, new[] { Type, new object[] { "P2", 1200, 75, 18000, null } }),
                new KeyValuePair<string, object[][]>(PileTables.Piles, rows));

            Finding one = Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == TableRuleIds.MissingKey);
            Assert.StartsWith("Rows 5, 6, 7, 8, 9 and " + (count - 5) + " more of Piles have no Pile name.", one.Title);
            Assert.Equal(2, one.Detail.Split(new[] { "Correct" }, System.StringSplitOptions.None).Length);
            Assert.DoesNotContain("of type P", one.Detail);
        }

        // One of a type there is none of, or of no type, is not counted, so the line for them all does not say they are.
        [Theory]
        [InlineData("P1", "P9")]
        [InlineData("P9", "P1")]
        [InlineData("P1", null)]
        public void Piles_with_no_name_that_are_not_all_counted(string first, string second)
        {
            WorkbookSnapshot workbook = FindingWordsTests.Workbook(new KeyValuePair<string, object[][]>(PileTables.Piles,
                new[] { first, second }.Select(type => Sheet.Row(null, type, 1000, 2000, -2.5, -20.575)).ToArray()));

            Assert.Equal("Correct Pile in Piles.", Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == TableRuleIds.MissingKey).Detail);
        }

        [Theory]
        [InlineData(8, 35)]
        [InlineData(5, 35)]
        [InlineData(2, 38)]
        public void Many_piles_with_no_name_in_a_few_lengths_are_counted_as_piles(int lengths, int more)
        {
            object[][] rows = Enumerable.Range(0, 40).Select(i => Sheet.Row(null, "P1", 1000, 2000, -2.5, -5 - i % lengths)).ToArray();
            WorkbookSnapshot workbook = FindingWordsTests.Workbook(new KeyValuePair<string, object[][]>(PileTables.Piles, rows));

            Assert.EndsWith("The same is wrong on " + more + " more.", Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == "P-05").Detail);
        }

        [Fact]
        public void Many_piles_with_no_name_each_wrong_in_its_own_way_are_counted_after_the_fifth()
        {
            // Each is shorter than its cage, by a length of its own.
            object[][] rows = Enumerable.Range(0, 40).Select(i => Sheet.Row(null, "P1", 1000, 2000, -2.5, -5 - i * 0.1)).ToArray();
            WorkbookSnapshot workbook = FindingWordsTests.Workbook(new KeyValuePair<string, object[][]>(PileTables.Piles, rows));

            Finding one = Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == "P-05");
            Assert.EndsWith("The same is wrong on 35 more.", one.Detail);
            Assert.True(one.Detail.Length < 1200, one.Detail);
        }

        // Include a different rule on the very same name cell, even when the table has no repeats.
        private static List<(Finding Finding, Issue Issue)> NameFindings(PileInput input)
        {
            var findings = new List<(Finding, Issue)>();
            foreach (Issue issue in PileSchedule.Build(input.Project).Issues.Where(i => TellsAName(i.RuleId)))
            {
                InputCell cell = input.Find(issue.Cells[0]);
                var subjects = new[] { TableEntities.Cell(cell.TableId, cell.Key, cell.Header) };
                findings.Add((new Finding(issue.RuleId, Severity.Warning, "Name", "Detail", null, subjects, null, null), issue));
            }
            var first = input.Tables[PileTables.Piles].Rows[0];
            var other = TableEntities.Cell(PileTables.Piles, first.Key, PileTables.Pile);
            findings.Insert(0, (new Finding("other", Severity.Warning, "Other", null, null, new[] { other }, null, null), null));
            return findings;
        }

        [Fact]
        public void Many_repeated_names_read_the_problems_only_twice()
        {
            var rows = Enumerable.Range(0, 120).Select(i => Pile("A" + (i / 2))).ToArray();
            var table = Sheet.Read(RebarXTables.Find(PileTables.Piles), rows);
            var problems = new CountedProblems(table.Problems);
            var input = PileInput.Read(Example.Workbook(WithProblems(table, problems)));
            var findings = NameFindings(input);
            int before = problems.Reads;
            KeyFaults.Join(findings, input, _ => null);
            Assert.Equal(60, findings.Count(f => f.Finding.RuleId == TableRuleIds.DuplicateKey));
            // Once for TableFindings and once for the sheet rows.
            Assert.InRange(problems.Reads - before, 1, 2 * problems.Count);
        }

        // The platform's internal With keeps the snapshot and substitutes only its list of problems.
        private static TableSnapshot WithProblems(TableSnapshot table, IReadOnlyList<TableProblem> problems)
        {
            var method = typeof(TableSnapshot).GetMethod("With", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            return (TableSnapshot)method.Invoke(table, new object[] { problems });
        }

        private sealed class CountedProblems(IReadOnlyList<TableProblem> source) : IReadOnlyList<TableProblem>
        {
            public int Reads { get; private set; }
            public int Count => source.Count;
            public TableProblem this[int i] { get { Reads++; return source[i]; } }
            public IEnumerator<TableProblem> GetEnumerator()
            {
                for (int i = 0; i < Count; i++) yield return this[i];
            }
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }

        private static bool TellsAName(string rule) => new[]
        {
            PileRules.TypeMarkRepeated, PileRules.TypeWithoutMark, PileRules.PileMarkRepeated, PileRules.PileWithoutMark,
            PileRules.CapNameRepeated, PileRules.CapWithoutName,
        }.Contains(rule);
    }
}
