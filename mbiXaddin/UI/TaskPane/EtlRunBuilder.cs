/* ========================================================================================================
 * FILE: EtlRunBuilder.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views.EtlInspector
 * --------------------------------------------------------------------------------------------------------
 * The merged "Run" view (pipeline-observability roadmap P8.2) — the per-entity last-sync narrative.
 * Replaces the two separate Flow and Log tabs with ONE tab: the pipeline FLOW (which leads with the
 * quick stats) followed by the detailed report sections (alerts, issues, coverage, timeline, DB
 * health, diagnostics).
 *
 * First cut (strangler): composes the existing EtlFlowBuilder + EtlLogBuilder bodies under one shared
 * entity header and one stats row (EtlLogBuilder.BuildBody is called with includeStats:false to avoid
 * a duplicate). Later P8 pieces curate further (interleave node detail, drop display-time re-detection)
 * and then retire the standalone Flow/Log builders.
 * ======================================================================================================== */

using mbiXaddin.Core.Models;
using mbiXaddin.Core.Security;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Pipeline;
using System.Data;
using System.Text;

namespace mbiXaddin.UI.TaskPane.Views.EtlInspector
{
    public static class EtlRunBuilder
    {
        public static string Build(
            TableMetadataContext ctx,
            LocalDbManager db,
            PipelineLogger pipeLog,
            ISecurityContext security,
            string error = null)
        {
            if (!string.IsNullOrEmpty(error))
                return EtlStyles.Alert("error", "Error", error);

            if (ctx == null)
                return EtlStyles.Alert("warning", "No Entity",
                    "Select an entity to view its sync run.");

            var sb = new StringBuilder(8192);

            sb.Append($"<h1><span class='accent'>{EtlStyles.Esc(ctx.EntityKey)}</span></h1>");
            sb.Append($"<div class='subtitle'>Sync Run &mdash; {EtlStyles.Esc(ctx.DisplayName ?? ctx.EntityKey)}</div>");

            // Perf: load this entity's last-session events ONCE and share them with both bodies
            // (each builder used to query GetLastSessionEvents independently — a double DB round-trip
            // per Run render).
            DataTable sessionEvents = pipeLog?.GetLastSessionEvents(ctx.EntityKey);

            // Flow narrative (leads with the quick stats), then the detailed report with its stats row
            // suppressed so the page shows a single stats row.
            sb.Append(EtlFlowBuilder.BuildBody(ctx, db, pipeLog, security, sessionEvents));
            sb.Append(EtlStyles.Divider());
            sb.Append(EtlLogBuilder.BuildBody(ctx, db, pipeLog, includeStats: false, preloadedEvents: sessionEvents));

            return sb.ToString();
        }
    }
}
