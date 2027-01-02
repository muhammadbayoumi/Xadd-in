using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

namespace mbi.rebarx.ui.results
{
    /// <summary>The Errors and Warnings on one pile type, or on the project where <see cref="Mark"/> is null (#1839).</summary>
    internal sealed class TypeWarnings
    {
        internal TypeWarnings(string mark, bool drawn, string state, IReadOnlyList<Finding> findings, string noSheet = null)
        {
            Mark = mark;
            Drawn = drawn;
            State = state;
            Findings = findings;
            NoSheet = noSheet;
        }

        /// <summary>The pile type's mark; null for what concerns no one type.</summary>
        internal string Mark { get; }

        /// <summary>False for a type the drawings leave out.</summary>
        internal bool Drawn { get; }

        /// <summary>The sheets the type is on, or why it is not drawn; null for the project.</summary>
        internal string State { get; }

        /// <summary>Why a type that is drawn has no sheet, as its drawings don't fit on one; null where it has its sheets.</summary>
        internal string NoSheet { get; }

        /// <summary>The findings, Errors first.</summary>
        internal IReadOnlyList<Finding> Findings { get; }
    }

    /// <summary>
    /// What an export's warnings page says (the owner's answer on #1839, issuecomment-7992066146): every Error and Warning of
    /// the project, those the Issues tab lists and in its words, by pile type. A type that is not drawn comes first, with the
    /// reason; an Info stays in the tab, save the one of a type with no zones yet, which has no bars for it (#1886), and the one
    /// of a type whose number of piles is not known, which has no totals for it (#1915). Pure: no COM, no UI.
    /// </summary>
    internal sealed class ProjectWarnings
    {
        // The tables whose rows name a pile type, by the core's names, which are their table ids.
        private static readonly HashSet<string> TypedTables = new HashSet<string>(StringComparer.Ordinal)
        {
            PileTables.Types, PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings, PileTables.Piles,
        };

        private ProjectWarnings(IReadOnlyList<TypeWarnings> types, int turnedOff)
        {
            Types = types;
            TurnedOff = turnedOff;
            Errors = types.Sum(t => t.Findings.Count(f => f.Severity == Severity.Error));
            Warnings = types.Sum(t => t.Findings.Count(f => f.Severity == Severity.Warning));
            NotDrawn = types.Count(t => !t.Drawn);
            NoSheet = types.Count(t => t.NoSheet != null);
            NoTotals = types.Count(t => t.Findings.Any(IsOnNoCount));
        }

        /// <summary>The groups: the types not drawn, those with no sheet, the others in the schedule's order, then the project. None is empty, save a type not drawn or with no sheet.</summary>
        internal IReadOnlyList<TypeWarnings> Types { get; }

        private int TurnedOff { get; }
        internal int Errors { get; }
        internal int Warnings { get; }
        internal int NotDrawn { get; }
        internal int NoSheet { get; }

        /// <summary>The types that only inform that their number of piles is not known; one that warns of it is in <see cref="Warnings"/>.</summary>
        internal int NoTotals { get; }

        // The core's one Info on a value: a Pile count left blank while Piles holds no pile (#1915).
        private static bool IsOnNoCount(Finding finding) => finding.Severity == Severity.Info && finding.RuleId == PileRules.ValueImpossible;

        /// <summary>Whether there is nothing to say, so no page.</summary>
        internal bool IsEmpty => Types.Count == 0 && TurnedOff == 0;

        /// <summary>How many there are, such as "1 pile type not drawn, 2 errors, 3 warnings".</summary>
        internal string Count
        {
            get
            {
                string counted = Counts.ErrorsAndWarnings(Errors, Warnings, ", ");
                string notDrawn = NotDrawn == 0 ? "" : Counts.Of(NotDrawn, "pile type") + " not drawn";
                string noSheet = NoSheet == 0 ? "" : Counts.Of(NoSheet, "pile type") + " with no sheet";
                string noTotals = NoTotals == 0 ? "" : Counts.Of(NoTotals, "pile type") + " with no totals";
                string off = TurnedOff == 0 ? "" : Counts.Of(TurnedOff, "warning") + " turned off in Settings";
                return string.Join(", ", new[] { notDrawn, noSheet, noTotals, counted, off }.Where(words => words.Length > 0));
            }
        }

