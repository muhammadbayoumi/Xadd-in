using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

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
        /// that ends in the same zone, after the first one's line (#1447: one notice per lapped run). A name typed twice or left
        /// blank, which the table's own check finds too, takes that finding's place (<see cref="KeyFaults"/>).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is null.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellation"/> was cancelled.</exception>
        public static FindingSet Of(WorkbookSnapshot snapshot, CancellationToken cancellation) => Of(snapshot, cancellation, null);

        /// <summary>The same, with the blank cells of the new row the user is typing as information (<see cref="TypedRow"/>).</summary>
        internal static FindingSet Of(WorkbookSnapshot snapshot, CancellationToken cancellation, TypedRow typed)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            PileInput input = PileInput.Read(snapshot);
            cancellation.ThrowIfCancellationRequested();
            PileSchedule schedule = PileSchedule.Build(input.Project);
            cancellation.ThrowIfCancellationRequested();
            // The core counts no passed checks, and the validator puts the snapshot's fingerprint on the set it shows.
            return new FindingSet(TypedRow.Quiet(Of(input, schedule, cancellation: cancellation, typed: typed), snapshot, typed).Select(f => f.Finding).ToList(), 0, "");
        }

        /// <summary>The same findings from an input already read and its schedule, each with every issue it was made of.</summary>
        internal static IReadOnlyList<(Finding Finding, IReadOnlyList<Issue> Issues)> Of(PileInput input, PileSchedule schedule,
            Func<IReadOnlyList<Finding>> letters = null, CancellationToken cancellation = default, PileLayout layout = null, mbi.platform.drawing.SheetSize size = null,
            TypedRow typed = null)
        {
            var findings = new List<(Finding Finding, Issue Issue)>();
            // Each finding's issues, by its place.
            var issues = new List<List<Issue>>();
            var byKey = new Dictionary<string, int>(StringComparer.Ordinal);
            // What each finding made of several issues tells, and which sentences it holds, so that a table of many unnamed rows, which share one
            // key, is read once.
            var told = new Dictionary<int, Told>();
            Func<string, bool> drawn = PileScenes.DrawnOf(schedule);
            Func<string, PileTypeSchedule> scheduled = BbsSchedule.TypeOf(schedule);
            // The zones past a type's cage that add up to one total are one finding, which names each kind and its cells (#1839).
            var past = new Dictionary<(string Type, double Total, string PastToe), (int At, List<string> Roles)>();
            foreach (Issue issue in input.Warnings.Shown(schedule.Issues))
            {
                if (IssueWords.Past(issue, input.Project, out double total, out double cage))
                {
                    string type = issue.Data["type"], role = issue.Data["role"];
                    Finding one = Of(issue, input, schedule.Preferences.BarShapeReference, drawn, scheduled, out _);
                    issue.Data.TryGetValue("pastToe", out string pastToe);
                    if (!past.TryGetValue((type, total, pastToe), out (int At, List<string> Roles) group))
                    {
                        past.Add((type, total, pastToe), (findings.Count, new List<string> { role }));
                        findings.Add((one, issue));
                        issues.Add(new List<Issue> { issue });
                        continue;
                    }
                    issues[group.At].Add(issue);
                    if (!group.Roles.Contains(role)) group.Roles.Add(role);
                    Finding first = findings[group.At].Finding;
                    findings[group.At] = (new Finding(first.RuleId, first.Severity, FindingWords.PastTitle(type, group.Roles, total, cage),
                                                      FindingWords.ZoneDifference(new IssueWords.Reader(issue), total, cage, group.Roles.ToArray()), first.SectionId,
                                                      first.Subjects.Concat(one.Subjects).Distinct().ToList(), null, first.Blocks), findings[group.At].Issue);
                    continue;
                }
                Finding finding = Of(issue, input, schedule.Preferences.BarShapeReference, drawn, scheduled, out bool worded);
                if (byKey.TryGetValue(finding.Key, out int at))
                {
                    Told all;
                    if (!told.TryGetValue(at, out all)) told.Add(at, all = new Told(findings[at].Finding, findings[at].Issue));
                    all.Add(finding, issue, worded);
                    issues[at].Add(issue);
                    continue;
                }
                byKey.Add(finding.Key, findings.Count);
                findings.Add((finding, issue));
                issues.Add(new List<Issue> { issue });
            }
            foreach (KeyValuePair<int, Told> merged in told)
                findings[merged.Key] = (merged.Value.Merged(IsOnPiles(findings[merged.Key].Issue) ? MostOfPiles : int.MaxValue), findings[merged.Key].Issue);
            CellFaults.Join(findings, input, issues);
            KeyFaults.Join(findings, input, at => told.TryGetValue(at, out Told all) ? all.Details : null);
            var extra = CellFaults.UnreadFindings(input, schedule.Issues);
            size = size ?? RebarXSheets.DefaultSize;
            if (input.Project.Piles.Any(PileLayout.Typed))
            {
                if (layout == null) layout = PileLayout.Fit(input, size, "validation", schedule: schedule);
                extra = extra.Concat(layout.WarningsWhile(typed));
            }
            if (input.Warnings.IsOn(WarningChoices.MissingLetters))
                extra = extra.Concat(letters == null ? SheetFontWarnings.Of(input, schedule, size, cancellation, () => layout) : letters());
            return findings.Select((f, i) => (f.Finding, (IReadOnlyList<Issue>)issues[i]))
                           .Concat(extra.Select(f => (f, (IReadOnlyList<Issue>)new Issue[0]))).ToList();
        }

        // The issue as a finding; worded when IssueWords words its rule.
        private static Finding Of(Issue issue, PileInput input, BarShapeReference reference, Func<string, bool> drawn, Func<string, PileTypeSchedule> scheduled,
                                  out bool worded)
        {
            Severity severity = SeverityOf(issue.Severity);
            // A cell cited twice is one subject: a finding names each subject once. A cite of no table has none.
            List<EntityRef> subjects = issue.Cells.Select(input.Find).Where(cell => cell != null).Select(SubjectOf).ToList();
            if (issue.RuleId == PileRules.PileCountDiffers)
            {
                var missing = input.Project.Piles.Where(p => !p.HasCoordinates &&
                    PileMarks.Comparer.Equals(PileMarks.Normalize(p.Type ?? ""), issue.Data["type"])).ToList();
                foreach (var row in missing.Take(3))
                foreach (string field in new[] { PileTables.X, PileTables.Y })
                {
                    var cell = input.Find(new SourceRef(PileTables.Piles, row.Row, field));
                    if (cell != null && !string.IsNullOrEmpty(cell.Key)) subjects.Add(SubjectOf(cell));
                }
            }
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
            worded = IssueWords.TryWord(issue, reference, out title, out detail, input.Project, drawn, scheduled);
            if (!worded) title = BbsSummary.Item(issue, reference);
            return new Finding(issue.RuleId, severity, title, detail, null, subjects.Distinct().ToList(), null, blocks);
        }

        // The most sentences a finding on Piles tells of the piles that share its key, those with no name; the rest are counted.
        private const int MostOfPiles = 5;

        private static bool IsOnPiles(Issue issue) => issue.Cells.Count > 0 && issue.Cells[0].Table == PileTables.Piles;

        // One finding of those that share a key: the gravest's words, or the first's of those as grave, and what any blocks.
        // Where the rule is worded, the title and line of each other follow, so each run keeps its notice (#1447), and each
        // sentence is said once; a rule worded only by its id and data keeps the first one's words.
        private sealed class Told
        {
            private readonly List<(string Title, string Detail)> _words = new List<(string, string)>();
            private readonly HashSet<(string, string)> _said = new HashSet<(string, string)>();
            // The rows of the issues' first cells.
            private readonly HashSet<int> _rows = new HashSet<int>();
            private readonly List<string> _blocks = new List<string>();
            private readonly HashSet<string> _blocked = new HashSet<string>(StringComparer.Ordinal);
            private Finding _first;

            internal Told(Finding first, Issue issue)
            {
                _first = first;
                _words.Add((first.Title, first.Detail));
                _said.Add(_words[0]);
                Row(issue);
                Block(first);
            }

            internal void Add(Finding next, Issue issue, bool worded)
            {
                Row(issue);
                Block(next);
                bool graver = next.Severity > _first.Severity;
                if (graver) _first = next;
                if (graver && !worded) _words.Clear();
                if (!worded && !graver) return;
                var words = (next.Title, next.Detail);
                if (next.Detail == null && next.Title == _first.Title && !graver) return;
                if (!_said.Add(words))
                {
                    if (!graver) return;
                    _words.Remove(words);
                }
                if (graver) _words.Insert(0, words);
                else _words.Add(words);
            }

            // The lines said, without the titles, each once.
            internal IEnumerable<string> Details => _words.Select(w => w.Detail).Where(d => !string.IsNullOrEmpty(d)).Distinct();

            internal Finding Merged(int most)
            {
                List<(string Title, string Detail)> told = _words.Take(most).ToList();
                // One cell to correct for several, as a cage too short for a turn and for a ring, is said once, at the end.
                bool once = _first.RuleId == PileRules.NoZones;
                IEnumerable<string> said = told.SelectMany((w, i) => new[]
                {
                    i == 0 ? null : w.Title, once && i + 1 < told.Count && told[i + 1].Detail == w.Detail ? null : w.Detail,
                });
                // Several rows may say one sentence, so the rest are the rows past the sentences told; none is counted where all are told.
                int more = most == int.MaxValue ? 0 : _rows.Count - Math.Min(_words.Count, most);
                if (more > 0) said = said.Concat(new[] { "The same is wrong on " + more.ToString(System.Globalization.CultureInfo.InvariantCulture) + " more." });
                string detail = string.Join(" ", said.Where(w => !string.IsNullOrEmpty(w)));
                return new Finding(_first.RuleId, _first.Severity, _first.Title, detail.Length == 0 ? null : detail, _first.SectionId, _first.Subjects, _first.Fixes, _blocks);
            }

            private void Row(Issue issue)
            {
                if (issue.Cells.Count > 0) _rows.Add(issue.Cells[0].Row);
            }

            private void Block(Finding finding) => _blocks.AddRange(finding.Blocks.Where(_blocked.Add));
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
               || CellFaults.IsOnAValue(finding)
                  && finding.Subjects.Contains(TableEntities.Cell(PileTables.Settings, "", RebarXTables.HeaderOf(PileTables.Settings, PileTables.Cover)));

        private static bool IsOn(Finding finding, string mark, string column)
            => CellFaults.IsOnAValue(finding)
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
