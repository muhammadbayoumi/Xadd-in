/* ========================================================================================================
 * FILE: DataExplorerPanel.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * Data Explorer tab — browse local SQLite tables, preview rows, export to Excel.
 *
 * FEATURES:
 *   - Dropdown to select any data table
 *   - DataGridView with first N rows (configurable, default 200)
 *   - Info bar: row count, column count, table size
 *   - Export selected table to a new Excel worksheet
 *   - Async loading — never blocks Excel
 *   - Uses SystemColors for native look
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.Interop;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.UI;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.UI.TaskPane.Views
{
    public sealed class DataExplorerPanel : UserControl, IActivatable
    {
        private const int PreviewLimit = 200;

        private readonly LocalDbManager _db;
        private readonly ILoggerService _logger;

        // ── Controls ──
        private readonly ComboBox _cmbTable;
        private readonly Label _lblInfo;
        private readonly DataGridView _grid;
        private readonly Button _btnExport;
        private readonly Label _spinner;
        private readonly Panel _contentPanel;

        private readonly Panel _pnlFooter;
        private readonly Label _lblFooter;
        private readonly Excel.Application _excelApp;


        private bool _loading;
        private bool _firstRun = true;
        private string _currentTable;

        // ════════════════════════════════════════════════════════════
        // CONSTRUCTOR
        // ════════════════════════════════════════════════════════════

        public DataExplorerPanel(LocalDbManager db, ILoggerService logger, Excel.Application excelApp)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _logger = logger;
            _excelApp = excelApp ?? throw new ArgumentNullException(nameof(excelApp));

            Dock = DockStyle.Fill;
            BackColor = SystemColors.Window;

            // ── Toolbar ──
            var toolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 62,
                Padding = new Padding(12, 8, 12, 4),
                BackColor = SystemColors.Window
            };

            // Row 1: Table selector
            toolbar.Controls.Add(CreateLabel("Table:", 12, 8));

            _cmbTable = new ComboBox
            {
                Location = new Point(54, 5),
                Width = 220,
                Height = 23,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = SystemFonts.MessageBoxFont,
                FlatStyle = FlatStyle.System
            };
            _cmbTable.SelectedIndexChanged += async (s, e) => await LoadTableAsync();
            toolbar.Controls.Add(_cmbTable);

            // Row 2: Info (Clean format)
            _lblInfo = new Label
            {
                Location = new Point(12, 36),
                Size = new Size(350, 18),
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = SystemColors.GrayText,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = "Select a table to view its data..."
            };
            toolbar.Controls.Add(_lblInfo);


            _btnExport = new Button
            {
                Text = "Export to Sheet",
                Location = new Point(285, 4),
                Width = 115,
                Height = 25,
                FlatStyle = FlatStyle.Standard,
                Cursor = Cursors.Hand,
                Enabled = false
            };
            
            _btnExport.Click += OnExportClick;
            toolbar.Controls.Add(_btnExport);

            // ── Spinner ──
            _spinner = new Label
            {
                Text = "●  Loading...",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 11f),
                ForeColor = SystemColors.Highlight,
                Visible = false
            };

            // ── Grid ──
            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToResizeRows = false,
                AllowUserToOrderColumns = true,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                MultiSelect = false,
                RowHeadersVisible = true,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.None,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells,
                ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText,
                EnableHeadersVisualStyles = false
            };

            // Header style
            _grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = SystemColors.ControlLight,
                ForeColor = SystemColors.ControlText,
                Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Bold),
                SelectionBackColor = SystemColors.ControlLight,
                SelectionForeColor = SystemColors.ControlText,
                Padding = new Padding(4, 0, 4, 0)
            };
            _grid.ColumnHeadersHeight = 28;

            // Cell style
            _grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = SystemColors.Window,
                ForeColor = SystemColors.ControlText,
                Font = SystemFonts.MessageBoxFont,
                SelectionBackColor = SystemColors.Highlight,
                SelectionForeColor = SystemColors.HighlightText,
                Padding = new Padding(3, 0, 3, 0)
            };
            _grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = SystemColors.ControlLightLight
            };
            _grid.RowTemplate.Height = 22;
            _grid.RowHeadersWidth = 40;

            // ── Content wrapper ──
            _contentPanel = new Panel { Dock = DockStyle.Fill };
            _contentPanel.Controls.Add(_grid);

            // ── Info bar (bottom) ──
            _pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 50,
                Padding = new Padding(12, 4, 12, 4),
                BackColor = SystemColors.Window
            };
            _lblFooter = new Label
            {
                Dock = DockStyle.Fill,
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 8f),
                ForeColor = SystemColors.GrayText,
                TextAlign = ContentAlignment.TopLeft,
                Text = ""
            };
            _pnlFooter.Controls.Add(_lblFooter);
            Controls.Add(_contentPanel);
            Controls.Add(_pnlFooter);
            Controls.Add(_spinner);
            Controls.Add(toolbar);
        }

        // ════════════════════════════════════════════════════════════
        // IActivatable
        // ════════════════════════════════════════════════════════════

        public async void OnActivated()
        {
            if (_firstRun)
            {
                _firstRun = false;
                await LoadTableListAsync();
            }
        }

        // ════════════════════════════════════════════════════════════
        // LOAD TABLE LIST (async)
        // ════════════════════════════════════════════════════════════

        private async Task LoadTableListAsync()
        {
            bool loadFailed = false;
            var tables = await Task.Run(() =>
            {
                try
                {
                    return _db.GetTableNames()
                        .Where(t => !t.StartsWith("_SYS_") && !t.StartsWith("sqlite_"))
                        .OrderBy(t => t)
                        .ToList();
                }
                catch (Exception ex)
                {
                    // Never swallow silently — log so a real DB error is not mistaken for an empty DB.
                    loadFailed = true;
                    _logger?.LogError("DataExplorer: failed to load table list.", ex, "DataExplorer");
                    return new List<string>();
                }
            });

            Action updateUi = () =>
            {
                _cmbTable.Items.Clear();
                foreach (var t in tables)
                    _cmbTable.Items.Add(t);

                if (_cmbTable.Items.Count > 0)
                    _cmbTable.SelectedIndex = 0;
                else
                    _lblInfo.Text = loadFailed
                        ? "Could not load tables — see the log for details."
                        : "No data tables found.";
            };

            if (InvokeRequired) BeginInvoke(updateUi);
            else updateUi();
        }

        // ════════════════════════════════════════════════════════════
        // LOAD TABLE DATA (async)
        // ════════════════════════════════════════════════════════════

        private async Task LoadTableAsync()
        {
            if (_loading) return;
            string tableName = _cmbTable.SelectedItem?.ToString();
            if (string.IsNullOrEmpty(tableName)) return;

            _loading = true;
            _currentTable = tableName;
            ShowSpinner(true);

            var result = await Task.Run(() => QueryTable(tableName));

            Action updateUi = () =>
            {
                // Safety: never bind a null DataTable (would crash the grid).
                if (result.Data == null)
                {
                    result.Data = new DataTable();
                }

                _grid.DataSource = null;
                _grid.DataSource = result.Data;

                // Auto-size efficiently for large data
                foreach (DataGridViewColumn col in _grid.Columns)
                {
                    col.AutoSizeMode = DataGridViewAutoSizeColumnMode.DisplayedCells;
                    if (col.Width > 200) col.Width = 200;
                    col.MinimumWidth = 50;
                }

                // Info bar text.
                if (result.TotalRows == 0)
                {
                    _lblInfo.Text = "Table is empty. No data to display.";
                    _lblInfo.ForeColor = Color.IndianRed;
                }
                else
                {
                    // Total rows exceed the previewed rows (PreviewLimit)?
                    if (result.TotalRows > result.Data.Rows.Count)
                    {
                        _lblInfo.Text = $"Total Rows: {result.TotalRows:N0} (Showing first {result.Data.Rows.Count})   |   Columns: {result.Data.Columns.Count}";
                    }
                    else
                    {
                        _lblInfo.Text = $"Total Rows: {result.TotalRows:N0}   |   Columns: {result.Data.Columns.Count}";
                    }

                    _lblInfo.ForeColor = SystemColors.GrayText;
                }

                _btnExport.Enabled = result.Data.Rows.Count > 0;
                // Footer info from sync state
                try
                {
                    var syncState = _db.GetSyncState(tableName);
                    if (syncState != null)
                    {
                        var parts = new List<string>();
                        if (!string.IsNullOrEmpty(syncState.SourceVersion))
                            parts.Add($"Version: {syncState.SourceVersion}");
                        if (!string.IsNullOrEmpty(syncState.SourceRegion))
                            parts.Add($"Region: {syncState.SourceRegion}");
                        if (syncState.SyncedAt.HasValue)
                            parts.Add($"Synced: {syncState.SyncedAt.Value.ToLocalTime():dd MMM, HH:mm}");
                        if (!string.IsNullOrEmpty(syncState.UserTier))
                            parts.Add($"Tier: {syncState.UserTier}");
                        _lblFooter.Text = string.Join("  ·  ", parts);
                    }
                    else
                    {
                        _lblFooter.Text = "No sync record available.";
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning($"DataExplorer: failed to read sync state for '{tableName}': {ex.Message}", "DataExplorer");
                    _lblFooter.Text = "";
                }


                ShowSpinner(false);
                _loading = false;
            };

            if (InvokeRequired) BeginInvoke(updateUi);
            else updateUi();
        }

        private TableResult QueryTable(string tableName)
        {
            var result = new TableResult();
            try
            {
                // Total count
                var countObj = _db.ExecuteScalar($"SELECT COUNT(*) FROM [{tableName}];");
                result.TotalRows = countObj != null ? Convert.ToInt64(countObj) : 0;

                // Preview data
                result.Data = _db.ExecuteDataTable(
                    $"SELECT * FROM [{tableName}] LIMIT {PreviewLimit};");
                StripProvenance(result.Data);
            }
            catch (Exception ex)
            {
                _logger?.LogError($"DataExplorer: Failed to query '{tableName}'.", ex, "DataExplorer");
                result.Data = new DataTable();
            }
            return result;
        }

        // Defect #8: the hidden row-provenance column (_SRC) is bookkeeping, never user data — drop it
        // from any SELECT * result before it is previewed or exported. No-op on tables without it.
        private static void StripProvenance(DataTable dt)
        {
            if (dt != null && dt.Columns.Contains(LocalDbManager.ProvenanceColumn))
                dt.Columns.Remove(LocalDbManager.ProvenanceColumn);
        }

        private void ShowSpinner(bool show)
        {
            Action act = () =>
            {
                _spinner.Visible = show;
                _contentPanel.Visible = !show;
            };
            if (InvokeRequired) BeginInvoke(act);
            else act();
        }

        // ════════════════════════════════════════════════════════════
        // EXPORT TO EXCEL SHEET
        // ════════════════════════════════════════════════════════════

        private async void OnExportClick(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_currentTable)) return;

            // Same proactive guard as the metadata export path: a structure-protected workbook cannot take
            // a new sheet, so warn (via the shared dialog infrastructure) before loading the data.
            if (WorksheetRenderer.IsStructureProtected(_excelApp?.ActiveWorkbook))
            {
                DialogHelper.ShowWarning(WorksheetRenderer.ProtectedWorkbookMessage, "Export");
                return;
            }

            _btnExport.Enabled = false;
            _btnExport.Text = "Exporting...";

            try
            {
                var fullData = await Task.Run(() =>
                    _db.ExecuteDataTable($"SELECT * FROM [{_currentTable}];"));
                StripProvenance(fullData);

                if (fullData == null || fullData.Rows.Count == 0)
                {
                    DialogHelper.ShowInfo("No data to export.", "Export");
                    return;
                }

                // COM must run on UI thread
                Action doExport = () =>
                {
                    ExportToExcel(fullData, _currentTable);
                    _logger?.LogInfo($"DataExplorer: Exported '{_currentTable}' ({fullData.Rows.Count} rows).", "DataExplorer");
                };

                if (InvokeRequired)
                    Invoke(doExport);
                else
                    doExport();
            }
            catch (Exception ex)
            {
                _logger?.LogError($"DataExplorer: Export failed for '{_currentTable}'.", ex, "DataExplorer");
                DialogHelper.ShowError($"Failed to export '{_currentTable}'.\n\nDetails: {ex.Message}", "Export Failed");
            }
            finally
            {
                Action reset = () =>
                {
                    _btnExport.Text = "Export to Sheet";
                    _btnExport.Enabled = true;
                };
                if (InvokeRequired) BeginInvoke(reset);
                else reset();
            }
        }
        private void ExportToExcel(DataTable data, string tableName)
        {
            if (_excelApp == null) return;

            Excel.Workbook wb = _excelApp.ActiveWorkbook;
            if (wb == null)
            {
                DialogHelper.ShowWarning("No active workbook.", "Export");
                return;
            }

            int rowCount = data.Rows.Count;
            int colCount = data.Columns.Count;
            if (colCount == 0)
            {
                DialogHelper.ShowInfo("Table has no columns to export.", "Export");
                return;
            }

            // Build the raw header + value arrays (no metadata formatting — this is the developer path).
            var headers = new string[colCount];
            for (int c = 0; c < colCount; c++)
                headers[c] = data.Columns[c].ColumnName;

            var values = new object[rowCount, colCount];
            for (int r = 0; r < rowCount; r++)
                for (int c = 0; c < colCount; c++)
                {
                    object v = data.Rows[r][c];
                    values[r, c] = v == DBNull.Value ? null : v;
                }

            string sheetName = WorksheetRenderer.SanitizeSheetName(tableName);

            // All Excel interop, COM release, and app-state save/restore now live in the shared
            // WorksheetRenderer — the developer path no longer hand-rolls (and leaks) its own interop.
            using (WorksheetRenderer.BeginFastWrite(_excelApp))
            {
                Excel.Worksheet sheet = WorksheetRenderer.PrepareSheet(wb, sheetName, replaceExisting: true);
                try
                {
                    WorksheetRenderer.WriteHeaderRow(sheet, headers);
                    WorksheetRenderer.WriteDataBlock(sheet, 2, values);
                    WorksheetRenderer.CreateTable(
                        sheet, rowCount + 1, colCount,
                        tableName: "tbl_" + sheetName,
                        tableStyle: "TableStyleMedium2",
                        showAutoFilterDropdown: true,
                        log: _logger);
                    // dev path keeps AutoFit (decision 14-C), but P1-guarded: above the row limit the
                    // content-measuring pass is skipped (default widths) rather than freezing the UI thread.
                    WorksheetRenderer.AutoFitColumnsGuarded(sheet, rowCount, _logger, "DataExplorer export");
                    WorksheetRenderer.FreezeTopRow(_excelApp, sheet);
                }
                finally
                {
                    ComInterop.Release(sheet);
                }
            }
        }
        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        private static Label CreateLabel(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                Font = SystemFonts.MessageBoxFont,
                ForeColor = SystemColors.ControlText,
                TextAlign = ContentAlignment.MiddleLeft
            };
        }

        private sealed class TableResult
        {
            public DataTable Data = new DataTable();
            public long TotalRows;
        }
    }
}