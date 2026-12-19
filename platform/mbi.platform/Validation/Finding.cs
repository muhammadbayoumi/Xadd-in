using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text;
using mbi.platform.editing;

namespace mbi.platform.validation
{
    /// <summary>
    /// How serious a finding is (design-shell.md 7.6). The values are those of Xadd-in's <c>ValidationSeverity</c>
    /// (mbiXaddin/Core/Validation/Validation.cs) and RebarX's <c>IssueSeverity</c> (modules/rebarx/mbi.rebarx.core/Issues.cs),
    /// without Critical: nothing stops the whole project (#138 -7836306178, call 1; ruling R4).
    /// </summary>
    public enum Severity
    {
        /// <summary>A difference to act on, never a failure (ruling R14).</summary>
        Info = 0,

        /// <summary>Computed, but probably a mistake or a risk.</summary>
        Warning = 1,

        /// <summary>Wrong; the results it names in <see cref="Finding.Blocks"/> are not computed (ruling R4).</summary>
        Error = 2,
    }

    /// <summary>
    /// One finding (design 3.6.8; design-shell.md 7.6): a rule that a value or the model breaks, what it is about, how to
    /// fix it, and which results it blocks. Immutable; every list is a read-only copy. The words are the module's,
    /// shown as given (#138 -7836306178, call 3).
    /// </summary>
    public sealed class Finding
    {
        /// <summary>Creates a finding.</summary>
        /// <param name="ruleId">The rule's stable id, shown, such as "S-01" or "table.missing-header".</param>
        /// <param name="severity">Error, Warning or Info.</param>
        /// <param name="title">One line saying what is wrong.</param>
        /// <param name="detail">More words; null for none.</param>
        /// <param name="sectionId">The section whose count it shows in; null for none.</param>
        /// <param name="subjects">
        /// What it is about, each named once, in the module's order: the first is the one focused when the finding is
        /// activated. Null for none: a finding about the whole project.
        /// </param>
        /// <param name="fixes">The ways to fix it, at most one primary (ruling R4); null for none.</param>
        /// <param name="blocks">The results it blocks, such as "points/SEC01"; only an Error blocks any; null for none.</param>
        /// <exception cref="ArgumentException">
        /// The rule id or the title is null, empty or white space; a subject is empty or named twice; a fix is null; two
        /// fixes are primary; a block is null, empty or white space; or a Warning or an Info blocks a result.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="severity"/> is not one of the three.</exception>
        public Finding(string ruleId, Severity severity, string title, string detail, string sectionId,
                       IReadOnlyList<EntityRef> subjects, IReadOnlyList<FixCommand> fixes, IReadOnlyList<string> blocks)
        {
            if (string.IsNullOrWhiteSpace(ruleId)) throw new ArgumentException("A finding names its rule.", nameof(ruleId));
            if (!IsKnown(severity))
                throw new ArgumentOutOfRangeException(nameof(severity), severity, "A finding is an Error, a Warning or an Info.");
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("A finding says what is wrong.", nameof(title));

            List<EntityRef> subjectList = (subjects ?? (IReadOnlyList<EntityRef>)new EntityRef[0]).ToList();
            var seen = new HashSet<EntityRef>();
            foreach (EntityRef subject in subjectList)
            {
                if (subject.IsEmpty) throw new ArgumentException("A finding's subject is never empty.", nameof(subjects));
                if (!seen.Add(subject)) throw new ArgumentException("A finding names " + subject + " twice.", nameof(subjects));
            }

            List<FixCommand> fixList = (fixes ?? (IReadOnlyList<FixCommand>)new FixCommand[0]).ToList();
            if (fixList.Any(fix => fix == null)) throw new ArgumentException("A finding's fix is never null.", nameof(fixes));
            if (fixList.Count(fix => fix.IsPrimary) > 1) throw new ArgumentException("A finding has at most one primary fix.", nameof(fixes));

            List<string> blockList = (blocks ?? (IReadOnlyList<string>)new string[0]).ToList();
            if (blockList.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("A blocked result is named.", nameof(blocks));
            if (severity != Severity.Error && blockList.Count > 0)
                throw new ArgumentException("Only an Error blocks a result (ruling R4).", nameof(blocks));

            RuleId = ruleId;
            Severity = severity;
            Title = title;
            Detail = detail;
            SectionId = sectionId;
            Subjects = new ReadOnlyCollection<EntityRef>(subjectList);
            Fixes = new ReadOnlyCollection<FixCommand>(fixList);
            Blocks = new ReadOnlyCollection<string>(blockList);
            Key = KeyOf(ruleId, subjectList);
        }

        /// <summary>The rule's stable id, shown.</summary>
        public string RuleId { get; }

        /// <summary>Error, Warning or Info.</summary>
        public Severity Severity { get; }

        /// <summary>One line saying what is wrong.</summary>
        public string Title { get; }

        /// <summary>More words, or null.</summary>
        public string Detail { get; }

        /// <summary>The section whose count it shows in, or null for none.</summary>
        public string SectionId { get; }

        /// <summary>What it is about, in the module's order; empty for the whole project.</summary>
        public IReadOnlyList<EntityRef> Subjects { get; }

        /// <summary>The ways to fix it (ruling R4).</summary>
        public IReadOnlyList<FixCommand> Fixes { get; }

        /// <summary>The results it blocks; empty unless it is an Error.</summary>
        public IReadOnlyList<string> Blocks { get; }

        /// <summary>
        /// The finding's identity from run to run (design 3.6.8): its rule id, compared exactly, and its subjects, in any
        /// order, each compared as <see cref="EntityRef"/> compares (the kind exactly, the key ignoring case). Opaque text:
        /// compare it ordinally, never parse it.
        /// </summary>
        public string Key { get; }

        /// <summary>
        /// The key: each part prefixed by its length, so no rule id, kind or key can make two keys meet; each subject's key
        /// in <see cref="TableReading.FoldKey"/>'s form, the one <see cref="TableReading.KeyComparer"/> compares by; the subjects
        /// sorted, so their order does not matter. A subject named twice counts once, as when two rows meet after a rekey
        /// (<see cref="FindingsDiff"/>); a finding itself never names one twice.
        /// </summary>
        internal static string KeyOf(string ruleId, IEnumerable<EntityRef> subjects)
        {
            var key = new StringBuilder();
            Part(key, ruleId);
            IEnumerable<string[]> sorted = subjects
                .Distinct()
                .Select(subject => new[] { subject.Kind, TableReading.FoldKey(subject.Key) })
                .OrderBy(pair => pair[0], StringComparer.Ordinal)
                .ThenBy(pair => pair[1], StringComparer.Ordinal);
            foreach (string[] pair in sorted)
            {
                key.Append('|');
                Part(key, pair[0]);
                Part(key, pair[1]);
            }
            return key.ToString();
        }

        /// <summary>Whether a severity is one of the three; the one place that says so.</summary>
        internal static bool IsKnown(Severity severity)
            => severity == Severity.Info || severity == Severity.Warning || severity == Severity.Error;

        private static void Part(StringBuilder key, string text)
            => key.Append(text.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(text);
    }
}
