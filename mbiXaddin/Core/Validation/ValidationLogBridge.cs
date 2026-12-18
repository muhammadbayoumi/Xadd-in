/* ========================================================================================================
 * FILE: ValidationLogBridge.cs
 * NAMESPACE: mbiXaddin.Core.Validation
 * --------------------------------------------------------------------------------------------------------
 * Logs the findings of the SAMPLED raw-row check (DataIngestionService.ValidateRawSample) — its only caller.
 * ValidationOrchestrator.ValidateRawRow writes its per-field lines at Trace, which no build records, so this
 * is the one recorded line per finding there.
 *
 * NOT for anything ValidationOrchestrator already logs: ValidateEntity / ValidateBatch (metadata fetch) and
 * ValidateContext (sync) write each finding once, at its own level. Routing those here as well logged every
 * config finding twice (#700); Sync.Tests' ValidationFindingsLoggedOnceGuardTests keeps them apart.
 *
 * VISIBILITY: logged at WARNING — a source-data finding seen in the owner's Debug build only (#706 answer A).
 *
 * Info-severity results are skipped (too noisy).
 * ======================================================================================================== */

using mbiXaddin.Core.Logging;

namespace mbiXaddin.Core.Validation
{
    public static class ValidationLogBridge
    {
        /// <summary>
        /// Logs a single non-Info validation finding to the developer log. Never throws on a null logger.
        /// The message carries entity/source context and the finding's own [Severity] Field: Message (Code).
        /// </summary>
        public static void Raise(
            ILoggerService log,
            string entityKey,
            string sourceKey,
            ValidationResult result,
            string source = "Validation")
        {
            if (log == null) return;
            if (result.Severity == ValidationSeverity.Info) return;   // not surfaced — too noisy

            // The one shape of a finding's line (ValidationReportLogger.FormatFinding), with the source named.
            string key = string.IsNullOrWhiteSpace(sourceKey) ? entityKey : $"{entityKey}/{sourceKey}";
            log.LogWarning(ValidationReportLogger.FormatFinding(null, key, result), source);
        }
    }
}
