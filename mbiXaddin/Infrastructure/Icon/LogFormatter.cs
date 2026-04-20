/* ========================================================================================================
 * FILE: LogFormatter.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Logging
 * --------------------------------------------------------------------------------------------------------
 * Unified log message formatter + ILoggerService extension methods.
 *
 * WHAT IT DOES:
 *   Produces log messages following the project's standard format:
 *
 *     [ACTION]  Subject  →  Phase/Result  |  key=value, key=value
 *
 *   Examples of the output string this produces:
 *     [SYNC] T_DIESEL → Success | rows=1250, dur=340ms
 *     [VALIDATE] T_BITUMEN → Begin | cols=11, sources=1
 *     [CACHE] SRC_Country_Reference → Hit | age=6h
 *     [SCHEMA] mbiXaddin_SHEET_LIBRARY → Created | cols=5
 *     [SYNC] T_BITUMEN/SRC_Bitumen → Skip (Unchanged) | version=Fri 17 Apr 2026
 *
 * WHY:
 *   Consistent format → Log Viewer can filter by [ACTION] tag, group by pattern, and
 *   present metrics clearly. See LOGGING-STANDARD.md for the full rationale and action
 *   tag catalogue.
 *
 * USAGE — via extension methods (preferred):
 *     _log.Info(LogActions.Sync, subject: "T_DIESEL", result: "Success",
 *         metrics: new { rows = 1250, dur = "340ms" });
 *     _log.Begin(LogActions.Validate, subject: entityKey,
 *         metrics: new { cols = ctx.Columns.Count });
 *     _log.Skip(LogActions.Sync, subject: pair, reason: "Unchanged",
 *         metrics: new { version });
 *     _log.Fail(LogActions.Fetch, subject: url, reason: "HTTP 503", ex: httpEx);
 *
 * USAGE — via formatter directly (when you need the string):
 *     string msg = LogFormatter.Action(LogActions.Sync, "T_DIESEL", "Success",
 *         new { rows = 1250 });
 *     _log.LogInfo(msg, "SyncManager");
 *
 * PERFORMANCE:
 *   Uses reflection on anonymous objects to enumerate metrics properties. Each call is
 *   ~5μs on a modern machine — negligible compared to the cost of the actual log write.
 *   Pre-sized StringBuilders avoid intermediate allocations.
 * ======================================================================================================== */

using System;
using System.Reflection;
using System.Text;

namespace mbiXaddin.Infrastructure.Logging
{
    // ════════════════════════════════════════════════════════════════════════════
    //  ACTION TAG CATALOGUE
    //
    //  One constant per action tag. Using constants prevents typos and gives IDE
    //  autocomplete. See LOGGING-STANDARD.md for the meaning of each tag.
    //
    //  NEVER add a tag here without also adding it to LOGGING-STANDARD.md.
    // ════════════════════════════════════════════════════════════════════════════

    public static class LogActions
    {
        // ── Lifecycle / bootstrap ──
        public const string Boot = "BOOT";         // Startup, shutdown, reconnect
        public const string Update = "UPDATE";       // Self-update check / install
        public const string License = "LICENSE";      // License validation

        // ── Data pipeline ──
        public const string Sync = "SYNC";         // SyncManager orchestration
        public const string Fetch = "FETCH";        // Remote data retrieval (HTTP)
        public const string Cache = "CACHE";        // Local cache hit/miss/purge
        public const string Validate = "VALIDATE";     // ValidationOrchestrator
        public const string Ingest = "INGEST";       // DataIngestionService row-level
        public const string Schema = "SCHEMA";       // CREATE/DROP/ALTER TABLE
        public const string Map = "MAP";          // Data-to-schema mapping
        public const string Transform = "TRANSFORM";    // DataSanitizer / SmartConverter

        // ── Database ──
        public const string Db = "DB";           // Generic SQL operation
        public const string Preset = "PRESET";       // PresetResolver

        // ── UI / user actions ──
        public const string Export = "EXPORT";       // ExportService → Excel
        public const string Ui = "UI";           // Panel open/close, ribbon click
        public const string Icon = "ICON";         // IconService sync

        // ── Config / metadata ──
        public const string Config = "CONFIG";       // Settings load/change
        public const string Metadata = "METADATA";     // MetadataOrchestrator load

        // ── Diagnostics ──
        public const string Diag = "DIAG";         // DiagnosticsPanel checks
        public const string Trace = "TRACE";        // Fine-grained dev tracing
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  FORMATTER
    //
    //  Produces strings in this shape:
    //     [ACTION] Subject → Phase | key=value, key=value
    //
    //  Rules:
    //    - [ACTION] is always uppercase in square brackets at the start.
    //    - Subject is a short, searchable identifier (table name, entity key, URL).
    //    - Phase/Result describes what happened (Begin, End, Success, Fail, Skip, ...).
    //    - Metrics, if present, follow " | " and are comma-separated key=value.
    //    - Missing parts are dropped cleanly — no dangling separators.
    // ════════════════════════════════════════════════════════════════════════════

