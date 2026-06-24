/* ========================================================================================================
 * FILE: EtlInspectorView.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * Main container for the ETL Inspector TaskPane.
 * Manages layout, tab navigation, entity selection, and view routing.
 *
 * ARCHITECTURE:
 *   EtlInspectorView (this file) — layout + routing
 *   ├── EtlDashboardBuilder.cs   — Dashboard grid view
 *   ├── EtlInfoBuilder.cs        — Full detail info view
 *   ├── EtlRunBuilder.cs         — Sync Run: pipeline flow + report (merges Flow + Log;
 *   │                              composes EtlFlowBuilder.BuildBody + EtlLogBuilder.BuildBody)
 *   └── EtlRawLogBuilder.cs      — Raw Log: filterable grid over _SYS_PIPELINE_LOG
 *
 * VIEW ROUTING:
 *   "dashboard" → EtlDashboardBuilder.Build()
 *   "info"      → EtlInfoBuilder.Build()
 *   "run"       → EtlRunBuilder.Build()
 *   "rawlog"    → EtlRawLogBuilder.Build()
 *
 * UI COMPONENTS:
 *   Tab Bar     — Office 365 style (Label + underline, no TabControl)
 *   Entity Bar  — ComboBox dropdown (visible on detail views)
 *   Content     — WebBrowser rendering HTML from builders
 * ======================================================================================================== */

