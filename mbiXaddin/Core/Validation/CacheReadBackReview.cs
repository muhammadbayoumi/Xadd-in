/* ========================================================================================================
 * FILE: CacheReadBackReview.cs
 * NAMESPACE: mbiXaddin.Core.Validation
 * --------------------------------------------------------------------------------------------------------
 * Decides what the cache read-back (MetadataOrchestrator.ReadEntities) does with one cached config row,
 * and logs its findings. Lifted out of the orchestrator so it can be tested (TESTING.md rule 2).
 *
 *   - A Critical finding drops the row from the cache load; anything else keeps it. The rule is ConfigRowRule's,
 *     the same the online fetch follows (#729).
 *   - Each finding is logged at Warn: a config finding the owner fixes in the sheet ([GUIDE] Log.md §2.4,
 *     #706 answer A). It was Debug for kept rows (#700).
 *   - Each finding is logged ONCE per session. The cache is read back many times in one session (boot,
 *     reconnect, export, sync), and the same unchanged finding at every read is noise, not news.
 *
 * One instance per MetadataOrchestrator (a singleton), so "once" means once per Excel session.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Logging;

namespace mbiXaddin.Core.Validation
{
    public sealed class CacheReadBackReview
    {
        private readonly HashSet<string> _logged = new HashSet<string>(StringComparer.Ordinal);
        private readonly object _gate = new object();

        /// <summary>
        /// Validates <paramref name="entity"/>, logs each new finding once, and says whether the row is kept.
        /// </summary>
        /// <param name="tab">The config tab, e.g. "SYS_DEFINITIONS".</param>
        /// <param name="skipFields">Fields deliberately not cached (e.g. SOURCE_URI); their findings are ignored.</param>
        /// <param name="hadFindings">true when the row has any finding (kept or not).</param>
        /// <returns>true to keep the row; false when it has a Critical finding.</returns>
        public bool Review(IValidatableEntity entity, string tab, ICollection<string> skipFields,
            ILoggerService log, string source, out bool hadFindings)
        {
            hadFindings = false;
            if (entity == null) return false;

            var findings = entity.Validate()
                .Where(f => !f.IsValid && f.Severity != ValidationSeverity.Info)
                .Where(f => skipFields == null || !skipFields.Contains(f.FieldName))
                .ToList();
            if (findings.Count == 0) return true;
            hadFindings = true;

            bool keep = ConfigRowRule.Keeps(findings);
            string key = ValidationOrchestrator.ExtractEntityKey(entity);
            string outcome = "read back from the cache, " +
                (keep ? "the row is kept" : "the row is dropped from the cache load");

            foreach (var f in findings)
            {
                string line = ValidationReportLogger.FormatFinding(tab, key, f, outcome);
                bool first;
                lock (_gate) first = _logged.Add(line);
                if (first) log?.LogWarning(line, source);
            }
            return keep;
        }
    }
}