        /// <summary>The project's warnings, from what the core made of its tables and the types its drawings leave out.</summary>
        /// <param name="read">What the core made of the tables.</param>
        /// <param name="leftOut">The types not drawn.</param>
        /// <param name="noSheets">Why each drawn type that has no sheet has none, by its mark (<see cref="PileMarks.Comparer"/>); null for none.</param>
        /// <param name="scaleWarnings">Any smaller details on sheets that actually printed, by pile type.</param>
        /// <param name="detailsWarnings">What the printed sheets leave out of the spiral and ring details, and why, by pile type.</param>
        /// <param name="listWarnings">The extra sheet number and the lists that needed it, by type.</param>
        /// <param name="columnWarnings">Boxes omitted for lack of room, by sheet number.</param>
        /// <param name="size">The project drawing paper.</param>
        /// <param name="zoneWarnings">Zone figures omitted where a dimension chain is full.</param>
        internal static ProjectWarnings Of(SheetSize size, RebarXRead read, IReadOnlyList<PileLeftOut> leftOut, IReadOnlyDictionary<string, string> noSheets = null,
                                           IReadOnlyDictionary<string, string> scaleWarnings = null, IReadOnlyDictionary<string, string> detailsWarnings = null,
                                           IReadOnlyDictionary<string, (int Number, string Detail)> listWarnings = null,
                                           IReadOnlyDictionary<int, string> columnWarnings = null, IReadOnlyDictionary<string, (string Title, string Detail)> zoneWarnings = null)
        {
            if (read == null) throw new ArgumentNullException(nameof(read));
            if (leftOut == null) throw new ArgumentNullException(nameof(leftOut));

            var ofType = new Dictionary<string, List<Finding>>(PileMarks.Comparer);
            foreach (string mark in leftOut.Select(l => l.Mark).Concat(read.Schedule.Types.Select(t => t.Mark)))
                if (!ofType.ContainsKey(mark)) ofType.Add(mark, new List<Finding>());
            var ofProject = new List<Finding>();
            foreach ((Finding finding, IReadOnlyList<Issue> issues) in FindingsOf(read, size))
            {
                // A type with no zones yet only informs, and has no bars: an export says why (#1886), as it does of one with no
                // totals (#1915).
                if (finding.Severity == Severity.Info && finding.RuleId != PileRules.NoZones && !IsOnNoCount(finding)) continue;
                // A finding on several types, as on piles of two types that share a mark or have none, is the project's.
                ISet<string> on = TypesOf(finding, issues, read);
                string mark = on.Count == 1 ? on.Single() : null;
                List<Finding> of;
                (mark != null && ofType.TryGetValue(mark, out of) ? of : ofProject).Add(finding);
            }

            var types = new List<TypeWarnings>();
            foreach (PileLeftOut type in leftOut)
                types.Add(new TypeWarnings(type.Mark, false, WhyNotDrawn(type), Ordered(ofType[type.Mark])));
            // Those already listed.
            var listed = new HashSet<string>(leftOut.Select(l => l.Mark), PileMarks.Comparer);
            foreach (PileTypeSchedule type in read.Schedule.Types)
            {
                string why;
                if (noSheets == null || listed.Contains(type.Mark) || !noSheets.TryGetValue(type.Mark, out why)) continue;
                types.Add(new TypeWarnings(type.Mark, true, "No sheet", Ordered(ofType[type.Mark]), why));
                listed.Add(type.Mark);
            }
            foreach (PileTypeSchedule type in read.Schedule.Types)
            {
                if (listed.Contains(type.Mark)) continue;
                var fit = read.Numbers(size)[type.Mark];
                if (fit == null)
                {
                    // A caller without the export's sheet diagnostics still needs the type's findings.
                    if (ofType[type.Mark].Count != 0)
                        types.Add(new TypeWarnings(type.Mark, true, "No sheet", Ordered(ofType[type.Mark])));
                    continue;
                }
                if (zoneWarnings != null && zoneWarnings.TryGetValue(type.Mark, out var zones))
                    ofType[type.Mark].Add(new Finding("Sheet " + Counts.Number(fit.First) + " zones", Severity.Warning,
                        zones.Title, zones.Detail, null, null, null, null));
                if (scaleWarnings != null && scaleWarnings.TryGetValue(type.Mark, out string warning))
                {
                    InputCell cell = read.Input.Find(new SourceRef(PileTables.Types, type.Row.Row, PileTables.Diameter));
                    EntityRef[] subjects = cell == null ? Array.Empty<EntityRef>() : new[] { TableEntities.Cell(cell.TableId, cell.Key, cell.Header) };
                    ofType[type.Mark].Add(new Finding("Sheet " + Counts.Number(fit.First) + " scale", Severity.Warning, warning,
                                                      cell == null ? "See Diameter in Pile types." : null, null, subjects, null, null));
                }
                if (detailsWarnings != null && detailsWarnings.TryGetValue(type.Mark, out string details))
                    ofType[type.Mark].Add(new Finding("Sheet " + RebarXSheet3.FirstSection(size, type, fit.First).ToString(CultureInfo.InvariantCulture) + " details", Severity.Warning, details,
                        "See the Bar schedule for each bar's A, B and Length. B is the spiral pitch or the ring lap.",
                        null, null, null, null));
                if (columnWarnings != null)
                    for (int number = fit.First; number <= fit.Sheets; number++)
                        if (columnWarnings.TryGetValue(number, out string column))
                            ofType[type.Mark].Add(new Finding("Sheet " + Counts.Number(number) + " column", Severity.Warning, column,
                                ColumnAdvice(read.Input), null, null, null, null));
                // Its sheets run from the elevation to the bar schedule's, and to the lists' where it has one.
                int last = fit.Sheets;
                if (listWarnings != null && listWarnings.TryGetValue(type.Mark, out var lists))
                {
                    last = lists.Number;
                    ofType[type.Mark].Add(new Finding("Sheet lists", Severity.Warning,
                        type.Mark + "'s lists are longer than the space beside its drawings.", lists.Detail, null, null, null, null));
                }
                string state = "Sheets " + string.Join(", ", Enumerable.Range(fit.First, last - fit.First).Select(Counts.Number)) + " and " + Counts.Number(last);
                if (ofType[type.Mark].Count > 0)
                    types.Add(new TypeWarnings(type.Mark, true, state, Ordered(ofType[type.Mark])));
            }
            if (columnWarnings != null)
                foreach (var pair in columnWarnings.Where(p => p.Key <= read.Numbers(size).Layout.Count))
                    ofProject.Add(new Finding("Sheet " + Counts.Number(pair.Key) + " column", Severity.Warning, pair.Value,
                        ColumnAdvice(read.Input), null, null, null, null));
            if (ofProject.Count > 0) types.Add(new TypeWarnings(null, true, null, Ordered(ofProject)));
            return new ProjectWarnings(types.AsReadOnly(), read.TurnedOffFor(size));
        }

