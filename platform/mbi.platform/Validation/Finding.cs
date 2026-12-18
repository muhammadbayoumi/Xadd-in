using System;
using System.Collections.Generic;

namespace mbi.platform.validation
{
    /// <summary>Stub.</summary>
    public enum Severity
    {
        /// <summary>Stub.</summary>
        Info = 0,
        /// <summary>Stub.</summary>
        Warning = 1,
        /// <summary>Stub.</summary>
        Error = 2,
    }

    /// <summary>Stub.</summary>
    public sealed class Finding
    {
        /// <summary>Stub.</summary>
        public Finding(string ruleId, Severity severity, string title, string detail, string sectionId,
                       IReadOnlyList<EntityRef> subjects, IReadOnlyList<FixCommand> fixes, IReadOnlyList<string> blocks)
            => throw new NotImplementedException();
        /// <summary>Stub.</summary>
        public string RuleId { get; }
        /// <summary>Stub.</summary>
        public Severity Severity { get; }
        /// <summary>Stub.</summary>
        public string Title { get; }
        /// <summary>Stub.</summary>
        public string Detail { get; }
        /// <summary>Stub.</summary>
        public string SectionId { get; }
        /// <summary>Stub.</summary>
        public IReadOnlyList<EntityRef> Subjects { get; }
        /// <summary>Stub.</summary>
        public IReadOnlyList<FixCommand> Fixes { get; }
        /// <summary>Stub.</summary>
        public IReadOnlyList<string> Blocks { get; }
        /// <summary>Stub.</summary>
        public string Key { get; }
    }
}
