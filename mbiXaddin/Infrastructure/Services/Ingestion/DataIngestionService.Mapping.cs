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
using mbiXaddin.Core.Validation;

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
            RunEntitlement ent)
        {
            var plan = new List<MappingAction>(mappings.Count);

            foreach (var map in mappings)
            {
                // 0. Sanitize key before lookup
                string targetKey = SanitizeKey(
                    map.TARGET_ATTRIBUTE_KEY, "TARGET_ATTRIBUTE_KEY",
                    context.EntityKey, _log);
                map.TARGET_ATTRIBUTE_KEY = targetKey;

                // 1. Must fetch the column first
                var col = context.GetColumn(targetKey);

                // 2. Now we inspect it: if it is null (not present in SchemaRules) we skip it immediately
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

                    _log.LogWarning($"[{context.EntityKey}] Orphan mapping: '{map.TARGET_ATTRIBUTE_KEY}' — not in schema.\n{msg}", SourceName);
                    continue;
                }                // 3. If we reach here, the column exists and we continue safely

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
        /// back (the pass stops early). <paramref name="pkRepeats"/>, when given, sees every mapped row with
        /// its sheet row number (#951). <paramref name="sheetRowOfCurrent"/>, when given, gives the sheet row of
        /// the row just read; without it rows are counted from the header.
        /// </summary>
        private (int totalMapped, int skipped, bool writeFailed) ExecuteMapping(
            IEnumerable<string[]> rows,
            List<MappingAction> plan,
            string entityKey,
            IReadOnlyList<SchemaRuleEntity> schema,
            string sourceKey,
            int skipRows,
            int batchSize,
            Func<List<Dictionary<string, object>>, bool> writeBatch,
            PrimaryKeyRepeatTracker pkRepeats = null,
            Func<int> sheetRowOfCurrent = null)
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

            // Compute the row number of the first data row in the Google sheet:
            // +1 for the header, +1 because the counter starts at 1 not 0
            int currentLine = skipRows + 2;

            // Batches are flushed to the writer as they fill — only one batch of mapped rows is ever in
            // memory (the accumulator reuses its buffer). A failed flush aborts the pass.
            var batcher = new BatchAccumulator<Dictionary<string, object>>(batchSize, writeBatch);

            foreach (var cells in rows)
            {
                // The reader drops blank lines, so counting rows drifts after a blank sheet row; when the
                // reader can say the row's own sheet row, that number is used (#951 gate).
                if (sheetRowOfCurrent != null) currentLine = sheetRowOfCurrent();

                // P1-3 FIX: sample first 3 cells instead of cells.All()
                if (MappingHelpers.IsEmptyRow(cells))
                {
                    skipped++;
                    currentLine++;
                    continue;
                }

                // T3: sampled per-cell raw-row validation — the richest human-data-entry detector.
                // Findings are logged once each, via ValidationLogBridge.
                if (validateSchema != null && validatedRows < MaxValidateSampleRows)
                {
                    ValidateRawSample(cells, plan, validateSchema, entityKey, sourceKey, currentLine);
                    validatedRows++;
                }

                errBuf.Clear();
                var row = MapRow(cells, plan, entityKey, errBuf, ref errCount, currentLine, diag);

                if (row == null)
                {
                    skipped++;
                    currentLine++;
                    continue;
                }

                // #951: note the row's key and sheet row, so a key that repeats is named after the write.
                pkRepeats?.Observe(row, sourceKey, currentLine);

                totalMapped++;
                currentLine++;

                if (!batcher.Add(row)) { writeFailed = true; break; }
            }

            // Flush the final partial batch.
            if (!writeFailed && !batcher.Complete())
                writeFailed = true;

            if (skipped > 0)
            {
                _log.LogWarning(
                    $"[{entityKey}] {skipped} row(s) dropped during mapping; {totalMapped} valid row(s) produced from {totalMapped + skipped} source rows.",
                    SourceName);
            }

            // P5.5 / P5.2 / P5.3: surface column-level data-quality lineage to the developer log,
            // aggregated per column so the volume stays bounded by column count, not row count.
            foreach (var kv in diag.DefaultUsed)
                _log.LogDebug(
                    $"[{entityKey}] Column '{kv.Key}': default '{diag.DefaultValue[kv.Key]}' used for {kv.Value} row(s).", SourceName);

            foreach (var kv in diag.TransformFailed)
                _log.LogWarning(
                    $"[{entityKey}] Column '{kv.Key}': transform '{kv.Value.SampleInfo}' failed for {kv.Value.Count} row(s); " +
                    $"e.g. raw '{kv.Value.SampleRaw}' → {kv.Value.SampleError}.", SourceName);

            // DARK SPOT #1 (silent NULL data loss): a non-empty value that parses to NULL — surfaced here.
            foreach (var kv in diag.ConvertFailed)
                _log.LogWarning(
                    $"[{entityKey}] Column '{kv.Key}': {kv.Value.Count} value(s) could not be parsed as {kv.Value.SampleInfo} " +
                    $"and were stored as NULL (e.g. raw '{kv.Value.SampleRaw}').", SourceName);

            return (totalMapped, skipped, writeFailed);
        }

        /// <summary>
        /// T3 — runs the full per-cell ValidateRawRow on one raw source row (sampled by the caller) and
        /// routes every non-Info finding to the developer log via the shared ValidationLogBridge.
        /// Observability must never break ingestion, so all failures are swallowed.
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

                // The sample decides nothing: MapRow keeps or drops the row by the column's own rules.
                var report = _validator.ValidateRawRow(entityKey, rawRow, schema, lineNum,
                    "This sampled check does not drop the row; mapping applies the column's own null and error rules.");
                foreach (var result in report.Results)
                    ValidationLogBridge.Raise(_log, entityKey, sourceKey, result, SourceName);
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
                                LogError(errBuf, colKey, "NULL_CRITICAL", entityKey, ref errCount, lineNum);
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
                            logWarning: _sanitizerWarn);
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
                                LogError(errBuf, colKey, "TRANSFORM_FAIL", entityKey, ref errCount, lineNum);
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
                        LogError(errBuf, colKey, "FILTERED", entityKey, ref errCount, lineNum);
                        return null;  // ← entire row dropped
                    }
                }


                // ── Critical null check ──
                if (value == null && action.IsCritical)
                {
                    LogError(errBuf, colKey, "NULL_CRITICAL_FINAL", entityKey, ref errCount, lineNum);
                    return null;
                }

                row[colKey] = value;
            }

            if (row.Count > 0) return row;

            // No column produced a value (all masked/empty/filtered away) — record the drop too,
            // routed through the same capped logger so it reaches both the dev log and the trace.
            LogError(errBuf, "(row)", "NO_VALUES_PRODUCED", entityKey, ref errCount, lineNum);
            return null;
        }
    }
}