        private static string ColumnAdvice(PileInput input)
        {
            if (input.ProjectNotes.Count > 0)
                return input.References.Count > 0 ? "Shorten the Project notes or the References list." : "Shorten the Project notes.";
            if (input.References.Count > 0) return "Shorten the References list.";
            if (input.Parties.Count > 0)
                return input.Revisions.Count > 0 ? "Shorten or clear cells in Parties or Revisions." : "Shorten or clear cells in Parties.";
            if (input.Revisions.Count > 0) return "Shorten or clear cells in Revisions.";
            return "Check the boxes listed above before issuing the drawing.";
        }

        internal static string ListDetail(int documents, int totalDocuments, int notes, int totalNotes, int sheet,
                                          int unprintedDocuments, int unprintedNotes)
        {
            var missing = new List<string>();
            if (documents > 0) missing.Add(Counts.Number(documents) + " of " + Counts.Of(totalDocuments, "document"));
            if (notes > 0) missing.Add(Counts.Number(notes) + " of " + Counts.Of(totalNotes, "project note"));
            string first = string.Join(" and ", missing) + (documents + notes == 1 ? " doesn't" : " don't") + " fit there. ";
            string where = "Sheet " + Counts.Number(sheet) + ".";
            if (unprintedDocuments + unprintedNotes == 0)
                return first + (missing.Count == 2 ? "Both lists are whole on " : "The whole list is on ") + where;

            var omitted = new List<string>();
            var shorten = new List<string>();
            if (unprintedDocuments > 0)
            {
                omitted.Add(Counts.Of(unprintedDocuments, "document"));
                shorten.Add("the References table");
            }
            if (unprintedNotes > 0)
            {
                omitted.Add(Counts.Of(unprintedNotes, "project note"));
                shorten.Add("Project notes in Settings");
            }
            return first + "See " + where + " " + string.Join(" and ", omitted)
                + (unprintedDocuments + unprintedNotes == 1 ? " is" : " are") + " on no sheet. Shorten " + string.Join(" and ", shorten) + ".";
        }

