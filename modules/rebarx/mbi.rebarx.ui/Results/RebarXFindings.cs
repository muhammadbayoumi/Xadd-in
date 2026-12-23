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
        /// order, worded as the BBS sheet words it (<see cref="BbsSummary.Item"/>): the issues that have words with their
        /// title and their line apart (<see cref="IssueWords"/>), and every other issue as its rule id and data while #296 is
        /// paused. Two issues of one rule on the same cells are one finding, with the graver one's words, or the first's of two
        /// as grave, which blocks what either blocks, since a set holds one finding per rule and subjects. A cutting notice keeps the words of each run
        /// that ends in the same zone, after the first one's line (#1447: one notice per lapped run).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is null.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellation"/> was cancelled.</exception>
        public static FindingSet Of(WorkbookSnapshot snapshot, CancellationToken cancellation)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            PileInput input = PileInput.Read(snapshot);
            cancellation.ThrowIfCancellationRequested();
            PileSchedule schedule = PileSchedule.Build(input.Project);
            cancellation.ThrowIfCancellationRequested();
            // The core counts no passed checks, and the validator puts the snapshot's fingerprint on the set it shows.
            return new FindingSet(Of(input, schedule).Select(f => f.Finding).ToList(), 0, "");
        }

        /// <summary>The same findings from an input already read and its schedule, each with the first issue it was made of.</summary>
        internal static IReadOnlyList<(Finding Finding, Issue Issue)> Of(PileInput input, PileSchedule schedule)
        {
            var findings = new List<(Finding Finding, Issue Issue)>();
            var byKey = new Dictionary<string, int>(StringComparer.Ordinal);
            // The zones past a type's cage that add up to one total are one finding, which names each kind and its cells (#1839).
            var past = new Dictionary<(string Type, double Total), (int At, List<string> Roles)>();
            foreach (Issue issue in schedule.Issues)
            {
                if (IssueWords.Past(issue, input.Project, out double total, out double cage))
                {
                    string type = issue.Data["type"], role = issue.Data["role"];
                    Finding one = Of(issue, input, schedule.Preferences.BarShapeReference, out _);
                    if (!past.TryGetValue((type, total), out (int At, List<string> Roles) group))
                    {
                        past.Add((type, total), (findings.Count, new List<string> { role }));
                        findings.Add((one, issue));
                        continue;
                    }
                    if (!group.Roles.Contains(role)) group.Roles.Add(role);
                    Finding first = findings[group.At].Finding;
                    findings[group.At] = (new Finding(first.RuleId, first.Severity, FindingWords.PastTitle(type, group.Roles, total, cage),
                                                      FindingWords.PastTheCage(group.Roles.ToArray()), first.SectionId,
                                                      first.Subjects.Concat(one.Subjects).Distinct().ToList(), null, first.Blocks), findings[group.At].Issue);
                    continue;
                }
                Finding finding = Of(issue, input, schedule.Preferences.BarShapeReference, out bool worded);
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
        private static Finding Of(Issue issue, PileInput input, BarShapeReference reference, out bool worded)
        {
            Severity severity = SeverityOf(issue.Severity);
            // A cell cited twice is one subject: a finding names each subject once. A cite of no table has none.
            List<EntityRef> subjects = issue.Cells.Select(input.Find).Where(cell => cell != null).Select(SubjectOf).Distinct().ToList();
            // Only an Error blocks a result in the platform (ruling R4), so a Warning that leaves bars out says so in its words
            // alone (IssueWords, #1839). An Error of bars that run into each other stops the type's drawings.
            var blocks = new List<string>();
            if (severity == Severity.Error)
            {
                blocks.AddRange(issue.Blocks.Select(BlockOf).Distinct(StringComparer.Ordinal));
                string type;
                if (Collisions.Contains(issue.RuleId) && issue.Data.TryGetValue("type", out type)) blocks.Add(DrawingOf(type));
            }
            string title, detail;
            worded = IssueWords.TryWord(issue, reference, out title, out detail, input.Project);
            if (!worded) title = BbsSummary.Item(issue, reference);
            return new Finding(issue.RuleId, severity, title, detail, null, subjects, null, blocks);
        }

        // One finding of the two that share a key: the graver's words, or the first's of two as grave, and what either blocks. Where the rule is worded, the
        // second's title and line follow the first's line, so each run keeps its notice (#1447); a rule worded only by its id
        // and data keeps the first one's words.
        private static Finding Merged(Finding first, Finding second, bool worded)
        {
            if (second.Severity > first.Severity) (first, second) = (second, first);
            List<string> blocks = first.Blocks.Concat(second.Blocks).Distinct(StringComparer.Ordinal).ToList();
            // Two that say one sentence say it once.
            if (worded && second.Title == first.Title && (second.Detail == null || second.Detail == first.Detail)) worded = false;
            // One cell to correct for both, as a cage too short for a turn and for a ring, is said once, at the end.
            string detail = worded && first.RuleId == PileRules.NoZones && first.Detail == second.Detail ? second.Title + " " + second.Detail
                : worded
                ? string.Join(" ", new[] { first.Detail, second.Title, second.Detail }.Where(words => !string.IsNullOrEmpty(words)))
                : first.Detail;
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
        /// Whether a finding is an Error that stops a pile type's drawings (#1439, #1839): its bars run into each other, or it
        /// blocks one of its bar outputs, or that output of every type. One that blocks the key plan alone stops no drawing.
        /// </summary>
        internal static bool StopsDrawingOf(Finding finding, string mark)
            => finding.Severity == Severity.Error
               && (finding.Blocks.Contains(DrawingOf(mark), PileMarks.Comparer) || new[] { OutputKind.LongitudinalBars, OutputKind.SpiralBars, OutputKind.RingBars }.Any(kind =>
                   finding.Blocks.Contains(BlockOf(new OutputKey(kind, mark)), PileMarks.Comparer)
                   || finding.Blocks.Contains(BlockOf(new OutputKey(kind, null)), StringComparer.Ordinal)));

        /// <summary>
        /// Whether a finding is on a pile type's Diameter or Cage length, which nothing takes the place of: the type has no
        /// drawings for want of either (<see cref="mbi.rebarx.ui.drawing.PileLeftOutReason.SizeMissing"/>), though it only warns.
        /// </summary>
        internal static bool IsOnASizeOf(Finding finding, string mark) => IsOn(finding, mark, PileTables.Diameter) || IsOn(finding, mark, PileTables.CageLength);

        /// <summary>Whether a finding is on the Cover a pile type may take, its own or Settings'.</summary>
        internal static bool IsOnTheCoverOf(Finding finding, string mark)
            => IsOn(finding, mark, PileTables.Cover)
               || finding.RuleId == PileRules.ValueImpossible
                  && finding.Subjects.Contains(TableEntities.Cell(PileTables.Settings, "", RebarXTables.HeaderOf(PileTables.Settings, PileTables.Cover)));

        private static bool IsOn(Finding finding, string mark, string column)
            => finding.RuleId == PileRules.ValueImpossible
               && finding.Subjects.Contains(TableEntities.Cell(PileTables.Types, mark, RebarXTables.HeaderOf(PileTables.Types, column)));

        /// <summary>Whether an Error stops a pile type's drawings because its bars run into each other (#1839).</summary>
        internal static bool IsCollision(Finding finding) => finding.Blocks.Any(block => block.StartsWith(Drawing, StringComparison.Ordinal));

        // The rules whose Error says bars run into each other: the main bars (S-01), a pitch or spacing not more than its bar
        // (V-01), and a cage with no room (F-01).
        private static readonly HashSet<string> Collisions =
            new HashSet<string>(StringComparer.Ordinal) { PileRules.ClearSpacing, PileRules.ValueImpossible, PileRules.NoRoom };

        // A type's drawings as a blocked result, "Drawing/P1".
        private const string Drawing = "Drawing/";

        private static string DrawingOf(string mark) => Drawing + mark;

        /// <summary>A blocked output as "Kind/Subject", the subject "*" for every type, such as "LongitudinalBars/P1".</summary>
        private static string BlockOf(OutputKey key)
            => string.Format(CultureInfo.InvariantCulture, "{0}/{1}", key.Kind, key.Subject ?? "*");
    }
}
