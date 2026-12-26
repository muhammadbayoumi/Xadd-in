using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.platform.validation
{
    /// <summary>
    /// The findings of one validation run (design 3.6.8; design-shell.md 7.6): one immutable set that every view reads
    /// and none copies (the sidebar's counts, the review section's cards and passed count, table row tints and badges,
    /// highlighted shapes, the status bar). The counts come from here, never from the module (3.4.2). Each finding's
    /// <see cref="Finding.Key"/> is unique in the set, so the next run's set can be compared with this one by key.
    /// </summary>
    public sealed class FindingSet
    {
        private static readonly ReadOnlyCollection<Finding> None = new ReadOnlyCollection<Finding>(new Finding[0]);

        private readonly int[] _counts = new int[3];
        private readonly Dictionary<string, ReadOnlyCollection<Finding>> _bySection;
        private readonly ReadOnlyCollection<Finding> _noSection;
        private readonly Dictionary<EntityRef, ReadOnlyCollection<Finding>> _bySubject;
        private readonly HashSet<string> _blocked;
        private readonly Dictionary<string, Finding> _byKey;

        /// <summary>The set before any run: no finding, nothing passed, no input.</summary>
        public static readonly FindingSet Empty = new FindingSet(new Finding[0], 0, null);

        /// <summary>Creates a set.</summary>
        /// <param name="findings">The findings, in the order the views show them; copied.</param>
        /// <param name="passedCount">How many checks passed, for "9 checks passed".</param>
        /// <param name="inputFingerprint">The fingerprint of the snapshot the run checked; null when it checked none.</param>
        /// <exception cref="ArgumentNullException"><paramref name="findings"/> is null.</exception>
        /// <exception cref="ArgumentException">A finding is null, or two findings have one key.</exception>
        /// <param name="checksFailed">
        /// Whether the module's checks gave no findings, so the set holds only the tables' own (<see cref="ChecksFailed"/>).
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="passedCount"/> is below 0.</exception>
        public FindingSet(IReadOnlyList<Finding> findings, int passedCount, string inputFingerprint, bool checksFailed = false)
        {
            if (findings == null) throw new ArgumentNullException(nameof(findings));
            if (passedCount < 0) throw new ArgumentOutOfRangeException(nameof(passedCount), passedCount, "A count is never below 0.");

            List<Finding> list = findings.ToList();
            _byKey = new Dictionary<string, Finding>(StringComparer.Ordinal);
            _blocked = new HashSet<string>(StringComparer.Ordinal);
            var bySection = new Dictionary<string, List<Finding>>(StringComparer.Ordinal);
            var noSection = new List<Finding>();
            var bySubject = new Dictionary<EntityRef, List<Finding>>();
            foreach (Finding finding in list)
            {
                if (finding == null) throw new ArgumentException("A set holds no null finding.", nameof(findings));
                if (_byKey.ContainsKey(finding.Key))
                    throw new ArgumentException("Two findings of rule " + finding.RuleId + " name the same subjects: a key names one finding.", nameof(findings));
                _byKey.Add(finding.Key, finding);
                _counts[(int)finding.Severity]++;
                _blocked.UnionWith(finding.Blocks); // only an Error has any: Finding refuses the rest (ruling R4)
                if (finding.SectionId == null) noSection.Add(finding);
                else Add(bySection, finding.SectionId, finding);
                foreach (EntityRef subject in finding.Subjects) Add(bySubject, subject, finding);
            }

            Findings = new ReadOnlyCollection<Finding>(list);
            PassedCount = passedCount;
            InputFingerprint = inputFingerprint;
            ChecksFailed = checksFailed;
            _bySection = bySection.ToDictionary(pair => pair.Key, pair => new ReadOnlyCollection<Finding>(pair.Value), bySection.Comparer);
            _noSection = new ReadOnlyCollection<Finding>(noSection);
            _bySubject = bySubject.ToDictionary(pair => pair.Key, pair => new ReadOnlyCollection<Finding>(pair.Value), bySubject.Comparer);
        }

        /// <summary>The findings, in the order the views show them.</summary>
        public IReadOnlyList<Finding> Findings { get; }

        /// <summary>How many checks passed.</summary>
        public int PassedCount { get; }

        /// <summary>The fingerprint of the snapshot the run checked, or null when it checked none.</summary>
        public string InputFingerprint { get; }

        /// <summary>
        /// Whether the module's checks gave no findings in the run (they failed, cancelled themselves or returned no set), so
        /// the set holds only the tables' own findings; the validator records why in the module's log (#1438).
        /// </summary>
        public bool ChecksFailed { get; }

        /// <summary>How many findings have a severity.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="severity"/> is not one of the three.</exception>
        public int Count(Severity severity)
        {
            if (!Finding.IsKnown(severity))
                throw new ArgumentOutOfRangeException(nameof(severity), severity, "A finding is an Error, a Warning or an Info.");
            return _counts[(int)severity];
        }

        /// <summary>
        /// The findings of one section, in order; for null, those shown in no section. Section ids compare as exact text.
        /// </summary>
        public IReadOnlyList<Finding> ForSection(string sectionId)
        {
            if (sectionId == null) return _noSection;
            return _bySection.TryGetValue(sectionId, out ReadOnlyCollection<Finding> found) ? found : None;
        }

        /// <summary>
        /// The findings that name a subject, in order, compared as <see cref="EntityRef"/> compares; none for an empty
        /// reference. A finding about a row's cell names the cell; whether it also names the row is its maker's choice.
        /// </summary>
        public IReadOnlyList<Finding> About(EntityRef subject)
            => _bySubject.TryGetValue(subject, out ReadOnlyCollection<Finding> found) ? found : None;

        /// <summary>Whether an Error blocks a result (ruling R4); result ids compare as exact text.</summary>
        public bool IsBlocked(string resultId) => resultId != null && _blocked.Contains(resultId);

        /// <summary>The finding with a key, or null.</summary>
        public Finding Find(string key)
            => key != null && _byKey.TryGetValue(key, out Finding found) ? found : null;

        private static void Add<TKey>(Dictionary<TKey, List<Finding>> index, TKey key, Finding finding)
        {
            if (!index.TryGetValue(key, out List<Finding> list)) index.Add(key, list = new List<Finding>());
            list.Add(finding);
        }
    }
}