using mbiXaddin.Core.Models;
using mbiXaddin.Core.Security;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Pipeline;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.UI.TaskPane.Views.EtlInspector;
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public sealed class EtlInspectorView : UserControl
    {
        // ── Dependencies ──
        private readonly IMetadataRegistry _registry;
        private readonly PipelineLogger _pipeLog;
        private readonly LocalDbManager _db;
        private readonly ISecurityContext _security;

        // ── Tab Bar ──
        private Panel _tabPanel;
        private Label[] _tabLabels;
        private Panel _tabUnderline;
        private string _activeTabKey = "console";
        private static readonly string[] TabKeys = { "console", "dashboard", "info", "run", "rawlog", "log" };
        private static readonly string[] TabNames = { "Console", "Dashboard", "Info", "Run", "Raw Log", "Log" };

        // ── Entity Bar ──
        private Panel _headerPanel;
        private ComboBox _entityDropdown;

        // ── Content ──
        private WebBrowser _browser;

        // ── State ──
        private string _currentView = "console";
        private string _selectedEntityKey;
        private bool _suppressEntityEvent;   // guards programmatic dropdown population

        // ════════════════════════════════════════════════════════════
        // CONSTRUCTOR
        // ════════════════════════════════════════════════════════════

        public EtlInspectorView(
            IMetadataRegistry registry,
            PipelineLogger pipeLog,
            LocalDbManager db,
            ISecurityContext security)
        {
            _registry = registry;
            _pipeLog = pipeLog;
            _db = db;
            _security = security;

            Dock = DockStyle.Fill;
            BackColor = Color.White;

            BuildLayout();
            LoadView("console");
        }

        // ════════════════════════════════════════════════════════════
        // LAYOUT
        // ════════════════════════════════════════════════════════════

        private void BuildLayout()
        {
            SuspendLayout();

            // ── Tab Bar (Office 365 style) ──
            BuildTabBar();

            // ── Entity Bar (dropdown — visible on detail views) ──
            BuildEntityBar();

            // ── WebBrowser (content area) ──
            _browser = new WebBrowser
            {
                Dock = DockStyle.Fill,
                IsWebBrowserContextMenuEnabled = false,
                AllowWebBrowserDrop = false,
                ScriptErrorsSuppressed = true,
                ScrollBarsEnabled = true,
                WebBrowserShortcutsEnabled = false
            };
            _browser.Navigating += OnBrowserNavigating;

            // Assembly order (bottom → top)
            Controls.Add(_browser);
            Controls.Add(_headerPanel);
            Controls.Add(_tabPanel);

            ResumeLayout(true);
        }

        // ── Tab Bar ──

        private void BuildTabBar()
        {
            _tabPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 34,
                BackColor = Color.White,
                Padding = new Padding(4, 0, 4, 0)
            };

            // Bottom border line
            var tabBorder = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = Color.FromArgb(237, 237, 237)
            };
            _tabPanel.Controls.Add(tabBorder);

            // Active tab underline
            _tabUnderline = new Panel
            {
                Height = 2,
                BackColor = Color.FromArgb(0, 120, 212),
                Visible = false
            };
            _tabPanel.Controls.Add(_tabUnderline);

            // Tab labels
            _tabLabels = new Label[TabKeys.Length];
            int xPos = 8;

            for (int i = 0; i < TabKeys.Length; i++)
            {
                int index = i; // capture for closure
                var lbl = new Label
                {
                    Text = TabNames[i],
                    AutoSize = true,
                    Location = new Point(xPos, 9),
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                    ForeColor = Color.FromArgb(96, 96, 96),
                    Cursor = Cursors.Hand,
                    Padding = new Padding(6, 0, 6, 0),
                    Tag = TabKeys[i]
                };

                lbl.Click += (s, e) => SelectTab(TabKeys[index]);

                lbl.MouseEnter += (s, e) =>
                {
                    if (TabKeys[index] != _activeTabKey)
                        lbl.ForeColor = Color.FromArgb(50, 50, 50);
                };

                lbl.MouseLeave += (s, e) =>
                {
                    if (TabKeys[index] != _activeTabKey)
                        lbl.ForeColor = Color.FromArgb(96, 96, 96);
                };

                _tabLabels[i] = lbl;
                _tabPanel.Controls.Add(lbl);
                lbl.BringToFront();

                xPos += lbl.PreferredWidth + 16;
            }

            // Default selection
            UpdateTabVisuals("console");
        }

        // ── Entity Bar ──

        private void BuildEntityBar()
        {
            _headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 36,
                BackColor = Color.FromArgb(250, 250, 250),
                Padding = new Padding(8, 4, 8, 4),
                Visible = false
            };

            var lblEntity = new Label
            {
                Text = "Entity:",
                AutoSize = true,
                Location = new Point(8, 10),
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(96, 96, 96)
            };

            _entityDropdown = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f),
                Width = 260,
                Location = new Point(56, 6)
            };
            _entityDropdown.SelectedIndexChanged += OnEntitySelected;

            _headerPanel.Controls.Add(lblEntity);
            _headerPanel.Controls.Add(_entityDropdown);

            // Bottom border
            _headerPanel.Controls.Add(new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = Color.FromArgb(229, 229, 229)
            });
        }

        // ════════════════════════════════════════════════════════════
        // TAB MANAGEMENT
        // ════════════════════════════════════════════════════════════

        private void SelectTab(string key)
        {
            if (key == _activeTabKey && key == _currentView) return;

            _activeTabKey = key;
            UpdateTabVisuals(key);
            OnTabChanged(key);
        }

        private void UpdateTabVisuals(string activeKey)
        {
            for (int i = 0; i < TabKeys.Length; i++)
            {
                bool isActive = TabKeys[i] == activeKey;

                _tabLabels[i].Font = new Font("Segoe UI", 9.5f,
                    isActive ? FontStyle.Bold : FontStyle.Regular);
                _tabLabels[i].ForeColor = isActive
                    ? Color.FromArgb(0, 120, 212)
                    : Color.FromArgb(96, 96, 96);

                if (isActive)
                {
                    _tabUnderline.SetBounds(
                        _tabLabels[i].Left,
                        _tabPanel.Height - 3,
                        _tabLabels[i].Width,
                        2);
                    _tabUnderline.Visible = true;
                    _tabUnderline.BringToFront();
                }
            }
        }

        // ════════════════════════════════════════════════════════════
        // VIEW ROUTING
        // ════════════════════════════════════════════════════════════

        private void OnTabChanged(string tabKey)
        {
            // Auto-select the first entity only for per-entity detail views. Console defaults to its
            // fleet view (null = "All entities") and Dashboard ignores entity selection — neither
            // should force a specific entity.
            if (tabKey != "dashboard" && tabKey != "console" && string.IsNullOrEmpty(_selectedEntityKey))
            {
                var first = _registry?.GetAll()?.FirstOrDefault();
                if (first != null)
                    _selectedEntityKey = first.EntityKey;
            }

            LoadView(tabKey);
        }

        private void LoadView(string viewKey)
        {
            _currentView = viewKey;

            try
            {
                string html;

                switch (viewKey)
                {
                    case "console":
                        _headerPanel.Visible = true;
                        PopulateDropdown();
                        html = BuildConsole();
                        break;

                    case "dashboard":
                        _headerPanel.Visible = false;
                        html = BuildDashboard();
                        break;

                    case "info":
                        _headerPanel.Visible = true;
                        PopulateDropdown();
                        html = BuildInfo();
                        break;

                    case "run":
                        _headerPanel.Visible = true;
                        PopulateDropdown();
                        html = BuildRun();
                        break;

                    case "rawlog":
                        _headerPanel.Visible = true;
                        PopulateDropdown();
                        html = BuildRawLog();
                        break;

                    case "log":
                        _headerPanel.Visible = true;
                        PopulateDropdown();
                        html = BuildLogExplorer();
                        break;

                    default:
                        html = EtlStyles.WrapPage(
                            EtlStyles.Alert("info", "Coming Soon",
                                $"The '{viewKey}' view is under development."));
                        break;
                }

                SetHtml(html);
            }
            catch (Exception ex)
            {
                SetHtml(EtlStyles.WrapPage(
                    EtlStyles.Alert("error", "Render Error", ex.Message)));
            }
        }

        // ════════════════════════════════════════════════════════════
        // VIEW BUILDERS
        // ════════════════════════════════════════════════════════════

        private string BuildConsole() =>
            EtlStyles.WrapPage(EtlConsoleBuilder.Build(_registry, _db, _pipeLog, _security, _selectedEntityKey));

        private string BuildDashboard() =>
            EtlDashboardBuilder.Build(_registry, _db, _pipeLog);

        private string BuildInfo()
        {
            var ctx = GetSelectedContext();
            return EtlStyles.WrapPage(EtlInfoBuilder.Build(ctx, _db, _pipeLog, _security));
        }

        private string BuildRun()
        {
            var ctx = GetSelectedContext();
            return EtlStyles.WrapPage(EtlRunBuilder.Build(ctx, _db, _pipeLog, _security));
        }

        private string BuildRawLog()
        {
            var ctx = GetSelectedContext();
            return EtlStyles.WrapPage(EtlRawLogBuilder.Build(ctx, _pipeLog));
        }

        private string BuildLogExplorer()
        {
            var ctx = GetSelectedContext();   // null = "All entities" → explorer shows all
            return EtlStyles.WrapPage(EtlLogExplorerBuilder.Build(ctx, _pipeLog));
        }

        // ════════════════════════════════════════════════════════════
        // EVENT HANDLERS
        // ════════════════════════════════════════════════════════════

        private void OnEntitySelected(object sender, EventArgs e)
        {
            if (_suppressEntityEvent) return;   // programmatic population, not a user pick

            var item = _entityDropdown.SelectedItem as EntityItem;
            if (item == null || item.Key == _selectedEntityKey) return;

            _selectedEntityKey = item.Key;   // null = "All entities" (Console fleet view)
            LoadView(_currentView);
        }

        private void OnBrowserNavigating(object sender, WebBrowserNavigatingEventArgs e)
        {
            string url = e.Url?.ToString() ?? "";

            if (url == "about:blank" || url.StartsWith("res://")) return;

            if (url.Contains("view:") || url.Contains("entity:"))
            {
                e.Cancel = true;

                string command = url;
                int idx = command.LastIndexOf('/');
                if (idx >= 0) command = command.Substring(idx + 1);

                if (command.StartsWith("view:"))
                {
                    SelectTab(command.Substring(5));
                }
                else if (command.StartsWith("entity:"))
                {
                    // Drill from the fleet view into one entity's Console. Sync the dropdown to match,
                    // then (re)render Console — calling LoadView directly because SelectTab is a no-op
                    // when Console is already the active tab.
                    _selectedEntityKey = command.Substring(7);
                    SelectEntityInDropdown(_selectedEntityKey);
                    if (_activeTabKey != "console") SelectTab("console");
                    else LoadView("console");
                }
            }
        }

        // ════════════════════════════════════════════════════════════
        // ENTITY DROPDOWN
        // ════════════════════════════════════════════════════════════

        private void PopulateDropdown()
        {
            if (_entityDropdown.Items.Count > 0) return;
            if (_registry == null || _registry.Count == 0) return;

            // Programmatic population fires SelectedIndexChanged; suppress it so it isn't mistaken
            // for a user pick (which would re-render mid-build).
            _suppressEntityEvent = true;
            try
            {
                _entityDropdown.Items.Clear();

                // "All entities" sentinel (Key = null) — drives the Console fleet view.
                _entityDropdown.Items.Add(new EntityItem { Key = null, Display = "All entities" });

                foreach (var ctx in _registry.GetAll().OrderBy(c => c.DisplayName ?? c.EntityKey))
                    _entityDropdown.Items.Add(new EntityItem
                    {
                        Key = ctx.EntityKey,
                        Display = ctx.DisplayName ?? ctx.EntityKey
                    });

                // Restore the current selection; default to "All entities" (index 0) when none.
                int idx = 0;
                if (!string.IsNullOrEmpty(_selectedEntityKey))
                    for (int i = 0; i < _entityDropdown.Items.Count; i++)
                        if (((EntityItem)_entityDropdown.Items[i]).Key == _selectedEntityKey) { idx = i; break; }

                _entityDropdown.SelectedIndex = idx;
                _selectedEntityKey = ((EntityItem)_entityDropdown.Items[idx]).Key;
            }
            finally { _suppressEntityEvent = false; }
        }

        private TableMetadataContext GetSelectedContext()
        {
            if (string.IsNullOrEmpty(_selectedEntityKey)) return null;
            return _registry?.Get(_selectedEntityKey);
        }

        /// <summary>Sets the entity dropdown's selection to match <paramref name="key"/> without firing
        /// the user-pick handler. Used when navigation (an entity link) changes the selection in code.</summary>
        private void SelectEntityInDropdown(string key)
        {
            if (_entityDropdown == null || _entityDropdown.Items.Count == 0) return;
            _suppressEntityEvent = true;
            try
            {
                for (int i = 0; i < _entityDropdown.Items.Count; i++)
                    if (((EntityItem)_entityDropdown.Items[i]).Key == key)
                    {
                        _entityDropdown.SelectedIndex = i;
                        break;
                    }
            }
            finally { _suppressEntityEvent = false; }
        }

        // ════════════════════════════════════════════════════════════
        // HTML RENDERING
        // ════════════════════════════════════════════════════════════

        private void SetHtml(string html)
        {
            try
            {
                if (_browser == null || _browser.IsDisposed) return;
                _browser.DocumentText = html ?? "<!DOCTYPE html><html><body></body></html>";
            }
            catch { /* intentional: setting browser content can fail transiently during navigation — non-fatal */ }
        }

        // ════════════════════════════════════════════════════════════
        // CLEANUP
        // ════════════════════════════════════════════════════════════

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try
                {
                    if (_browser != null)
                    {
                        _browser.Navigating -= OnBrowserNavigating;
                        _browser.Dispose();
                        _browser = null;
                    }

                    if (_entityDropdown != null)
                    {
                        _entityDropdown.SelectedIndexChanged -= OnEntitySelected;
                        _entityDropdown.Dispose();
                        _entityDropdown = null;
                    }

                    _tabPanel?.Dispose();
                    _tabPanel = null;

                    _headerPanel?.Dispose();
                    _headerPanel = null;
                }
                catch { /* intentional: Dispose must never throw */ }
            }

            base.Dispose(disposing);
        }

        // ════════════════════════════════════════════════════════════
        // INNER TYPES
        // ════════════════════════════════════════════════════════════

        private sealed class EntityItem
        {
            public string Key;
            public string Display;
            public override string ToString() => Display;
        }
    }
}