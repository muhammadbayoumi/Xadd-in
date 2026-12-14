// ModuleActivations.cs: which modules were pressed in this Excel session (design 2.4.2 rule L7, guard G1a). PURE, so it
// is file-linked into Core.Tests; ModuleSession holds one for the session.

using System;
using System.Collections.Generic;

namespace mbiXaddin.Core.Modules
{
    /// <summary>
    /// The module ids pressed in this Excel session, case ignored. The start-up audit reads them (guard G1a), and
    /// shutdown reaches the module bridge only when there is one (rule L7). Safe to use from any thread.
    /// </summary>
    public sealed class ModuleActivations
    {
        /// <summary>The stop reason when Excel closes (design 2.6.2).</summary>
        public const string ExcelShutdown = "excel-shutdown";

        private readonly object _lock = new object();
        private readonly HashSet<string> _ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Records a press of the module.</summary>
        public void Record(string moduleId)
        {
            if (string.IsNullOrEmpty(moduleId))
            {
                throw new ArgumentException("A module id is required.", nameof(moduleId));
            }

            lock (_lock)
            {
                _ids.Add(moduleId);
            }
        }

        /// <summary>Whether any module was pressed.</summary>
        public bool HasActivations
        {
            get
            {
                lock (_lock)
                {
                    return _ids.Count > 0;
                }
            }
        }

        /// <summary>A snapshot of the ids pressed so far; later presses do not change it.</summary>
        public IReadOnlyCollection<string> ActivatedIds
        {
            get
            {
                lock (_lock)
                {
                    return new List<string>(_ids);
                }
            }
        }

        /// <summary>
        /// The reason a stop gives: the one passed, or <see cref="ExcelShutdown"/> when it is null or empty.
        /// </summary>
        public static string ShutdownReason(string reasonCode)
            => string.IsNullOrEmpty(reasonCode) ? ExcelShutdown : reasonCode;
    }
}
