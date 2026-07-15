/* ========================================================================================================
 * FILE: EtlConsoleBuilder.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views.EtlInspector
 * --------------------------------------------------------------------------------------------------------
 * ETL Console — a DEVELOPER-only fleet overview computed LIVE from the metadata registry.
 *
 * For every entity it runs TableMetadataContext.ValidateCompleteness() and surfaces anything the system
 * finds INVALID or cannot interpret (missing FK targets, incomplete mappings, unrecognized config, …).
 * There is NO event/log DB behind this — the findings are re-computed from the real registry/config every
 * time the pane is opened. Nothing is read from a log file.
 *
 * VIEWS:
 *   selectedEntityKey == null → fleet overview (health band + "Needs Attention" + all-entities grid)
 *   selectedEntityKey != null → that entity's live findings (drill-in from the grid)
 *
 * RenderFindings/RenderFindingsInline are shared with EtlInfoBuilder's "Review Alerts" section.
 * ======================================================================================================== */

using System.Collections.Generic;
using System.Linq;
using System.Text;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Security;
using mbiXaddin.Core.Validation;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Services;

namespace mbiXaddin.UI.TaskPane.Views.EtlInspector
{
    public static class EtlConsoleBuilder
    {
        // ════════════════════════════════════════════════════════════
        // ENTRY POINT
        // ════════════════════════════════════════════════════════════

        public static string Build(
            IMetadataRegistry registry,
            LocalDbManager db,
            ISecurityContext security,
            string selectedEntityKey)
        {
            if (registry == null || registry.Count == 0)
                return EtlStyles.Alert("info", "No Metadata",
                    "The registry is empty — run a sync first, then reopen the ETL Console.");

            return string.IsNullOrEmpty(selectedEntityKey)
                ? BuildFleet(registry)
                : BuildEntity(registry, selectedEntityKey);
        }

        // ════════════════════════════════════════════════════════════
        // FLEET OVERVIEW (All entities)
        // ════════════════════════════════════════════════════════════

