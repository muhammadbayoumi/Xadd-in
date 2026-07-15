/* ========================================================================================================
 * FILE: ValidationLogBridge.cs
 * NAMESPACE: mbiXaddin.Core.Validation
 * --------------------------------------------------------------------------------------------------------
 * The SINGLE mapping from a validation finding to the developer log.
 *
 * Replaces the retired ValidationAlertBridge (which wrote rows to the _SYS_PERSISTENT_ALERTS DB table via
 * PipelineLogger). Every fetch-time and sync-time validation finding routes through here so the message
 * shape lives in exactly one place and cannot drift.
 *
 * VISIBILITY: findings are logged at WARNING level — recorded for the DEVELOPER (a diagnostic/Debug build
 * writes Warning+ to the log file) but NOT surfaced to the normal user (the shipped/User build records
 * Error+ only). This matches the intent: diagnostics live in the dev log, never in the user path.
 *
 * Info-severity results are skipped (too noisy).
 * ======================================================================================================== */

using mbiXaddin.Infrastructure.Logging;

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

            string ctx = string.IsNullOrWhiteSpace(sourceKey) ? entityKey : $"{entityKey}/{sourceKey}";
            log.LogWarning($"[{ctx}] {result}", source);
        }
    }
}
