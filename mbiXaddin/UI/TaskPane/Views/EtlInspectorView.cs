/* ========================================================================================================
 * FILE: EtlInspectorView.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * Main container for the ETL Inspector TaskPane.
 * Manages layout, data collection, and view routing.
 *
 * ARCHITECTURE:
 *   EtlInspectorView (this file) — layout + routing + data
 *   ├── EtlTabStrip.cs           — Fluent tab control
 *   ├── EtlDashboardBuilder.cs   — Dashboard grid view
 *   ├── EtlSummaryBuilder.cs     — Quick summary on entity click
 *   ├── EtlInfoBuilder.cs        — Full detail info view
 *   ├── EtlFlowBuilder.cs        — Pipeline flow (Phase 5 — TODO)
 *   └── EtlLogBuilder.cs         — Log + persistent alerts (Phase 6 — TODO)
 *
 * VIEW ROUTING:
 *   "dashboard" → EtlDashboardBuilder.Build()   — default landing page
 *   "summary"   → EtlSummaryBuilder.Build()     — on entity click in grid
 *   "info"      → EtlInfoBuilder.Build()        — full detail
 *   "flow"      → EtlFlowBuilder.Build()        — TODO Phase 5
 *   "log"       → EtlLogBuilder.Build()         — TODO Phase 6
 * ======================================================================================================== */

