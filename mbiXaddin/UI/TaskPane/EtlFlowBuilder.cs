/* ========================================================================================================
 * FILE: EtlFlowBuilder.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views.EtlInspector
 * --------------------------------------------------------------------------------------------------------
 * Builds the Pipeline Flow View HTML — visual representation of the sync pipeline.
 * Shows each stage as a node in a vertical flow with status indicators.
 *
 * STRUCTURE (each node = one method, independently editable):
 *   Build()              — assembles header + stats + all nodes
 *   BuildStats()         — quick stats bar (rows, duration, mapped, failed, dropped)
 *   NodeSources()        — data sources + profile + region
 *   NodeSecurity()       — license + region gates + decision hash
 *   NodeSchema()         — drift detection + column inventory
 *   NodeMapping()        — source → target arrows with status
 *   NodeIntegrity()      — PK + Mandatory + Orphan + Spaces checks
 *   NodeTransforms()     — transform chain visualization
 *   NodeNullHandling()   — defaults + drops
 *   NodeValidation()     — row-level validation results
 *   NodeWrite()          — SQLite ingestion stats
 *   NodeState()          — sync state saved
 *
 * DATA SOURCES:
 *   TableMetadataContext  — definition, columns, sources, maps
 *   LocalDbManager        — sync states
 *   PipelineLogger        — last session events
 *
 * DESIGN RULES:
 *   - No emoji — uses EtlStyles.Dot(), Badge(), EventIcon()
 *   - Each node shows real pipeline events when available
 *   - Falls back to metadata analysis when no events exist
 *   - Nodes with issues get warning/error status dots
 * ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Pipeline;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using mbiXaddin.Core.Security;

namespace mbiXaddin.UI.TaskPane.Views.EtlInspector
{
    public static class EtlFlowBuilder
    {
        // ════════════════════════════════════════════════════════════
        // MAIN ENTRY POINT
        // ════════════════════════════════════════════════════════════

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
                    "Select an entity to view its pipeline flow.");

            var sb = new StringBuilder(4096);

            // Header
            sb.Append($"<h1><span class='accent'>{EtlStyles.Esc(ctx.EntityKey)}</span></h1>");
            sb.Append($"<div class='subtitle'>Pipeline Flow &mdash; {EtlStyles.Esc(ctx.DisplayName ?? ctx.EntityKey)}</div>");

            sb.Append(BuildBody(ctx, db, pipeLog, security));

            return sb.ToString();
        }

        /// <summary>
        /// The Flow content WITHOUT the page header (quick stats + the pipeline-flow nodes). Exposed so
        /// the merged Run view (P8.2) can embed the flow narrative under one shared header.
        /// </summary>
        public static string BuildBody(
            TableMetadataContext ctx,
            LocalDbManager db,
            PipelineLogger pipeLog,
            ISecurityContext security,
            DataTable preloadedEvents = null)
        {
            var evts = LoadEvents(ctx.EntityKey, pipeLog, preloadedEvents);

            var sb = new StringBuilder(4096);

            // Quick stats
            sb.Append(BuildStats(ctx, evts));

            // Flow container
            sb.Append("<div class='flow'>");

            sb.Append(NodeSources(ctx));
            sb.Append(NodeSecurity(ctx, evts, security));
            sb.Append(NodeSchema(ctx, evts));
            sb.Append(NodeMapping(ctx, evts));
            sb.Append(NodeIntegrity(ctx, evts));
            sb.Append(NodeTransforms(ctx, evts));
            sb.Append(NodeNullHandling(evts));
            sb.Append(NodeValidation(evts));
            sb.Append(NodeWrite(ctx, evts));
            sb.Append(NodeState(evts));

            sb.Append("</div>"); // end flow

            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // QUICK STATS BAR
        // ════════════════════════════════════════════════════════════

        private static string BuildStats(TableMetadataContext ctx, List<Evt> evts)
        {
            var end = evts.LastOrDefault(e => e.Type == PipelineEvent.SyncEnd);
            int mapOk = evts.Count(e => e.Type == PipelineEvent.MapResolve);
            int mapFail = evts.Count(e => e.Type == PipelineEvent.MapFail);
            int drops = evts.Count(e => e.Type == PipelineEvent.RowDrop);

            // If no sync happened, show minimal stats
            if (end == null && mapOk == 0)
            {
                return EtlStyles.StatsRow(
                    EtlStyles.Stat((ctx.Sources?.Count ?? 0).ToString(), "Sources", "blue"),
                    EtlStyles.Stat(
                        (ctx.HasColumns ? ctx.Columns.Count : 0).ToString(), "Columns", ""),
                    EtlStyles.Stat("--", "Last Sync", "")
                );
            }

            var stats = new List<string>();
            stats.Add(EtlStyles.Stat(end?.RowCount?.ToString() ?? "0", "Rows",
                (end?.RowCount ?? 0) > 0 ? "green" : ""));
            stats.Add(EtlStyles.Stat(
                end?.DurationMs != null ? $"{end.DurationMs}ms" : "--", "Duration", ""));
            stats.Add(EtlStyles.Stat(mapOk.ToString(), "Mapped", mapOk > 0 ? "green" : ""));

            if (mapFail > 0)
                stats.Add(EtlStyles.Stat(mapFail.ToString(), "Failed", "red"));
            if (drops > 0)
                stats.Add(EtlStyles.Stat(drops.ToString(), "Dropped", "amber"));

            return EtlStyles.StatsRow(stats.ToArray());
        }
        // ════════════════════════════════════════════════════════════
        // NODE 1: SOURCES
        // ════════════════════════════════════════════════════════════

        private static string NodeSources(TableMetadataContext ctx)
        {
            var body = new StringBuilder();

            if (ctx.Sources == null || ctx.Sources.Count == 0)
            {
                body.Append("<div>No sources configured.</div>");
                return EtlStyles.FlowNode("error", "Sources (0)", body.ToString());
            }

            foreach (var s in ctx.Sources)
            {
                string dot = s.IS_ACTIVE ? EtlStyles.Dot("green") : EtlStyles.Dot("gray");
                body.Append($"<div style='margin-bottom:6px'>");
                body.Append($"<strong>{dot} {EtlStyles.Esc(s.DISPLAY_LABEL ?? s.SOURCE_KEY)}</strong>");
                body.Append(EtlStyles.KvBegin());
                body.Append(EtlStyles.Kv("Profile", EtlStyles.Esc(ResolveProfileLabel(s, ctx.EntityKey))));
                body.Append(EtlStyles.Kv("Region",
                    string.IsNullOrEmpty(s.SOURCE_REGION) ? "GLOBAL" : EtlStyles.Esc(s.SOURCE_REGION)));
                if (!string.IsNullOrEmpty(s.VERSION_TAG))
                    body.Append(EtlStyles.Kv("Version", $"v{EtlStyles.Esc(s.VERSION_TAG)}"));
                body.Append(EtlStyles.Kv("License", EtlStyles.Badge("type", s.MIN_LICENSE_REQ.ToString())));
                body.Append(EtlStyles.KvEnd());
                body.Append("</div>");
            }

            int active = ctx.Sources.Count(s => s.IS_ACTIVE);
            string cls = active == ctx.Sources.Count ? "ok" : active > 0 ? "warning" : "error";
            return EtlStyles.FlowNode(cls,
                $"Sources ({active}/{ctx.Sources.Count} active)", body.ToString());
        }
        // ════════════════════════════════════════════════════════════
        // NODE 2: SECURITY + DECISION
        // ════════════════════════════════════════════════════════════

        private static string NodeSecurity(TableMetadataContext ctx, List<Evt> evts, ISecurityContext security)
        {
            var body = new StringBuilder();
            var def = ctx.Definition;

            // License info
            body.Append($"<div>Table License: {EtlStyles.Badge("type", def?.LICENSE_TIER.ToString() ?? "Free")}</div>");

            string userTier = security.GetCurrentTier().ToString();
            body.Append($"<div>User Tier: {EtlStyles.Badge("info", userTier)}</div>");

            // Security events
            var secEvts = evts.Where(e =>
                e.Type == PipelineEvent.AccessBlocked ||
                e.Type == PipelineEvent.RegionBlocked ||
                e.Type == PipelineEvent.SyncSkip).ToList();

            if (secEvts.Count > 0)
            {
                foreach (var e in secEvts)
                {
                    string badge = e.Type.Contains("BLOCK")
                        ? EtlStyles.Badge("warn", e.Type)
                        : EtlStyles.Badge("skip", "SKIP");
                    body.Append($"<div style='margin:3px 0'>{badge}</div>");
                    body.Append($"<div style='font-size:11px;color:#606060;margin-left:4px'>{EtlStyles.Esc(EtlStyles.Tr(e.Message, 120))}</div>");
                }
            }
            else
            {
                body.Append($"<div>{EtlStyles.Dot("green")} All security gates passed. Hash changed &rarr; sync needed.</div>");
            }

            string cls = secEvts.Count > 0 ? "warning" : "ok";
            return EtlStyles.FlowNode(cls, "Security + Decision", body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // NODE 3: SCHEMA
        // ════════════════════════════════════════════════════════════

        private static string NodeSchema(TableMetadataContext ctx, List<Evt> evts)
        {
            var body = new StringBuilder();

            // Drift events
            var driftEvts = evts.Where(e =>
                e.Type == PipelineEvent.SchemaDrift ||
                e.Type == PipelineEvent.SchemaCreate).ToList();

            if (driftEvts.Count > 0)
            {
                foreach (var e in driftEvts)
                {
                    body.Append($"<div>{EtlStyles.Badge("warn", "DRIFT")} {EtlStyles.Esc(EtlStyles.Tr(e.Message, 70))}</div>");
                }
            }

            // Column summary
            if (ctx.HasColumns)
            {
                int total = ctx.Columns.Count;
                int persisted = ctx.PersistedColumns.Count();
                int virtual_ = ctx.Columns.Count(c => c.IS_VIRTUAL);
                int pks = ctx.Columns.Count(c => c.IS_PK);
                int mandatory = ctx.Columns.Count(c => c.IS_MANDATORY);

                body.Append($"<div>{total} columns: {persisted} persisted");
                if (virtual_ > 0) body.Append($", {virtual_} virtual");
                body.Append($"</div>");
                body.Append($"<div>{pks} PK, {mandatory} mandatory</div>");

                // Columns as compact data table
                var colHeaders = new[] { "#", "Column", "Type", "Flags" };
                var colRows = new List<string[]>();
                foreach (var c in ctx.Columns.OrderBy(c => c.ORDINAL_POS))
                {
                    var flags = new StringBuilder();
                    if (c.IS_PK) flags.Append(EtlStyles.Badge("pk", "PK"));
                    if (c.IS_MANDATORY) flags.Append(EtlStyles.Badge("req", "REQ"));
                    if (c.SEMANTIC_ROLE != SemanticRole.NONE)
                        flags.Append(EtlStyles.Badge("engine", c.SEMANTIC_ROLE.ToString()));
                    if (!c.IS_VISIBLE) flags.Append(EtlStyles.Badge("hidden", "HIDE"));

                    colRows.Add(new[]
                    {
                        c.ORDINAL_POS.ToString(),
                        $"<strong>{EtlStyles.Esc(c.ATTRIBUTE_KEY)}</strong>",
                        EtlStyles.Badge("type", c.DATA_TYPE.ToString()),
                        flags.ToString()
                    });
                }
                body.Append(EtlStyles.DataTable(colHeaders, colRows));
            }
            else
            {
                body.Append($"<div>{EtlStyles.Badge("err", "EMPTY")} No columns defined in SYS_SCHEMA_RULES.</div>");
            }

            string cls = driftEvts.Count > 0 ? "warning" : ctx.HasColumns ? "ok" : "error";
            int colCount = ctx.HasColumns ? ctx.Columns.Count : 0;
            return EtlStyles.FlowNode(cls, $"Schema ({colCount} columns)", body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // NODE 4: MAPPING
        // ════════════════════════════════════════════════════════════

        private static string NodeMapping(TableMetadataContext ctx, List<Evt> evts)
        {
            var body = new StringBuilder();

            // Use pipeline events if available
            var mapEvts = evts.Where(e =>
                e.Type == PipelineEvent.MapResolve ||
                e.Type == PipelineEvent.MapFail ||
                e.Type == PipelineEvent.MapConstant).ToList();

            int mapOk = 0, mapFail = 0;

            if (mapEvts.Count > 0)
            {
                foreach (var e in mapEvts)
                {
                    if (e.Type == PipelineEvent.MapResolve)
                    {
                        body.Append(EtlStyles.MapRow(
                            EtlStyles.Esc(e.ResolvedValue ?? e.RawValue ?? "?"),
                            "&#8594;",
                            EtlStyles.Esc(e.ColumnKey ?? "?"), true));
                        mapOk++;
                    }
                    else if (e.Type == PipelineEvent.MapConstant)
                    {
                        body.Append(EtlStyles.MapRow(
                            $"=\"{EtlStyles.Esc(e.ResolvedValue ?? "")}\"",
                            "&#9552;&#8594;",
                            EtlStyles.Esc(e.ColumnKey ?? "?"), true));
                        mapOk++;
                    }
                    else
                    {
                        body.Append(EtlStyles.MapRow(
                            EtlStyles.Esc(e.RawValue ?? "?"),
                            "&#10007;",
                            EtlStyles.Esc(e.ColumnKey ?? "?"), false));
                        mapFail++;
                    }
                }
            }
            else
            {
                // Fallback: show mappings from metadata
                if (ctx.Maps != null)
                {
                    foreach (var kv in ctx.Maps)
                    {
                        if (kv.Value == null) continue;
                        foreach (var map in kv.Value)
                        {
                            var col = ctx.GetColumn(map.TARGET_ATTRIBUTE_KEY);
                            bool isConst = map.SOURCE_TYPE == MapSourceType.Constant;
                            string src = isConst
                                ? $"=\"{EtlStyles.Esc(map.SOURCE_EXPRESSION ?? "")}\""
                                : $"\"{EtlStyles.Esc(map.SOURCE_EXPRESSION ?? "")}\"";
                            string arrow = isConst ? "&#9552;&#8594;" : "&#8594;";
                            string tgt = $"{EtlStyles.Esc(map.TARGET_ATTRIBUTE_KEY)} ({col?.DATA_TYPE.ToString() ?? "?"})";

                            body.Append(EtlStyles.MapRow(src, arrow, tgt, true));

                            if (map.HasTransform)
                                body.Append(EtlStyles.MapDetail(map.TRANSFORM_CHAIN));

                            mapOk++;
                        }
                    }
                }
            }

            string cls = mapFail > 0 ? "warning" : mapOk > 0 ? "ok" : "skip";
            return EtlStyles.FlowNode(cls,
                $"Mapping ({mapOk} ok, {mapFail} fail)", body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // NODE 5: INTEGRITY CHECKS (new)
        // ════════════════════════════════════════════════════════════

        private static string NodeIntegrity(TableMetadataContext ctx, List<Evt> evts)
        {
            var body = new StringBuilder();
            int issues = 0;
            bool hasFatal = false;

            // PK check
            var pk = ctx.PrimaryKeyColumn;
            if (pk == null)
            {
                string strategy = ctx.Definition?.STORAGE_STRATEGY.ToString() ?? "MergeUpsert";
                if (strategy == "MergeUpsert")
                {
                    body.Append($"<div>{EtlStyles.Badge("err", "FATAL")} No Primary Key defined. MergeUpsert will create duplicates.</div>");
                    hasFatal = true;
                }
                else
                {
                    body.Append($"<div>{EtlStyles.Badge("warn", "WARN")} No Primary Key defined. ReplaceAll works but no row-level updates.</div>");
                }
                issues++;
            }
            else
            {
                body.Append($"<div>{EtlStyles.Dot("green")} PK: {EtlStyles.Badge("pk", "PK")} {EtlStyles.Esc(pk.ATTRIBUTE_KEY)} ({pk.DATA_TYPE})</div>");
            }

            // Check for mapped PK (from events or metadata)
            if (pk != null && ctx.Maps != null)
            {
                bool pkMapped = false;
                foreach (var kv in ctx.Maps)
                    if (kv.Value != null)
                        foreach (var map in kv.Value)
                            if (string.Equals(map.TARGET_ATTRIBUTE_KEY, pk.ATTRIBUTE_KEY, StringComparison.OrdinalIgnoreCase))
                                pkMapped = true;

                if (!pkMapped)
                {
                    body.Append($"<div>{EtlStyles.Badge("err", "FATAL")} PK '{EtlStyles.Esc(pk.ATTRIBUTE_KEY)}' exists in schema but has no mapping in DataMap.</div>");
                    hasFatal = true;
                    issues++;
                }
            }

            // Mandatory unmapped check
            if (ctx.HasColumns && ctx.Maps != null)
            {
                var mappedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var kv in ctx.Maps)
                    if (kv.Value != null)
                        foreach (var map in kv.Value)
                            mappedKeys.Add(map.TARGET_ATTRIBUTE_KEY);

                foreach (var col in ctx.PersistedColumns)
                {
                    if (col.IS_MANDATORY && !mappedKeys.Contains(col.ATTRIBUTE_KEY))
                    {
                        body.Append($"<div>{EtlStyles.Badge("err", "REQ")} Mandatory column '{EtlStyles.Esc(col.ATTRIBUTE_KEY)}' has no mapping. All rows will be rejected.</div>");
                        hasFatal = true;
                        issues++;
                    }
                }

                // Orphan mappings
                var schemaKeys = new HashSet<string>(
                    ctx.Columns.Select(c => c.ATTRIBUTE_KEY), StringComparer.OrdinalIgnoreCase);

                foreach (var key in mappedKeys)
                {
                    if (!schemaKeys.Contains(key))
                    {
                        body.Append($"<div>{EtlStyles.Badge("warn", "ORPHAN")} Mapping '{EtlStyles.Esc(key)}' not found in schema. Will be ignored.</div>");
                        issues++;
                    }
                }
            }

            // Key spaces (from events)
            var spaceEvts = evts.Where(e =>
                e.Type == PipelineEvent.Warning &&
                e.Message != null && e.Message.Contains("internal spaces")).ToList();

            foreach (var e in spaceEvts)
            {
                body.Append($"<div>{EtlStyles.Badge("warn", "SPACES")} {EtlStyles.Esc(EtlStyles.Tr(e.Message, 80))}</div>");
                issues++;
            }

            // Summary if no issues
            if (issues == 0)
                body.Append($"<div>{EtlStyles.Dot("green")} All integrity checks passed.</div>");

            string cls = hasFatal ? "error" : issues > 0 ? "warning" : "ok";
            string title = issues > 0 ? $"Integrity Checks ({issues} issue{(issues > 1 ? "s" : "")})" : "Integrity Checks";
            return EtlStyles.FlowNode(cls, title, body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // NODE 6: TRANSFORMS
        // ════════════════════════════════════════════════════════════

        private static string NodeTransforms(TableMetadataContext ctx, List<Evt> evts)
        {
            // Count chains from metadata
            int chainCount = 0;
            if (ctx.Maps != null)
                foreach (var kv in ctx.Maps)
                    if (kv.Value != null)
                        chainCount += kv.Value.Count(m => m.HasTransform);

            var txFails = evts.Where(e => e.Type == PipelineEvent.TransformFail).ToList();

            if (chainCount == 0 && txFails.Count == 0)
                return ""; // Skip node entirely if no transforms

            var body = new StringBuilder();

            // Show chains from metadata
            if (ctx.Maps != null)
                foreach (var kv in ctx.Maps)
                    if (kv.Value != null)
                        foreach (var m in kv.Value.Where(m => m.HasTransform))
                            body.Append($"<div><strong>{EtlStyles.Esc(m.TARGET_ATTRIBUTE_KEY)}</strong>: " +
                                $"<span style='font-family:Consolas;font-size:10px;color:#0078D4'>{EtlStyles.Esc(m.TRANSFORM_CHAIN)}</span></div>");

            // Show failures from events
            foreach (var e in txFails)
                body.Append($"<div>{EtlStyles.Badge("err", "FAIL")} {EtlStyles.Esc(e.ColumnKey ?? "")}: {EtlStyles.Esc(EtlStyles.Tr(e.Message, 60))}</div>");

            string cls = txFails.Count > 0 ? "warning" : "ok";
            return EtlStyles.FlowNode(cls, $"Transforms ({chainCount} chain{(chainCount != 1 ? "s" : "")})", body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // NODE 7: NULL HANDLING
        // ════════════════════════════════════════════════════════════

        private static string NodeNullHandling(List<Evt> evts)
        {
            var defEvts = evts.Where(e =>
                e.Type == PipelineEvent.DefaultUsed ||
                e.Type == PipelineEvent.NullStored).ToList();

            var dropEvts = evts.Where(e => e.Type == PipelineEvent.RowDrop).ToList();

            if (defEvts.Count == 0 && dropEvts.Count == 0)
                return ""; // Skip if nothing to show

            var body = new StringBuilder();

            foreach (var e in defEvts)
            {
                string icon = e.Type == PipelineEvent.DefaultUsed ? "&#8592;" : "&#8709;";
                body.Append($"<div>{icon} <strong>{EtlStyles.Esc(e.ColumnKey ?? "")}</strong>: ");
                if (e.Type == PipelineEvent.DefaultUsed)
                    body.Append($"default \"{EtlStyles.Esc(e.ResolvedValue ?? "")}\" &#8594; {e.RowCount ?? 0} row(s)");
                else
                    body.Append($"NULL stored for {e.RowCount ?? 0} row(s)");
                body.Append("</div>");
            }

            foreach (var e in dropEvts)
                body.Append($"<div>{EtlStyles.Badge("warn", "DROP")} {EtlStyles.Esc(EtlStyles.Tr(e.Message, 60))}</div>");

            string cls = dropEvts.Count > 0 ? "warning" : "ok";
            return EtlStyles.FlowNode(cls,
                $"Null Handling ({defEvts.Count} defaults, {dropEvts.Count} drops)",
                body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // NODE 8: VALIDATION
        // ════════════════════════════════════════════════════════════

        private static string NodeValidation(List<Evt> evts)
        {
            var valEvts = evts.Where(e =>
                e.Type == PipelineEvent.Validate ||
                e.Type == PipelineEvent.ValidateWarn ||
                e.Type == PipelineEvent.ValidateFail).ToList();

            if (valEvts.Count == 0)
                return ""; // Skip if no validation events

            var body = new StringBuilder();

            foreach (var e in valEvts)
            {
                string badge;
                if (e.Type == PipelineEvent.ValidateFail)
                    badge = EtlStyles.Badge("err", "FAIL");
                else if (e.Severity == PipelineSeverity.Warn)
                    badge = EtlStyles.Badge("warn", "WARN");
                else
                    badge = EtlStyles.Badge("ok", "PASS");

                body.Append($"<div>{badge} {EtlStyles.Esc(EtlStyles.Tr(e.Message, 80))}</div>");
            }

            bool hasFail = valEvts.Any(e => e.Type == PipelineEvent.ValidateFail);
            bool hasWarn = valEvts.Any(e => e.Severity == PipelineSeverity.Warn);
            string cls = hasFail ? "error" : hasWarn ? "warning" : "ok";

            return EtlStyles.FlowNode(cls, "Validation", body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // NODE 9: WRITE TO SQLITE
        // ════════════════════════════════════════════════════════════

        private static string NodeWrite(TableMetadataContext ctx, List<Evt> evts)
        {
            var ingEvt = evts.LastOrDefault(e => e.Type == PipelineEvent.Ingest);

            if (ingEvt == null)
            {
                // No ingest event — check if sync was skipped
                var skipEvt = evts.LastOrDefault(e => e.Type == PipelineEvent.SyncSkip);
                if (skipEvt != null)
                    return EtlStyles.FlowNode("skip", "Write to SQLite",
                        $"<div>Skipped: {EtlStyles.Esc(EtlStyles.Tr(skipEvt.Message, 80))}</div>");

                return EtlStyles.FlowNode("skip", "Write to SQLite",
                    "<div>No ingestion data available. Run a sync to see results.</div>");
            }

            string strategy = ctx.Definition?.STORAGE_STRATEGY.ToString() ?? "?";
            var body = new StringBuilder();
            body.Append($"<div><strong>{EtlStyles.FormatNum(ingEvt.RowCount)} rows</strong>");
            body.Append($" via <strong>{EtlStyles.Esc(strategy)}</strong>");
            if (ingEvt.DurationMs.HasValue)
                body.Append($" in <strong>{ingEvt.DurationMs}ms</strong>");
            body.Append("</div>");

            return EtlStyles.FlowNode("ok", "Write to SQLite", body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // NODE 10: SAVE STATE
        // ════════════════════════════════════════════════════════════

        private static string NodeState(List<Evt> evts)
        {
            var endEvt = evts.LastOrDefault(e => e.Type == PipelineEvent.SyncEnd);

            var body = new StringBuilder();

            if (endEvt != null)
            {
                bool success = endEvt.Severity != PipelineSeverity.Error &&
                               endEvt.Severity != PipelineSeverity.Critical;

                body.Append($"<div>_SYS_SYNC_STATE + _SYS_PIPELINE_LOG ({evts.Count} events)</div>");

                if (endEvt.DurationMs.HasValue)
                    body.Append($"<div>Total duration: {endEvt.DurationMs}ms</div>");

                if (!string.IsNullOrEmpty(endEvt.Message))
                    body.Append($"<div style='font-size:11px;color:#707070'>{EtlStyles.Esc(EtlStyles.Tr(endEvt.Message, 80))}</div>");

                string cls = success ? "ok" : "error";
                string title = success ? "State Saved" : "State Saved (with errors)";
                return EtlStyles.FlowNode(cls, title, body.ToString());
            }

            body.Append("<div>No sync session data available.</div>");
            return EtlStyles.FlowNode("skip", "State", body.ToString());
        }

        // ════════════════════════════════════════════════════════════
        // DATA LOADING
        // ════════════════════════════════════════════════════════════

        private static List<Evt> LoadEvents(string entityKey, PipelineLogger pipeLog, DataTable preloaded = null)
        {
            var result = new List<Evt>();

            try
            {
                var dt = preloaded ?? pipeLog?.GetLastSessionEvents(entityKey);
                if (dt == null) return result;

                foreach (DataRow row in dt.Rows)
                {
                    result.Add(new Evt
                    {
                        Type = row["EVENT_TYPE"]?.ToString() ?? "",
                        Severity = row["SEVERITY"]?.ToString() ?? PipelineSeverity.Info,
                        Message = row["MESSAGE"]?.ToString() ?? "",
                        ColumnKey = row["COLUMN_KEY"] != DBNull.Value ? row["COLUMN_KEY"]?.ToString() : null,
                        RawValue = row["RAW_VALUE"] != DBNull.Value ? row["RAW_VALUE"]?.ToString() : null,
                        ResolvedValue = row["RESOLVED_VALUE"] != DBNull.Value ? row["RESOLVED_VALUE"]?.ToString() : null,
                        RowCount = row["ROW_COUNT"] != DBNull.Value ? Convert.ToInt32(row["ROW_COUNT"]) : (int?)null,
                        DurationMs = row["DURATION_MS"] != DBNull.Value ? Convert.ToInt32(row["DURATION_MS"]) : (int?)null,
                        Time = row["CREATED_AT"]?.ToString() ?? ""
                    });
                }
            }
            catch { /* intentional: a malformed pipeline-log row is skipped; return what parsed */ }

            return result;
        }

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        private static string ResolveProfileLabel(DataSourceEntity src, string entityKey)
        {
            if (string.IsNullOrWhiteSpace(src.PROFILE_KEY))
                return $"{entityKey} (auto)";
            if (string.Equals(src.PROFILE_KEY, "DEFAULT", StringComparison.OrdinalIgnoreCase))
                return $"{entityKey} (default)";
            return src.PROFILE_KEY;
        }

        // ════════════════════════════════════════════════════════════
        // DATA MODEL
        // ════════════════════════════════════════════════════════════

        private sealed class Evt
        {
            public string Type;
            public string Severity;
            public string Message;
            public string ColumnKey;
            public string RawValue;
            public string ResolvedValue;
            public int? RowCount;
            public int? DurationMs;
            public string Time;
        }
    }
}