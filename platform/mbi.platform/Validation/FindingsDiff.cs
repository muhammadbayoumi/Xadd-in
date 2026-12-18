using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.validation
{
    /// <summary>
    /// A finding of the previous set and the finding of the next set with the same key, after the previous finding's
    /// subjects followed their rows' new keys: the same finding from run to run, whose words, severity and fixes may have
    /// changed.
    /// </summary>
    public sealed class KeptFinding
    {
        internal KeptFinding(Finding previous, Finding current)
        {
            Previous = previous;
            Current = current;
        }

        /// <summary>The finding in the previous set.</summary>
        public Finding Previous { get; }

        /// <summary>The finding in the current set.</summary>
        public Finding Current { get; }
    }

    /// <summary>
    /// The findings changed (design-shell.md 7.5 "Output", 7.6): the new set, and how it differs from the previous one by
    /// key, so the views update without losing what the user selected, typed or focused.
    /// </summary>
    public sealed class FindingsChanged : EventArgs
    {
        internal FindingsChanged(FindingSet previous, FindingSet current, IList<Finding> added, IList<Finding> removed,
                                 IList<KeptFinding> kept)
        {
            Previous = previous;
            Current = current;
            Added = new ReadOnlyCollection<Finding>(added);
            Removed = new ReadOnlyCollection<Finding>(removed);
            Kept = new ReadOnlyCollection<KeptFinding>(kept);
        }

        /// <summary>The set the views showed.</summary>
        public FindingSet Previous { get; }

        /// <summary>The set the views show now.</summary>
        public FindingSet Current { get; }

        /// <summary>The current set's findings that match none of the previous set's, in the current set's order.</summary>
        public IReadOnlyList<Finding> Added { get; }

        /// <summary>The previous set's findings that match none of the current set's, in the previous set's order.</summary>
        public IReadOnlyList<Finding> Removed { get; }

        /// <summary>Each current finding that matches a previous one, with it, in the current set's order.</summary>
        public IReadOnlyList<KeptFinding> Kept { get; }
    }

    /// <summary>
    /// Compares the next run's set with the previous one by key (#842, SH-3 s2; design 3.6.8; design-shell.md 7.5). Each
    /// previous finding's subjects first follow their rows' new keys through every change since the previous run, in
    /// order (<see cref="TableEntities.Repoint"/>); within one change every rekey applies at once, so a swap of two keys
    /// swaps them. A previous finding then matches the current finding with its re-pointed key. When two previous
    /// findings meet on one key, the first is kept and the other is removed. Pure: it changes neither set.
    /// </summary>
    public static class FindingsDiff
    {
        /// <summary>Compares two sets.</summary>
        /// <param name="previous">The set the views showed; <see cref="FindingSet.Empty"/> before the first run.</param>
        /// <param name="current">The new run's set.</param>
        /// <param name="changes">The changes since the previous run, oldest first; null for none.</param>
        /// <exception cref="ArgumentNullException">A set is null.</exception>
        /// <exception cref="ArgumentException">A change in the list is null.</exception>
        public static FindingsChanged Compare(FindingSet previous, FindingSet current, IReadOnlyList<ModelChange> changes)
        {
            if (previous == null) throw new ArgumentNullException(nameof(previous));
            if (current == null) throw new ArgumentNullException(nameof(current));
            List<ModelChange> steps = (changes ?? (IReadOnlyList<ModelChange>)new ModelChange[0]).ToList();
            if (steps.Any(step => step == null)) throw new ArgumentException("A change in the list is never null.", nameof(changes));

            var matched = new Dictionary<string, Finding>(StringComparer.Ordinal); // current key -> the previous finding kept on it
            var removed = new List<Finding>();
            foreach (Finding finding in previous.Findings)
            {
                IEnumerable<EntityRef> subjects = finding.Subjects;
                foreach (ModelChange step in steps) subjects = Repoint(subjects, step.Rekeyed);
                string key = Finding.KeyOf(finding.RuleId, subjects.ToList());

                if (current.Find(key) != null && !matched.ContainsKey(key)) matched.Add(key, finding);
                else removed.Add(finding);
            }

            var added = new List<Finding>();
            var kept = new List<KeptFinding>();
            foreach (Finding finding in current.Findings)
            {
                if (matched.TryGetValue(finding.Key, out Finding before)) kept.Add(new KeptFinding(before, finding));
                else added.Add(finding);
            }
            return new FindingsChanged(previous, current, added, removed, kept);
        }

        /// <summary>The subjects after one change: each follows the first rekey that moves it; none moves twice.</summary>
        private static IEnumerable<EntityRef> Repoint(IEnumerable<EntityRef> subjects, IReadOnlyList<KeyChange> rekeyed)
        {
            var result = new List<EntityRef>();
            foreach (EntityRef subject in subjects)
            {
                EntityRef moved = subject;
                foreach (KeyChange rekey in rekeyed)
                {
                    if (TableEntities.TryRepoint(subject, rekey, out moved)) break;
                }
                result.Add(moved);
            }
            return result;
        }
    }
}