using mbiXaddin.Core.Models;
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
    /// <summary>
    /// ETL Inspector — forensic view of the entire data pipeline.
    /// Uses WebBrowser for HTML rendering + EtlTabStrip for navigation.
    /// </summary>
    public sealed class EtlInspectorView : UserControl
    {
        private const string SourceName = "EtlInspector";

        // ── Dependencies ──
        private readonly IMetadataRegistry _registry;
        private readonly PipelineLogger _pipeLog;
        private readonly LocalDbManager _db;

        // ── Controls ──
        private TabControl _tabControl;
        private ComboBox _entityDropdown;
        private Panel _headerPanel;
        private WebBrowser _browser;

        // ── State ──
        private string _currentView = "dashboard";
        private string _selectedEntityKey;

        // ════════════════════════════════════════════════════════════
        // CONSTRUCTOR
        // ════════════════════════════════════════════════════════════

        public EtlInspectorView(
            IMetadataRegistry registry,
            PipelineLogger pipeLog,
            LocalDbManager db)
        {
            _registry = registry;
            _pipeLog = pipeLog;
            _db = db;

            Dock = DockStyle.Fill;
            BackColor = Color.White;

            BuildLayout();
            LoadView("dashboard");
        }

        // ════════════════════════════════════════════════════════════
        // LAYOUT
        // ════════════════════════════════════════════════════════════

        private void BuildLayout()
        {
            SuspendLayout();

            // ── Native TabControl ──
            _tabControl = new TabControl
            {
                Dock = DockStyle.Top,
                Height = 28,
                Font = new Font("Segoe UI", 9f),
                Appearance = TabAppearance.FlatButtons,
                ItemSize = new Size(70, 24),
                SizeMode = TabSizeMode.Fixed
            };

            _tabControl.TabPages.Add("dashboard", "Dashboard");
            _tabControl.TabPages.Add("info", "Info");
            _tabControl.TabPages.Add("flow", "Flow");
            _tabControl.TabPages.Add("log", "Log");

            _tabControl.SelectedIndexChanged += (s, e) =>
            {
                string key = _tabControl.SelectedTab?.Name ?? "dashboard";
                OnTabChanged(key);
            };

            // ── Header Panel (entity dropdown) ──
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

            var headerBorder = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = Color.FromArgb(229, 229, 229)
            };
            _headerPanel.Controls.Add(headerBorder);

            // ── WebBrowser ──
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

            // Assembly (bottom → top)
            Controls.Add(_browser);
            Controls.Add(_headerPanel);
            Controls.Add(_tabControl);

            ResumeLayout(true);
        }
        // ════════════════════════════════════════════════════════════
        // VIEW ROUTING
        // ════════════════════════════════════════════════════════════

        private void LoadView(string viewKey)
        {
            _currentView = viewKey;

            try
            {
                string html;

                switch (viewKey)
                {
                    case "dashboard":
                        _headerPanel.Visible = false;
                        html = BuildDashboard();
                        break;

                    case "summary":
                        _headerPanel.Visible = true;
                        PopulateDropdown();
                        html = BuildSummary();
                        break;

                    case "info":
                        _headerPanel.Visible = true;
                        PopulateDropdown();
                        html = BuildInfo();
                        break;

                    // TODO Phase 5:
                    case "flow":
                        _headerPanel.Visible = true;
                        PopulateDropdown();
                        html = BuildFlow();
                        break;


                    // TODO Phase 6:
                    case "log":
                        _headerPanel.Visible = true;
                        PopulateDropdown();
                        html = BuildLog();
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
        // VIEW BUILDERS (delegate to dedicated builder classes)
        // ════════════════════════════════════════════════════════════

        private string BuildDashboard()
        {
            return EtlDashboardBuilder.Build(_registry, _db, _pipeLog);
        }

        private string BuildSummary()
        {
            var ctx = GetSelectedContext();
            return EtlStyles.WrapPage(
                EtlSummaryBuilder.Build(ctx, _db, _pipeLog));
        }

        private string BuildInfo()
        {
            var ctx = GetSelectedContext();
            return EtlStyles.WrapPage(
                EtlInfoBuilder.Build(ctx, _db, _pipeLog));
        }

        // TODO Phase 5:
        private string BuildFlow()
        {
            var ctx = GetSelectedContext();
            return EtlStyles.WrapPage(
                EtlFlowBuilder.Build(ctx, _db, _pipeLog));
        }

        // TODO Phase 6:
        private string BuildLog()
        {
            var ctx = GetSelectedContext();
            return EtlStyles.WrapPage(
                EtlLogBuilder.Build(ctx, _db, _pipeLog));
        }
        // ════════════════════════════════════════════════════════════
        // EVENT HANDLERS
        // ════════════════════════════════════════════════════════════

        private void OnTabChanged(string tabKey)
        {
            // If switching to a detail view with no entity selected,
            // auto-select the first entity
            if (tabKey != "dashboard" && string.IsNullOrEmpty(_selectedEntityKey))
            {
                var first = _registry?.GetAll()?.FirstOrDefault();
                if (first != null)
                    _selectedEntityKey = first.EntityKey;
            }

            LoadView(tabKey);
        }

        private void OnEntitySelected(object sender, EventArgs e)
        {
            var item = _entityDropdown.SelectedItem as EntityItem;
            if (item == null || item.Key == _selectedEntityKey) return;

            _selectedEntityKey = item.Key;
            LoadView(_currentView);
        }

        /// <summary>
        /// Intercepts navigation from HTML (sendPrompt-style commands).
        /// Handles: "view:info", "view:flow", "view:log", "entity:T_DIESEL"
        /// </summary>
        private void OnBrowserNavigating(object sender, WebBrowserNavigatingEventArgs e)
        {
            string url = e.Url?.ToString() ?? "";

            // Ignore initial page load
            if (url == "about:blank" || url.StartsWith("res://")) return;

            // Handle custom commands
            if (url.Contains("view:") || url.Contains("entity:"))
            {
                e.Cancel = true;

                string command = url;
                // Extract command from URL fragments
                int idx = command.LastIndexOf('/');
                if (idx >= 0) command = command.Substring(idx + 1);

                if (command.StartsWith("view:"))
                {
                    string view = command.Substring(5);
                    SelectTabByName(view);
                }
                else if (command.StartsWith("entity:"))
                {
                    string entityKey = command.Substring(7);
                    _selectedEntityKey = entityKey;
                    SelectTabByName("info");
                }
            }
        }
        private void SelectTabByName(string name)
        {
            if (_tabControl == null) return;
            foreach (TabPage tab in _tabControl.TabPages)
            {
                if (string.Equals(tab.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    _tabControl.SelectedTab = tab;
                    return;
                }
            }
        }
        // ════════════════════════════════════════════════════════════
        // ENTITY DROPDOWN
        // ════════════════════════════════════════════════════════════

        private void PopulateDropdown()
        {
            if (_entityDropdown.Items.Count > 0) return; // already populated

            _entityDropdown.Items.Clear();

            if (_registry == null || _registry.Count == 0) return;

            foreach (var ctx in _registry.GetAll().OrderBy(c => c.DisplayName ?? c.EntityKey))
            {
                _entityDropdown.Items.Add(new EntityItem
                {
                    Key = ctx.EntityKey,
                    Display = $"{(ctx.IsActive ? "●" : "○")} {ctx.DisplayName ?? ctx.EntityKey}"
                });
            }

            // Select current entity or first
            if (!string.IsNullOrEmpty(_selectedEntityKey))
            {
                for (int i = 0; i < _entityDropdown.Items.Count; i++)
                {
                    if (((EntityItem)_entityDropdown.Items[i]).Key == _selectedEntityKey)
                    {
                        _entityDropdown.SelectedIndex = i;
                        return;
                    }
                }
            }

            if (_entityDropdown.Items.Count > 0)
            {
                _entityDropdown.SelectedIndex = 0;
                _selectedEntityKey = ((EntityItem)_entityDropdown.Items[0]).Key;
            }
        }

        private TableMetadataContext GetSelectedContext()
        {
            if (string.IsNullOrEmpty(_selectedEntityKey)) return null;
            return _registry?.Get(_selectedEntityKey);
        }

        // ════════════════════════════════════════════════════════════
        // HTML RENDERING
        // ════════════════════════════════════════════════════════════

        private void SetHtml(string html)
        {
            try
            {
                if (_browser.IsDisposed) return;
                _browser.DocumentText = html ?? "<!DOCTYPE html><html><body></body></html>";
            }
            catch
            {
                // WebBrowser can throw if Excel is shutting down
            }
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

                    if (_tabControl != null)
                    {
                        _tabControl.Dispose();
                        _tabControl = null;
                    }

                    if (_entityDropdown != null)
                    {
                        _entityDropdown.SelectedIndexChanged -= OnEntitySelected;
                        _entityDropdown.Dispose();
                        _entityDropdown = null;
                    }

                    _headerPanel?.Dispose();
                    _headerPanel = null;
                }
                catch { }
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