using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// RebarX's stage 2 (#870 part 2): the core's issues as the platform's findings, each on the cells it names, so that the
    /// validator shows them on their cells and in the Issues tab beside the platform's own (stage 1). Pure: no COM, no UI, so
    /// the validator calls it off the UI thread.
    /// </summary>
    public static class RebarXFindings
    {
        /// <summary>
        /// The findings of one snapshot: read as Calculate and the Drawing tab read it, one finding per core issue in the core's
        /// order, worded as the BBS sheet words it (<see cref="BbsSummary.Item"/>): the cutting notices #1447 worded with their
        /// title and their line apart (<see cref="IssueWords"/>), and every other issue as its rule id and data while #296 is
        /// paused. Two issues of one rule on the same cells are one finding, with the first one's words, which blocks what
        /// either blocks, since a set holds one finding per rule and subjects. A cutting notice keeps the words of each run
        /// that ends in the same zone, after the first one's line (#1447: one notice per lapped run).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is null.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellation"/> was cancelled.</exception>
        public static FindingSet Of(WorkbookSnapshot snapshot, CancellationToken cancellation)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            PileInput input = PileInput.Read(snapshot);
            cancellation.ThrowIfCancellationRequested();
            IReadOnlyList<Issue> issues = PileSchedule.Build(input.Project).Issues;
            cancellation.ThrowIfCancellationRequested();
            // The core counts no passed checks, and the validator puts the snapshot's fingerprint on the set it shows.
            return new FindingSet(Of(input, issues).Select(f => f.Finding).ToList(), 0, "");
        }

        /// <summary>The same findings from an input already read and its schedule's issues, each with the first issue it was made of.</summary>
        internal static IReadOnlyList<(Finding Finding, Issue Issue)> Of(PileInput input, IReadOnlyList<Issue> issues)
        {
            var findings = new List<(Finding Finding, Issue Issue)>();
            var byKey = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Issue issue in issues)
            {
                Finding finding = Of(issue, input, out bool worded);
                if (byKey.TryGetValue(finding.Key, out int at))
                {
                    findings[at] = (Merged(findings[at].Finding, finding, worded), findings[at].Issue);
                    continue;
                }
                byKey.Add(finding.Key, findings.Count);
                findings.Add((finding, issue));
            }
            return findings;
        }

        // The issue as a finding; worded when IssueWords words its rule.
        private static Finding Of(Issue issue, PileInput input, out bool worded)
        {
            Severity severity = SeverityOf(issue.Severity);
            // A cell cited twice is one subject: a finding names each subject once. A cite of no table has none.
            List<EntityRef> subjects = issue.Cells.Select(input.Find).Where(cell => cell != null).Select(SubjectOf).Distinct().ToList();
            List<string> blocks = severity == Severity.Error
                ? issue.Blocks.Select(BlockOf).Distinct(StringComparer.Ordinal).ToList()
                : new List<string>();
            BarShapeReference reference = input.Project.Preferences.BarShapeReference;
            string title, detail;
            worded = IssueWords.TryWord(issue, reference, out title, out detail, input.Project);
            if (!worded) title = BbsSummary.Item(issue, reference);
            return new Finding(issue.RuleId, severity, title, detail, null, subjects, null, blocks);
        }

        // One finding of the two that share a key: the first's words, and what either blocks. Where the rule is worded, the
        // second's title and line follow the first's line, so each run keeps its notice (#1447); a rule worded only by its id
        // and data keeps the first one's words.
        private static Finding Merged(Finding first, Finding second, bool worded)
        {
            List<string> blocks = first.Blocks.Concat(second.Blocks).Distinct(StringComparer.Ordinal).ToList();
            // Two of Z-01 say one sentence, which is said once.
            if (worded && second.Detail == null && second.Title == first.Title) worded = false;
            string detail = worded ? string.Join(" ", new[] { first.Detail, second.Title, second.Detail }.Where(s => !string.IsNullOrEmpty(s))) : first.Detail;
            return new Finding(first.RuleId, first.Severity, first.Title, detail, first.SectionId, first.Subjects, first.Fixes, blocks);
        }

        private static Severity SeverityOf(IssueSeverity severity)
        {
            switch (severity)
            {
                case IssueSeverity.Error: return Severity.Error;
                case IssueSeverity.Warning: return Severity.Warning;
                case IssueSeverity.Info: return Severity.Info;
                default: throw new ArgumentOutOfRangeException(nameof(severity), severity, "An issue is an Error, a Warning or an Info.");
            }
        }

        /// <summary>
        /// The cell's subject, as stage 1 names the same place (TableFindings): a whole table or column at sheet row 0, else
        /// a row, or the cell of a row. The core's table name is the schema's table id (<see cref="RebarXTables"/>). No core
        /// issue reaches the Table or the Row place today: the core cites every cell with its column (the Row place is a
        /// zone's From at the top of the cage, which is 0 and never wrong), so only the Column and Cell places are tested.
        /// </summary>
        private static EntityRef SubjectOf(InputCell cell)
        {
            if (cell.Key == null)
                return cell.Header == null ? TableEntities.Table(cell.TableId) : TableEntities.Column(cell.TableId, cell.Header);
            return cell.Header == null ? TableEntities.Row(cell.TableId, cell.Key) : TableEntities.Cell(cell.TableId, cell.Key, cell.Header);
        }

        /// <summary>
        /// Whether a finding stops bars of a pile type, so the drawings leave the type out (#1439): an Error that blocks one of
        /// its bar outputs, or that output of every type. One that blocks the key plan alone stops no bars.
        /// </summary>
        internal static bool StopsBarsOf(Finding finding, string mark)
            => finding.Severity == Severity.Error
               && new[] { OutputKind.LongitudinalBars, OutputKind.SpiralBars, OutputKind.RingBars }.Any(kind =>
                   finding.Blocks.Contains(BlockOf(new OutputKey(kind, mark)), PileMarks.Comparer)
                   || finding.Blocks.Contains(BlockOf(new OutputKey(kind, null)), StringComparer.Ordinal));

        /// <summary>A blocked output as "Kind/Subject", the subject "*" for every type, such as "LongitudinalBars/P1".</summary>
        private static string BlockOf(OutputKey key)
            => string.Format(CultureInfo.InvariantCulture, "{0}/{1}", key.Kind, key.Subject ?? "*");
    }
}
