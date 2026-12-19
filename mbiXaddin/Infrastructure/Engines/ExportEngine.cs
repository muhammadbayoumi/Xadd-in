/* ========================================================================================================
 * FILE: ExportEngine.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * Renders entity data to Excel with full metadata-driven formatting.
 *
 * READS FROM:
 *   MetadataRegistry  → TableMetadataContext (Definition, Columns, UX_CONFIG, SYS_CONFIG)
 *   LocalDbManager    → SQLite data rows
 *   OR external       → DataTable / List<Dictionary<string,object>>
 *
 * WRITES TO:
 *   Excel Worksheet   → ListObject (Table), Headers, Data, Formatting, Validation, etc.
 *
 * RENDER PIPELINE (ordered — each step depends on prior steps):
 *   1. ClearSheet          — Remove old tables, filters, protection, content
 *   2. ApplyTableUxConfig  — TabColor, Direction, ZoomLevel, ShowGridlines
 *   3. WriteHeaders        — DISPLAY_HEADER text + alignment (no colors — Table handles it)
 *   4. WriteDataRows       — Bulk write via 2D array (single interop call)
 *   5. ApplyListObject     — Create Excel Table (ListObject) with TableStyle
 *   6. ApplyColumnFormats  — Width, Format, Align, WrapText (AFTER table to avoid override)
 *   7. ApplyValidation     — Min/Max constraints + List dropdowns (Static/Distinct)
 *   8. ApplyFooter         — Footer text below the table (written before protection)
 *   9. ApplyHeader         — Optional banner ABOVE the table (inserts rows → shifts table & footer down)
 *  10. ApplyTableSysConfig — Sheet protection (AllowEdit; runs after the header insert, which a lock blocks)
 *  11. ApplyFreezePanes    — Freeze (LAST — Zoom changes reset it; offset by the inserted header rows)
 *  12. SelectFirstCell     — Cursor to A1
 *
 * VISIBILITY RULE:
 *   Columns with IS_VISIBLE=false are shown ONLY if user has Admin tier.
 *
 * SECURITY:
 *   SOURCE_URI is never exposed. SYS_CONFIG.AllowEdit controls sheet protection.
 * ======================================================================================================== */

using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Utils;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.Core.Logging;
using Microsoft.Office.Interop.Excel;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using mbiXaddin.Core.UI;            // ExportFilterQuery (generated, parameterized filter)
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using mbiXaddin.Core.Security;
using XlAlign = Microsoft.Office.Interop.Excel.XlHAlign;

namespace mbiXaddin.Infrastructure.Engines
{
    public class ExportEngine
    {
        private const string SourceName = "ExportEngine";
        private const string NoDataYetText = "\u26A0 No data yet. Sync the data from the ribbon, then open this table again.";

        // Enabling Range.WrapText auto-fits the height of EVERY row — an O(rows) pass with no property-set
        // workaround (an explicit pre-set row height does NOT prevent it; measured). It is honored for
        // normal-size tables (where wrapping is readable) but SKIPPED above this row limit, with a warning,
        // because the per-row auto-fit makes large exports unacceptably slow (~24s for 8728 rows). This is
        // the ExportEngine (metadata-driven) path; DataExplorer never wraps — it optimizes purely for speed.
        private const int WrapTextRowLimit = 1000;

        // Hard cap on rows materialized into Excel (A2). The export path holds the data ~3x at peak — the
        // SQLite DataTable, the interop object[,] block, and Excel's own copy — so an unbounded SELECT * is
        // an OOM single-point-of-failure on 32-bit Office (~1.2 GB usable). The query is capped here
        // (bounding the DataTable) and the write streams in blocks (bounding the object[,]); a table with
        // more rows is truncated with a visible notice. Generous by design — it protects against pathological
        // sizes without truncating any realistic reference/cost table; beyond it, refine the view WHERE_FILTER.
        private const int MaxExportRows = 100_000;

        // Rows per interop write block. Keeps the object[,] buffer small (WriteBlockRows × cols) regardless
        // of the total, so a large export never allocates one giant 2D array on the UI thread.
        private const int WriteBlockRows = 5_000;

        private readonly ILoggerService _log;
        private readonly IMetadataRegistry _registry;
        private readonly LocalDbManager _db;
        private readonly ISecurityContext _security;
        private readonly MetadataOrchestrator _metaOrchestrator;
        private readonly ExportRegion _region;

        public ExportEngine(
            ILoggerService log,
            IMetadataRegistry registry,
            LocalDbManager db,
            ISecurityContext security,
            MetadataOrchestrator metaOrchestrator,
            ExportRegion region)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _security = security ?? throw new ArgumentNullException(nameof(security));
            _metaOrchestrator = metaOrchestrator ?? throw new ArgumentNullException(nameof(metaOrchestrator));
            _region = region;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 1: PUBLIC API
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Primary entry point — renders entity data with optional ExportView.
        /// </summary>
        public Worksheet RenderToSheet(string entityKey, string viewKey = null, bool includeLinked = false)
        {
            var ctx = ResolveContext(entityKey);
            var view = !string.IsNullOrEmpty(viewKey) ? ctx.GetExportView(viewKey) : null;
            var data = LoadFromSqlite(ctx, view);
            var sheet = CreateSheet(ctx, view);
            RenderInternal(sheet, ctx, data, view, fromStore: true);

            if (includeLinked)
                RenderLinkedEntities(ctx, view);

            return sheet;
        }

        /// <summary>
        /// Renders an entity filtered by a GENERATED, parameterized predicate — the export-tree path.
        /// <para>
        /// Deliberately separate from the viewKey overload. That one applies SYS_EXPORT_VIEWS.WHERE_FILTER,
        /// which is text a human authored and the engine may interpolate. This one carries values that
        /// came out of the data itself (scraped category names, one of which is already
        /// "Epoxy &amp; Cement Flooring"), so they are BOUND and never concatenated. Two trust levels,
        /// two code paths, no chance of one being mistaken for the other.
        /// </para>
        /// </summary>
        public Worksheet RenderFilteredToSheet(
            string entityKey, ExportFilterQuery filter, bool includeLinked = false)
        {
            var ctx = ResolveContext(entityKey);
            var data = LoadFromSqlite(ctx, view: null, filter: filter);
            var sheet = CreateSheet(ctx, null);
            RenderInternal(sheet, ctx, data, fromStore: true);

            if (includeLinked) RenderLinkedEntities(ctx, null);
            return sheet;
        }

        /// <summary>Async wrapper mirroring SafeRenderToSheetAsync, for the same UI-thread reasons.</summary>
        public async Task<Worksheet> SafeRenderFilteredToSheetAsync(
            string entityKey, ExportFilterQuery filter, bool includeLinked = false)
        {
            await EnsureRegistryReadyAsync(entityKey).ConfigureAwait(true);
            return RenderFilteredToSheet(entityKey, filter, includeLinked);
        }

        /// <summary>Renders to an EXISTING worksheet (clears first).</summary>
        public void RenderToSheet(string entityKey, Worksheet sheet)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            var ctx = ResolveContext(entityKey);
            RenderInternal(sheet, ctx, LoadFromSqlite(ctx), fromStore: true);
        }

        /// <summary>Renders external DataTable using entity metadata for formatting.</summary>
        public Worksheet RenderToSheet(string entityKey, System.Data.DataTable externalData)
        {
            var ctx = ResolveContext(entityKey);
            var sheet = CreateSheet(ctx);
            RenderInternal(sheet, ctx, UnifyFromDataTable(externalData));
            return sheet;
        }

        /// <summary>Renders external dictionary rows using entity metadata for formatting.</summary>
        public Worksheet RenderToSheet(string entityKey, List<Dictionary<string, object>> rows)
        {
            var ctx = ResolveContext(entityKey);
            var sheet = CreateSheet(ctx);
            RenderInternal(sheet, ctx, UnifyFromDictList(rows));
            return sheet;
        }

