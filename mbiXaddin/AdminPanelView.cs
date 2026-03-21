/* ========================================================================================================
 * FILE: AdminPanelView.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * Admin control panel — the primary TaskPane view.
 * Contains 4 tabs: Dashboard, Diagnostics, Data Explorer, Sync Log.
 *
 * DASHBOARD DESIGN:
 *   - Collapsible card sections (click header to toggle)
 *   - Clean label:value layout with colored status indicators
 *   - No dots — uses ● character + colored text for status
 *   - Refresh button reloads all data on demand
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Database;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public sealed class AdminPanelView : UserControl
    {
        // ── Tab Keys ──
        public const string TabDashboard = "dashboard";
        public const string TabDiagnostics = "diagnostics";
        public const string TabDataExplorer = "dataexplorer";
        public const string TabSyncLog = "synclog";

        // ── Services ──
        private readonly IAddinState _state;
        private readonly LocalDbManager _db;

        // ── Controls ──
        private readonly TabControl _tabControl;
        private readonly TabPage _tabDashboard;
        private readonly TabPage _tabDiagnostics;
        private readonly TabPage _tabDataExplorer;
        private readonly TabPage _tabSyncLog;
        private FlowLayoutPanel _dashboardFlow;

        // ── Lazy init flags ──
        private bool _diagnosticsBuilt;
        private bool _dataExplorerBuilt;
        private bool _syncLogBuilt;
        private SyncLogPanel _syncLogPanel;


        // ════════════════════════════════════════════════════════════
        // THEME
        // ════════════════════════════════════════════════════════════

        private static class T
        {
            public static readonly Color HeaderBg = Color.FromArgb(45, 45, 48);
            public static readonly Color BgLight = Color.FromArgb(246, 246, 246);
            public static readonly Color CardBg = Color.White;
            public static readonly Color Border = Color.FromArgb(225, 225, 225);
            public static readonly Color TitleText = Color.FromArgb(50, 50, 50);
            public static readonly Color Label = Color.FromArgb(110, 110, 110);
            public static readonly Color Value = Color.FromArgb(35, 35, 35);
            public static readonly Color Blue = Color.FromArgb(0, 122, 204);
            public static readonly Color Green = Color.FromArgb(16, 137, 62);
            public static readonly Color Red = Color.FromArgb(205, 49, 49);
            public static readonly Color Orange = Color.FromArgb(215, 130, 20);
            public static readonly Color Dim = Color.FromArgb(155, 155, 155);
            public static readonly Font LabelFont = new Font("Segoe UI", 8.75f);
            public static readonly Font ValueFont = new Font("Segoe UI Semibold", 8.75f);
            public static readonly Font SectionFont = new Font("Segoe UI Semibold", 9f);
        }

        // ════════════════════════════════════════════════════════════
        // CONSTRUCTOR
        // ════════════════════════════════════════════════════════════

        public AdminPanelView(IAddinState state, LocalDbManager db)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _db = db ?? throw new ArgumentNullException(nameof(db));

            SuspendLayout();
            Dock = DockStyle.Fill;
            BackColor = T.BgLight;

            // ── Header ──
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 42,
                BackColor = T.HeaderBg,
                Padding = new Padding(14, 0, 0, 0)
            };
            pnlHeader.Controls.Add(new Label
            {
                Text = "⚙  Admin Control Panel",
                Dock = DockStyle.Fill,
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 11f),
                TextAlign = ContentAlignment.MiddleLeft
            });

            // ── TabControl ──
            _tabControl = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 8.75f),
                Padding = new Point(12, 4)
            };

            _tabDashboard = new TabPage("📊 Dashboard") { Tag = TabDashboard, BackColor = T.BgLight, Padding = new Padding(0) };
            _tabDiagnostics = new TabPage("🔍 Diagnostics") { Tag = TabDiagnostics, BackColor = Color.White, Padding = new Padding(6) };
            _tabDataExplorer = new TabPage("📂 Explorer") { Tag = TabDataExplorer, BackColor = Color.White, Padding = new Padding(6) };
            _tabSyncLog = new TabPage("📋 Log") { Tag = TabSyncLog, BackColor = Color.White, Padding = new Padding(6) };

            _tabControl.TabPages.AddRange(new[] { _tabDashboard, _tabDiagnostics, _tabDataExplorer, _tabSyncLog });
            _tabControl.SelectedIndexChanged += OnTabChanged;

            Controls.Add(_tabControl);
            Controls.Add(pnlHeader);
            ResumeLayout(true);

            BuildDashboardContent();
        }

        public void ActivateTab(string key)
        {
            foreach (TabPage tp in _tabControl.TabPages)
                if (string.Equals(tp.Tag?.ToString(), key, StringComparison.OrdinalIgnoreCase))
                { _tabControl.SelectedTab = tp; return; }
        }

        private void OnTabChanged(object sender, EventArgs e)
        {
            var sel = _tabControl.SelectedTab;
            if (sel == _tabDashboard) RefreshDashboard();
            else if (sel == _tabDiagnostics && !_diagnosticsBuilt) { BuildPlaceholder(sel, "🔍", "Diagnostics", "Entity inspector, validation,\nschema drift detection."); _diagnosticsBuilt = true; }
            else if (sel == _tabDataExplorer && !_dataExplorerBuilt) { BuildPlaceholder(sel, "📂", "Data Explorer", "Browse local SQLite tables\nand export to Excel."); _dataExplorerBuilt = true; }
            else if (sel == _tabSyncLog && !_syncLogBuilt) { BuildSyncLogContent(); }
        }

        // ════════════════════════════════════════════════════════════
        // DASHBOARD
        // ════════════════════════════════════════════════════════════

        private void BuildDashboardContent()
        {
            _dashboardFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(8, 6, 8, 6),
                BackColor = T.BgLight
            };

            // Refresh button
            var pnlBar = new Panel { Width = 370, Height = 32, Margin = new Padding(0, 0, 0, 2) };
            var btn = new Button
            {
                Text = "Refresh",
                Width = 80,
                Height = 26,
                Location = new Point(290, 3),
                FlatStyle = FlatStyle.Flat,
                BackColor = T.Blue,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.25f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += (s, ev) => RefreshDashboard();
            pnlBar.Controls.Add(btn);
            _dashboardFlow.Controls.Add(pnlBar);

            _tabDashboard.Controls.Add(_dashboardFlow);
            RefreshDashboard();
        }

        private void RefreshDashboard()
        {
            if (_dashboardFlow == null) return;
            while (_dashboardFlow.Controls.Count > 1)
                _dashboardFlow.Controls[_dashboardFlow.Controls.Count - 1].Dispose();

            var snap = _state.Snapshot;

            _dashboardFlow.Controls.Add(BuildSystemCard(snap));
            _dashboardFlow.Controls.Add(BuildDatabaseCard());
            _dashboardFlow.Controls.Add(BuildSyncCard(snap));
            _dashboardFlow.Controls.Add(BuildServicesCard(snap));
            _dashboardFlow.Controls.Add(BuildInfoCard());
        }

        // ════════════════════════════════════════════════════════════
        // CARD: SYSTEM STATUS
        // ════════════════════════════════════════════════════════════

        private CollapsibleCard BuildSystemCard(AddinSnapshot snap)
        {
            var card = new CollapsibleCard("▸ SYSTEM STATUS", 370);

            bool online = snap.IsOnline;
            string licTier = snap.User?.Tier.ToString() ?? "Unknown";
            string licStatus = snap.User?.Status.ToString() ?? "None";
            bool licActive = snap.IsLicenseActive;
            string region = snap.User?.RegionCode ?? "GLOBAL";
            string boot = snap.SystemBootState.ToString();

            card.AddRow("Network", online ? "● Online" : "● Offline", online ? T.Green : T.Red);
            card.AddRow("License", $"{licTier}  ·  {licStatus}", licActive ? T.Green : licStatus == "Expired" ? T.Orange : T.Red);
            card.AddRow("Region", region, T.Value);
            card.AddRow("Boot", boot, boot == "Ready" ? T.Green : T.Orange);

            return card;
        }

        // ════════════════════════════════════════════════════════════
        // CARD: DATABASE
        // ════════════════════════════════════════════════════════════

        private CollapsibleCard BuildDatabaseCard()
        {
            var card = new CollapsibleCard("▸ DATABASE", 370);

            double sizeMb = 0;
            try
            {
                if (File.Exists(Paths.DatabaseFullPath))
                    sizeMb = Math.Round(new FileInfo(Paths.DatabaseFullPath).Length / 1024.0 / 1024.0, 2);
            }
            catch { }

            int dataCount = 0; long totalRows = 0; int sysCount = 0;
            try
            {
                var all = _db.GetTableNames();
                var data = all.Where(t => !t.StartsWith("_SYS_") && !t.StartsWith("sqlite_")).ToList();
                dataCount = data.Count;
                sysCount = all.Count(t => t.StartsWith("_SYS_"));
                foreach (var t in data)
                {
                    var r = _db.ExecuteScalar($"SELECT COUNT(*) FROM [{t}];");
                    if (r != null) totalRows += Convert.ToInt64(r);
                }
            }
            catch { }

            card.AddRow("Size", $"{sizeMb:N2} MB", T.Value);
            card.AddRow("Data Tables", dataCount.ToString(), T.Blue);
            card.AddRow("Total Rows", totalRows.ToString("N0"), T.Value);
            card.AddRow("System Tables", sysCount.ToString(), T.Dim);

            return card;
        }

        // ════════════════════════════════════════════════════════════
        // CARD: LAST SYNC
        // ════════════════════════════════════════════════════════════

        private CollapsibleCard BuildSyncCard(AddinSnapshot snap)
        {
            var card = new CollapsibleCard("▸ LAST SYNC", 370);
            var report = snap.DataSync.LastReport;

            if (report == null)
            {
                string s = snap.DataSync.Status == DataSyncStatus.Running ? "● In Progress" :
                           snap.DataSync.Status == DataSyncStatus.Failed ? "● Failed" : "No sync this session";
                Color c = snap.DataSync.Status == DataSyncStatus.Failed ? T.Red :
                          snap.DataSync.Status == DataSyncStatus.Running ? T.Orange : T.Dim;
                card.AddRow("Status", s, c);
                if (!string.IsNullOrEmpty(snap.DataSync.Error))
                    card.AddRow("Error", Truncate(snap.DataSync.Error, 55), T.Red);
            }
            else
            {
                string status = report.IsAborted ? "● Aborted" :
                                report.Failed > 0 ? "● Partial" : "● Success";
                Color sc = report.IsAborted ? T.Orange :
                           report.Failed > 0 ? T.Red : T.Green;

                card.AddRow("Status", status, sc);
                card.AddRow("Time", report.FinishedAt?.ToLocalTime().ToString("dd MMM, hh:mm tt") ?? "—", T.Value);
                card.AddRow("Duration", $"{report.Duration.TotalSeconds:F1}s", T.Value);

                // Sources line
                var parts = new System.Collections.Generic.List<string>();
                if (report.SourcesSynced > 0) parts.Add($"{report.SourcesSynced} synced");
                if (report.SourcesUnchanged > 0) parts.Add($"{report.SourcesUnchanged} unchanged");
                if (report.SourcesFailed > 0) parts.Add($"{report.SourcesFailed} failed");
                if (report.SourcesBlocked > 0) parts.Add($"{report.SourcesBlocked} blocked");
                if (parts.Count > 0) card.AddRow("Sources", string.Join(", ", parts), T.Value);

                // Cleanup line
                var clean = new System.Collections.Generic.List<string>();
                if (report.OrphansRemoved > 0) clean.Add($"{report.OrphansRemoved} orphans");
                if (report.LicensePurged > 0) clean.Add($"{report.LicensePurged} lic-purged");
                if (report.RegionPurged > 0) clean.Add($"{report.RegionPurged} region-purged");
                if (clean.Count > 0) card.AddRow("Cleanup", string.Join(", ", clean), T.Orange);
            }

            return card;
        }

        // ════════════════════════════════════════════════════════════
        // CARD: SERVICES
        // ════════════════════════════════════════════════════════════

        private CollapsibleCard BuildServicesCard(AddinSnapshot snap)
        {
            var card = new CollapsibleCard("▸ SERVICES", 370);

            // License
            card.AddRow("License", StatusText(snap.LicenseCheck.Status), StatusColor(snap.LicenseCheck.Status));

            // Icons
            bool iconsOk = snap.IconState == IconSyncStatus.UpToDate || snap.IconState == IconSyncStatus.Succeeded;
            card.AddRow("Icons", iconsOk ? $"● v{snap.IconVersion}" : $"● {snap.IconState}", iconsOk ? T.Green : snap.IconState == IconSyncStatus.Error ? T.Red : T.Orange);

            // Updates
            string upText = snap.UpdateState == UpdateStatus.Idle ? $"● v{Identity.Version}" :
                            snap.UpdateState == UpdateStatus.UpdateAvailable ? $"● v{snap.NewVersion} available" :
                            $"● {snap.UpdateState}";
            Color upColor = snap.UpdateState == UpdateStatus.Idle ? T.Green :
                            snap.UpdateState == UpdateStatus.UpdateAvailable ? T.Blue :
                            snap.UpdateState == UpdateStatus.Error ? T.Red : T.Orange;
            card.AddRow("Updates", upText, upColor);

            // Data
            string dText = snap.DataSync.Status == DataSyncStatus.Succeeded ? "● Synced" :
                           snap.DataSync.Status == DataSyncStatus.Failed ? "● Failed" :
                           snap.DataSync.Status == DataSyncStatus.Running ? "● Running" : "● Idle";
            Color dColor = snap.DataSync.Status == DataSyncStatus.Succeeded ? T.Green :
                           snap.DataSync.Status == DataSyncStatus.Failed ? T.Red :
                           snap.DataSync.Status == DataSyncStatus.Running ? T.Orange : T.Dim;
            card.AddRow("Data", dText, dColor);

            return card;
        }

        // ════════════════════════════════════════════════════════════
        // CARD: INFO
        // ════════════════════════════════════════════════════════════

        private CollapsibleCard BuildInfoCard()
        {
            var card = new CollapsibleCard("▸ ADD-IN INFO", 370);
            card.AddRow("Name", Identity.ToolName, T.Value);
            card.AddRow("Version", $"v{Identity.Version}", T.Blue);
            card.AddRow("Publisher", Identity.CompanyName, T.Dim);
            return card;
        }

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        private static string StatusText(LicenseSyncStatus s)
        {
            switch (s)
            {
                case LicenseSyncStatus.Succeeded: return "● Verified";
                case LicenseSyncStatus.Running: return "● Checking...";
                case LicenseSyncStatus.Failed: return "● Failed";
                default: return "● Pending";
            }
        }

        private static Color StatusColor(LicenseSyncStatus s)
        {
            switch (s)
            {
                case LicenseSyncStatus.Succeeded: return T.Green;
                case LicenseSyncStatus.Failed: return T.Red;
                default: return T.Orange;
            }
        }

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= max ? s : s.Substring(0, max) + "...";
        }

        private void BuildPlaceholder(TabPage tab, string icon, string title, string desc)
        {
            var p = new Panel { Dock = DockStyle.Fill, BackColor = T.BgLight };
            p.Controls.Add(new Label { Text = desc + "\n\nComing soon.", Dock = DockStyle.Top, Height = 70, Font = T.LabelFont, ForeColor = T.Dim, TextAlign = ContentAlignment.TopCenter });
            p.Controls.Add(new Label { Text = title, Dock = DockStyle.Top, Height = 28, Font = new Font("Segoe UI Semibold", 12f), ForeColor = T.TitleText, TextAlign = ContentAlignment.MiddleCenter });
            p.Controls.Add(new Label { Text = icon, Dock = DockStyle.Top, Height = 45, Font = new Font("Segoe UI", 26f), TextAlign = ContentAlignment.MiddleCenter, ForeColor = T.Blue });
            p.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 70 });
            tab.Controls.Add(p);
        }

        // ════════════════════════════════════════════════════════════
        // COLLAPSIBLE CARD COMPONENT
        // ════════════════════════════════════════════════════════════

        private sealed class CollapsibleCard : Panel
        {
            private readonly Panel _header;
            private readonly TableLayoutPanel _body;
            private readonly Label _lblTitle;
            private bool _collapsed;
            private int _rowCount;
            private const int RowHeight = 24;
            private const int HeaderHeight = 34;

            public CollapsibleCard(string title, int width)
            {
                Width = width;
                Margin = new Padding(0, 0, 0, 6);
                BackColor = T.CardBg;

                // Header (clickable)
                _header = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = HeaderHeight,
                    BackColor = Color.FromArgb(250, 250, 250),
                    Cursor = Cursors.Hand
                };

                _lblTitle = new Label
                {
                    Text = title,
                    Dock = DockStyle.Fill,
                    Font = T.SectionFont,
                    ForeColor = T.TitleText,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(10, 0, 0, 0)
                };
                _lblTitle.Click += (s, e) => ToggleCollapse();
                _header.Click += (s, e) => ToggleCollapse();

                // Separator
                var sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = T.Border };

                _header.Controls.Add(_lblTitle);

                // Body (TableLayoutPanel for aligned rows)
                _body = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    AutoSize = false,
                    ColumnCount = 2,
                    Padding = new Padding(12, 6, 12, 6),
                    BackColor = T.CardBg
                };
                _body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
                _body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

                Controls.Add(_body);
                Controls.Add(sep);
                Controls.Add(_header);

                // Border paint
                Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var pen = new Pen(T.Border, 1))
                    using (var path = RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 5))
                        e.Graphics.DrawPath(pen, path);
                };
            }

            public void AddRow(string label, string value, Color valueColor)
            {
                _body.RowCount = _rowCount + 1;
                _body.RowStyles.Add(new RowStyle(SizeType.Absolute, RowHeight));

                _body.Controls.Add(new Label
                {
                    Text = label,
                    Dock = DockStyle.Fill,
                    Font = T.LabelFont,
                    ForeColor = T.Label,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Margin = Padding.Empty
                }, 0, _rowCount);

                _body.Controls.Add(new Label
                {
                    Text = value,
                    Dock = DockStyle.Fill,
                    Font = T.ValueFont,
                    ForeColor = valueColor,
                    TextAlign = ContentAlignment.MiddleLeft,
                    AutoEllipsis = true,
                    Margin = Padding.Empty
                }, 1, _rowCount);

                _rowCount++;
                UpdateHeight();
            }

            private void UpdateHeight()
            {
                int bodyH = (_rowCount * RowHeight) + 12;
                _body.Height = bodyH;
                Height = _collapsed ? HeaderHeight + 1 : HeaderHeight + 1 + bodyH;
            }

            private void ToggleCollapse()
            {
                _collapsed = !_collapsed;
                _body.Visible = !_collapsed;
                _lblTitle.Text = (_collapsed ? "▸ " : "▾ ") + _lblTitle.Text.Substring(2);
                UpdateHeight();
            }

            private static GraphicsPath RoundedRect(Rectangle rect, int r)
            {
                var p = new GraphicsPath();
                int d = r * 2;
                p.AddArc(rect.X, rect.Y, d, d, 180, 90);
                p.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
                p.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
                p.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
                p.CloseFigure();
                return p;
            }
        }




        private void BuildSyncLogContent()
        {
            _syncLogPanel = new SyncLogPanel { Dock = DockStyle.Fill };
            _tabSyncLog.Controls.Add(_syncLogPanel);
            _syncLogPanel.LoadAndDisplay();
            _syncLogBuilt = true;
        }
    }
}