        // OrderBy keeps the order of equals.
        private static IReadOnlyList<Finding> Ordered(IEnumerable<Finding> findings) =>
            findings.OrderBy(f => f.Severity == Severity.Error ? 0 : 1).ToList().AsReadOnly();

        private static string WhyNotDrawn(PileLeftOut type)
        {
            if (type.Reason == PileLeftOutReason.Error) return "Not drawn: an error stops it";
            if (type.Reason != PileLeftOutReason.Proportion) return "Not drawn: " + type.Why;
            return "Not drawn: its cage is too short to draw"
                   + (type.CageLength > 0 ? " (" + type.CageLength.ToString("#,0.##", CultureInfo.InvariantCulture) + " mm)" : "");
        }

        // The findings the Issues tab lists: the tables' own, then the core's, where one with the key of a table's takes its
        // place (Validator.Merge).
        internal static IReadOnlyList<(Finding Finding, IReadOnlyList<Issue> Issues)> FindingsOf(RebarXRead read, SheetSize size = null)
        {
            List<(Finding Finding, IReadOnlyList<Issue> Issues)> findings =
                TableFindings.Of(read.Snapshot, null).Select(f => (f, (IReadOnlyList<Issue>)new Issue[0])).ToList();
            var at = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < findings.Count; i++) at[findings[i].Finding.Key] = i;
            foreach ((Finding Finding, IReadOnlyList<Issue> Issues) one in RebarXFindings.Of(read.Input, read.Schedule, () => read.Letters(size ?? RebarXSheets.DefaultSize),
                layout: read.Complete && read.Input.Project.Piles.Any(drawing.PileLayout.Typed) ? read.Layout(size ?? RebarXSheets.DefaultSize) : null, size: size, typed: read.Typed))
            {
                int i;
                if (at.TryGetValue(one.Finding.Key, out i)) findings[i] = one;
                else findings.Add(one);
            }
            return TypedRow.Quiet(findings, read.Snapshot, read.Typed);
        }

        // The types a finding is on: those its issues name, and where one names none, or it has none, those of the rows it is on.
        internal static ISet<string> TypesOf(Finding finding, IReadOnlyList<Issue> issues, RebarXRead read)
        {
            var marks = new HashSet<string>(PileMarks.Comparer);
            bool all = issues.Count > 0;
            foreach (Issue issue in issues)
            {
                string named;
                if (issue.Data.TryGetValue("type", out named) && PileMarks.Normalize(named).Length > 0) marks.Add(PileMarks.Normalize(named));
                else all = false;
            }
            if (all) return marks;
            foreach (EntityRef subject in finding.Subjects)
            {
                string tableId, key, header;
                TableSnapshot table;
                if (!TableEntities.TryRead(subject, out tableId, out key, out header) || key == null || !TypedTables.Contains(tableId)
                    || !read.Snapshot.Tables.TryGetValue(tableId, out table)) continue;
                string typeHeader = RebarXTables.HeaderOf(tableId, PileTables.Type);
                foreach (RowSnapshot row in read.RowsOf(table, key))
                    marks.Add(PileInput.MarkOf(row[typeHeader]));
            }
            return marks;
        }
    }
}