        private static string BuildFleet(IMetadataRegistry registry)
        {
            var rows = new List<Row>();
            foreach (var ctx in registry.GetAll().OrderBy(c => c.DisplayName ?? c.EntityKey))
            {
                var report = SafeValidate(ctx);
                rows.Add(new Row
                {
                    Key = ctx.EntityKey,
                    Name = ctx.DisplayName ?? ctx.EntityKey,
                    Columns = ctx.HasColumns ? ctx.Columns.Count : 0,
                    Sources = ctx.Sources?.Count ?? 0,
                    Errors = report?.ErrorCount ?? 0,
                    Warnings = report?.WarningCount ?? 0
                });
            }

            int totalErr = rows.Sum(r => r.Errors);
            int totalWarn = rows.Sum(r => r.Warnings);
            var problem = rows.Where(r => r.Errors > 0 || r.Warnings > 0)
                              .OrderByDescending(r => r.Errors).ThenByDescending(r => r.Warnings)
                              .ToList();

            var sb = new StringBuilder(4096);
            sb.Append("<h1>ETL Console <span class='accent'>· fleet</span></h1>");
            sb.Append(EtlStyles.InfoHint(
                "Config validation is recomputed live from the registry each time you open this — nothing is read from a log."));

            // ── Health band ──
            var band = new StringBuilder();
            band.Append(EtlStyles.Badge("info", $"{rows.Count} entities"));
            band.Append(" ");
            band.Append(EtlStyles.Badge(totalErr > 0 ? "err" : "ok", $"{totalErr} error(s)"));
            band.Append(" ");
            band.Append(EtlStyles.Badge(totalWarn > 0 ? "warn" : "ok", $"{totalWarn} warning(s)"));
            sb.Append(EtlStyles.Card("band", band.ToString()));

            // ── Needs Attention ──
            if (problem.Count == 0)
            {
                sb.Append(EtlStyles.Alert("success", "All clear",
                    "No entity has any invalid or unrecognized configuration."));
            }
            else
            {
                var body = new StringBuilder();
                foreach (var r in problem)
                {
                    string badges = "";
                    if (r.Errors > 0) badges += EtlStyles.Badge("err", $"{r.Errors} error(s)");
                    if (r.Warnings > 0) badges += " " + EtlStyles.Badge("warn", $"{r.Warnings} warning(s)");
                    body.Append(
                        $"<div class='persistent-alert'><span class='pa-dot'></span> " +
                        $"<a href='entity:{EtlStyles.Esc(r.Key)}' " +
                        $"style='color:inherit;text-decoration:none;font-weight:700'>{EtlStyles.Esc(r.Name)}</a> {badges}</div>");
                }
                sb.Append(EtlStyles.Section("attention", "Needs Attention", body.ToString(),
                    count: problem.Count, collapsed: false));
            }

            // ── All entities grid ──
            var headers = new[] { "Entity", "Columns", "Sources", "Errors", "Warnings" };
            var data = new List<string[]>();
            foreach (var r in rows)
                data.Add(new[]
                {
                    $"<a href='entity:{EtlStyles.Esc(r.Key)}'>{EtlStyles.Esc(r.Name)}</a>",
                    r.Columns.ToString(),
                    r.Sources.ToString(),
                    r.Errors > 0 ? EtlStyles.Badge("err", r.Errors.ToString()) : "0",
                    r.Warnings > 0 ? EtlStyles.Badge("warn", r.Warnings.ToString()) : "0"
                });
            sb.Append(EtlStyles.Section("grid", "All Entities",
                EtlStyles.DataTable(headers, data, clickable: true), count: rows.Count));

            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // PER-ENTITY CONSOLE (drill-in)
        // ════════════════════════════════════════════════════════════

        private static string BuildEntity(IMetadataRegistry registry, string entityKey)
        {
            var ctx = registry.Get(entityKey);
            if (ctx == null)
                return EtlStyles.Alert("warning", "Not Found",
                    $"Entity '{entityKey}' is not in the registry.");

            var sb = new StringBuilder(2048);
            sb.Append($"<h1><span class='accent'>{EtlStyles.Esc(ctx.EntityKey)}</span> · console</h1>");
            sb.Append("<p style='margin:0 0 12px'>" +
                      "<a href='view:console'>← back to fleet</a>&nbsp;&nbsp;·&nbsp;&nbsp;" +
                      "<a href='view:info'>full configuration in Info →</a></p>");
            sb.Append(RenderFindings(ctx, includeEntity: false));
            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // SHARED — live validation findings (also used by EtlInfoBuilder)
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Runs the live config validation for <paramref name="ctx"/> and renders every non-Info finding as
        /// a "Review Alerts" section. Renders a success banner when the system understands the config fully.
        /// Shared with EtlInfoBuilder so both surfaces use identical markup and the same live source.
        /// </summary>
        internal static string RenderFindings(TableMetadataContext ctx, bool includeEntity)
        {
            var report = SafeValidate(ctx);
            var findings = report?.Results?
                .Where(r => r.Severity != ValidationSeverity.Info)
                .OrderByDescending(r => r.Severity)
                .ToList() ?? new List<ValidationResult>();

            if (findings.Count == 0)
                return EtlStyles.Alert("success", "No issues",
                    "The system understands this entity's configuration — nothing invalid or unrecognized.");

            var headers = new[] { "Severity", "Field", "Message", "Code" };
            var data = new List<string[]>(findings.Count);
            foreach (var f in findings)
            {
                string sevCls = f.Severity == ValidationSeverity.Warning ? "warn" : "err";
                data.Add(new[]
                {
                    EtlStyles.Badge(sevCls, f.Severity.ToString().ToUpperInvariant()),
                    EtlStyles.Esc(string.IsNullOrWhiteSpace(f.FieldName) ? "—" : f.FieldName),
                    EtlStyles.Esc(f.Message),
                    EtlStyles.Esc(f.ErrorCode ?? "")
                });
            }

            string body =
                EtlStyles.InfoHint("Recomputed live from the current registry/config — fix the sheet value and re-sync to clear.") +
                EtlStyles.DataTable(headers, data);

            return EtlStyles.Section("review", "Review Alerts", body, count: findings.Count, collapsed: false);
        }

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        /// <summary>Validation must never break the pane — swallow and return null on any error.</summary>
        private static ValidationReport SafeValidate(TableMetadataContext ctx)
        {
            try { return ctx?.ValidateCompleteness(); }
            catch { return null; }
        }

        private sealed class Row
        {
            public string Key;
            public string Name;
            public int Columns;
            public int Sources;
            public int Errors;
            public int Warnings;
        }
    }
}
