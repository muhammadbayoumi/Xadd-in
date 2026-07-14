/* ========================================================================================================
 * FILE: DataIngestionService.Mapping.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * Partial of DataIngestionService (god-class decomposition #10, step 3b): the row-mapping HOT PATH, split
 * out of the main file so the orchestration and the mapping stay separately readable. This is the SAME
 * class — every field (_log/_pipeLog/_validator/_security), const (SourceName/TeaserText/MaxValidateSample-
 * Rows) and sibling method (SanitizeKey/ResolveRawValue/LogError/MapDiagnostics/MappingAction) it uses lives
 * in the main DataIngestionService.cs; a partial split keeps behaviour identical by construction (no dep
 * threading, no call-site changes). The pure, dependency-light helpers were already extracted to
 * MappingHelpers (step 3a); what remains here is the state-coupled mapping.
 *
 *   • BuildExecutionPlan — compiles the per-source column plan (once per source).
 *   • ExecuteMapping     — the streamed map→write pass (bounded batches, defect #13).
 *   • ValidateRawSample  — sampled per-cell raw-row validation → pipeline alerts.
 *   • MapRow             — maps one source row to a DB row (null/transform/cast/filter/critical gates).
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Utils;
using mbiXaddin.Infrastructure.Pipeline;

namespace mbiXaddin.Infrastructure.Services
{
    public partial class DataIngestionService
    {
        // ============================================================
        // EXECUTION PLAN (compiled once per source)
        // ============================================================

        private List<MappingAction> BuildExecutionPlan(
            string[] headers,
            IReadOnlyList<DataMapEntity> mappings,
            TableMetadataContext context,
            RunEntitlement ent,
            PipelineSession session = null)
        {
            var plan = new List<MappingAction>(mappings.Count);

            foreach (var map in mappings)
            {
                // 0. Sanitize key before lookup
                string targetKey = SanitizeKey(
                    map.TARGET_ATTRIBUTE_KEY, "TARGET_ATTRIBUTE_KEY",
                    context.EntityKey, session, _log, _pipeLog);
                map.TARGET_ATTRIBUTE_KEY = targetKey;

                // 1. يجب جلب العمود أولاً
                var col = context.GetColumn(targetKey);

                // 2. الآن نفحصه: إذا كان null (غير موجود في SchemaRules) نتخطاه فوراً
                if (col == null)
                {
                    string msg =
                        $"🟡 Warning: The field '{map.TARGET_ATTRIBUTE_KEY}' exists in SYS_DATA_MAP but is not defined in SYS_SCHEMA_RULES.\n" +
                        $"   It has been automatically ignored to prevent database errors.\n\n" +
                        $"   Possible Causes:\n" +
                        $"   • Typo in TARGET_ATTRIBUTE_KEY (ensure it exactly matches the ATTRIBUTE_KEY in SYS_SCHEMA_RULES).\n" +
                        $"   • The column was removed from SYS_SCHEMA_RULES but not deleted from SYS_DATA_MAP.\n" +
                        $"   • The column belongs to a different table (incorrect ENTITY_KEY).\n\n" +
                        $"   Action Required: Verify the exact field name or delete this mapping row from SYS_DATA_MAP.";

                    _log.LogWarning($"[{context.EntityKey}] Orphan mapping: '{map.TARGET_ATTRIBUTE_KEY}' — not in schema.", SourceName);
                    session?.LogMapFail(map.TARGET_ATTRIBUTE_KEY, map.SOURCE_EXPRESSION ?? "", msg);
                    _pipeLog.LogPersistentAlert(context.EntityKey, null, PipelineSeverity.Warn,
                        PipelineEvent.AlertOrphanMapping, $"Orphan mapping: '{map.TARGET_ATTRIBUTE_KEY}' not in schema.");
                    continue;
                }                // 3. إذا وصلنا هنا، فالعمود موجود ونكمل العمل بأمان

                // Pinned-tier equivalent of _security.IsColumnAllowed — the mask decision must use
                // the SAME entitlement snapshot the sync state will be stamped with (see RunEntitlement).
                bool masked = col != null &&
                              col.LICENSE_TIER != LicenseTier.Free &&
                              !(ent.Allows(col.LICENSE_TIER) && col.IS_VISIBLE);

                var action = new MappingAction
                {
                    Map = map,
                    Column = col,
                    SourceIndex = MappingHelpers.ResolveHeaderIndex(headers, map, _log),
                    IsMasked = masked,
                    IsCritical = col != null && (col.IS_PK || col.IS_MANDATORY),
                    DataTypeName = col?.DATA_TYPE.ToString() ?? string.Empty
                };


                if (action.SourceIndex < 0 && map.SOURCE_TYPE == MapSourceType.Header)
                {
                    string availableHeaders = string.Join(", ", headers.Select(h => $"'{h}'"));
                    _log.LogError(
                        $"[MAPPING ERROR] Table '{context.EntityKey}': Target '{map.TARGET_ATTRIBUTE_KEY}' " +
                        $"expects header '{map.SOURCE_EXPRESSION}' (Mode={map.MATCH_MODE}) but it was NOT FOUND. " +
                        $"Found columns: [{availableHeaders}].",
                        null, SourceName);
                    session?.LogMapFail(map.TARGET_ATTRIBUTE_KEY, map.SOURCE_EXPRESSION,
                        $"Header '{map.SOURCE_EXPRESSION}' not found in source TSV (MatchMode={map.MATCH_MODE}). Column will be NULL.");
                }
                else if (map.SOURCE_TYPE == MapSourceType.Header)
                {
                    session?.LogMapResolve(map.TARGET_ATTRIBUTE_KEY, map.SOURCE_EXPRESSION,
                        map.MATCH_MODE.ToString(), "Header");
                }
                else if (map.SOURCE_TYPE == MapSourceType.Constant)
                {
                    session?.LogMapConstant(map.TARGET_ATTRIBUTE_KEY, map.SOURCE_EXPRESSION);
                }
                else
                {
                    session?.LogMapResolve(map.TARGET_ATTRIBUTE_KEY, map.SOURCE_EXPRESSION ?? "",
                        "N/A", map.SOURCE_TYPE.ToString());
                }

                plan.Add(action);
            }

            return plan;
        }

        // ============================================================
        // EXECUTE MAPPING (performance hot path)
        // ============================================================

        /// <summary>
        /// Maps parsed rows to DB rows and STREAMS them to <paramref name="writeBatch"/> in chunks of
        /// <paramref name="batchSize"/> (defect #13), so the full mapped-row set is never held in memory.
        /// All the per-source state (line numbers, sampled validation, aggregated lineage diagnostics) is
        /// maintained across batches because this remains ONE pass over the rows. Returns the totals plus
        /// a writeFailed flag — true means a batch write failed and the caller must roll the transaction
        /// back (the pass stops early).
        /// </summary>
        private (int totalMapped, int skipped, bool writeFailed) ExecuteMapping(
            IEnumerable<string[]> rows,
            List<MappingAction> plan,
            string entityKey,
            IReadOnlyList<SchemaRuleEntity> schema,
            string sourceKey,
            int skipRows,
            PipelineSession session,
            int batchSize,
            Func<List<Dictionary<string, object>>, bool> writeBatch)
        {
            int skipped = 0;
            int totalMapped = 0;
            int errCount = 0;
            bool writeFailed = false;
            var errBuf = new StringBuilder();
            var diag = new MapDiagnostics();

            // Source-scoped schema for the sampled raw-row validation: only the columns THIS
            // source actually maps, so a column owned by another source is never wrongly flagged
            // as a missing mandatory value.
            List<SchemaRuleEntity> validateSchema = null;
            int validatedRows = 0;
            if (schema != null && schema.Count > 0)
            {
                var mappedKeys = new HashSet<string>(
                    plan.Select(a => a.Map.TARGET_ATTRIBUTE_KEY), StringComparer.OrdinalIgnoreCase);
                var scoped = schema.Where(c => mappedKeys.Contains(c.ATTRIBUTE_KEY)).ToList();
                validateSchema = scoped.Count > 0 ? scoped : null;
            }

            // حساب رقم أول سطر بيانات في شيت جوجل:
            // +1 للهيدر، +1 لأن العداد يبدأ من 1 وليس 0
            int currentLine = skipRows + 2;

            // Batches are flushed to the writer as they fill — only one batch of mapped rows is ever in
            // memory (the accumulator reuses its buffer). A failed flush aborts the pass.
            var batcher = new BatchAccumulator<Dictionary<string, object>>(batchSize, writeBatch);

            foreach (var cells in rows)
            {
                // P1-3 FIX: sample first 3 cells instead of cells.All()
                if (MappingHelpers.IsEmptyRow(cells))
                {
                    skipped++;
                    currentLine++;
                    continue;
                }

                // T3: sampled per-cell raw-row validation — the richest human-data-entry detector.
                // Findings flow to the pipeline trace/alerts via ValidationAlertBridge, not the dev log.
                if (validateSchema != null && validatedRows < MaxValidateSampleRows)
                {
                    ValidateRawSample(cells, plan, validateSchema, entityKey, sourceKey, currentLine);
                    validatedRows++;
                }

                errBuf.Clear();
                var row = MapRow(cells, plan, entityKey, errBuf, ref errCount, currentLine, session, diag);

                if (row == null)
                {
                    skipped++;
                    currentLine++;
                    continue;
                }

                totalMapped++;
                currentLine++;

                if (!batcher.Add(row)) { writeFailed = true; break; }
            }

            // Flush the final partial batch.
            if (!writeFailed && !batcher.Complete())
                writeFailed = true;

            if (skipped > 0)
            {
                _log.LogInfo($"'{entityKey}': {totalMapped} mapped | {skipped} skipped.", SourceName);
                session?.LogWarning(
                    $"{skipped} row(s) dropped during mapping. {totalMapped} valid row(s) produced from {totalMapped + skipped} source rows.");
            }

            // P5.5 / P5.2 / P5.3: surface column-level lineage as events, aggregated per column so the
            // trace volume stays bounded by column count, not row count.
            if (session != null)
            {
                foreach (var kv in diag.DefaultUsed)
                    session.LogDefaultUsed(kv.Key, diag.DefaultValue[kv.Key], kv.Value);

                foreach (var kv in diag.TransformFailed)
                    session.LogTransformFail(kv.Key, kv.Value.SampleInfo, kv.Value.SampleRaw,
                        $"{kv.Value.Count} row(s) failed; e.g. {kv.Value.SampleError}");

                foreach (var kv in diag.ConvertFailed)
                    session.LogTypeConvertFail(kv.Key, kv.Value.SampleRaw, kv.Value.SampleInfo,
                        $"{kv.Value.Count} row(s) could not be parsed; cell(s) stored as NULL");
            }

            return (totalMapped, skipped, writeFailed);
        }

        /// <summary>
        /// T3 — runs the full per-cell ValidateRawRow on one raw source row (sampled by the caller) and
        /// routes every non-Info finding to the pipeline via the shared ValidationAlertBridge, so the
        /// column + code structured identity and dedup are preserved. Observability must never break
        /// ingestion, so all failures are swallowed.
        /// </summary>
        private void ValidateRawSample(
            string[] cells,
            List<MappingAction> plan,
            List<SchemaRuleEntity> schema,
            string entityKey,
            string sourceKey,
            int lineNum)
        {
            try
            {
                var rawRow = new Dictionary<string, string>(plan.Count, StringComparer.OrdinalIgnoreCase);
                foreach (var action in plan)
                    rawRow[action.Map.TARGET_ATTRIBUTE_KEY] = ResolveRawValue(cells, action);

                var report = _validator.ValidateRawRow(entityKey, rawRow, schema, lineNum);
                foreach (var result in report.Results)
                    ValidationAlertBridge.Raise(_pipeLog, entityKey, sourceKey, result);
            }
            catch (Exception ex)
            {
                _log.LogDebug($"ValidateRawSample failed at line {lineNum}: {ex.Message}", SourceName);
            }
        }

        private Dictionary<string, object> MapRow(
            string[] cells,
            List<MappingAction> plan,
            string entityKey,
            StringBuilder errBuf,
            ref int errCount,
            int lineNum,
            PipelineSession session = null,
            MapDiagnostics diag = null)
        {
            var row = new Dictionary<string, object>(plan.Count, StringComparer.OrdinalIgnoreCase);

            foreach (var action in plan)
            {
                string colKey = action.Map.TARGET_ATTRIBUTE_KEY;

                // ── GATE 3: masked column ──
                if (action.IsMasked)
                {
                    row[colKey] = TeaserText;
                    continue;
                }

                // ── Resolve raw value ──
                string raw = ResolveRawValue(cells, action);

                // ── AutoTrim ──
                var cfg = action.Map.PROCESS_CONFIG;
                if (cfg.AutoTrim && raw != null) raw = raw.Trim();

                // ── Null strategy ──
                if (string.IsNullOrEmpty(raw))
                {
                    switch (cfg.NullStrategy)
                    {
                        case "UseDefault":
                            raw = cfg.DefaultValue;
                            if (!string.IsNullOrEmpty(raw)) diag?.RecordDefault(colKey, raw);
                            break;
                        case "Fail":
                            if (action.IsCritical)
                            {
                                LogError(errBuf, colKey, "NULL_CRITICAL", entityKey, ref errCount, lineNum, session);
                                return null;
                            }
                            break;
                    }
                }

                // ── Transform chain ──
                object value = null;
                if (!string.IsNullOrEmpty(raw))
                {
                    try
                    {
                        value = DataSanitizer.ApplyTransformChain(
                            raw,
                            action.Map.TRANSFORM_CHAIN,
                            logWarning: msg => _log.LogWarning(msg, SourceName));
                    }
                    catch (Exception ex)
                    {
                        // P5.3: record the transform failure as lineage (aggregated per column below),
                        // independent of the error strategy applied next.
                        diag?.RecordTransformFail(colKey, action.Map.TRANSFORM_CHAIN, raw, ex.Message);
                        switch (cfg.ErrorStrategy)
                        {
                            case "UseDefault":
                                value = cfg.DefaultValue;
                                if (!string.IsNullOrEmpty(cfg.DefaultValue)) diag?.RecordDefault(colKey, cfg.DefaultValue);
                                break;
                            case "Fail":
                                LogError(errBuf, colKey, "TRANSFORM_FAIL", entityKey, ref errCount, lineNum, session);
                                return null;
                        }
                    }
                }

                // ── Type cast ──
                if (value != null && !string.IsNullOrEmpty(action.DataTypeName))
                {
                    string beforeCast = value.ToString();
                    value = SmartConverter.ParseToDbValue(beforeCast, action.DataTypeName);
                    // P5.2: a non-empty value that parses to null is a type-conversion failure
                    // (the cell is stored as NULL). Aggregated per column below.
                    if (value == null && !string.IsNullOrEmpty(beforeCast))
                        diag?.RecordConvertFail(colKey, beforeCast, action.DataTypeName);
                }

                // ── ROW FILTER (config-driven row exclusion) ──
                if (!string.IsNullOrEmpty(cfg.RowFilter))
                {
                    if (!MappingHelpers.EvaluateRowFilter(value, cfg.RowFilter))
                    {
                        LogError(errBuf, colKey, "FILTERED", entityKey, ref errCount, lineNum, session);
                        return null;  // ← entire row dropped
                    }
                }


                // ── Critical null check ──
                if (value == null && action.IsCritical)
                {
                    LogError(errBuf, colKey, "NULL_CRITICAL_FINAL", entityKey, ref errCount, lineNum, session);
                    return null;
                }

                row[colKey] = value;
            }

            if (row.Count > 0) return row;

            // No column produced a value (all masked/empty/filtered away) — record the drop too,
            // routed through the same capped logger so it reaches both the dev log and the trace.
            LogError(errBuf, "(row)", "NO_VALUES_PRODUCED", entityKey, ref errCount, lineNum, session);
            return null;
        }
    }
}
