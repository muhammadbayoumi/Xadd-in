/* ========================================================================================================
 * FILE: DataPanel.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * Data tab — database metrics, per-table breakdown, last sync report.
 * All DB queries run async on ThreadPool. Uses SystemColors for native look.
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Services;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public sealed class DataPanel : UserControl, IActivatable
    {
        private readonly IAddinState _state;
        private readonly LocalDbManager _db;
        private Panel _contentPanel;
        private Label _spinner;
        private bool _loading;

        public DataPanel(IAddinState state, LocalDbManager db)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            Dock = DockStyle.Fill;
            BackColor = SystemColors.Window;
            BuildLayout();
        }

        // ════════════════════════════════════════════════════════════
        // LAYOUT
        // ════════════════════════════════════════════════════════════

        private void BuildLayout()
        {
            _spinner = new Label
            {
                Text = "●",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 18f),
                ForeColor = SystemColors.Highlight,
                Visible = false
            };

            _contentPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(16, 20, 16, 12),
                BackColor = SystemColors.Window
            };

            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 40,
                Padding = new Padding(16, 8, 16, 8),
                BackColor = SystemColors.Window
            };
            var btn = new Button
            {
                Text = "Refresh",
                Width = 80,
                Height = 26,
                Dock = DockStyle.Right,
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand
            };
            btn.Click += async (s, e) => await LoadAsync();
            pnlBottom.Controls.Add(btn);

            Controls.Add(_contentPanel);
            Controls.Add(_spinner);
            Controls.Add(pnlBottom);
        }

        // ════════════════════════════════════════════════════════════
        // IActivatable
        // ════════════════════════════════════════════════════════════

        public async void OnActivated() => await LoadAsync();

        private async Task LoadAsync()
        {
            if (_loading) return;
            _loading = true;
            ShowSpinner(true);

            var snap = _state.Snapshot;
            var metrics = await Task.Run(() => CollectMetrics());

            Action buildUi = () =>
            {
                BuildContent(snap, metrics);
                ShowSpinner(false);
                _loading = false;
            };

            if (InvokeRequired) BeginInvoke(buildUi);
            else buildUi();
        }

        private void ShowSpinner(bool show)
        {
            Action act = () => { _spinner.Visible = show; _contentPanel.Visible = !show; };
            if (InvokeRequired) BeginInvoke(act);
            else act();
        }

        // ════════════════════════════════════════════════════════════
        // COLLECT METRICS (background thread)
        // ════════════════════════════════════════════════════════════

        private DataMetrics CollectMetrics()
        {
            var m = new DataMetrics();
            try
            {
                string path = Paths.DatabaseFullPath;
                if (File.Exists(path))
                    m.SizeMb = Math.Round(new FileInfo(path).Length / 1024.0 / 1024.0, 2);

                string walPath = path + "-wal";
                if (File.Exists(walPath))
                    m.WalSizeMb = Math.Round(new FileInfo(walPath).Length / 1024.0 / 1024.0, 2);

                var allTables = _db.GetTableNames();
                m.SysTableCount = allTables.Count(t => t.StartsWith("_SYS_"));

                var dataTables = allTables
                    .Where(t => !t.StartsWith("_SYS_") && !t.StartsWith("sqlite_"))
                    .ToList();

                // P3'-A: one batched sync-state read instead of one query per table.
                var syncStates = _db.GetAllSyncStates();

                foreach (var t in dataTables)
                {
                    long rows = 0;
                    try
                    {
                        var r = _db.ExecuteScalar($"SELECT COUNT(*) FROM [{t}];");
                        if (r != null) rows = Convert.ToInt64(r);
                    }
                    catch { /* intentional: a per-table COUNT failure leaves rows=0 — non-fatal for the panel */ }

                    // Entity-level sync state for this table (SOURCE_KEY = "*").
                    syncStates.TryGetValue($"{t}|*", out var syncState);

                    m.Tables.Add(new TableInfo
                    {
                        Name = t,
                        Rows = rows,
                        Version = syncState?.SourceVersion ?? "—",
                        Status = syncState?.SyncStatus ?? "Unknown",
                        SyncedAt = syncState?.SyncedAt
                    });
                    m.TotalRows += rows;
                }
            }
            catch { /* intentional: metrics gathering is best-effort; return whatever was collected */ }
            return m;
        }

        // ════════════════════════════════════════════════════════════
        // BUILD CONTENT
        // ════════════════════════════════════════════════════════════

        private void BuildContent(AddinSnapshot snap, DataMetrics m)
        {
            _contentPanel.SuspendLayout();
            _contentPanel.Controls.Clear();
            int y = 0;

            // ── Section: Storage ──
            y = AddSection("Storage", y);
            y = AddRow("Database", $"{m.SizeMb:N2} MB", SystemColors.ControlText, y);
            if (m.WalSizeMb > 0)
                y = AddRow("WAL", $"{m.WalSizeMb:N2} MB", SystemColors.GrayText, y);
            y = AddRow("Data Tables", m.Tables.Count.ToString(), SystemColors.Highlight, y);
            y = AddRow("Total Rows", m.TotalRows.ToString("N0"), SystemColors.ControlText, y);
            y = AddRow("System Tables", m.SysTableCount.ToString(), SystemColors.GrayText, y);
            y += 8;

            // ── Section: Last Sync ──
            y = AddSection("Last Sync", y);
            var rpt = snap.DataSync.LastReport;

            if (rpt == null)
            {
                string syncText = snap.DataSync.Status == DataSyncStatus.Running ? "In Progress" :
                                  snap.DataSync.Status == DataSyncStatus.Failed ? "Failed" :
                                  "No sync this session";
                Color syncColor = snap.DataSync.Status == DataSyncStatus.Failed
                    ? Color.FromArgb(205, 49, 49)
                    : SystemColors.GrayText;
                y = AddRow("Status", Dot(syncText), syncColor, y);

                if (!string.IsNullOrEmpty(snap.DataSync.Error))
                    y = AddRow("Error", Trunc(snap.DataSync.Error, 45), Color.FromArgb(205, 49, 49), y);
            }
            else
            {
                string status = rpt.IsAborted ? "Aborted" :
                                rpt.Failed > 0 ? "Partial" : "Success";
                Color sc = rpt.IsAborted ? Color.FromArgb(215, 130, 20) :
                           rpt.Failed > 0 ? Color.FromArgb(205, 49, 49) :
                           Color.FromArgb(16, 137, 62);
                y = AddRow("Status", Dot(status), sc, y);
                y = AddRow("Completed", rpt.FinishedAt?.ToLocalTime().ToString("dd MMM, hh:mm tt") ?? "—",
                    SystemColors.ControlText, y);
                y = AddRow("Duration", $"{rpt.Duration.TotalSeconds:F1}s", SystemColors.ControlText, y);

                var parts = new List<string>();
                if (rpt.SourcesSynced > 0) parts.Add($"{rpt.SourcesSynced} synced");
                if (rpt.SourcesUnchanged > 0) parts.Add($"{rpt.SourcesUnchanged} unchanged");
                if (rpt.SourcesNotDue > 0) parts.Add($"{rpt.SourcesNotDue} not due");
                if (rpt.SourcesDeferred > 0) parts.Add($"{rpt.SourcesDeferred} deferred");
                if (rpt.SourcesFailed > 0) parts.Add($"{rpt.SourcesFailed} failed");
                if (rpt.SourcesBlocked > 0) parts.Add($"{rpt.SourcesBlocked} blocked");
                if (parts.Count > 0)
                    y = AddRow("Sources", string.Join(", ", parts), SystemColors.ControlText, y);

                if (rpt.OrphansRemoved > 0 || rpt.LicensePurged > 0 || rpt.RegionPurged > 0)
                {
                    var clean = new List<string>();
                    if (rpt.OrphansRemoved > 0) clean.Add($"{rpt.OrphansRemoved} orphans");
                    if (rpt.LicensePurged > 0) clean.Add($"{rpt.LicensePurged} lic-purged");
                    if (rpt.RegionPurged > 0) clean.Add($"{rpt.RegionPurged} region");
                    y = AddRow("Cleanup", string.Join(", ", clean), Color.FromArgb(215, 130, 20), y);
                }
            }
            y += 8;

            // ── Section: Tables ──
            if (m.Tables.Count > 0)
            {
                y = AddSection("Tables", y);
                foreach (var t in m.Tables)
                {
                    string statusIcon = t.Status == "SYNCED" ? "●" :
                                        t.Status == "FAILED" ? "●" :
                                        t.Status == "PENDING" ? "●" : "●";
                    Color statusColor = t.Status == "SYNCED" ? Color.FromArgb(16, 137, 62) :
                                        t.Status == "FAILED" ? Color.FromArgb(205, 49, 49) :
                                        SystemColors.GrayText;

                    string verPart = t.Version != "—" ? $"  ·  v{t.Version}" : "";
                    string info = $"{statusIcon} {t.Rows:N0} rows{verPart}";
                    if (t.SyncedAt.HasValue)
                        info += $"  ·  {t.SyncedAt.Value.ToLocalTime():dd MMM HH:mm}";

                    y = AddRow(t.Name, info, statusColor, y);
                }
            }

            _contentPanel.ResumeLayout(true);
        }

        // ════════════════════════════════════════════════════════════
        // ROW BUILDERS
        // ════════════════════════════════════════════════════════════

        private int AddSection(string title, int y)
        {
            _contentPanel.Controls.Add(new Label
            {
                Text = title,
                Location = new Point(0, y),
                Size = new Size(_contentPanel.ClientSize.Width - 32, 22),
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 8.75f, FontStyle.Bold),
                ForeColor = SystemColors.ControlText,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            });
            y += 22;

            _contentPanel.Controls.Add(new Panel
            {
                Location = new Point(0, y),
                Size = new Size(_contentPanel.ClientSize.Width - 32, 1),
                BackColor = SystemColors.ControlLight,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            });
            return y + 6;
        }

        private int AddRow(string label, string value, Color valueColor, int y)
        {
            _contentPanel.Controls.Add(new Label
            {
                Text = label,
                Location = new Point(4, y),
                Size = new Size(88, 20),
                Font = SystemFonts.MessageBoxFont,
                ForeColor = SystemColors.GrayText,
                TextAlign = ContentAlignment.MiddleLeft
            });

            _contentPanel.Controls.Add(new Label
            {
                Text = value ?? "—",
                Location = new Point(94, y),
                Size = new Size(_contentPanel.ClientSize.Width - 126, 20),
                Font = SystemFonts.MessageBoxFont,
                ForeColor = valueColor,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            });
            return y + 22;
        }

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        private static string Dot(string t) => "● " + t;
        private static string Trunc(string s, int m) =>
            string.IsNullOrEmpty(s) ? "" : s.Length <= m ? s : s.Substring(0, m) + "...";

        // ── Models ──

        private sealed class DataMetrics
        {
            public double SizeMb;
            public double WalSizeMb;
            public int SysTableCount;
            public long TotalRows;
            public List<TableInfo> Tables = new List<TableInfo>();
        }

        private sealed class TableInfo
        {
            public string Name;
            public long Rows;
            public string Version;
            public string Status;
            public DateTime? SyncedAt;
        }
    }
}