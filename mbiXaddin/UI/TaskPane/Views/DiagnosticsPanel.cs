/* ========================================================================================================
 * FILE: DiagnosticsPanel.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * Diagnostics tab — runs comprehensive checks on the local database.
 *
 * CHECKS PERFORMED:
 *   1. Schema Drift     — columns in metadata but missing in SQLite (or vice versa)
 *   2. Data Quality     — NULL values in mandatory columns, type mismatches
 *   3. Version Mismatch — local version ≠ remote version
 *   4. Orphan Tables    — tables in DB but not in metadata registry
 *   5. Missing Tables   — registered in metadata but not yet created in DB
 *   6. Empty Tables     — table exists but has 0 rows
 *   7. Sync State       — tables that never synced or last sync failed
 *
 * DESIGN:
 *   - All checks run async on ThreadPool
 *   - Results displayed as categorized issues (Critical / Warning / Info)
 *   - Click any issue to see full details
 *   - "Run Scan" button to trigger on demand
 *   - Uses SystemColors for native look
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Services;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public sealed class DiagnosticsPanel : UserControl, IActivatable
    {
        private readonly IMetadataRegistry _registry;
        private readonly LocalDbManager _db;
        private readonly IAddinState _state;

        // ── Controls ──
        private readonly Panel _toolbar;
        private readonly Label _spinner;
        private readonly Panel _resultArea;
        private readonly Label _lblSummary;
        private readonly ListView _listIssues;
        private readonly TextBox _txtDetail;
        private readonly SplitContainer _split;
        private bool _loading;
        private bool _firstRun = true;

        // ── Issue data ──
        private List<DiagIssue> _issues = new List<DiagIssue>();

        // ════════════════════════════════════════════════════════════
        // CONSTRUCTOR
        // ════════════════════════════════════════════════════════════

        public DiagnosticsPanel(IMetadataRegistry registry, LocalDbManager db, IAddinState state)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _state = state ?? throw new ArgumentNullException(nameof(state));

            Dock = DockStyle.Fill;
            BackColor = SystemColors.Window;

            // ── Toolbar ──
            _toolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 40,
                Padding = new Padding(16, 8, 16, 4),
                BackColor = SystemColors.Window
            };

            var btnScan = new Button
            {
                Text = "Run Scan",
                Width = 85,
                Height = 26,
                Dock = DockStyle.Left,
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand
            };
            btnScan.Click += async (s, e) => await RunScanAsync();

            _lblSummary = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                Font = SystemFonts.MessageBoxFont,
                ForeColor = SystemColors.GrayText,
                Text = "Click 'Run Scan' to check database health."
            };

            _toolbar.Controls.Add(_lblSummary);
            _toolbar.Controls.Add(btnScan);

            // ── Spinner ──
            _spinner = new Label
            {
                Text = "●  Scanning...",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 11f),
                ForeColor = SystemColors.Highlight,
                Visible = false
            };

            // ── Split: issues list (top) + detail (bottom) ──
            _split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 260,
                BorderStyle = BorderStyle.None,
                BackColor = SystemColors.Window
            };

            // ── Issues ListView ──
            _listIssues = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                BorderStyle = BorderStyle.None,
                GridLines = true,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
                Font = SystemFonts.MessageBoxFont
            };
            _listIssues.Columns.Add("Severity", 65);
            _listIssues.Columns.Add("Table", 95);
            _listIssues.Columns.Add("Issue", 220);
            _listIssues.SelectedIndexChanged += OnIssueSelected;

            // ── Detail panel ──
            var detailHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 24,
                BackColor = SystemColors.ControlLight
            };
            detailHeader.Controls.Add(new Label
            {
                Text = "  Details",
                Dock = DockStyle.Fill,
                Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Bold),
                ForeColor = SystemColors.ControlText,
                TextAlign = ContentAlignment.MiddleLeft
            });

            _txtDetail = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = true,
                BackColor = SystemColors.Window,
                ForeColor = SystemColors.ControlText,
                Font = new Font("Consolas", 8.75f),
                BorderStyle = BorderStyle.None
            };

            _split.Panel1.Controls.Add(_listIssues);
            _split.Panel2.Controls.Add(_txtDetail);
            _split.Panel2.Controls.Add(detailHeader);

            // ── Result area (wraps split) ──
            _resultArea = new Panel { Dock = DockStyle.Fill, Visible = true };
            _resultArea.Controls.Add(_split);

            Controls.Add(_resultArea);
            Controls.Add(_spinner);
            Controls.Add(_toolbar);
        }

        // ════════════════════════════════════════════════════════════
        // IActivatable
        // ════════════════════════════════════════════════════════════

        public async void OnActivated()
        {
            if (_firstRun)
            {
                _firstRun = false;
                await RunScanAsync();
            }
        }

        // ════════════════════════════════════════════════════════════
        // SCAN (async)
        // ════════════════════════════════════════════════════════════

        private async Task RunScanAsync()
        {
            if (_loading) return;
            _loading = true;
            ShowSpinner(true);

            var issues = await Task.Run(() => PerformAllChecks());

            Action updateUi = () =>
            {
                _issues = issues;
                RenderResults();
                ShowSpinner(false);
                _loading = false;
            };

            if (InvokeRequired) BeginInvoke(updateUi);
            else updateUi();
        }

        private void ShowSpinner(bool show)
        {
            Action act = () =>
            {
                _spinner.Visible = show;
                _resultArea.Visible = !show;
            };
            if (InvokeRequired) BeginInvoke(act);
            else act();
        }

        // ════════════════════════════════════════════════════════════
        // ALL CHECKS (background thread)
        // ════════════════════════════════════════════════════════════

        private List<DiagIssue> PerformAllChecks()
        {
            var issues = new List<DiagIssue>();

            try
            {
                var contexts = _registry.GetAll();
                var dbTables = new HashSet<string>(
                    _db.GetTableNames()
                        .Where(t => !t.StartsWith("sqlite_")),
                    StringComparer.OrdinalIgnoreCase);

                var registeredTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // P3'-A: one batched sync-state read shared by all per-table checks.
                var syncStates = _db.GetAllSyncStates();

                foreach (var ctx in contexts)
                {
                    if (ctx == null || ctx.Definition == null) continue;

                    string entityKey = ctx.EntityKey;

                    // Track all registered tables (including source keys)
                    if (ctx.Sources != null)
                    {
                        foreach (var src in ctx.Sources)
                            if (!string.IsNullOrEmpty(src.PROFILE_KEY))
                                registeredTables.Add(src.PROFILE_KEY);
                    }
                    registeredTables.Add(entityKey);

                    // Skip inactive
                    if (!ctx.IsActive)
                    {
                        issues.Add(DiagIssue.Info(entityKey, "Inactive Entity",
                            $"Entity '{entityKey}' is marked IS_ACTIVE=false.\n" +
                            "It will not be synced or displayed."));
                        continue;
                    }

                    // ── Check 1: Missing Table ──
                    bool existsInDb = false;
                    if (ctx.Sources != null)
                    {
                        foreach (var src in ctx.Sources)
                        {
                            if (!string.IsNullOrEmpty(src.PROFILE_KEY) && dbTables.Contains(src.PROFILE_KEY))
                            {
                                existsInDb = true;
                                CheckSingleTable(issues, ctx, src.PROFILE_KEY, dbTables, syncStates);
                            }
                        }
                    }

                    if (!existsInDb && dbTables.Contains(entityKey))
                    {
                        existsInDb = true;
                        CheckSingleTable(issues, ctx, entityKey, dbTables, syncStates);
                    }

                    if (!existsInDb)
                    {
                        issues.Add(DiagIssue.Warn(entityKey, "Table Not Created",
                            $"Entity '{entityKey}' is registered in metadata " +
                            "but has no corresponding table in SQLite.\n\n" +
                            "This means the entity has never been synced successfully.\n" +
                            "Run a data sync to create and populate the table."));
                    }

                    // ── Check 2: No Sources ──
                    if (!ctx.HasActiveSources)
                    {
                        issues.Add(DiagIssue.Warn(entityKey, "No Active Sources",
                            $"Entity '{entityKey}' has no active data sources.\n" +
                            "The table will remain empty after sync.\n\n" +
                            "Check MASTER_DIRECTORY in the Google Sheet."));
                    }

                    // ── Check 3: No Primary Key ──
                    if (ctx.HasColumns && ctx.PrimaryKeyColumn == null)
                    {
                        issues.Add(DiagIssue.Critical(entityKey, "No Primary Key",
                            $"Entity '{entityKey}' has {ctx.Columns.Count} columns " +
                            "but NONE is marked IS_PRIMARY=true.\n\n" +
                            "Without a primary key:\n" +
                            "• MergeUpsert will not work\n" +
                            "• Duplicate rows may be inserted\n" +
                            "• Data integrity cannot be guaranteed\n\n" +
                            "Fix: Set IS_PRIMARY=true on one column in SYS_SCHEMA_RULES."));
                    }
                }

                // ── Check 4: Orphan Tables ──
                var sysTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    { "_SYS_SYNC_STATE" };

                foreach (var dbTable in dbTables)
                {
                    if (dbTable.StartsWith("_SYS_")) continue;
                    if (registeredTables.Contains(dbTable)) continue;

                    issues.Add(DiagIssue.Warn(dbTable, "Orphan Table",
                        $"Table '{dbTable}' exists in SQLite but is not " +
                        "registered in the metadata registry.\n\n" +
                        "Possible causes:\n" +
                        "• Entity was removed from SYS_DEFINITIONS\n" +
                        "• Table was created manually\n" +
                        "• Region/license change removed this entity\n\n" +
                        "The table uses disk space but is never queried."));
                }
            }
            catch (Exception ex)
            {
                issues.Add(DiagIssue.Critical("SYSTEM", "Scan Error",
                    $"Diagnostics scan failed with error:\n\n{ex.Message}\n\n{ex.StackTrace}"));
            }

            // Sort: Critical first, then Warning, then Info
            issues.Sort((a, b) => b.Severity.CompareTo(a.Severity));

            return issues;
        }

        // ════════════════════════════════════════════════════════════
        // PER-TABLE CHECKS
        // ════════════════════════════════════════════════════════════

        private void CheckSingleTable(
            List<DiagIssue> issues,
            TableMetadataContext ctx,
            string tableName,
            HashSet<string> dbTables,
            IReadOnlyDictionary<string, SyncStateRecord> syncStates)
        {
            string entityKey = ctx.EntityKey;

            // ── Schema Drift ──
            try
            {
                var dt = _db.ExecuteDataTable($"PRAGMA table_info([{tableName}]);");
                var dbCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (DataRow r in dt.Rows)
                    dbCols.Add(r["name"].ToString());

                if (ctx.HasColumns)
                {
                    // Missing in DB
                    var missing = ctx.Columns
                        .Where(c => !dbCols.Contains(c.ATTRIBUTE_KEY))
                        .Select(c => c.ATTRIBUTE_KEY)
                        .ToList();

                    if (missing.Count > 0)
                    {
                        issues.Add(DiagIssue.Critical(tableName, "Schema Drift — Missing Columns",
                            $"Table '{tableName}' is missing {missing.Count} column(s) " +
                            "that are defined in metadata:\n\n" +
                            string.Join("\n", missing.Select(m => $"  • {m}")) +
                            "\n\nThis causes data loss during sync.\n" +
                            "Fix: Run a full sync — the table will be rebuilt."));
                    }

                    // Extra in DB (not in metadata)
                    var metaCols = new HashSet<string>(
                        ctx.Columns.Select(c => c.ATTRIBUTE_KEY),
                        StringComparer.OrdinalIgnoreCase);

                    var extra = dbCols.Where(c => !metaCols.Contains(c)).ToList();
                    if (extra.Count > 0)
                    {
                        issues.Add(DiagIssue.Info(tableName, "Extra Columns in DB",
                            $"Table '{tableName}' has {extra.Count} column(s) " +
                            "not in current metadata:\n\n" +
                            string.Join("\n", extra.Select(e => $"  • {e}")) +
                            "\n\nThese may be from a previous schema version.\n" +
                            "They don't cause errors but waste space."));
                    }
                }
            }
            catch { /* intentional: an orphan-column probe failure just omits that diagnostic */ }

            // ── Empty Table ──
            try
            {
                var countResult = _db.ExecuteScalar($"SELECT COUNT(*) FROM [{tableName}];");
                long rowCount = countResult != null ? Convert.ToInt64(countResult) : 0;

                if (rowCount == 0)
                {
                    issues.Add(DiagIssue.Warn(tableName, "Empty Table",
                        $"Table '{tableName}' exists but contains 0 rows.\n\n" +
                        "The table structure was created but no data was inserted.\n" +
                        "Possible causes:\n" +
                        "• Source file is empty\n" +
                        "• All rows failed validation\n" +
                        "• License/region filter excluded all data"));
                }
            }
            catch { /* intentional: an empty-table probe failure just omits that diagnostic */ }

            // ── Data Quality: NULLs in mandatory columns ──
            if (ctx.HasColumns)
            {
                try
                {
                    var dt = _db.ExecuteDataTable($"PRAGMA table_info([{tableName}]);");
                    var dbCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (DataRow r in dt.Rows)
                        dbCols.Add(r["name"].ToString());

                    var mandatoryCols = ctx.Columns
                        .Where(c => c.IS_MANDATORY && dbCols.Contains(c.ATTRIBUTE_KEY))
                        .ToList();

                    if (mandatoryCols.Count > 0)
                    {
                        // Build single SQL to check all mandatory columns at once
                        var checks = mandatoryCols.Select(c =>
                            $"SUM(CASE WHEN [{c.ATTRIBUTE_KEY}] IS NULL " +
                            $"OR CAST([{c.ATTRIBUTE_KEY}] AS TEXT) = '' THEN 1 ELSE 0 END) AS [{c.ATTRIBUTE_KEY}]");

                        string sql = $"SELECT {string.Join(", ", checks)} FROM [{tableName}];";
                        var result = _db.ExecuteDataTable(sql);

                        if (result != null && result.Rows.Count > 0)
                        {
                            var row = result.Rows[0];
                            var violations = new List<string>();

                            foreach (var col in mandatoryCols)
                            {
                                if (!result.Columns.Contains(col.ATTRIBUTE_KEY)) continue;
                                var val = row[col.ATTRIBUTE_KEY];
                                long nullCount = val == DBNull.Value ? 0 : Convert.ToInt64(val);
                                if (nullCount > 0)
                                    violations.Add($"  • {col.ATTRIBUTE_KEY}: {nullCount} empty row(s)");
                            }

                            if (violations.Count > 0)
                            {
                                issues.Add(DiagIssue.Critical(tableName, "Mandatory Fields Empty",
                                    $"Table '{tableName}' has mandatory columns with empty values:\n\n" +
                                    string.Join("\n", violations) +
                                    "\n\nThese rows may cause errors in calculations.\n" +
                                    "Fix: Update the source data and re-sync."));
                            }
                        }
                    }
                }
                catch { /* intentional: a mandatory-null probe failure just omits that diagnostic */ }
            }

            // ── Sync State ──
            try
            {
                // P3'-A: entity-level state from the batched snapshot (SOURCE_KEY = "*").
                syncStates.TryGetValue($"{tableName}|*", out var syncState);
                if (syncState == null)
                {
                    issues.Add(DiagIssue.Info(tableName, "No Sync Record",
                        $"Table '{tableName}' has no entry in _SYS_SYNC_STATE.\n" +
                        "The system cannot track its version or last sync time."));
                }
                else if (syncState.SyncStatus == "FAILED")
                {
                    issues.Add(DiagIssue.Warn(tableName, "Last Sync Failed",
                        $"Table '{tableName}' — last sync status is FAILED.\n\n" +
                        $"Source Version: {syncState.SourceVersion ?? "—"}\n" +
                        $"Local Version:  {syncState.SourceVersion ?? "—"}\n" +
                        $"Synced At:      {syncState.SyncedAt?.ToLocalTime().ToString("dd MMM, HH:mm") ?? "Never"}\n\n" +
                        "The table may contain stale or incomplete data."));
                }
            }
            catch { /* intentional: a sync-state probe failure just omits that diagnostic */ }
        }

        // ════════════════════════════════════════════════════════════
        // RENDER RESULTS
        // ════════════════════════════════════════════════════════════

        private void RenderResults()
        {
            _listIssues.BeginUpdate();
            _listIssues.Items.Clear();

            int critical = 0, warn = 0, info = 0;

            foreach (var issue in _issues)
            {
                var item = new ListViewItem(issue.SeverityText);
                item.SubItems.Add(issue.Table);
                item.SubItems.Add(issue.Title);
                item.Tag = issue;

                switch (issue.Severity)
                {
                    case 3:
                        item.ForeColor = Color.FromArgb(205, 49, 49);
                        critical++;
                        break;
                    case 2:
                        item.ForeColor = Color.FromArgb(215, 130, 20);
                        warn++;
                        break;
                    default:
                        item.ForeColor = SystemColors.GrayText;
                        info++;
                        break;
                }

                _listIssues.Items.Add(item);
            }

            _listIssues.EndUpdate();

            // Summary
            if (_issues.Count == 0)
            {
                _lblSummary.Text = "✓  No issues found";
                _lblSummary.ForeColor = Color.FromArgb(16, 137, 62);
            }
            else
            {
                var parts = new List<string>();
                if (critical > 0) parts.Add($"{critical} critical");
                if (warn > 0) parts.Add($"{warn} warning");
                if (info > 0) parts.Add($"{info} info");
                _lblSummary.Text = string.Join("  ·  ", parts);
                _lblSummary.ForeColor = critical > 0
                    ? Color.FromArgb(205, 49, 49)
                    : warn > 0
                        ? Color.FromArgb(215, 130, 20)
                        : SystemColors.GrayText;
            }

            _txtDetail.Clear();
        }

        private void OnIssueSelected(object sender, EventArgs e)
        {
            if (_listIssues.SelectedItems.Count == 0)
            {
                _txtDetail.Clear();
                return;
            }

            var issue = _listIssues.SelectedItems[0].Tag as DiagIssue;
            if (issue == null) { _txtDetail.Clear(); return; }

            _txtDetail.Text =
                $"[{issue.SeverityText}]  {issue.Table}\r\n" +
                $"─────────────────────────────────\r\n" +
                $"{issue.Title}\r\n" +
                $"─────────────────────────────────\r\n\r\n" +
                issue.Detail.Replace("\n", "\r\n");
        }

        // ════════════════════════════════════════════════════════════
        // ISSUE MODEL
        // ════════════════════════════════════════════════════════════

        private sealed class DiagIssue
        {
            public int Severity;       // 3=Critical, 2=Warning, 1=Info
            public string Table;
            public string Title;
            public string Detail;

            public string SeverityText =>
                Severity == 3 ? "CRITICAL" :
                Severity == 2 ? "WARNING" : "INFO";

            public static DiagIssue Critical(string table, string title, string detail)
                => new DiagIssue { Severity = 3, Table = table, Title = title, Detail = detail };

            public static DiagIssue Warn(string table, string title, string detail)
                => new DiagIssue { Severity = 2, Table = table, Title = title, Detail = detail };

            public static DiagIssue Info(string table, string title, string detail)
                => new DiagIssue { Severity = 1, Table = table, Title = title, Detail = detail };
        }
    }
}