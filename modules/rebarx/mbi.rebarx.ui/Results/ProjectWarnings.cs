using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

namespace mbi.rebarx.ui.results
{
    /// <summary>The Errors and Warnings on one pile type, or on the project where <see cref="Mark"/> is null (#1839).</summary>
    internal sealed class TypeWarnings
    {
        internal TypeWarnings(string mark, bool drawn, string state, IReadOnlyList<Finding> findings)
        {
            Mark = mark;
            Drawn = drawn;
            State = state;
            Findings = findings;
        }

        /// <summary>The pile type's mark; null for what concerns no one type.</summary>
        internal string Mark { get; }

        /// <summary>False for a type the drawings leave out.</summary>
        internal bool Drawn { get; }

        /// <summary>The sheets the type is on, or why it is not drawn; null for the project.</summary>
        internal string State { get; }

        /// <summary>The findings, Errors first.</summary>
        internal IReadOnlyList<Finding> Findings { get; }
    }

    /// <summary>
    /// What an export's warnings page says (the owner's answer on #1839, issuecomment-7992066146): every Error and Warning of
    /// the project, those the Issues tab lists and in its words, by pile type. A type that is not drawn comes first, with the
    /// reason; an Info stays in the tab. Pure: no COM, no UI.
    /// </summary>
    internal sealed class ProjectWarnings
    {
        // The tables whose rows name a pile type, by the core's names, which are their table ids.
        private static readonly HashSet<string> TypedTables = new HashSet<string>(StringComparer.Ordinal)
        {
            PileTables.Types, PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings, PileTables.Piles,
        };

        private ProjectWarnings(IReadOnlyList<TypeWarnings> types)
        {
            Types = types;
            Errors = types.Sum(t => t.Findings.Count(f => f.Severity == Severity.Error));
            Warnings = types.Sum(t => t.Findings.Count(f => f.Severity == Severity.Warning));
            NotDrawn = types.Count(t => !t.Drawn);
        }

        /// <summary>The groups: the types not drawn, the others in the schedule's order, then the project. None is empty, save a type not drawn.</summary>
        internal IReadOnlyList<TypeWarnings> Types { get; }

        internal int Errors { get; }
        internal int Warnings { get; }
        internal int NotDrawn { get; }

        /// <summary>Whether there is nothing to say, so no page.</summary>
        internal bool IsEmpty => Types.Count == 0;

        /// <summary>How many there are, such as "1 pile type not drawn, 2 errors, 3 warnings".</summary>
        internal string Count
        {
            get
            {
                string counted = Counts.ErrorsAndWarnings(Errors, Warnings, ", ");
                if (NotDrawn == 0) return counted;
                string notDrawn = Counts.Of(NotDrawn, "pile type") + " not drawn";
                return counted.Length == 0 ? notDrawn : notDrawn + ", " + counted;
            }
        }

        /// <summary>The project's warnings, from what the core made of its tables and the types its drawings leave out.</summary>
        internal static ProjectWarnings Of(RebarXRead read, IReadOnlyList<PileLeftOut> leftOut)
        {
            if (read == null) throw new ArgumentNullException(nameof(read));
            if (leftOut == null) throw new ArgumentNullException(nameof(leftOut));

            var ofType = new Dictionary<string, List<Finding>>(PileMarks.Comparer);
            foreach (string mark in leftOut.Select(l => l.Mark).Concat(read.Schedule.Types.Select(t => t.Mark)))
                if (!ofType.ContainsKey(mark)) ofType.Add(mark, new List<Finding>());
            var ofProject = new List<Finding>();
            foreach ((Finding finding, Issue issue) in FindingsOf(read))
            {
                if (finding.Severity == Severity.Info) continue;
                string mark = TypeOf(finding, issue, read);
                List<Finding> of;
                (mark != null && ofType.TryGetValue(mark, out of) ? of : ofProject).Add(finding);
            }

            var types = new List<TypeWarnings>();
            foreach (PileLeftOut type in leftOut)
                types.Add(new TypeWarnings(type.Mark, false, WhyNotDrawn(type), Ordered(ofType[type.Mark])));
            var notDrawn = new HashSet<string>(leftOut.Select(l => l.Mark), PileMarks.Comparer);
            foreach (PileTypeSchedule type in read.Schedule.Types)
                if (!notDrawn.Contains(type.Mark) && ofType[type.Mark].Count > 0)
                    types.Add(new TypeWarnings(type.Mark, true, RebarXSheet3.Needed(type) ? "Sheets 2 and " + RebarXSheet3.Number.ToString(CultureInfo.InvariantCulture) : "Sheet 2",
                                               Ordered(ofType[type.Mark])));
            if (ofProject.Count > 0) types.Add(new TypeWarnings(null, true, null, Ordered(ofProject)));
            return new ProjectWarnings(types.AsReadOnly());
        }

        // OrderBy keeps the order of equals.
        private static IReadOnlyList<Finding> Ordered(IEnumerable<Finding> findings) =>
            findings.OrderBy(f => f.Severity == Severity.Error ? 0 : 1).ToList().AsReadOnly();

        private static string WhyNotDrawn(PileLeftOut type)
        {
            if (type.Reason == PileLeftOutReason.Error) return "Not drawn: an error stops it";
            return "Not drawn: its cage is too short to draw"
                   + (type.CageLength.HasValue ? " (" + type.CageLength.Value.ToString("#,0.##", CultureInfo.InvariantCulture) + " mm)" : "");
        }

        // The findings the Issues tab lists: the tables' own, then the core's, where one with the key of a table's takes its
        // place (Validator.Merge).
        private static IEnumerable<(Finding Finding, Issue Issue)> FindingsOf(RebarXRead read)
        {
            List<(Finding Finding, Issue Issue)> findings = TableFindings.Of(read.Snapshot, null).Select(f => (f, (Issue)null)).ToList();
            var at = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < findings.Count; i++) at[findings[i].Finding.Key] = i;
            foreach ((Finding Finding, Issue Issue) one in RebarXFindings.Of(read.Input, read.Schedule.Issues))
            {
                int i;
                if (at.TryGetValue(one.Finding.Key, out i)) findings[i] = one;
                else findings.Add(one);
            }
            return findings;
        }

        // The type a finding is on: the one its issue names, else the one type of the rows it is on; null where that is none
        // or several, as for a pile mark two types share.
        private static string TypeOf(Finding finding, Issue issue, RebarXRead read)
        {
            string named;
            if (issue != null && issue.Data.TryGetValue("type", out named) && PileMarks.Normalize(named).Length > 0) return PileMarks.Normalize(named);
            var marks = new HashSet<string>(PileMarks.Comparer);
            foreach (EntityRef subject in finding.Subjects)
            {
                string tableId, key, header;
                TableSnapshot table;
                if (!TableEntities.TryRead(subject, out tableId, out key, out header) || key == null || !TypedTables.Contains(tableId)
                    || !read.Snapshot.Tables.TryGetValue(tableId, out table)) continue;
                string typeHeader = RebarXTables.HeaderOf(tableId, PileTables.Type);
                foreach (RowSnapshot row in table.Rows.Where(r => string.Equals(r.Key, key, StringComparison.Ordinal)))
                    marks.Add(PileInput.MarkOf(row[typeHeader]));
            }
            return marks.Count == 1 ? marks.Single() : null;
        }
    }
}