        /// <summary>Renders external DataTable to an existing worksheet.</summary>
        public void RenderToSheet(string entityKey, Worksheet sheet, System.Data.DataTable externalData)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            RenderInternal(sheet, ResolveContext(entityKey), UnifyFromDataTable(externalData));
        }

        /// <summary>Renders external dictionary rows to an existing worksheet.</summary>
        public void RenderToSheet(string entityKey, Worksheet sheet, List<Dictionary<string, object>> rows)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            RenderInternal(sheet, ResolveContext(entityKey), UnifyFromDictList(rows));
        }

        /// <summary>
        /// Safe export — ensures Registry is loaded before rendering.
        /// If Registry is empty, attempts instant local load from SQLite.
        /// Throws InvalidOperationException with a user-friendly message if the entity is unavailable.
        /// </summary>
        /// <remarks>
        /// Previously used GetAwaiter().GetResult() which risked a UI-thread deadlock
        /// because callers run on the VSTO UI thread. Full async restores safety.
        /// ConfigureAwait(true) is intentional: RenderToSheet touches Excel Interop
        /// and MUST resume on the UI thread after the await.
        /// </remarks>
        public async Task<Worksheet> SafeRenderToSheetAsync(
            string entityKey,
            string viewKey = null,
            bool includeLinked = false)
        {
            await EnsureRegistryReadyAsync(entityKey).ConfigureAwait(true);

            // RenderToSheet touches Excel interop → must remain on UI thread.
            // ConfigureAwait(true) above guarantees we are back on UI thread here.
            return RenderToSheet(entityKey, viewKey, includeLinked);
        }

        /// <summary>
        /// Shared readiness guard for every async render entry point: primes the registry from SQLite if
        /// it is still empty, then refuses clearly rather than rendering an empty sheet. Extracted so the
        /// view path and the filtered path cannot drift into different notions of "ready".
        /// </summary>
        private async Task EnsureRegistryReadyAsync(string entityKey)
        {
            if (_registry.Count == 0)
            {
                try
                {
                    await Task.Run(() => _metaOrchestrator.LoadFromSqlite()).ConfigureAwait(true);
                }
                catch (Exception ex)
                {
                    // Not fatal — the Count==0 check below turns it into a clear message.
                    // Hit on first run, or while SQLite is still initializing.
                    _log.LogWarning(
                        $"EnsureRegistryReadyAsync: fallback Registry load failed. Reason: {ex.Message}",
                        SourceName);
                }
            }

            if (_registry.Count == 0)
                throw new InvalidOperationException(
                    "Data is still loading. Please wait a moment and try again.");

            if (!_registry.Contains(entityKey))
                throw new InvalidOperationException(
                    $"Table '{entityKey}' is not available. Wait for sync to complete or check the entity key.");
        }

        // ════════════════════════════════════════════════════════════
        // CORE RENDER PIPELINE
        // ════════════════════════════════════════════════════════════

        private void RenderInternal(Worksheet sheet, TableMetadataContext ctx, UnifiedData data, ExportViewEntity view = null, bool fromStore = false)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            string entityKey = ctx.EntityKey;

            try
            {
                var visibleCols = GetVisibleColumns(ctx, view);
                if (visibleCols.Count == 0)
                {
                    _log.LogWarning($"[{entityKey}] No visible columns for current user tier.", SourceName);
                    return;
                }

                // ── TEASER (TASK-006): which columns are locked for the current tier, and is the whole
                //    entity locked? A fully-locked entity is never synced (no rows), so synthesize
                //    placeholder rows to show a teaser instead of an empty sheet. ──
                var teaser = BuildTeaserPlan(ctx, visibleCols);
                if (teaser.EntityLocked && data.RowCount == 0)
                    data = BuildTeaserPlaceholder(teaser.RowCount);

                var app = sheet.Application;
                bool prevScreenUpdating = app.ScreenUpdating;
                bool prevEnableEvents = app.EnableEvents;
                app.ScreenUpdating = false;
                app.EnableEvents = false;

                try
                {
                    // ── Pipeline — order matters. Each step is timed (Issue 16) so the per-phase
                    // breakdown in the log pinpoints the bottleneck instead of only a total. ──
                    var phase = System.Diagnostics.Stopwatch.StartNew();
                    var breakdown = new System.Text.StringBuilder();
                    void Mark(string name)
                    {
                        breakdown.Append($" {name}={phase.ElapsedMilliseconds}ms");
                        phase.Restart();
                    }

                    ClearSheet(sheet); Mark("Clear");
                    ApplyTableUxConfig(sheet, ctx); Mark("UxConfig");
                    WriteHeaders(sheet, visibleCols, view); Mark("Headers");
                    int rowsWritten = WriteDataRows(sheet, visibleCols, data, teaser.LockedColumns, teaser.Text); Mark("Data");
                    ApplyListObject(sheet, ctx, visibleCols, rowsWritten); Mark("Table");
                    bool autoFitAll = ctx.Definition != null && ctx.Definition.IsUxResolved
                        && ctx.Definition.UX_CONFIG.AutoFitColumns == true;
                    ApplyColumnFormats(sheet, visibleCols, rowsWritten, autoFitAll); Mark("Formats");
                    ApplyAutoFit(sheet, ctx, visibleCols, autoFitAll, rowsWritten); Mark("AutoFit");
                    ApplyValidation(sheet, visibleCols, rowsWritten, data); Mark("Validation");
                    ApplyFooter(sheet, ctx, visibleCols.Count, rowsWritten, view); Mark("Footer");
                    // A2: if the row cap dropped rows, tell the user in the sheet (never a silent partial).
                    if (rowsWritten < data.RowCount)
                    {
                        ApplyTruncationNotice(sheet, entityKey, visibleCols.Count, rowsWritten);
                        Mark("Truncated");
                    }
                    // #279: a table whose data never arrived says so where its rows would be, instead of opening empty.
                    if (fromStore && rowsWritten == 0 && !DataArrived(entityKey))
                    {
                        ApplyNoDataNotice(sheet, entityKey, visibleCols.Count);
                        Mark("NoData");
                    }
                    // #865: the chosen Region left no row; say so instead of opening an empty sheet.
                    else if (fromStore && rowsWritten == 0 && !data.ReadFailed && RegionColumn(ctx) != null)
                    {
                        ApplyNoRowsNotice(sheet, entityKey, visibleCols.Count);
                        Mark("NoRows");
                    }
                    // Header is a banner inserted ABOVE the table (it shifts the table, ListObject, and
                    // footer down), so it must run before protection (insert fails on a locked sheet) and
                    // before freeze (which is then offset to keep tracking the real column-header row).
                    int headerOffset = ApplyHeader(sheet, ctx, visibleCols.Count, view,
                        teaser.IsTeaser ? TeaserBannerText : null); Mark("Header");
                    ApplyTableSysConfig(sheet, ctx); Mark("Protect");
                    ApplyFreezePanes(sheet, ctx, headerOffset); Mark("Freeze");
                    SelectFirstCell(sheet); Mark("Select");

                    sw.Stop();
                    _log.LogInfo(
                        $"[{entityKey}] Rendered {rowsWritten} rows × {visibleCols.Count} cols in {sw.ElapsedMilliseconds}ms.",
                        SourceName);
                    _log.LogInfo($"[{entityKey}] Phase breakdown:{breakdown}", SourceName);
                }
                finally
                {
                    app.ScreenUpdating = prevScreenUpdating;
                    app.EnableEvents = prevEnableEvents;
                }
            }
            catch (Exception ex)
            {
                _log.LogError($"[{entityKey}] Render failed.", ex, SourceName);
                throw;
            }
        }

        /// <summary>Renders linked entities as additional worksheets.</summary>
        private void RenderLinkedEntities(TableMetadataContext ctx, ExportViewEntity view = null)
        {
            var linked = view?.LinkedViews ?? ctx.Definition?.EXPORT_CONFIG?.LinkedEntities;
            if (linked == null || linked.Count == 0) return;

            foreach (var link in linked)
            {
                if (string.IsNullOrEmpty(link.EntityKey)) continue;
                try
                {
                    var linkedCtx = _registry.Get(link.EntityKey);
                    if (linkedCtx == null)
                    {
                        _log.LogWarning($"[{ctx.EntityKey}] Linked entity '{link.EntityKey}' not found.", SourceName);
                        continue;
                    }

                    var linkedView = link.HasView ? linkedCtx.GetExportView(link.ViewKey) : null;
                    if (link.HasView && linkedView == null)
                        _log.LogWarning(
                            $"[{ctx.EntityKey}] Linked view '{link.ViewKey}' is not an active view of '{link.EntityKey}' — " +
                            "exporting the full table. Check IS_ACTIVE/ENTITY_KEY in SYS_EXPORT_VIEWS (or refresh metadata if just added).",
                            SourceName);
                    var linkedSheet = CreateSheet(linkedCtx, linkedView);
                    RenderInternal(linkedSheet, linkedCtx, LoadFromSqlite(linkedCtx, linkedView), linkedView, fromStore: true);
                    _log.LogInfo($"[{ctx.EntityKey}] Linked entity '{link.EntityKey}' rendered.", SourceName);
                }
                catch (Exception ex)
                {
                    _log.LogWarning($"[{ctx.EntityKey}] Failed to render linked '{link.EntityKey}': {ex.Message}", SourceName);
                }
            }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 2: SHEET SETUP
        // ════════════════════════════════════════════════════════════

        private void ApplyTableUxConfig(Worksheet sheet, TableMetadataContext ctx)
        {
            var def = ctx.Definition;
            if (def == null || !def.IsUxResolved) return;
            var ux = def.UX_CONFIG;

            // Tab Color
            if (!string.IsNullOrEmpty(ux.TabColor))
                TryApply(ctx.EntityKey, "TabColor", () =>
                {
                    var c = HexToColor(ux.TabColor);
                    if (c.HasValue) sheet.Tab.Color = ColorTranslator.ToOle(c.Value);
                });

            // Direction
            if (!string.IsNullOrEmpty(ux.Direction))
                TryApply(ctx.EntityKey, "Direction", () =>
                    sheet.DisplayRightToLeft = string.Equals(ux.Direction, "RTL", StringComparison.OrdinalIgnoreCase));

            // Zoom + Gridlines — both need the active Window. Acquire it ONCE, break the
            // sheet.Application.ActiveWindow chain into locals, and release both interop RCWs
            // afterwards (9-A). Only the locally-obtained proxies are released — never the
            // VSTO-owned Application root.
            if (ux.ZoomLevel.HasValue || ux.ShowGridlines.HasValue)
                TryApply(ctx.EntityKey, "WindowView", () =>
                {
                    sheet.Activate();
                    Application app = null;
                    Window win = null;
                    try
                    {
                        app = sheet.Application;
                        win = app.ActiveWindow;

                        if (ux.ZoomLevel.HasValue)
                            win.Zoom = Math.Max(10, Math.Min(400, ux.ZoomLevel.Value));
                        if (ux.ShowGridlines.HasValue)
                            win.DisplayGridlines = ux.ShowGridlines.Value;
                    }
                    finally
                    {
                        ReleaseCom(win);
                        ReleaseCom(app);
                    }
                });
        }

        private void ApplyTableSysConfig(Worksheet sheet, TableMetadataContext ctx)
        {
            var def = ctx.Definition;
            if (def == null || !def.IsSysResolved) return;

            if (def.SYS_CONFIG.AllowEdit == false)
            {
                TryApply(ctx.EntityKey, "Protection", () =>
                {
                    sheet.Protect(
                        Password: Type.Missing,
                        DrawingObjects: true,
                        Contents: true,
                        Scenarios: Type.Missing,
                        UserInterfaceOnly: true,
                        AllowFormattingCells: Type.Missing,
                        AllowFormattingColumns: Type.Missing,
                        AllowFormattingRows: Type.Missing,
                        AllowInsertingColumns: Type.Missing,
                        AllowInsertingRows: Type.Missing,
                        AllowInsertingHyperlinks: Type.Missing,
                        AllowDeletingColumns: Type.Missing,
                        AllowDeletingRows: Type.Missing,
                        AllowSorting: true,
                        AllowFiltering: true,
                        AllowUsingPivotTables: true);

                    _log.LogDebug($"[{ctx.EntityKey}] Sheet protected (AllowEdit=false).", SourceName);
                });
            }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 3: HEADERS
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// 9-A: releases a single COM RCW obtained locally (e.g. a Range or Window returned
        /// by a property/indexer call) so Excel interop objects do not accumulate and leave
        /// a ghost Excel.exe after the workbook closes. Only pass objects WE created here —
        /// never the VSTO-owned roots (Globals.ThisAddIn.Application, the passed-in sheet).
        /// </summary>
        private static void ReleaseCom(object comObject)
            => mbiXaddin.Infrastructure.Interop.ComInterop.Release(comObject);

        /// <summary>
        /// Writes header text + alignment only.
        /// Colors and bold are handled by the ListObject TableStyle.
        /// Per-column HeaderColor overrides are applied AFTER table creation in ApplyListObject.
        /// </summary>
        private void WriteHeaders(Worksheet sheet, List<SchemaRuleEntity> columns, ExportViewEntity view = null)
        {
            int colCount = columns.Count;
            if (colCount == 0) return;

            // Bulk-write all header text in a SINGLE interop call via the shared renderer.
            var headers = new string[colCount];
            for (int i = 0; i < colCount; i++)
            {
                var col = columns[i];
                string alias = view?.GetColumnAlias(col.ATTRIBUTE_KEY);
                // alias (if any) → DISPLAY_HEADER → raw key. For view exports without an alias this now
                // correctly uses DISPLAY_HEADER instead of echoing the raw ATTRIBUTE_KEY.
                headers[i] = ExportNaming.ResolveHeader(alias, col.DISPLAY_HEADER, col.ATTRIBUTE_KEY);
            }
            WorksheetRenderer.WriteHeaderRow(sheet, headers);

            // Per-column alignment (only when explicitly configured) — the shared COM-safe helper
            // acquires and releases each header-cell RCW so the loop leaves nothing behind.
            for (int i = 0; i < colCount; i++)
            {
                var col = columns[i];
                if (!col.IsUxResolved || string.IsNullOrEmpty(col.UX_CONFIG.Align)) continue;

                WorksheetRenderer.WithCell(sheet, 1, i + 1,
                    cell => cell.HorizontalAlignment = GetAlignHorizontal(col.UX_CONFIG.Align));
            }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 4: DATA ROWS
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Writes the data rows in bounded blocks (A2): each block is one interop call of a small
        /// object[WriteBlockRows, cols] buffer, so a large export never allocates one giant 2D array on the
        /// UI thread. The row count is capped at MaxExportRows (the SQLite path is already query-capped; this
        /// also guards the external-data overloads). Returns the number of rows actually written — a value
        /// below data.RowCount signals RenderInternal that the export was truncated.
        /// No per-cell formatting — that's handled by ApplyColumnFormats.
        /// </summary>
        private int WriteDataRows(Worksheet sheet, List<SchemaRuleEntity> columns, UnifiedData data,
            HashSet<string> lockedColumns = null, string teaserText = null)
        {
            if (data.RowCount == 0) return 0;

            // Cap defensively: the SQLite path is already capped by the query LIMIT, but the external-data
            // overloads (RenderToSheet with a caller-supplied DataTable / dict list) bypass it. Above the cap
            // the extra rows are dropped and RenderInternal surfaces a truncation notice.
            int rowCount = Math.Min(data.RowCount, MaxExportRows);
            int colCount = columns.Count;

            // Per-BOOL-column tally of values that are not 1/0/true/false (logged once after the fill).
            var boolBad = new int[colCount];
            var boolSample = new string[colCount];

            bool hasLocks = lockedColumns != null && lockedColumns.Count > 0;

            // P3: resolve each column's storage accessor ONCE, so the per-cell loop below does not
            // re-resolve the column name for every cell (rows × cols name lookups on the UI thread).
            var getters = new Func<int, object>[colCount];
            for (int c = 0; c < colCount; c++)
                getters[c] = data.ColumnGetter(columns[c].ATTRIBUTE_KEY);

            // A2: stream the write in blocks so the interop buffer stays bounded (WriteBlockRows × cols) no
            // matter how large the export is — never one giant object[rowCount, colCount] on the UI thread.
            for (int start = 0; start < rowCount; start += WriteBlockRows)
            {
                int blockRows = Math.Min(WriteBlockRows, rowCount - start);
                var values = new object[blockRows, colCount];

                for (int i = 0; i < blockRows; i++)
                {
                    int r = start + i;
                    for (int c = 0; c < colCount; c++)
                    {
                        var col = columns[c];

                        // TEASER (TASK-006): a locked column is masked at RENDER time — the stored value (if
                        // any) is never emitted, only the teaser placeholder. This is what keeps premium data
                        // from leaking even when it exists in SQLite from a prior higher-tier session.
                        if (hasLocks && lockedColumns.Contains(col.ATTRIBUTE_KEY))
                        {
                            values[i, c] = teaserText;
                            continue;
                        }

                        object raw = getters[c](r);
                        if (raw == null || raw == DBNull.Value) { values[i, c] = null; continue; }

                        if (col.DATA_TYPE == ColumnDataType.BOOL)
                        {
                            // BOOL renders strictly as TRUE/FALSE; unrecognized values are flagged + shown as-is.
                            string disp = BoolDisplay.Normalize(raw.ToString(), out bool recognized);
                            if (!recognized) { boolBad[c]++; if (boolSample[c] == null) boolSample[c] = disp; }
                            values[i, c] = string.IsNullOrEmpty(disp) ? null : disp;
                        }
                        else
                        {
                            values[i, c] = raw;
                        }
                    }
                }

                // Bulk-write this block via the shared renderer (one interop call per block, COM-safe).
                WorksheetRenderer.WriteDataBlock(sheet, 2 + start, values);
            }

            // One data-quality warning per BOOL column that contained non-boolean values.
            for (int c = 0; c < colCount; c++)
                if (boolBad[c] > 0)
                    _log.LogWarning(
                        $"[{columns[c].ENTITY_KEY}] BOOL column '{columns[c].ATTRIBUTE_KEY}': {boolBad[c]} " +
                        $"value(s) are not 1/0/true/false (e.g. '{boolSample[c]}') — displayed as-is.",
                        SourceName);

            return rowCount;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 5: LIST OBJECT (Excel Table)
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Creates a ListObject (Excel Table) from the data range.
        /// TableStyle handles: header colors, bold, banded rows, borders.
        /// Per-column HeaderColor overrides are applied AFTER table creation.
        /// Falls back to AutoFilter if ListObject creation fails.
        /// </summary>
        private void ApplyListObject(Worksheet sheet, TableMetadataContext ctx, List<SchemaRuleEntity> columns, int rowCount)
        {
            if (rowCount == 0 || columns.Count == 0) return;

            string tableName = WorksheetRenderer.SanitizeTableName(ctx.EntityKey);

            // Table creation + AutoFilter fallback now live in the shared renderer (COM-safe).
            bool created = WorksheetRenderer.CreateTable(
                sheet, rowCount + 1, columns.Count, tableName, ResolveTableStyle(ctx),
                showAutoFilterDropdown: false, log: _log);

            // Per-column header color overrides (UX_CONFIG.HeaderColor wins over the TableStyle).
            ApplyHeaderColorOverrides(sheet, columns);

            if (created)
                _log.LogDebug($"[{ctx.EntityKey}] ListObject '{tableName}' created.", SourceName);
        }

        /// <summary>
        /// Overrides TableStyle header colors for columns that have explicit UX_CONFIG.HeaderColor.
        /// Must run AFTER ListObject creation so the override wins.
        /// </summary>
        private void ApplyHeaderColorOverrides(Worksheet sheet, List<SchemaRuleEntity> columns)
        {
            for (int i = 0; i < columns.Count; i++)
            {
                var col = columns[i];
                if (!col.IsUxResolved || string.IsNullOrEmpty(col.UX_CONFIG.HeaderColor)) continue;

                var color = HexToColor(col.UX_CONFIG.HeaderColor);
                if (!color.HasValue) continue;

                WorksheetRenderer.WithCell(sheet, 1, i + 1, cell =>
                {
                    cell.Interior.Color = ColorTranslator.ToOle(color.Value);
                    int brightness = (color.Value.R + color.Value.G + color.Value.B) / 3;
                    cell.Font.Color = ColorTranslator.ToOle(brightness < 140 ? Color.White : Color.Black);
                });
            }
        }

        private static string ResolveTableStyle(TableMetadataContext ctx)
        {
            // FUTURE: read from ctx.Definition.UX_CONFIG.TableStyle or SYS_CONFIG.TableStyle
            // when the property is added to TableUxConfig/TableSysConfig.
            // For now, use a sensible default.
            return "TableStyleMedium2";
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 6: COLUMN FORMATTING
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Applies column-level formatting: Width, NumberFormat, Alignment, WrapText.
        /// Runs AFTER ApplyListObject so user settings override table defaults.
        /// </summary>
        private void ApplyColumnFormats(Worksheet sheet, List<SchemaRuleEntity> columns, int rowCount, bool autoFitAll = false)
        {
            if (rowCount == 0) return;

            // Pass 1 — width + number format + alignment per column.
            for (int i = 0; i < columns.Count; i++)
            {
                var col = columns[i];
                int excelCol = i + 1;

                // ── Width (whole column) — skipped for columns that will be auto-fit (AutoFit overrides Width). ──
                bool columnAutoFit = autoFitAll || (col.IsUxResolved && col.UX_CONFIG.AutoFit == true);
                if (!columnAutoFit)
                {
                    double width = col.IsUxResolved && col.UX_CONFIG.Width.HasValue
                        ? col.UX_CONFIG.Width.Value
                        : GetDefaultWidth(col.DATA_TYPE);
                    WorksheetRenderer.WithColumn(sheet, excelCol, column => column.ColumnWidth = width);
                }

                // ── Number format / alignment (data range) ──
                string format = col.IsUxResolved && !string.IsNullOrEmpty(col.UX_CONFIG.Format)
                    ? col.UX_CONFIG.Format
                    : GetDefaultFormat(col.DATA_TYPE);
                XlAlign align = col.IsUxResolved && !string.IsNullOrEmpty(col.UX_CONFIG.Align)
                    ? GetAlignHorizontal(col.UX_CONFIG.Align)
                    : GetDefaultAlignment(col.DATA_TYPE);

                WorksheetRenderer.WithRange(sheet, 2, excelCol, rowCount + 1, excelCol, dataRange =>
                {
                    if (format != null) dataRange.NumberFormat = format;
                    dataRange.HorizontalAlignment = align;
                });

                // FUTURE: col.UX_CONFIG.FontColor  → dataRange.Font.Color
                // FUTURE: col.UX_CONFIG.BackColor  → dataRange.Interior.Color
                // FUTURE: col.UX_CONFIG.Locked     → dataRange.Locked (with Protection)
            }

            // Pass 2 — WrapText (always applied; the row-height strategy adapts by table size).
            ApplyWrapText(sheet, columns, rowCount);
        }

        /// <summary>
        /// Enables WrapText on the columns that request it (metadata-driven). Setting WrapText auto-fits
        /// every row's height — an O(rows) pass with no property-set workaround. It is honored up to
        /// WrapTextRowLimit and SKIPPED above it (with a warning), because the per-row auto-fit makes large
        /// exports unacceptably slow. When applied, all wrap columns are set in a SINGLE multi-area
        /// assignment so Excel runs the auto-fit once rather than once per column.
        /// </summary>
        private void ApplyWrapText(Worksheet sheet, List<SchemaRuleEntity> columns, int rowCount)
        {
            // Build a single multi-area address (e.g. "B2:B8729,D2:D8729") of every wrap column.
            var address = new System.Text.StringBuilder();
            int wrapCount = 0;
            for (int i = 0; i < columns.Count; i++)
            {
                var col = columns[i];
                if (!col.IsUxResolved || col.UX_CONFIG.WrapText != true) continue;
                wrapCount++;
                string letter = GetColumnLetter(i + 1);
                if (address.Length > 0) address.Append(',');
                address.Append($"{letter}2:{letter}{rowCount + 1}");
            }
            if (wrapCount == 0) return;

            // Perf guard: WrapText's per-row height auto-fit is too slow on large tables. Skip + warn.
            if (rowCount > WrapTextRowLimit)
            {
                _log.LogWarning(
                    $"WrapText skipped for {wrapCount} column(s): {rowCount} rows exceeds the " +
                    $"{WrapTextRowLimit}-row limit (per-row height auto-fit is too slow at this size). " +
                    $"Data is unchanged — text is simply not wrapped.",
                    SourceName);
                return;
            }

            // One assignment over all wrap columns ⇒ one row-height auto-fit pass instead of one per column.
            Range union = null;
            try
            {
                union = sheet.Range[address.ToString()];
                union.WrapText = true;
            }
            catch (Exception ex)
            {
                // WrapText is cosmetic — a failure (e.g. an over-long multi-area address) must not block export.
                _log.LogWarning($"WrapText application failed: {ex.Message}", SourceName);
            }
            finally { ReleaseCom(union); }
        }

        /// <summary>
        /// Auto-fits column widths to content when requested via metadata. Table-level AutoFitColumns fits
        /// ALL columns in one call; otherwise each column with ColumnUxConfig.AutoFit=true is fitted
        /// individually. Runs after data + formats so Excel measures real content. AutoFit scans cells
        /// (O(rows)) of synchronous COM work on the UI thread. P1: above WorksheetRenderer.AutoFitRowLimit
        /// the measuring pass is skipped and the would-be-auto-fit columns get a fixed type-based width
        /// instead (mirrors the Pass-1 width logic), so a large export never freezes Excel.
        /// </summary>
        private void ApplyAutoFit(Worksheet sheet, TableMetadataContext ctx, List<SchemaRuleEntity> columns, bool autoFitAll, int rowCount)
        {
            // P1 perf guard — large table: substitute fixed widths for measuring (no UI-thread freeze).
            if (rowCount > WorksheetRenderer.AutoFitRowLimit)
            {
                int fixedCount = 0;
                for (int i = 0; i < columns.Count; i++)
                {
                    var col = columns[i];
                    if (!(autoFitAll || (col.IsUxResolved && col.UX_CONFIG.AutoFit == true))) continue;

                    double width = col.IsUxResolved && col.UX_CONFIG.Width.HasValue
                        ? col.UX_CONFIG.Width.Value
                        : GetDefaultWidth(col.DATA_TYPE);
                    int excelCol = i + 1;
                    WorksheetRenderer.WithColumn(sheet, excelCol, column => column.ColumnWidth = width);
                    fixedCount++;
                }

                if (fixedCount > 0)
                    _log.LogWarning(
                        $"[{ctx.EntityKey}] AutoFit skipped for {fixedCount} column(s): {rowCount} rows exceeds the " +
                        $"{WorksheetRenderer.AutoFitRowLimit}-row limit (content measuring is too slow on the UI thread). " +
                        "Fixed type-based widths applied instead.", SourceName);
                return;
            }

            if (autoFitAll)
            {
                WorksheetRenderer.AutoFitColumns(sheet);
                _log.LogDebug($"[{ctx.EntityKey}] AutoFit applied to all columns.", SourceName);
                return;
            }

            int fitted = 0;
            for (int i = 0; i < columns.Count; i++)
            {
                var col = columns[i];
                if (col.IsUxResolved && col.UX_CONFIG.AutoFit == true)
                {
                    WorksheetRenderer.AutoFitColumn(sheet, i + 1);
                    fitted++;
                }
            }

            if (fitted > 0)
                _log.LogDebug($"[{ctx.EntityKey}] AutoFit applied to {fitted} column(s).", SourceName);
        }

        private static double GetDefaultWidth(ColumnDataType type)
        {
            switch (type)
            {
                case ColumnDataType.DECIMAL:
                case ColumnDataType.PERCENTAGE: return 14;
                case ColumnDataType.INT: return 10;
                case ColumnDataType.BOOL: return 8;
                case ColumnDataType.DATE: return 12;
                case ColumnDataType.DATETIME: return 18;
                case ColumnDataType.GUID: return 22;
                case ColumnDataType.JSON: return 30;
                default: return 16;
            }
        }

        private static string GetDefaultFormat(ColumnDataType type)
        {
            switch (type)
            {
                case ColumnDataType.DECIMAL: return "#,##0.00";
                case ColumnDataType.PERCENTAGE: return "0.00%";
                case ColumnDataType.INT: return "#,##0";
                case ColumnDataType.DATE: return "dd/MM/yyyy";
                case ColumnDataType.DATETIME: return "dd/MM/yyyy HH:mm";
                case ColumnDataType.GUID:
                case ColumnDataType.JSON:
                case ColumnDataType.TEXT: return "@";
                default: return null;
            }
        }

        private static XlAlign GetDefaultAlignment(ColumnDataType type)
        {
            switch (type)
            {
                case ColumnDataType.DECIMAL:
                case ColumnDataType.PERCENTAGE:
                case ColumnDataType.INT: return XlAlign.xlHAlignRight;
                case ColumnDataType.BOOL: return XlAlign.xlHAlignCenter;
                default: return XlAlign.xlHAlignLeft;
            }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 7: VALIDATION (Min/Max + List Dropdowns)
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Applies data validation from ColumnLogicConfig:
        /// - Min/Max numeric constraints
        /// - List dropdowns (Static user-defined or Distinct from data)
        /// </summary>
        private void ApplyValidation(Worksheet sheet, List<SchemaRuleEntity> columns, int rowCount, UnifiedData data)
        {
            if (rowCount == 0) return;

            for (int i = 0; i < columns.Count; i++)
            {
                var col = columns[i];
                if (!col.IsLogicResolved) continue;
                var logic = col.LOGIC_CONFIG;

                bool needsMinMax = logic.Min.HasValue || logic.Max.HasValue;
                if (!needsMinMax && !logic.HasList) continue;

                int excelCol = i + 1;
                WorksheetRenderer.WithRange(sheet, 2, excelCol, rowCount + 1, excelCol, dataRange =>
                {
                    // ── Min/Max validation ──
                    if (needsMinMax)
                        ApplyMinMaxValidation(dataRange, col, logic);

                    // ── List dropdown ──
                    if (logic.HasList)
                        ApplyListDropdown(sheet, dataRange, col, logic, columns.Count, data);
                });
            }
        }

        private void ApplyMinMaxValidation(Range dataRange, SchemaRuleEntity col, ColumnLogicConfig logic)
        {
            try
            {
                decimal min = logic.Min ?? decimal.MinValue;
                decimal max = logic.Max ?? decimal.MaxValue;
                var culture = System.Globalization.CultureInfo.InvariantCulture;

                dataRange.Validation.Delete();
                dataRange.Validation.Add(
                    XlDVType.xlValidateDecimal,
                    XlDVAlertStyle.xlValidAlertWarning,
                    XlFormatConditionOperator.xlBetween,
                    min.ToString(culture),
                    max.ToString(culture));
                dataRange.Validation.ErrorTitle = col.DISPLAY_HEADER ?? col.ATTRIBUTE_KEY;
                dataRange.Validation.ErrorMessage = $"Value must be between {min.ToString(culture)} and {max.ToString(culture)}.";
            }
            catch (Exception ex)
            {
                _log.LogWarning($"Min/Max validation failed for '{col.ATTRIBUTE_KEY}': {ex.Message}", SourceName);
            }
        }

        private void ApplyListDropdown(Worksheet sheet, Range dataRange, SchemaRuleEntity col,
            ColumnLogicConfig logic, int visibleColCount, UnifiedData data)
        {
            try
            {
                string listFormula = null;

                if (logic.IsStaticList)
                {
                    listFormula = logic.ListItems;
                }
                else if (logic.IsDistinctList)
                {
                    listFormula = BuildDistinctList(data, col.ATTRIBUTE_KEY);
                }

                if (string.IsNullOrEmpty(listFormula)) return;

                var alertStyle = logic.ListStrict == true
                    ? XlDVAlertStyle.xlValidAlertStop
                    : XlDVAlertStyle.xlValidAlertWarning;

                // Excel validation formula limit is ~255 chars for inline lists.
                // For longer lists, write values to a hidden helper column.
                if (listFormula.Length <= 255)
                {
                    dataRange.Validation.Delete();
                    dataRange.Validation.Add(XlDVType.xlValidateList, alertStyle, Type.Missing, listFormula);
                }
                else
                {
                    string refRange = WriteHiddenListColumn(sheet, listFormula, visibleColCount);
                    dataRange.Validation.Delete();
                    dataRange.Validation.Add(XlDVType.xlValidateList, alertStyle, Type.Missing, $"={refRange}");
                }

                dataRange.Validation.InCellDropdown = true;
                dataRange.Validation.ErrorTitle = col.DISPLAY_HEADER ?? col.ATTRIBUTE_KEY;
                dataRange.Validation.ErrorMessage = logic.ListStrict == true
                    ? "Please select a value from the list."
                    : "Value not in the suggested list.";

                _log.LogDebug($"[{col.ENTITY_KEY}] List validation ({logic.ListSource}) applied to '{col.ATTRIBUTE_KEY}'.", SourceName);
            }
            catch (Exception ex)
            {
                _log.LogWarning($"List validation failed for '{col.ATTRIBUTE_KEY}': {ex.Message}", SourceName);
            }
        }

        /// <summary>Extracts distinct non-empty values from column data, sorted alphabetically.</summary>
        private static string BuildDistinctList(UnifiedData data, string attributeKey)
        {
            var unique = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int r = 0; r < data.RowCount; r++)
            {
                var val = data.GetValue(r, attributeKey);
                if (val == null || val == DBNull.Value) continue;
                string s = val.ToString().Trim();
                if (s.Length > 0)
                    unique.Add(s);
            }

            return unique.Count > 0 ? string.Join(",", unique) : null;
        }

        /// <summary>
        /// Writes list items to a hidden helper column for long validation lists.
        /// Returns the absolute range reference (e.g. "$M$1:$M$25").
        /// </summary>
        private static string WriteHiddenListColumn(Worksheet sheet, string listFormula, int visibleColCount)
        {
            var rawItems = listFormula.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            var items = new string[rawItems.Length];
            for (int v = 0; v < rawItems.Length; v++) items[v] = rawItems[v].Trim();

            int helperCol = visibleColCount + 2; // gap of 1 column

            // Bulk-write the list in a single interop call (Issue 15) instead of one write per cell.
            WorksheetRenderer.WriteColumnValues(sheet, helperCol, items);
            WorksheetRenderer.WithColumn(sheet, helperCol, column => column.Hidden = true);

            string colLetter = GetColumnLetter(helperCol);
            return $"${colLetter}$1:${colLetter}${items.Length}";
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 8: FINISHING
        // ════════════════════════════════════════════════════════════

        private void ApplyFreezePanes(Worksheet sheet, TableMetadataContext ctx, int rowOffset = 0)
        {
            var def = ctx.Definition;
            if (def == null || !def.IsUxResolved) return;

            string freeze = def.UX_CONFIG.FreezePanes;
            if (string.IsNullOrEmpty(freeze)) return;

            TryApply(ctx.EntityKey, "FreezePanes", () => WorksheetRenderer.FreezePanesAt(sheet, freeze, rowOffset));
        }

        // ── Export-presentation resolution: per-view VIEW_CONFIG bag falls back to entity-level EXPORT_CONFIG ──

        private static string EffectiveFooterText(TableMetadataContext ctx, ExportViewEntity view)
            => view?.VIEW_CONFIG?.FooterText ?? ctx?.Definition?.EXPORT_CONFIG?.FooterText;

        private static string EffectiveFooterStyle(TableMetadataContext ctx, ExportViewEntity view)
            => view?.VIEW_CONFIG?.FooterStyle ?? ctx?.Definition?.EXPORT_CONFIG?.FooterStyle ?? "Note";

        private static string EffectiveHeaderText(TableMetadataContext ctx, ExportViewEntity view)
            => view?.VIEW_CONFIG?.HeaderText ?? ctx?.Definition?.EXPORT_CONFIG?.HeaderText;

        private static string EffectiveHeaderStyle(TableMetadataContext ctx, ExportViewEntity view)
            => view?.VIEW_CONFIG?.HeaderStyle ?? ctx?.Definition?.EXPORT_CONFIG?.HeaderStyle ?? "TableHeader";

        /// <summary>
        /// Writes a banner ABOVE the table by inserting blank rows at the top (the table, its ListObject,
        /// and the footer all shift down). Returns the number of rows inserted (0 when no header is
        /// configured) so the caller can offset the freeze to the real column-header row.
        /// Per-view HEADER_TEXT/HEADER_STYLE override the entity-level EXPORT_CONFIG.
        /// </summary>
        private int ApplyHeader(Worksheet sheet, TableMetadataContext ctx, int colCount,
            ExportViewEntity view = null, string teaserBanner = null)
        {
            string headerText = EffectiveHeaderText(ctx, view);
            // TEASER (TASK-006): surface an upgrade banner above any configured header (or standalone).
            if (!string.IsNullOrEmpty(teaserBanner))
                headerText = string.IsNullOrEmpty(headerText) ? teaserBanner : teaserBanner + "\n" + headerText;
            if (string.IsNullOrEmpty(headerText)) return 0;

            string[] lines = SplitBannerLines(headerText);   // one Excel row per line
            string headerStyle = EffectiveHeaderStyle(ctx, view);
            int inserted = 0;

            TryApply(ctx.EntityKey, "Header", () =>
            {
                WorksheetRenderer.InsertRowsAtTop(sheet, lines.Length);
                inserted = lines.Length;

                int lastCol = Math.Max(colCount, 1);
                for (int i = 0; i < lines.Length; i++)
                    WriteBannerLine(sheet, i + 1, lastCol, lines[i], headerStyle, baseSize: 12, center: true);
            });

            return inserted;
        }

        private void ApplyFooter(Worksheet sheet, TableMetadataContext ctx, int colCount, int rowsWritten, ExportViewEntity view = null)
        {
            string footerText = EffectiveFooterText(ctx, view);
            if (string.IsNullOrEmpty(footerText)) return;

            string[] lines = SplitBannerLines(footerText);   // one Excel row per line
            string footerStyle = EffectiveFooterStyle(ctx, view);

            TryApply(ctx.EntityKey, "Footer", () =>
            {
                int footerRow = rowsWritten + 3;
                int lastCol = Math.Max(colCount, 1);
                for (int i = 0; i < lines.Length; i++)
                    WriteBannerLine(sheet, footerRow + i, lastCol, lines[i], footerStyle, baseSize: 9, center: false);
            });
        }

        /// <summary>
        /// A2: writes a visible warning banner directly below the table when the export hit the
        /// MaxExportRows cap, so a partial export is never shown silently. Also logged for the developer
        /// stream. Placed at rowsWritten+2 (just below the last data row, above any footer at +3).
        /// </summary>
        private void ApplyTruncationNotice(Worksheet sheet, string entityKey, int colCount, int rowsWritten)
        {
            string cap = MaxExportRows.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            _log.LogWarning(
                $"[{entityKey}] Export truncated: showing the first {cap} rows — the table has more. " +
                "Refine the view's WHERE_FILTER to narrow the export.", SourceName);

            TryApply(entityKey, "TruncationNotice", () =>
            {
                int lastCol = Math.Max(colCount, 1);
                WriteBannerLine(sheet, rowsWritten + 2, lastCol,
                    $"⚠ Showing the first {cap} rows only — this table has more. " +
                    "Refine the view filter to narrow the export.",
                    "Warning", baseSize: 9, center: false);
            });
        }

        /// <summary>
        /// #279: writes a warning line in row 2, under the column headers, when a table read from the local
        /// store has no rows and its data has never arrived. With no rows no Excel table is made, so the row
        /// is free; the footer starts below it.
        /// </summary>
        private void ApplyNoDataNotice(Worksheet sheet, string entityKey, int colCount)
        {
            _log.LogInfo($"[{entityKey}] No data yet: the table's data has never arrived.", SourceName);
            TryApply(entityKey, "NoDataNotice", () =>
                WriteBannerLine(sheet, 2, Math.Max(colCount, 1), NoDataYetText,
                    "Warning", baseSize: 9, center: false));
        }

        /// <summary>
        /// #865: writes the owner's line in row 2 when the Region chosen on the RateX tab leaves no row,
        /// mirroring ApplyNoDataNotice.
        /// </summary>
        private void ApplyNoRowsNotice(Worksheet sheet, string entityKey, int colCount)
        {
            _log.LogInfo($"[{entityKey}] No rows for region '{_region.Code}'.", SourceName);
            TryApply(entityKey, "NoRowsNotice", () =>
                WriteBannerLine(sheet, 2, Math.Max(colCount, 1), _region.NoRowsLine(),
                    "Warning", baseSize: 9, center: false));
        }

        /// <summary>The table's country column when the chosen Region filters it: null for Global, or for a
        /// table with no COUNTRY column.</summary>
        private string RegionColumn(TableMetadataContext ctx)
        {
            if (_region == null || ctx == null) return null;
            ctx.ColumnByRole.TryGetValue(SemanticRole.COUNTRY, out var col);
            return _region.FilterColumn(col?.ATTRIBUTE_KEY);
        }

        private bool DataArrived(string entityKey)
        {
            try
            {
                return SyncStatus.DataArrived(_db.GetEntitySyncStates(entityKey)?.Select(s => s.SyncStatus));
            }
            catch (Exception ex)
            {
                _log.LogWarning($"[{entityKey}] Could not read the sync state: {ex.Message}", SourceName);
                return true;   // unsure: say nothing rather than something that may be wrong
            }
        }

        /// <summary>
        /// Splits banner text into one entry per line (\n, CRLF or CR). Each line is written to its own
        /// worksheet row — the author controls every line break with \n in the config text.
        /// </summary>
        private static string[] SplitBannerLines(string text) =>
            (text ?? "").Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');

        /// <summary>Writes one banner line into <paramref name="row"/>, merged across the columns and styled.</summary>
        private static void WriteBannerLine(Worksheet sheet, int row, int lastCol, string text, string style, int baseSize, bool center)
        {
            WorksheetRenderer.WithRange(sheet, row, 1, row, lastCol, line =>
            {
                line.Merge();
                line.Value2 = text;
                if (center) line.HorizontalAlignment = XlAlign.xlHAlignCenter;
                ApplyBannerStyle(line, style, baseSize);
            });
        }

        /// <summary>
        /// Applies the shared banner vocabulary (used by both the header banner and the footer row) to a
        /// merged range: "Note" (gray italic) | "Source" (small gray) | "Warning" (orange bold) |
        /// "Marketing" (branded bold). <paramref name="baseSize"/> sets the default font size — header
        /// banners are rendered larger than footers.
        /// </summary>
        private static void ApplyBannerStyle(Range range, string style, int baseSize)
        {
            range.Font.Size = baseSize;

            switch ((style ?? "Note").ToUpperInvariant())
            {
                case "NOTE":
                    range.Font.Name = "Consolas";
                    range.Font.Italic = true;
                    range.Font.Color = ColorTranslator.ToOle(Color.Gray);
                    break;
                case "SOURCE":
                    range.Font.Name = "Consolas";
                    range.Font.Size = Math.Max(baseSize - 1, 8);
                    range.Font.Color = ColorTranslator.ToOle(Color.FromArgb(100, 100, 100));
                    break;
                case "WARNING":
                    range.Font.Bold = true;
                    range.Font.Color = ColorTranslator.ToOle(Color.FromArgb(200, 100, 0));
                    break;
                case "MARKETING":
                    range.Font.Bold = true;
                    range.Font.Color = ColorTranslator.ToOle(Color.FromArgb(0, 102, 153));
                    break;
                case "TABLEHEADER":
                    // Mimics the ListObject header (TableStyleMedium2). Uses the Accent 1 THEME color for the
                    // fill (not a fixed RGB), so the banner re-colors with the workbook theme /
                    // Page Layout > Colors exactly like the table header, and stays consistent across Excel
                    // versions instead of drifting per default palette.
                    range.Interior.ThemeColor = XlThemeColor.xlThemeColorAccent1;
                    range.Interior.TintAndShade = 0;
                    range.Font.Bold = true;
                    range.Font.Color = ColorTranslator.ToOle(Color.White);
                    break;
            }
        }

        private static void SelectFirstCell(Worksheet sheet)
        {
            try
            {
                sheet.Activate();
            }
            catch { /* [CLEANUP] Sheet activation/selection is a UI polish step — ignore if Excel is busy or sheet is hidden. */ }
        }
        // ════════════════════════════════════════════════════════════
        // SECTION 9: HELPERS
        // ════════════════════════════════════════════════════════════

        // ── Context & Data Loading ──

        private TableMetadataContext ResolveContext(string entityKey)
        {
            if (string.IsNullOrWhiteSpace(entityKey))
                throw new ArgumentNullException(nameof(entityKey));

            var ctx = _registry.Get(entityKey);
            if (ctx == null)
                throw new InvalidOperationException($"Entity '{entityKey}' not found in MetadataRegistry.");

            return ctx;
        }

        private List<SchemaRuleEntity> GetVisibleColumns(TableMetadataContext ctx, ExportViewEntity view = null)
        {
            if (!ctx.HasColumns) return new List<SchemaRuleEntity>();

            bool isAdmin = _security.GetCurrentTier() == LicenseTier.Admin;

            // TEASER (TASK-006): higher-tier columns are NO LONGER dropped — they are KEPT so the export
            // shows them as locked (🔒) to entice an upgrade. Per-column access is still enforced, but at
            // RENDER time (WriteDataRows writes the teaser placeholder for locked cells, never the stored
            // value), so no premium data leaks. Admin additionally sees IS_VISIBLE=false columns.
            var cols = ctx.Columns
                .Where(c => !c.IS_VIRTUAL && (isAdmin || c.IS_VISIBLE))
                .OrderBy(c => c.ORDINAL_POS)
                .ToList();

            if (view != null && !view.ShowAllColumns && view.ColumnList != null)
            {
                var allowed = new HashSet<string>(view.ColumnList, StringComparer.OrdinalIgnoreCase);
                cols = cols.Where(c => allowed.Contains(c.ATTRIBUTE_KEY)).ToList();
            }

            return cols;
        }

        // ── TEASER (TASK-006) helpers ──────────────────────────────────────────────────────────────
        // 🔒 is the padlock (🔒), written escaped to stay encoding-safe in source (matching
        // the ribbon's RibbonContentBuilder). These are DEFAULTS — TableSysConfig.TeaserText overrides.
        private const string DefaultTeaserText = "🔒 Upgrade";
        private const int DefaultTeaserRowCount = 5;
        private const string TeaserBannerText = "🔒 Upgrade to Premium to unlock this table's data.";

        /// <summary>
        /// Per-render teaser decision: which columns are locked for the current tier, the placeholder
        /// text, and how many placeholder rows to synthesize for a fully-locked (never-synced) entity.
        /// </summary>
        private sealed class TeaserPlan
        {
            public bool EntityLocked;
            public HashSet<string> LockedColumns;
            public string Text;
            public int RowCount;
            public bool IsTeaser => EntityLocked || (LockedColumns != null && LockedColumns.Count > 0);
        }

        /// <summary>Computes the teaser plan for the current user tier. Admin never sees locks.</summary>
        private TeaserPlan BuildTeaserPlan(TableMetadataContext ctx, List<SchemaRuleEntity> cols)
        {
            var userTier = _security.GetCurrentTier();
            bool isAdmin = userTier == LicenseTier.Admin;
            var sys = ctx.Definition != null && ctx.Definition.IsSysResolved ? ctx.Definition.SYS_CONFIG : null;

            var plan = new TeaserPlan
            {
                LockedColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                Text = (sys != null ? sys.TeaserText : null) ?? DefaultTeaserText,
                RowCount = Math.Max(1, (sys != null && sys.TeaserRowCount.HasValue) ? sys.TeaserRowCount.Value : DefaultTeaserRowCount),
                EntityLocked = !isAdmin && ctx.Definition != null && (int)userTier < (int)ctx.Definition.LICENSE_TIER
            };

            // A locked cell is one the current tier cannot access: either the whole entity is locked, or
            // this specific column requires a higher tier. Admin is exempt (sees everything).
            if (!isAdmin)
                foreach (var c in cols)
                    if (plan.EntityLocked || (int)userTier < (int)c.LICENSE_TIER)
                        plan.LockedColumns.Add(c.ATTRIBUTE_KEY);

            return plan;
        }

        /// <summary>Builds N empty rows so a fully-locked (never-synced) entity renders a visible teaser.</summary>
        private static UnifiedData BuildTeaserPlaceholder(int rows)
        {
            var list = new List<Dictionary<string, object>>(rows);
            for (int i = 0; i < rows; i++)
                list.Add(new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase));
            return new UnifiedData(list);
        }

        private UnifiedData LoadFromSqlite(
            TableMetadataContext ctx, ExportViewEntity view = null, ExportFilterQuery filter = null)
        {
            string entityKey = ctx.EntityKey;
            try
            {
                // A generated filter and an authored view filter are mutually exclusive by construction:
                // the export-tree path never carries a viewKey. If both ever arrived, the generated one
                // wins, because it is the one whose values are bound.
                string whereFilter = filter != null && !string.IsNullOrEmpty(filter.Where)
                    ? filter.Where
                    : (view != null && view.HasFilter ? view.WHERE_FILTER : null);
                string sortBy = view != null && view.HasSortBy ? view.SORT_BY : null;
                // #865: with a country chosen in Region, keep only its rows in a table that has a COUNTRY column.
                string country = RegionColumn(ctx);
                if (country != null)
                    whereFilter = ExportQuerySql.WithRegion(whereFilter, country);
                // Cap the read at MaxExportRows so the DataTable can never grow unbounded. The +1 is a
                // truncation probe: if the table has more than the cap, one extra row comes back and
                // WriteDataRows (which stops at MaxExportRows) leaves rowsWritten < data.RowCount, which
                // RenderInternal detects to show the "showing first N rows" notice.
                var sql = ExportQuerySql.BuildSelect(entityKey, whereFilter, sortBy, MaxExportRows + 1);

                // The generated fragment references only parameter NAMES; the values are bound here and
                // never touch the SQL text.
                var parameters = new List<System.Data.SQLite.SQLiteParameter>();
                if (filter != null && filter.Parameters != null)
                    parameters.AddRange(filter.Parameters.Select(
                        kv => new System.Data.SQLite.SQLiteParameter(kv.Key, kv.Value)));
                if (country != null)
                    parameters.Add(new System.Data.SQLite.SQLiteParameter(ExportQuerySql.RegionParameter, _region.Key));
                var dt = parameters.Count > 0
                    ? _db.ExecuteDataTable(sql, parameters.ToArray())
                    : _db.ExecuteDataTable(sql);
                // Defect #8: BuildSelect is SELECT *, so drop the hidden row-provenance column before it
                // can leak into the exported sheet — it is bookkeeping, not user data.
                if (dt != null && dt.Columns.Contains(LocalDbManager.ProvenanceColumn))
                    dt.Columns.Remove(LocalDbManager.ProvenanceColumn);
                return dt == null ? UnifiedData.Empty : new UnifiedData(dt);
            }
            catch (Exception ex)
            {
                _log.LogWarning($"[{entityKey}] Failed to load from SQLite: {ex.Message}", SourceName);
                return UnifiedData.Failed;
            }
        }

        private static UnifiedData UnifyFromDataTable(System.Data.DataTable dt)
        {
            return dt == null || dt.Rows.Count == 0 ? UnifiedData.Empty : new UnifiedData(dt);
        }

        private static UnifiedData UnifyFromDictList(List<Dictionary<string, object>> rows)
        {
            return rows == null || rows.Count == 0 ? UnifiedData.Empty : new UnifiedData(rows);
        }

        // ── Sheet Management ──

        private static void ClearSheet(Worksheet sheet) => WorksheetRenderer.ClearSheet(sheet);

        private Worksheet CreateSheet(TableMetadataContext ctx, ExportViewEntity view = null)
        {
            var wb = Globals.ThisAddIn.Application.ActiveWorkbook;
            string baseName = view?.EffectiveLabel ?? ctx.Definition?.DISPLAY_NAME ?? ctx.EntityKey;

            // Append semantics — a " (n)" suffix is added on name collision — via the shared renderer.
            return WorksheetRenderer.PrepareSheet(wb, baseName, replaceExisting: false);
        }

        // ── Converters ──

        private static Color? HexToColor(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex)) return null;
            hex = hex.TrimStart('#');
            if (hex.Length != 6) return null;

            try
            {
                return Color.FromArgb(
                    Convert.ToInt32(hex.Substring(0, 2), 16),
                    Convert.ToInt32(hex.Substring(2, 2), 16),
                    Convert.ToInt32(hex.Substring(4, 2), 16));
            }
            catch { /* [EXPECTED] Invalid hex characters → null → caller uses default color. */ return null; }
        }

        private static XlAlign GetAlignHorizontal(string align)
        {
            switch ((align ?? "").Trim().ToUpperInvariant())
            {
                case "LEFT": return XlAlign.xlHAlignLeft;
                case "RIGHT": return XlAlign.xlHAlignRight;
                case "CENTER": return XlAlign.xlHAlignCenter;
                case "JUSTIFY": return XlAlign.xlHAlignJustify;
                default: return XlAlign.xlHAlignGeneral;
            }
        }

        private static string GetColumnLetter(int colNum)
            => mbiXaddin.Core.Utils.ExportNaming.GetColumnLetter(colNum);

        // ── Error Wrapper ──

        private void TryApply(string entityKey, string operation, System.Action action)
        {
            try { action(); }
            catch (Exception ex)
            {
                _log.LogWarning($"[{entityKey}] Failed to apply {operation}: {ex.Message}", SourceName);
            }
        }

        // ════════════════════════════════════════════════════════════
        // UNIFIED DATA
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Abstraction over DataTable and List&lt;Dictionary&gt; — provides uniform cell access.
        /// </summary>
        private sealed class UnifiedData
        {
            private readonly System.Data.DataTable _table;
            private readonly List<Dictionary<string, object>> _rows;

            public int RowCount => _table?.Rows.Count ?? _rows?.Count ?? 0;
            public static UnifiedData Empty => new UnifiedData();

            /// <summary>
            /// #952 review: a read that threw. It has no rows like Empty, but no notice may read it as
            /// "the country has no rows": the error is in the log, and the sheet must not tell the user to
            /// choose Global for it.
            /// </summary>
            public static UnifiedData Failed => new UnifiedData { ReadFailed = true };

            public bool ReadFailed { get; private set; }

            private UnifiedData() { }
            public UnifiedData(System.Data.DataTable dt) { _table = dt ?? throw new ArgumentNullException(nameof(dt)); }
            public UnifiedData(List<Dictionary<string, object>> rows) { _rows = rows ?? throw new ArgumentNullException(nameof(rows)); }

            public object GetValue(int rowIndex, string columnKey)
            {
                if (_table != null)
                {
                    if (rowIndex >= _table.Rows.Count || !_table.Columns.Contains(columnKey)) return null;
                    var val = _table.Rows[rowIndex][columnKey];
                    return val == DBNull.Value ? null : val;
                }

                if (_rows != null)
                {
                    if (rowIndex >= _rows.Count || _rows[rowIndex] == null) return null;
                    foreach (var kv in _rows[rowIndex])
                        if (string.Equals(kv.Key, columnKey, StringComparison.OrdinalIgnoreCase))
                            return kv.Value == DBNull.Value ? null : kv.Value;
                }

                return null;
            }

            /// <summary>
            /// P3: returns a value getter for one column with the name→storage resolution done ONCE, so the
            /// render loop no longer re-resolves the column name for every cell (a DataTable name→ordinal
            /// hash per cell, or an O(cols) case-insensitive scan of each dict row → O(rows×cols²)). Bind
            /// one getter per column BEFORE the row loop, then index by row.
            /// </summary>
            public Func<int, object> ColumnGetter(string columnKey)
            {
                if (_table != null)
                {
                    int ord = _table.Columns.IndexOf(columnKey);   // -1 when the column is absent
                    if (ord < 0) return _ => null;
                    return rowIndex =>
                    {
                        if (rowIndex >= _table.Rows.Count) return null;
                        var v = _table.Rows[rowIndex][ord];
                        return v == DBNull.Value ? null : v;
                    };
                }

                if (_rows != null)
                {
                    return rowIndex =>
                    {
                        if (rowIndex >= _rows.Count || _rows[rowIndex] == null) return null;
                        var row = _rows[rowIndex];
                        // Fast path for the common OrdinalIgnoreCase dicts; fall back to a case-insensitive
                        // scan so a dict built with a case-sensitive comparer still resolves correctly.
                        if (row.TryGetValue(columnKey, out var direct))
                            return direct == DBNull.Value ? null : direct;
                        foreach (var kv in row)
                            if (string.Equals(kv.Key, columnKey, StringComparison.OrdinalIgnoreCase))
                                return kv.Value == DBNull.Value ? null : kv.Value;
                        return null;
                    };
                }

                return _ => null;
            }
        }
    }
}

/* ════════════════════════════════════════════════════════════════════════════════════════════════════
 * FUTURE ROADMAP — ExportEngine
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ── TableUxConfig / TableSysConfig — future properties ───────────────────────────────────────────
 *   TableStyle       (string)  → ResolveTableStyle() reads it. "TableStyleMedium2" etc.
 *   CreateAsTable    (bool?)   → toggle ListObject vs plain range (currently always ListObject).
 *   ShowRowNumbers   (bool?)   → insert auto-numbered first column.
 *   MaxRows          (int?)    → cap rows exported to Excel (prevents slowdown on huge tables).
 *   AutoRefresh      (bool?)   → re-sync when workbook opens.
 *
 * ── ColumnUxConfig — future properties ───────────────────────────────────────────────────────────
 *   FontColor         (string)  → cell font color "#FF0000" — e.g. negative prices in red.
 *   BackColor         (string)  → cell background color — highlight columns.
 *   Locked            (bool?)   → protect specific columns (with AllowEdit=true on table).
 *   ConditionalFormat (string)  → JSON rules for conditional formatting.
 *   NumberPrefix      (string)  → text before number: "SAR ".
 *   NumberSuffix      (string)  → text after number: " /m²".
 *
 * ── ColumnLogicConfig — List validation (IMPLEMENTED) ────────────────────────────────────────────
 *   ListSource  = "Static" | "Distinct"
 *   ListItems   = comma-separated for Static
 *   ListStrict  = true (Stop) | false (Warning)
 *
 * ── ColumnLogicConfig — future LookupRef ─────────────────────────────────────────────────────────
 *   LookupRef = "ENTITY_KEY.ATTRIBUTE_KEY" → loads values from another table for dropdown.
 *   When implemented: load distinct values from referenced table via _db, same pattern as Distinct.
 *
 * ── Teaser Marketing ─────────────────────────────────────────────────────────────────────────────
 *   Locked columns ("🔒") for unlicensed tiers + upgrade banner at bottom.
 *   Config: data-driven from SYS_CONFIG + LICENSE_TIER per column.
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════ */