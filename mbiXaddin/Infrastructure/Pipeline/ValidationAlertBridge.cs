using mbiXaddin.Core.Diagnostics;
using mbiXaddin.Core.Validation;

namespace mbiXaddin.Infrastructure.Pipeline
{
    /// <summary>
    /// The SINGLE mapping from a validation finding to a persistent alert (pipeline-observability
    /// roadmap, DRY pass). Both the fetch-time bridge (MetadataOrchestrator.ValidateAndAlertBatch) and
    /// the sync-time bridge (SyncManager.BridgeValidationToAlerts) route every <see cref="ValidationResult"/>
    /// through here, so the descriptor choice, message shape, and structured identity (column + code)
    /// live in exactly one place and cannot drift.
    ///
    /// Info-level results are skipped (too noisy for the alerts panel). Critical/Error map to
    /// <see cref="AlertCatalog.ValidationFail"/>, Warning to <see cref="AlertCatalog.ValidationWarn"/>.
    /// The column and code carry the structured dedup identity (P4.4); the message keeps the [field]
    /// prefix for display until the ETL views read COLUMN_KEY directly (P8).
    /// </summary>
    public static class ValidationAlertBridge
    {
        public static void Raise(PipelineLogger pipeLog, string entityKey, string sourceKey, ValidationResult result)
        {
            if (pipeLog == null) return;
            if (result.Severity == ValidationSeverity.Info) return;   // not surfaced — too noisy

            // Canonical severity once: drives both the descriptor (blocking?) and the stored token.
            Severity canonical = ValidationSeverityConvert.ToCanonical(result.Severity);
            AlertDescriptor descriptor = SeverityConvert.IsErrorLevel(canonical)
                ? AlertCatalog.ValidationFail    // Critical / Error — blocking, red badge
                : AlertCatalog.ValidationWarn;   // Warning — advisory, orange badge

            string field = string.IsNullOrWhiteSpace(result.FieldName) ? "<entity>" : result.FieldName;

            pipeLog.RaiseAlert(
                entityKey: entityKey,
                descriptor: descriptor,
                message: $"[{field}] {result.Message}",
                sourceKey: sourceKey,
                severityOverride: SeverityConvert.ToText(canonical),
                columnKey: result.FieldName,
                code: result.ErrorCode);
        }
    }
}