    public static class LogFormatter
    {
        // ── Core API ────────────────────────────────────────────────────────────

        /// <summary>
        /// Generic formatter. Prefer the Begin/End/Skip/Fail shortcuts or the
        /// ILoggerService extension methods for common cases.
        /// </summary>
        public static string Action(string action, string subject = null,
            string result = null, object metrics = null)
        {
            var sb = new StringBuilder(96);

            sb.Append('[').Append(action ?? "?").Append(']');

            if (!string.IsNullOrEmpty(subject))
                sb.Append(' ').Append(subject);

            if (!string.IsNullOrEmpty(result))
                sb.Append(" → ").Append(result);

            string metricStr = FormatMetrics(metrics);
            if (metricStr.Length > 0)
                sb.Append(" | ").Append(metricStr);

            return sb.ToString();
        }

        // ── Common patterns ─────────────────────────────────────────────────────

        /// <summary>
        /// Begin of a multi-step operation. Pair with End() on the same subject.
        /// Output:  [ACTION] Subject → Begin | metrics
        /// </summary>
        public static string Begin(string action, string subject, object metrics = null)
            => Action(action, subject, "Begin", metrics);

        /// <summary>
        /// Successful completion. Output: [ACTION] Subject → Success | metrics
        /// Use Fail() for errors, Skip() for "no-op" outcomes.
        /// </summary>
        public static string End(string action, string subject, string result = "Success",
            object metrics = null)
            => Action(action, subject, result, metrics);

        /// <summary>
        /// Operation was skipped (expected no-op). Output: [ACTION] Subject → Skip (Reason) | metrics
        /// </summary>
        public static string Skip(string action, string subject, string reason,
            object metrics = null)
        {
            string phase = string.IsNullOrEmpty(reason) ? "Skip" : "Skip (" + reason + ")";
            return Action(action, subject, phase, metrics);
        }

        /// <summary>
        /// Operation failed. Output: [ACTION] Subject → Fail (reason) | metrics
        /// The caller still has to invoke _log.LogError/LogWarning — this only builds
        /// the message string. Include the Exception separately in the logger call.
        /// </summary>
        public static string Fail(string action, string subject, string reason,
            object metrics = null)
        {
            string phase = string.IsNullOrEmpty(reason) ? "Fail" : "Fail (" + reason + ")";
            return Action(action, subject, phase, metrics);
        }

        /// <summary>
        /// Progress indicator mid-operation. Output: [ACTION] Subject → Progress | pct=N%, ...
        /// </summary>
        public static string Progress(string action, string subject, object metrics = null)
            => Action(action, subject, "Progress", metrics);

        // ── Metrics helpers ─────────────────────────────────────────────────────

        /// <summary>
        /// Turns an anonymous object (or any object with public readable properties)
        /// into "key=value, key=value". Returns empty string for null or empty input.
        ///
        /// Null values are rendered as "null". Collections/IEnumerables are counted
        /// as "count=N" rather than dumped — otherwise a big list ruins log readability.
        /// </summary>
        public static string FormatMetrics(object metrics)
        {
            if (metrics == null) return string.Empty;

            // If the caller already formatted as a string, pass through unchanged.
            if (metrics is string preformatted) return preformatted;

            var props = metrics.GetType().GetProperties(
                BindingFlags.Public | BindingFlags.Instance);

            if (props.Length == 0) return string.Empty;

            var sb = new StringBuilder(64);
            bool first = true;
            foreach (var p in props)
            {
                object val;
                try { val = p.GetValue(metrics, null); }
                catch { continue; /* [CLEANUP] property getter threw — skip silently. */ }

                if (!first) sb.Append(", ");
                first = false;

                sb.Append(p.Name).Append('=');
                AppendValue(sb, val);
            }
            return sb.ToString();
        }

