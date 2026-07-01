/* ========================================================================================================
 * FILE: ConfigIssue.cs
 * NAMESPACE: mbiXaddin.Core.Configuration
 * --------------------------------------------------------------------------------------------------------
 * A single config-review finding produced by ConfigValidator. Pure data — no rendering, no I/O — so the
 * validator stays unit-testable and any surface (ETL panel, log, tests) can present the issues its own way.
 * ======================================================================================================== */

namespace mbiXaddin.Core.Configuration
{
    /// <summary>How serious a <see cref="ConfigIssue"/> is.</summary>
    public enum ConfigSeverity
    {
        /// <summary>The bag/value is dropped or broken at runtime — must be fixed.</summary>
        Error,

        /// <summary>Parses and runs, but does not do what the author likely intended (typo, unknown value).</summary>
        Warning
    }

    /// <summary>One finding about a config bag: where it is, what is wrong, and how to fix it.</summary>
    public sealed class ConfigIssue
    {
        /// <summary>Severity of the finding.</summary>
        public ConfigSeverity Severity { get; }

        /// <summary>Where the problem is, e.g. "EXPORT_CONFIG" or "col PRICE · UX_CONFIG".</summary>
        public string Scope { get; }

        /// <summary>The offending property/value name, or null when the whole bag failed to parse.</summary>
        public string Field { get; }

        /// <summary>What is wrong, in plain language.</summary>
        public string Message { get; }

        /// <summary>Optional hint on how to fix it (suggestion, allowed values, ...).</summary>
        public string Hint { get; }

        public ConfigIssue(ConfigSeverity severity, string scope, string field, string message, string hint = null)
        {
            Severity = severity;
            Scope = scope;
            Field = field;
            Message = message;
            Hint = hint;
        }
    }
}
