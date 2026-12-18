using System;
using System.Collections.Generic;

namespace mbi.platform.validation
{
    /// <summary>Stub.</summary>
    public sealed class FindingSet
    {
        /// <summary>Stub.</summary>
        public static FindingSet Empty => throw new NotImplementedException();
        /// <summary>Stub.</summary>
        public FindingSet(IReadOnlyList<Finding> findings, int passedCount, string inputFingerprint) => throw new NotImplementedException();
        /// <summary>Stub.</summary>
        public IReadOnlyList<Finding> Findings { get; }
        /// <summary>Stub.</summary>
        public int PassedCount { get; }
        /// <summary>Stub.</summary>
        public string InputFingerprint { get; }
        /// <summary>Stub.</summary>
        public int Count(Severity severity) => throw new NotImplementedException();
        /// <summary>Stub.</summary>
        public IReadOnlyList<Finding> ForSection(string sectionId) => throw new NotImplementedException();
        /// <summary>Stub.</summary>
        public IReadOnlyList<Finding> About(EntityRef subject) => throw new NotImplementedException();
        /// <summary>Stub.</summary>
        public bool IsBlocked(string resultId) => throw new NotImplementedException();
        /// <summary>Stub.</summary>
        public Finding Find(string key) => throw new NotImplementedException();
    }
}
