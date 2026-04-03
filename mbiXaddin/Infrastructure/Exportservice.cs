/* ========================================================================================================
 * FILE: ExportService.cs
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
 *   Excel Worksheet   → Headers, Data, Formatting, Tab Color, Direction, Freeze, etc.
 *
 * ARCHITECTURE (6 sections — each independently maintainable):
 *   Section 1: Public API          — RenderToSheet overloads
 *   Section 2: Sheet Setup         — TableUxConfig + TableSysConfig application
 *   Section 3: Header Row          — DISPLAY_HEADER + HeaderColor + styling
 *   Section 4: Data Rows           — Write cell values with type-aware formatting
 *   Section 5: Finishing           — AutoFilter, Validation, Protection, cursor reset
 *   Section 6: Helpers             — Color conversion, alignment, data unification
 *
 * VISIBILITY RULE:
 *   Columns with IS_VISIBLE=false are shown ONLY if user has Admin tier.
 *   Otherwise they are silently skipped — no column in Excel, no data written.
 *
 * SECURITY:
 *   SOURCE_URI is never exposed. SYS_CONFIG.AllowEdit controls sheet protection.
 * ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using Microsoft.Office.Interop.Excel;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using SecurityContext = mbiXaddin.Core.Security.SecurityContext;
using XlAlign = Microsoft.Office.Interop.Excel.XlHAlign;

namespace mbiXaddin.Infrastructure.Services
{
    public class ExportService
    {
        private const string SourceName = "ExportService";

        private readonly ILoggerService _log;
        private readonly IMetadataRegistry _registry;
        private readonly LocalDbManager _db;

        public ExportService(ILoggerService log, IMetadataRegistry registry, LocalDbManager db)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _db = db ?? throw new ArgumentNullException(nameof(db));
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 1: PUBLIC API
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Renders entity data from SQLite to a NEW worksheet in the active workbook.
        /// Creates the sheet with entity's DISPLAY_NAME or ENTITY_KEY.
        /// </summary>
        public Worksheet RenderToSheet(string entityKey)
        {
            var ctx = ResolveContext(entityKey);
            var data = LoadFromSqlite(entityKey);
            var sheet = CreateSheet(ctx);
            RenderInternal(sheet, ctx, data);
            return sheet;
        }
        /// <summary>
        /// Renders entity data with a specific ExportView.
        /// Filters columns, applies aliases, footer, and opens linked entities.
        /// </summary>
        public Worksheet RenderToSheet(string entityKey, string viewKey = null, bool includeLinked = false)
        {
            var ctx = ResolveContext(entityKey);
            var view = !string.IsNullOrEmpty(viewKey) ? ctx.GetExportView(viewKey) : null;
            var data = LoadFromSqlite(entityKey, view);
            var sheet = CreateSheet(ctx, view);
            RenderInternal(sheet, ctx, data, view);

            // Linked entities
            if (includeLinked)
                RenderLinkedEntities(ctx, view);

            return sheet;
        }

        /// <summary>
        /// Renders entity data from SQLite to an EXISTING worksheet.
        /// Clears all content and formatting before writing.
        /// </summary>
        public void RenderToSheet(string entityKey, Worksheet sheet)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            var ctx = ResolveContext(entityKey);
            var data = LoadFromSqlite(entityKey);
            RenderInternal(sheet, ctx, data);
        }

        /// <summary>
        /// Renders external DataTable to a worksheet using entity metadata for formatting.
        /// Useful for preview, calculated results, or data from external sources.
        /// </summary>
        public Worksheet RenderToSheet(string entityKey, System.Data.DataTable externalData)
        {
            var ctx = ResolveContext(entityKey);
            var data = UnifyFromDataTable(externalData, ctx);
            var sheet = CreateSheet(ctx);
            RenderInternal(sheet, ctx, data);
            return sheet;
        }

        /// <summary>
        /// Renders external row data to a worksheet using entity metadata for formatting.
        /// Useful for CostEngine output, API results, or in-memory computed data.
        /// </summary>
        public Worksheet RenderToSheet(string entityKey, List<Dictionary<string, object>> rows)
        {
            var ctx = ResolveContext(entityKey);
            var data = UnifyFromDictList(rows, ctx);
            var sheet = CreateSheet(ctx);
            RenderInternal(sheet, ctx, data);
            return sheet;
        }

        /// <summary>
        /// Renders to a specific existing sheet with external data.
        /// </summary>
        public void RenderToSheet(string entityKey, Worksheet sheet, System.Data.DataTable externalData)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            var ctx = ResolveContext(entityKey);
            var data = UnifyFromDataTable(externalData, ctx);
            RenderInternal(sheet, ctx, data);
        }

        /// <summary>
        /// Renders to a specific existing sheet with dictionary data.
        /// </summary>
        public void RenderToSheet(string entityKey, Worksheet sheet, List<Dictionary<string, object>> rows)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            var ctx = ResolveContext(entityKey);
            var data = UnifyFromDictList(rows, ctx);
            RenderInternal(sheet, ctx, data);
        }

        /// <summary>
        /// Opens linked entities as additional worksheets.
        /// Reads from ExportView.LinkedViews or EXPORT_CONFIG.LinkedEntities.
        /// </summary>
        private void RenderLinkedEntities(TableMetadataContext ctx, ExportViewEntity view = null)
        {
            // Determine linked entities: view overrides entity config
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
                    var linkedData = LoadFromSqlite(link.EntityKey, linkedView);
                    var linkedSheet = CreateSheet(linkedCtx, linkedView);
                    RenderInternal(linkedSheet, linkedCtx, linkedData, linkedView);

                    _log.LogInfo($"[{ctx.EntityKey}] Linked entity '{link.EntityKey}' rendered.", SourceName);
                }
                catch (Exception ex)
                {
                    _log.LogWarning($"[{ctx.EntityKey}] Failed to render linked '{link.EntityKey}': {ex.Message}", SourceName);
                }
            }
        }

        // ════════════════════════════════════════════════════════════
        // CORE RENDER PIPELINE
        // ════════════════════════════════════════════════════════════

        private void RenderInternal(Worksheet sheet, TableMetadataContext ctx, UnifiedData data, ExportViewEntity view = null)

        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            string entityKey = ctx.EntityKey;

            try
            {
                // Determine visible columns based on user's license tier
                var visibleCols = GetVisibleColumns(ctx, view);

                if (visibleCols.Count == 0)
                {
                    _log.LogWarning($"[{entityKey}] No visible columns for current user tier.", SourceName);
                    return;
                }

                // Disable screen updating for performance
                var app = sheet.Application;
                bool screenUpdating = app.ScreenUpdating;
                bool enableEvents = app.EnableEvents;
                app.ScreenUpdating = false;
                app.EnableEvents = false;

                try
                {
                    // ── Step 1: Clear ──
                    ClearSheet(sheet);

                    // ── Step 2: Sheet-level config ──
                    ApplyTableUxConfig(sheet, ctx);

                    // ── Step 3: Headers ──
                    WriteHeaders(sheet, visibleCols, view);

                    // ── Step 4: Data rows ──
                    int rowsWritten = WriteDataRows(sheet, visibleCols, data);

                    // ── Step 5: Column formatting ──
                    ApplyColumnFormats(sheet, visibleCols, rowsWritten);

                    // ── Step 6: Finishing ──
                    ApplyAutoFilter(sheet, visibleCols.Count, rowsWritten);
                    ApplyValidation(sheet, visibleCols, rowsWritten);
                    ApplyTableSysConfig(sheet, ctx);
                    ApplyFreezePanes(sheet, ctx);
                    ApplyFooter(sheet, ctx, visibleCols.Count, rowsWritten, view);
                    SelectFirstCell(sheet);

                    sw.Stop();
                    _log.LogInfo(
                        $"[{entityKey}] Rendered {rowsWritten} rows × {visibleCols.Count} columns " +
                        $"in {sw.ElapsedMilliseconds}ms.", SourceName);
                }
                finally
                {
                    app.ScreenUpdating = screenUpdating;
                    app.EnableEvents = enableEvents;
                }
            }
            catch (Exception ex)
            {
                _log.LogError($"[{entityKey}] Render failed.", ex, SourceName);
                throw;
            }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 2: SHEET SETUP
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Applies TableUxConfig to the worksheet:
        /// TabColor, Direction, FreezePanes, ZoomLevel, ShowGridlines.
        /// </summary>
        private void ApplyTableUxConfig(Worksheet sheet, TableMetadataContext ctx)
        {
            var def = ctx.Definition;
            if (def == null) return;

            // ── Tab Color ──
            if (def.IsUxResolved && !string.IsNullOrEmpty(def.UX_CONFIG.TabColor))
            {
                try
                {
                    var color = HexToColor(def.UX_CONFIG.TabColor);
                    if (color.HasValue)
                        sheet.Tab.Color = ColorTranslator.ToOle(color.Value);
                }
                catch (Exception ex)
                {
                    _log.LogWarning($"[{ctx.EntityKey}] Failed to set TabColor: {ex.Message}", SourceName);
                }
            }

            // ── Direction (RTL/LTR) ──
            if (def.IsUxResolved && !string.IsNullOrEmpty(def.UX_CONFIG.Direction))
            {
                try
                {
                    bool isRtl = string.Equals(def.UX_CONFIG.Direction, "RTL", StringComparison.OrdinalIgnoreCase);
                    sheet.DisplayRightToLeft = isRtl;
                }
                catch (Exception ex)
                {
                    _log.LogWarning($"[{ctx.EntityKey}] Failed to set Direction: {ex.Message}", SourceName);
                }
            }

            // ── Zoom Level ──
            if (def.IsUxResolved && def.UX_CONFIG.ZoomLevel.HasValue)
            {
                try
                {
                    int zoom = Math.Max(10, Math.Min(400, def.UX_CONFIG.ZoomLevel.Value));
                    // Zoom can only be set on the active sheet
                    sheet.Activate();
                    sheet.Application.ActiveWindow.Zoom = zoom;
                }
                catch (Exception ex)
                {
                    _log.LogWarning($"[{ctx.EntityKey}] Failed to set ZoomLevel: {ex.Message}", SourceName);
                }
            }

            // ── Show Gridlines ──
            if (def.IsUxResolved && def.UX_CONFIG.ShowGridlines.HasValue)
            {
                try
                {
                    sheet.Activate();
                    sheet.Application.ActiveWindow.DisplayGridlines = def.UX_CONFIG.ShowGridlines.Value;
                }
                catch (Exception ex)
                {
                    _log.LogWarning($"[{ctx.EntityKey}] Failed to set Gridlines: {ex.Message}", SourceName);
                }
            }

            // ── Freeze Panes ──
            // Must be applied AFTER data is written and AFTER Zoom (Excel quirk)
            // Called separately in finishing step
        }

        /// <summary>
        /// Applies TableSysConfig: sheet protection based on AllowEdit.
        /// Called after all data and formatting is written.
        /// </summary>
        private void ApplyTableSysConfig(Worksheet sheet, TableMetadataContext ctx)
        {
            var def = ctx.Definition;
            if (def == null || !def.IsSysResolved) return;

            // ── Protection ──
            if (def.SYS_CONFIG.AllowEdit == false)
            {
                try
                {
                    sheet.Protect(
                        Type.Missing,          // password
                        true,                  // DrawingObjects
                        true,                  // Contents
                        Type.Missing,          // Scenarios
                        Type.Missing,          // UserInterfaceOnly
                        Type.Missing, Type.Missing, Type.Missing, Type.Missing,
                        Type.Missing, Type.Missing, Type.Missing, Type.Missing,
                        true,                  // AllowSorting
                        true,                  // AllowFiltering
                        Type.Missing           // AllowUsingPivotTables
                    );
                    _log.LogDebug($"[{ctx.EntityKey}] Sheet protected (AllowEdit=false).", SourceName);
                }
                catch (Exception ex)
                {
                    _log.LogWarning($"[{ctx.EntityKey}] Failed to protect sheet: {ex.Message}", SourceName);
                }
            }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 3: HEADER ROW
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Writes DISPLAY_HEADER for each visible column in row 1.
        /// Applies: bold, background color, borders, alignment.
        /// </summary>
        private void WriteHeaders(Worksheet sheet, List<SchemaRuleEntity> columns, ExportViewEntity view = null)
        {
            for (int i = 0; i < columns.Count; i++)
            {
                var col = columns[i];
                var cell = (Range)sheet.Cells[1, i + 1];

                // Header text
                // Apply alias from ExportView if available, otherwise use DISPLAY_HEADER
                string header = view != null ? view.GetColumnAlias(col.ATTRIBUTE_KEY) : null;
                cell.Value2 = header ?? col.DISPLAY_HEADER ?? col.ATTRIBUTE_KEY;
                cell.Font.Bold = true;
                cell.Font.Size = 10;

                // Header background color
                if (col.IsUxResolved && !string.IsNullOrEmpty(col.UX_CONFIG.HeaderColor))
                {
                    var color = HexToColor(col.UX_CONFIG.HeaderColor);
                    if (color.HasValue)
                    {
                        cell.Interior.Color = ColorTranslator.ToOle(color.Value);
                        // Auto text color: white on dark backgrounds, black on light
                        int brightness = (color.Value.R + color.Value.G + color.Value.B) / 3;
                        cell.Font.Color = ColorTranslator.ToOle(brightness < 140 ? Color.White : Color.Black);
                    }
                }
                else
                {
                    // Default header style: light gray background
                    cell.Interior.Color = ColorTranslator.ToOle(Color.FromArgb(242, 242, 242));
                }

                // Header alignment
                if (col.IsUxResolved && !string.IsNullOrEmpty(col.UX_CONFIG.Align))
                    cell.HorizontalAlignment = GetAlignHorizontal(col.UX_CONFIG.Align);
                else
                    cell.HorizontalAlignment = XlAlign.xlHAlignCenter;

                // Bottom border
                cell.Borders[XlBordersIndex.xlEdgeBottom].LineStyle = XlLineStyle.xlContinuous;
                cell.Borders[XlBordersIndex.xlEdgeBottom].Weight = XlBorderWeight.xlMedium;
                cell.Borders[XlBordersIndex.xlEdgeBottom].Color = ColorTranslator.ToOle(Color.FromArgb(180, 180, 180));
            }

            // Set row height
            ((Range)sheet.Rows[1]).RowHeight = 22;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 4: DATA ROWS
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Writes data rows starting from row 2.
        /// Uses bulk write via 2D array for performance.
        /// Returns number of rows written.
        /// </summary>
        private int WriteDataRows(Worksheet sheet, List<SchemaRuleEntity> columns, UnifiedData data)
        {
            if (data.RowCount == 0) return 0;

            int rowCount = data.RowCount;
            int colCount = columns.Count;

            // Build 2D array for bulk write (much faster than cell-by-cell)
            var values = new object[rowCount, colCount];

            for (int r = 0; r < rowCount; r++)
            {
                for (int c = 0; c < colCount; c++)
                {
                    string colKey = columns[c].ATTRIBUTE_KEY;
                    object val = data.GetValue(r, colKey);

                    // Format value for Excel display
                    values[r, c] = FormatCellValue(val, columns[c]);
                }
            }

            // Bulk write to Excel (one interop call)
            var startCell = (Range)sheet.Cells[2, 1];
            var endCell = (Range)sheet.Cells[rowCount + 1, colCount];
            var range = sheet.Range[startCell, endCell];
            range.Value2 = values;

            // Zebra striping for readability
            for (int r = 0; r < rowCount; r++)
            {
                if (r % 2 == 1)
                {
                    var rowRange = sheet.Range[
                        (Range)sheet.Cells[r + 2, 1],
                        (Range)sheet.Cells[r + 2, colCount]];
                    rowRange.Interior.Color = ColorTranslator.ToOle(Color.FromArgb(248, 248, 252));
                }
            }

            return rowCount;
        }

        /// <summary>
        /// Formats a value for Excel display based on column data type.
        /// Returns the value as-is or converted for proper Excel handling.
        /// </summary>
        private static object FormatCellValue(object val, SchemaRuleEntity col)
        {
            if (val == null || val == DBNull.Value) return null;

            // Boolean → display as readable text
            if (col.DATA_TYPE == ColumnDataType.BOOL)
            {
                string s = val.ToString().Trim();
                if (s == "1" || string.Equals(s, "true", StringComparison.OrdinalIgnoreCase)) return "Yes";
                if (s == "0" || string.Equals(s, "false", StringComparison.OrdinalIgnoreCase)) return "No";
                return s;
            }

            return val;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 5: FINISHING
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Applies column-level formatting: Width, Format, Align, WrapText.
        /// Applied to the entire column (header + data) for consistency.
        /// </summary>
        private void ApplyColumnFormats(Worksheet sheet, List<SchemaRuleEntity> columns, int rowCount)
        {
            for (int i = 0; i < columns.Count; i++)
            {
                var col = columns[i];
                int excelCol = i + 1;
                var colRange = sheet.Range[
                    (Range)sheet.Cells[2, excelCol],
                    (Range)sheet.Cells[rowCount + 1, excelCol]];

                // ── Width ──
                if (col.IsUxResolved && col.UX_CONFIG.Width.HasValue)
                    ((Range)sheet.Columns[excelCol]).ColumnWidth = col.UX_CONFIG.Width.Value;
                else
                {
                    // Default widths by data type
                    switch (col.DATA_TYPE)
                    {
                        case ColumnDataType.DECIMAL:
                        case ColumnDataType.PERCENTAGE:
                            ((Range)sheet.Columns[excelCol]).ColumnWidth = 14;
                            break;
                        case ColumnDataType.INT:
                            ((Range)sheet.Columns[excelCol]).ColumnWidth = 10;
                            break;
                        case ColumnDataType.BOOL:
                            ((Range)sheet.Columns[excelCol]).ColumnWidth = 8;
                            break;
                        case ColumnDataType.DATE:
                            ((Range)sheet.Columns[excelCol]).ColumnWidth = 12;
                            break;
                        default:
                            ((Range)sheet.Columns[excelCol]).ColumnWidth = 16;
                            break;
                    }
                }

                // ── Format ──
                if (col.IsUxResolved && !string.IsNullOrEmpty(col.UX_CONFIG.Format))
                    colRange.NumberFormat = col.UX_CONFIG.Format;
                else
                {
                    // Default formats by data type
                    switch (col.DATA_TYPE)
                    {
                        case ColumnDataType.DECIMAL:
                            colRange.NumberFormat = "#,##0.00";
                            break;
                        case ColumnDataType.PERCENTAGE:
                            colRange.NumberFormat = "0.00%";
                            break;
                        case ColumnDataType.INT:
                            colRange.NumberFormat = "#,##0";
                            break;
                        case ColumnDataType.DATE:
                            colRange.NumberFormat = "dd/MM/yyyy";
                            break;
                        case ColumnDataType.TEXT:
                            colRange.NumberFormat = "@";
                            break;
                    }
                }

                // ── Alignment ──
                if (col.IsUxResolved && !string.IsNullOrEmpty(col.UX_CONFIG.Align))
                    colRange.HorizontalAlignment = GetAlignHorizontal(col.UX_CONFIG.Align);
                else
                {
                    // Default alignment by data type
                    switch (col.DATA_TYPE)
                    {
                        case ColumnDataType.DECIMAL:
                        case ColumnDataType.PERCENTAGE:
                        case ColumnDataType.INT:
                            colRange.HorizontalAlignment = XlAlign.xlHAlignRight;
                            break;
                        case ColumnDataType.BOOL:
                            colRange.HorizontalAlignment = XlAlign.xlHAlignCenter;
                            break;
                        default:
                            colRange.HorizontalAlignment = XlAlign.xlHAlignLeft;
                            break;
                    }
                }

                // ── Wrap Text ──
                if (col.IsUxResolved && col.UX_CONFIG.WrapText == true)
                    colRange.WrapText = true;
            }
        }

        /// <summary>
        /// Applies AutoFilter to the header row.
        /// </summary>
        private void ApplyAutoFilter(Worksheet sheet, int colCount, int rowCount)
        {
            if (rowCount == 0 || colCount == 0) return;

            try
            {
                var headerRange = sheet.Range[
                    (Range)sheet.Cells[1, 1],
                    (Range)sheet.Cells[rowCount + 1, colCount]];
                headerRange.AutoFilter(1, Type.Missing, XlAutoFilterOperator.xlAnd, Type.Missing, true);
            }
            catch (Exception ex)
            {
                _log.LogWarning($"Failed to apply AutoFilter: {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Applies data validation from ColumnLogicConfig: Min/Max constraints, LookupRef dropdowns.
        /// </summary>
        private void ApplyValidation(Worksheet sheet, List<SchemaRuleEntity> columns, int rowCount)
        {
            if (rowCount == 0) return;

            for (int i = 0; i < columns.Count; i++)
            {
                var col = columns[i];
                if (!col.IsLogicResolved) continue;
                var logic = col.LOGIC_CONFIG;
                int excelCol = i + 1;

                var dataRange = sheet.Range[
                    (Range)sheet.Cells[2, excelCol],
                    (Range)sheet.Cells[rowCount + 1, excelCol]];

                // ── Min/Max validation ──
                if (logic.Min.HasValue || logic.Max.HasValue)
                {
                    try
                    {
                        decimal min = logic.Min ?? decimal.MinValue;
                        decimal max = logic.Max ?? decimal.MaxValue;

                        dataRange.Validation.Delete();
                        dataRange.Validation.Add(
                            XlDVType.xlValidateDecimal,
                            XlDVAlertStyle.xlValidAlertWarning,
                            XlFormatConditionOperator.xlBetween,
                            min.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            max.ToString(System.Globalization.CultureInfo.InvariantCulture));
                        dataRange.Validation.ErrorMessage = $"Value must be between {min} and {max}.";
                        dataRange.Validation.ErrorTitle = col.ATTRIBUTE_KEY;
                    }
                    catch (Exception ex)
                    {
                        _log.LogWarning($"Failed to add validation for '{col.ATTRIBUTE_KEY}': {ex.Message}", SourceName);
                    }
                }

                // ── LookupRef dropdown ──
                // Future: when REF tables are loaded, create a dropdown from referenced values
                // if (!string.IsNullOrEmpty(logic.LookupRef))
                // {
                //     var refValues = LoadLookupValues(logic.LookupRef);
                //     dataRange.Validation.Add(XlDVType.xlValidateList, Formula1: string.Join(",", refValues));
                // }
            }
        }

        /// <summary>
        /// Applies FreezePanes after all content is written.
        /// Must be called last because Zoom changes can reset freeze.
        /// </summary>
        private void ApplyFreezePanes(Worksheet sheet, TableMetadataContext ctx)
        {
            var def = ctx.Definition;
            if (def == null || !def.IsUxResolved) return;

            string freeze = def.UX_CONFIG.FreezePanes;
            if (string.IsNullOrEmpty(freeze)) return;

            try
            {
                sheet.Activate();
                // Unfreeze first
                sheet.Application.ActiveWindow.FreezePanes = false;

                // Select the freeze cell
                var freezeCell = (Range)sheet.Range[freeze];
                freezeCell.Select();
                sheet.Application.ActiveWindow.FreezePanes = true;
            }
            catch (Exception ex)
            {
                _log.LogWarning($"[{ctx.EntityKey}] Failed to freeze panes at '{freeze}': {ex.Message}", SourceName);
            }
        }
        /// <summary>
        /// Writes footer text below the data table.
        /// Source: ExportView.FOOTER_TEXT or EXPORT_CONFIG.FooterText
        /// </summary>
        private void ApplyFooter(Worksheet sheet, TableMetadataContext ctx, int colCount, int rowsWritten, ExportViewEntity view = null)
        {
            // Determine footer text: view overrides entity
            string footerText = view?.FOOTER_TEXT ?? ctx.Definition?.EXPORT_CONFIG?.FooterText;
            if (string.IsNullOrEmpty(footerText)) return;

            string footerStyle = ctx.Definition?.EXPORT_CONFIG?.FooterStyle ?? "Note";

            try
            {
                int footerRow = rowsWritten + 3; // skip one blank row after data

                // Merge footer cells across all columns
                var footerRange = sheet.Range[
                    (Range)sheet.Cells[footerRow, 1],
                    (Range)sheet.Cells[footerRow, Math.Max(colCount, 1)]];
                footerRange.Merge();
                footerRange.Value2 = footerText;
                footerRange.Font.Size = 9;

                // Style based on FooterStyle
                switch (footerStyle.ToUpperInvariant())
                {
                    case "NOTE":
                        footerRange.Font.Italic = true;
                        footerRange.Font.Color = ColorTranslator.ToOle(Color.Gray);
                        break;
                    case "SOURCE":
                        footerRange.Font.Size = 8;
                        footerRange.Font.Color = ColorTranslator.ToOle(Color.FromArgb(100, 100, 100));
                        break;
                    case "WARNING":
                        footerRange.Font.Bold = true;
                        footerRange.Font.Color = ColorTranslator.ToOle(Color.FromArgb(200, 100, 0));
                        break;
                    case "MARKETING":
                        footerRange.Font.Bold = true;
                        footerRange.Font.Color = ColorTranslator.ToOle(Color.FromArgb(0, 102, 153));
                        break;
                }
            }
            catch (Exception ex)
            {
                _log.LogWarning($"[{ctx.EntityKey}] Failed to write footer: {ex.Message}", SourceName);
            }
        }
        /// <summary>
        /// Moves cursor to cell A1 for clean presentation.
        /// </summary>
        private static void SelectFirstCell(Worksheet sheet)
        {
            try
            {
                sheet.Activate();
                ((Range)sheet.Cells[1, 1]).Select();
            }
            catch { }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 6: HELPERS
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Gets the visible columns for the current user's license tier.
        /// IS_VISIBLE=false columns are only shown for Admin tier.
        /// Ordered by ORDINAL_POS.
        /// </summary>
        private List<SchemaRuleEntity> GetVisibleColumns(TableMetadataContext ctx, ExportViewEntity view = null)
        {
            if (!ctx.HasColumns) return new List<SchemaRuleEntity>();

            bool isAdmin = SecurityContext.GetCurrentTier() == LicenseTier.Admin;

            var cols = ctx.Columns
                .Where(c => c.IS_VISIBLE || isAdmin)
                .Where(c => !c.IS_VIRTUAL)
                .OrderBy(c => c.ORDINAL_POS)
                .ToList();

            // Filter by ExportView columns if specified
            if (view != null && !view.ShowAllColumns && view.ColumnList != null)
            {
                var allowed = new HashSet<string>(view.ColumnList, StringComparer.OrdinalIgnoreCase);
                cols = cols.Where(c => allowed.Contains(c.ATTRIBUTE_KEY)).ToList();
            }

            return cols;
        }
        /// <summary>
        /// Resolves entity key to TableMetadataContext.
        /// Throws if not found.
        /// </summary>
        private TableMetadataContext ResolveContext(string entityKey)
        {
            if (string.IsNullOrWhiteSpace(entityKey))
                throw new ArgumentNullException(nameof(entityKey));

            var ctx = _registry.Get(entityKey);
            if (ctx == null)
                throw new InvalidOperationException($"Entity '{entityKey}' not found in MetadataRegistry.");

            return ctx;
        }

        /// <summary>
        /// Loads entity data from SQLite.
        /// </summary>
        private UnifiedData LoadFromSqlite(string entityKey, ExportViewEntity view = null)
        {
            try
            {
                var sql = $"SELECT * FROM [{entityKey}]";

                if (view != null)
                {
                    if (view.HasFilter)
                        sql += $" WHERE {view.WHERE_FILTER}";
                    if (view.HasSortBy)
                        sql += $" ORDER BY {view.SORT_BY}";
                }

                var dt = _db.ExecuteDataTable(sql);
                if (dt == null) return UnifiedData.Empty;
                return new UnifiedData(dt);
            }
            catch (Exception ex)
            {
                _log.LogWarning($"[{entityKey}] Failed to load data from SQLite: {ex.Message}", SourceName);
                return UnifiedData.Empty;
            }
        }
        /// <summary>
        /// Converts external DataTable to UnifiedData, mapping columns by ATTRIBUTE_KEY.
        /// </summary>
        private static UnifiedData UnifyFromDataTable(System.Data.DataTable dt, TableMetadataContext ctx)
        {
            if (dt == null || dt.Rows.Count == 0) return UnifiedData.Empty;
            return new UnifiedData(dt);
        }

        /// <summary>
        /// Converts external Dictionary list to UnifiedData.
        /// </summary>
        private static UnifiedData UnifyFromDictList(List<Dictionary<string, object>> rows, TableMetadataContext ctx)
        {
            if (rows == null || rows.Count == 0) return UnifiedData.Empty;
            return new UnifiedData(rows);
        }

        /// <summary>
        /// Clears all content, formatting, and filters from the sheet.
        /// </summary>
        private static void ClearSheet(Worksheet sheet)
        {
            try
            {
                // Remove AutoFilter if active
                if (sheet.AutoFilterMode)
                    sheet.AutoFilterMode = false;

                // Remove protection if active
                try { sheet.Unprotect(); } catch { }

                // Clear all content and formatting
                sheet.Cells.Clear();
                sheet.Cells.Interior.ColorIndex = XlColorIndex.xlColorIndexNone;
                sheet.Cells.Font.Color = ColorTranslator.ToOle(Color.Black);
            }
            catch { }
        }

        /// <summary>
        /// Creates a new worksheet with the entity's display name.
        /// If a sheet with that name exists, generates a unique name.
        /// </summary>
        private Worksheet CreateSheet(TableMetadataContext ctx, ExportViewEntity view = null)

        {
            var app = Globals.ThisAddIn.Application;
            var wb = app.ActiveWorkbook;

            string baseName = view?.EffectiveLabel ?? ctx.Definition?.DISPLAY_NAME ?? ctx.EntityKey;
            // Excel sheet names: max 31 chars, no special characters
            baseName = SanitizeSheetName(baseName);

            string name = baseName;
            int suffix = 1;
            while (SheetExists(wb, name))
            {
                name = baseName.Length > 27 ? baseName.Substring(0, 27) + $" ({suffix})" : $"{baseName} ({suffix})";
                suffix++;
            }

            var sheet = (Worksheet)wb.Worksheets.Add(After: wb.Sheets[wb.Sheets.Count]);
            sheet.Name = name;
            return sheet;
        }

        /// <summary>
        /// Checks if a sheet with the given name exists.
        /// </summary>
        private static bool SheetExists(Workbook wb, string name)
        {
            foreach (Worksheet s in wb.Worksheets)
                if (string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        /// <summary>
        /// Sanitizes a string for use as an Excel sheet name.
        /// Removes invalid characters and trims to 31 characters.
        /// </summary>
        private static string SanitizeSheetName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Sheet";
            char[] invalid = { '\\', '/', '*', '[', ']', ':', '?' };
            foreach (var c in invalid) name = name.Replace(c, '_');
            if (name.Length > 31) name = name.Substring(0, 31);
            return name.Trim();
        }

        /// <summary>
        /// Converts "#RRGGBB" hex string to System.Drawing.Color.
        /// Returns null if parse fails.
        /// </summary>
        private static Color? HexToColor(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex)) return null;
            hex = hex.TrimStart('#');
            if (hex.Length != 6) return null;

            try
            {
                int r = Convert.ToInt32(hex.Substring(0, 2), 16);
                int g = Convert.ToInt32(hex.Substring(2, 2), 16);
                int b = Convert.ToInt32(hex.Substring(4, 2), 16);
                return Color.FromArgb(r, g, b);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Converts alignment string to Excel horizontal alignment.
        /// </summary>
        private static XlAlign GetAlignHorizontal(string align)
        {
            if (string.IsNullOrWhiteSpace(align)) return XlAlign.xlHAlignGeneral;

            switch (align.Trim().ToUpperInvariant())
            {
                case "LEFT": return XlAlign.xlHAlignLeft;
                case "RIGHT": return XlAlign.xlHAlignRight;
                case "CENTER": return XlAlign.xlHAlignCenter;
                case "JUSTIFY": return XlAlign.xlHAlignJustify;
                default: return XlAlign.xlHAlignGeneral;
            }
        }

        // ════════════════════════════════════════════════════════════
        // UNIFIED DATA — abstraction over multiple data sources
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Abstraction that unifies DataTable and List&lt;Dictionary&gt; access patterns.
        /// Allows ExportService to work with any data source without caring about format.
        /// </summary>
        private sealed class UnifiedData
        {
            private readonly System.Data.DataTable _table;
            private readonly List<Dictionary<string, object>> _rows;

            public int RowCount => _table?.Rows.Count ?? _rows?.Count ?? 0;
            public static UnifiedData Empty => new UnifiedData();

            private UnifiedData() { }

            public UnifiedData(System.Data.DataTable dt)
            {
                _table = dt ?? throw new ArgumentNullException(nameof(dt));
            }

            public UnifiedData(List<Dictionary<string, object>> rows)
            {
                _rows = rows ?? throw new ArgumentNullException(nameof(rows));
            }

            /// <summary>
            /// Gets a cell value by row index and column key.
            /// Returns null if not found.
            /// </summary>
            public object GetValue(int rowIndex, string columnKey)
            {
                if (_table != null)
                {
                    if (rowIndex >= _table.Rows.Count) return null;
                    if (!_table.Columns.Contains(columnKey)) return null;
                    var val = _table.Rows[rowIndex][columnKey];
                    return val == DBNull.Value ? null : val;
                }

                if (_rows != null)
                {
                    if (rowIndex >= _rows.Count) return null;
                    var row = _rows[rowIndex];
                    if (row == null) return null;
                    // Case-insensitive lookup
                    foreach (var kv in row)
                        if (string.Equals(kv.Key, columnKey, StringComparison.OrdinalIgnoreCase))
                            return kv.Value == DBNull.Value ? null : kv.Value;
                    return null;
                }

                return null;
            }
        }
    }
}