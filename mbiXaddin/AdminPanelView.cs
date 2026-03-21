/* ========================================================================================================
 * FILE: AdminPanelView.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * Admin control panel — the primary TaskPane view.
 * Contains 4 tabs: Dashboard, Diagnostics, Data Explorer, Sync Log.
 *
 * DESIGN:
 *   - Each tab is a Panel inside a TabControl.
 *   - Tab content is built lazily on first activation (no heavy work at construction).
 *   - This view is cached by HostControl — created once, reused forever.
 *   - Future tab content will be built in separate builder classes.
 * ======================================================================================================== */

using System;
using System.Drawing;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public sealed class AdminPanelView : UserControl
    {
        // ── Tab Keys (constants for external navigation) ──
        public const string TabDashboard = "dashboard";
        public const string TabDiagnostics = "diagnostics";
        public const string TabDataExplorer = "dataexplorer";
        public const string TabSyncLog = "synclog";

        // ── Controls ──
        private readonly TabControl _tabControl;
        private readonly TabPage _tabDashboard;
        private readonly TabPage _tabDiagnostics;
        private readonly TabPage _tabDataExplorer;
        private readonly TabPage _tabSyncLog;

        // ── Track which tabs have been initialized ──
        private bool _dashboardBuilt;
        private bool _diagnosticsBuilt;
        private bool _dataExplorerBuilt;
        private bool _syncLogBuilt;

        // ============================================================
        // CONSTRUCTOR
        // ============================================================

        public AdminPanelView()
        {
            SuspendLayout();

            Dock = DockStyle.Fill;
            BackColor = Color.White;
            Padding = Padding.Empty;

            // ── Header ──
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 48,
                BackColor = Color.FromArgb(45, 45, 48),
                Padding = new Padding(12, 0, 0, 0)
            };

            var lblTitle = new Label
            {
                Text = "⚙  Admin Control Panel",
                Dock = DockStyle.Fill,
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 12f),
                TextAlign = ContentAlignment.MiddleLeft
            };
            pnlHeader.Controls.Add(lblTitle);

            // ── TabControl ──
            _tabControl = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5f),
                Padding = new Point(12, 6),
                Margin = Padding.Empty
            };

            // ── Create tab pages ──
            _tabDashboard = CreateTab("📊 Dashboard", TabDashboard);
            _tabDiagnostics = CreateTab("🔍 Diagnostics", TabDiagnostics);
            _tabDataExplorer = CreateTab("📂 Data Explorer", TabDataExplorer);
            _tabSyncLog = CreateTab("📋 Sync Log", TabSyncLog);

            _tabControl.TabPages.Add(_tabDashboard);
            _tabControl.TabPages.Add(_tabDiagnostics);
            _tabControl.TabPages.Add(_tabDataExplorer);
            _tabControl.TabPages.Add(_tabSyncLog);

            // ── Wire tab change event (lazy loading) ──
            _tabControl.SelectedIndexChanged += OnTabChanged;

            // ── Layout ──
            Controls.Add(_tabControl);
            Controls.Add(pnlHeader);

            ResumeLayout(true);

            // ── Build first tab ──
            BuildDashboardContent();
        }

        // ============================================================
        // PUBLIC: Navigate to a specific tab
        // ============================================================

        /// <summary>
        /// Activates a tab by its key. Used by external callers
        /// (e.g. Ribbon menu items) to open a specific section.
        /// </summary>
        public void ActivateTab(string tabKey)
        {
            switch (tabKey?.ToLowerInvariant())
            {
                case TabDashboard: _tabControl.SelectedTab = _tabDashboard; break;
                case TabDiagnostics: _tabControl.SelectedTab = _tabDiagnostics; break;
                case TabDataExplorer: _tabControl.SelectedTab = _tabDataExplorer; break;
                case TabSyncLog: _tabControl.SelectedTab = _tabSyncLog; break;
            }
        }

        // ============================================================
        // TAB CHANGE — lazy content building
        // ============================================================

        private void OnTabChanged(object sender, EventArgs e)
        {
            var selected = _tabControl.SelectedTab;

            if (selected == _tabDashboard && !_dashboardBuilt)
                BuildDashboardContent();
            else if (selected == _tabDiagnostics && !_diagnosticsBuilt)
                BuildDiagnosticsContent();
            else if (selected == _tabDataExplorer && !_dataExplorerBuilt)
                BuildDataExplorerContent();
            else if (selected == _tabSyncLog && !_syncLogBuilt)
                BuildSyncLogContent();
        }

        // ============================================================
        // CONTENT BUILDERS (placeholder — will be replaced)
        // ============================================================

        private void BuildDashboardContent()
        {
            _tabDashboard.Controls.Add(CreatePlaceholder(
                "📊 Dashboard",
                "System health overview, sync status,\n" +
                "database metrics, and quick actions.\n\n" +
                "Coming in the next update."));
            _dashboardBuilt = true;
        }

        private void BuildDiagnosticsContent()
        {
            _tabDiagnostics.Controls.Add(CreatePlaceholder(
                "🔍 Diagnostics",
                "Entity inspector, validation results,\n" +
                "schema drift detection, and error analysis.\n\n" +
                "Coming in the next update."));
            _diagnosticsBuilt = true;
        }

        private void BuildDataExplorerContent()
        {
            _tabDataExplorer.Controls.Add(CreatePlaceholder(
                "📂 Data Explorer",
                "Browse local SQLite tables,\n" +
                "preview rows, and export to Excel sheets.\n\n" +
                "Coming in the next update."));
            _dataExplorerBuilt = true;
        }

        private void BuildSyncLogContent()
        {
            _tabSyncLog.Controls.Add(CreatePlaceholder(
                "📋 Sync Log",
                "Smart log viewer with filtering,\n" +
                "color-coded severity levels, and search.\n\n" +
                "Coming in the next update."));
            _syncLogBuilt = true;
        }

        // ============================================================
        // HELPERS
        // ============================================================

        private static TabPage CreateTab(string title, string tag)
        {
            return new TabPage
            {
                Text = title,
                Tag = tag,
                BackColor = Color.White,
                Padding = new Padding(8)
            };
        }

        private static Panel CreatePlaceholder(string title, string description)
        {
            var panel = new Panel { Dock = DockStyle.Fill };

            var lblIcon = new Label
            {
                Text = title.Substring(0, 2),
                Dock = DockStyle.Top,
                Height = 60,
                Font = new Font("Segoe UI", 28f),
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.FromArgb(0, 122, 204)
            };

            var lblTitle = new Label
            {
                Text = title.Substring(2).Trim(),
                Dock = DockStyle.Top,
                Height = 35,
                Font = new Font("Segoe UI Semibold", 14f),
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.FromArgb(45, 45, 48)
            };

            var lblDesc = new Label
            {
                Text = description,
                Dock = DockStyle.Top,
                Height = 100,
                Font = new Font("Segoe UI", 10f),
                TextAlign = ContentAlignment.TopCenter,
                ForeColor = Color.FromArgb(120, 120, 120),
                Padding = new Padding(20, 10, 20, 0)
            };

            var spacer = new Panel { Dock = DockStyle.Top, Height = 80 };

            panel.Controls.Add(lblDesc);
            panel.Controls.Add(lblTitle);
            panel.Controls.Add(lblIcon);
            panel.Controls.Add(spacer);

            return panel;
        }
    }
}