        private static void AppendValue(StringBuilder sb, object val)
        {
            if (val == null) { sb.Append("null"); return; }

            // IEnumerable → count=N   (but strings are enumerable too, so guard that)
            if (!(val is string) && val is System.Collections.IEnumerable enumerable)
            {
                int count = 0;
                foreach (var _ in enumerable) count++;
                sb.Append('[').Append(count).Append(']');
                return;
            }

            // DateTime → short form
            if (val is DateTime dt)
            {
                sb.Append(dt.ToString("yyyy-MM-dd HH:mm:ss"));
                return;
            }

            // TimeSpan → short form
            if (val is TimeSpan ts)
            {
                sb.Append(ts.TotalMilliseconds < 1000
                    ? ((int)ts.TotalMilliseconds) + "ms"
                    : ts.TotalSeconds.ToString("0.0") + "s");
                return;
            }

            // Bool → lowercase
            if (val is bool b) { sb.Append(b ? "true" : "false"); return; }

            // Default: ToString, but truncate long strings to keep lines scannable
            string s = val.ToString();
            if (s != null && s.Length > 120)
                sb.Append(s.Substring(0, 117)).Append("...");
            else
                sb.Append(s);
        }
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  EXTENSION METHODS  —  the preferred entry point in production code
    //
    //  These wrap the formatter + the underlying ILoggerService calls so callers
    //  write one line instead of two:
    //
    //    _log.Info(LogActions.Sync, "T_DIESEL", "Success", new { rows = 1250 });
    //
    //  All extensions respect the `source` parameter — it's forwarded to the
    //  logger unchanged (useful for filtering in the Log Viewer).
    // ════════════════════════════════════════════════════════════════════════════

    public static class LogFormatterExtensions
    {
        // ── Level × standard shape ──────────────────────────────────────────────

        public static void Info(this ILoggerService log,
            string action, string subject = null, string result = null,
            object metrics = null, string source = null)
        {
            if (log == null) return;
            log.LogInfo(LogFormatter.Action(action, subject, result, metrics), source);
        }

        public static void Warn(this ILoggerService log,
            string action, string subject = null, string result = null,
            object metrics = null, string source = null)
        {
            if (log == null) return;
            log.LogWarning(LogFormatter.Action(action, subject, result, metrics), source);
        }

        public static void Error(this ILoggerService log,
            string action, string subject = null, string result = null,
            object metrics = null, Exception ex = null, string source = null)
        {
            if (log == null) return;
            log.LogError(LogFormatter.Action(action, subject, result, metrics), ex, source);
        }

        public static void Critical(this ILoggerService log,
            string action, string subject = null, string result = null,
            object metrics = null, Exception ex = null, string source = null)
        {
            if (log == null) return;
            log.LogCritical(LogFormatter.Action(action, subject, result, metrics), ex, source);
        }

        public static void Debug(this ILoggerService log,
            string action, string subject = null, string result = null,
            object metrics = null, string source = null)
        {
            if (log == null) return;
            log.LogDebug(LogFormatter.Action(action, subject, result, metrics), source);
        }

        public static void Trace(this ILoggerService log,
            string action, string subject = null, string result = null,
            object metrics = null, string source = null)
        {
            if (log == null) return;
            log.LogTrace(LogFormatter.Action(action, subject, result, metrics), source);
        }

        // ── Shortcut patterns (Info level, most common case) ────────────────────

        /// <summary>
        /// Marks the beginning of a multi-step operation. Emits at Info level.
        /// Pair with End() or Fail() on the same subject.
        /// </summary>
        public static void Begin(this ILoggerService log,
            string action, string subject, object metrics = null, string source = null)
        {
            if (log == null) return;
            log.LogInfo(LogFormatter.Begin(action, subject, metrics), source);
        }

        /// <summary>
        /// Marks successful completion. Emits at Info level.
        /// For non-success outcomes use Skip() or Fail().
        /// </summary>
        public static void End(this ILoggerService log,
            string action, string subject, string result = "Success",
            object metrics = null, string source = null)
        {
            if (log == null) return;
            log.LogInfo(LogFormatter.End(action, subject, result, metrics), source);
        }

        /// <summary>
        /// Records an expected no-op (no changes, already synced, unchanged version).
        /// Emits at Info level — this is a normal outcome, not a warning.
        /// </summary>
        public static void Skip(this ILoggerService log,
            string action, string subject, string reason,
            object metrics = null, string source = null)
        {
            if (log == null) return;
            log.LogInfo(LogFormatter.Skip(action, subject, reason, metrics), source);
        }

        /// <summary>
        /// Records an operation failure. Emits at Warning level by default; pass
        /// level=Error or level=Critical for harder failures. Include ex when known.
        /// </summary>
        public static void Fail(this ILoggerService log,
            string action, string subject, string reason,
            object metrics = null, Exception ex = null, string source = null,
            FailLevel level = FailLevel.Warning)
        {
            if (log == null) return;
            string msg = LogFormatter.Fail(action, subject, reason, metrics);
            switch (level)
            {
                case FailLevel.Error: log.LogError(msg, ex, source); break;
                case FailLevel.Critical: log.LogCritical(msg, ex, source); break;
                default: log.LogWarning(msg, source); break;
            }
        }
    }

    /// <summary>
    /// Severity to use when recording an operation failure via <see cref="LogFormatterExtensions.Fail"/>.
    /// </summary>
    public enum FailLevel
    {
        Warning,
        Error,
        Critical
    }
}