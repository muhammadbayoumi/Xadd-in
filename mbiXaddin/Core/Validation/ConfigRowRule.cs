/* ========================================================================================================
 * FILE: ConfigRowRule.cs
 * NAMESPACE: mbiXaddin.Core.Validation
 * --------------------------------------------------------------------------------------------------------
 * The one rule for what happens to a config row with findings, online and from the cache alike (#729):
 *
 *   - A row with a Critical finding is left out: it is not saved and not registered.
 *   - Any other row is kept, whatever its errors and warnings.
 *
 * The owner chose this on #706 (issuecomment-7808121929): «يختفي دائماً (موصى به)». Before it, the cache
 * read-back dropped a Critical row and the online fetch kept it, so the same sheet gave a different registry
 * depending on how Excel started. Both paths now ask this class: the fetch through LeaveOutCriticalRows, and
 * the read-back (CacheReadBackReview) through Keeps.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Core.Validation
{
    public static class ConfigRowRule
    {
        /// <summary>
        /// true when a row with these findings is kept: none of them is a failing Critical finding.
        /// </summary>
        /// <param name="skipFields">Fields whose findings do not count (the read-back skips SOURCE_URI, which is
        /// never cached). Null counts every field.</param>
        public static bool Keeps(IEnumerable<ValidationResult> findings, ICollection<string> skipFields = null)
        {
            if (findings == null) return true;
            return !findings.Any(f => !f.IsValid
                                      && f.Severity == ValidationSeverity.Critical
                                      && (skipFields == null || !skipFields.Contains(f.FieldName)));
        }

        /// <summary>
        /// The rows to save and register after a fetch: each row whose report <see cref="Keeps"/>.
        /// <paramref name="reports"/> are ValidateBatch's, one per row in the same order.
        /// </summary>
        /// <exception cref="ArgumentException">The two lists differ in length, so they cannot be paired.</exception>
        public static List<T> KeptRows<T>(IReadOnlyList<T> rows, IReadOnlyList<ValidationReport> reports)
        {
            if (rows == null) return new List<T>();
            if (reports == null || reports.Count != rows.Count)
                throw new ArgumentException(
                    $"{rows.Count} rows but {reports?.Count ?? 0} reports: each row needs its own report.", nameof(reports));

            var kept = new List<T>(rows.Count);
            for (int i = 0; i < rows.Count; i++)
                if (Keeps(reports[i].Results)) kept.Add(rows[i]);
            return kept;
        }

        /// <summary>
        /// The fetch's step: validates <paramref name="rows"/> (each finding is logged once, by the validator)
        /// and removes, in place, each row with a Critical finding. Returns the rows it removed.
        /// </summary>
        /// <param name="summary">The validator's summary; null when there were no rows.</param>
        public static List<T> LeaveOutCriticalRows<T>(ValidationOrchestrator validator, List<T> rows,
            ValidationContext context, out EntityBatchSummary summary) where T : IValidatableEntity
        {
            summary = null;
            if (validator == null) throw new ArgumentNullException(nameof(validator));
            if (rows == null || rows.Count == 0) return new List<T>();

            summary = validator.ValidateBatch(rows, context);
            if (summary == null || summary.Critical == 0) return new List<T>();   // nothing can be left out

            var reports = summary.Reports;
            if (reports.Count != rows.Count)
                throw new InvalidOperationException(
                    $"{rows.Count} rows but {reports.Count} reports: each row needs its own report.");

            var kept = new List<T>(rows.Count);
            var leftOut = new List<T>();
            for (int i = 0; i < rows.Count; i++)
                (Keeps(reports[i].Results, context?.DropIgnoresFields) ? kept : leftOut).Add(rows[i]);
            rows.Clear();
            rows.AddRange(kept);
            return leftOut;
        }
    }
}
