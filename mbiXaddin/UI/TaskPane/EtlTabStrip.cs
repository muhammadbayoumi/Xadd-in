/* ========================================================================================================
 * FILE: EtlTabStrip.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views.EtlInspector
 * --------------------------------------------------------------------------------------------------------
 * Modern Fluent-style tab strip control for WinForms.
 * Replaces RadioButtons with a segmented control that matches Microsoft's Fluent Design.
 *
 * USAGE:
 *   var tabs = new EtlTabStrip();
 *   tabs.AddTab("dashboard", "📊 Dashboard");
 *   tabs.AddTab("info",      "📋 Info");
 *   tabs.AddTab("flow",      "▶ Flow");
 *   tabs.AddTab("log",       "📈 Log");
 *   tabs.TabChanged += (key) => LoadView(key);
 *   tabs.SelectTab("dashboard");
 *
 * DESIGN:
 *   - Uses standard Button controls (no custom painting)
 *   - Active tab has accent underline + bold text
 *   - Hover effect via MouseEnter/MouseLeave
 *   - Keyboard accessible (Tab + Enter)
 *   - SystemColors for native look
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views.EtlInspector
{
    /// <summary>
    /// Modern tab strip — Fluent Design inspired.
    /// Each tab is a flat Button with an accent underline when active.
    /// </summary>
    public sealed class EtlTabStrip : UserControl
    {
        // ── Design Tokens (Fluent) ──
        private static readonly Color AccentColor = Color.FromArgb(0, 120, 212);    // #0078D4 — Microsoft Blue
        private static readonly Color HoverBg = Color.FromArgb(243, 243, 243);       // #F3F3F3
        private static readonly Color ActiveBg = Color.FromArgb(255, 255, 255);      // White
        private static readonly Color InactiveFg = Color.FromArgb(96, 96, 96);       // #606060
        private static readonly Color ActiveFg = Color.FromArgb(0, 0, 0);            // Black
        private static readonly Color BorderColor = Color.FromArgb(229, 229, 229);   // #E5E5E5

        private readonly FlowLayoutPanel _tabPanel;
        private readonly Panel _underline;
        private readonly List<TabInfo> _tabs = new List<TabInfo>();
        private string _activeKey;

        /// <summary>Fires when user clicks a different tab. Receives the tab key.</summary>
        public event Action<string> TabChanged;

        /// <summary>Currently selected tab key.</summary>
        public string ActiveTab => _activeKey;

        public EtlTabStrip()
        {
            Height = 38;
            Dock = DockStyle.Top;
            BackColor = ActiveBg;
            Padding = new Padding(4, 0, 4, 0);

            // ── Tab container ──
            _tabPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = false,
                BackColor = ActiveBg,
                Padding = new Padding(0),
                Margin = new Padding(0)
            };

            // ── Bottom border line ──
            var bottomBorder = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = BorderColor
            };

            // ── Active tab underline (accent) ──
            _underline = new Panel
            {
                Height = 2,
                BackColor = AccentColor,
                Visible = false
            };

            Controls.Add(_tabPanel);
            Controls.Add(_underline);
            Controls.Add(bottomBorder);

            _tabPanel.BringToFront();
        }

        /// <summary>
        /// Adds a tab to the strip.
        /// </summary>
        /// <param name="key">Unique identifier for this tab.</param>
        /// <param name="label">Display text (supports emoji prefix).</param>
        public void AddTab(string key, string label)
        {
            var btn = new Button
            {
                Text = label,
                FlatStyle = FlatStyle.Flat,
                AutoSize = false,
                Height = 34,
                Width = MeasureTabWidth(label),
                Margin = new Padding(1, 2, 1, 0),
                Padding = new Padding(8, 0, 8, 0),
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                ForeColor = InactiveFg,
                BackColor = ActiveBg,
                TextAlign = ContentAlignment.MiddleCenter,
                TabStop = true,
                Tag = key
            };

            // Remove button border
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = HoverBg;
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(235, 235, 235);

            // Events
            btn.Click += (s, e) => SelectTab(key);
            btn.MouseEnter += (s, e) =>
            {
                if (key != _activeKey)
                    btn.BackColor = HoverBg;
            };
            btn.MouseLeave += (s, e) =>
            {
                if (key != _activeKey)
                    btn.BackColor = ActiveBg;
            };

            _tabPanel.Controls.Add(btn);
            _tabs.Add(new TabInfo { Key = key, Label = label, Button = btn });

            // Auto-select first tab
            if (_tabs.Count == 1)
                SelectTab(key);
        }

        /// <summary>
        /// Selects a tab by key. Updates visual state and fires TabChanged.
        /// </summary>
        public void SelectTab(string key)
        {
            if (key == _activeKey) return;

            _activeKey = key;

            foreach (var tab in _tabs)
            {
                bool isActive = string.Equals(tab.Key, key, StringComparison.OrdinalIgnoreCase);

                tab.Button.Font = new Font("Segoe UI", 9f,
                    isActive ? FontStyle.Bold : FontStyle.Regular);
                tab.Button.ForeColor = isActive ? ActiveFg : InactiveFg;
                tab.Button.BackColor = ActiveBg;
            }

            UpdateUnderline(key);
            TabChanged?.Invoke(key);
        }

        /// <summary>
        /// Updates the badge/label of an existing tab.
        /// Useful for showing counts: "📈 Log (3)"
        /// </summary>
        public void UpdateTabLabel(string key, string newLabel)
        {
            var tab = _tabs.Find(t =>
                string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));

            if (tab != null)
            {
                tab.Label = newLabel;
                tab.Button.Text = newLabel;
                tab.Button.Width = MeasureTabWidth(newLabel);
            }
        }

        /// <summary>
        /// Enables or disables a tab.
        /// </summary>
        public void SetTabEnabled(string key, bool enabled)
        {
            var tab = _tabs.Find(t =>
                string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));

            if (tab != null)
            {
                tab.Button.Enabled = enabled;
                tab.Button.ForeColor = enabled ? InactiveFg : Color.FromArgb(180, 180, 180);
            }
        }

        // ── Underline positioning ──

        private void UpdateUnderline(string key)
        {
            var tab = _tabs.Find(t =>
                string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));

            if (tab == null)
            {
                _underline.Visible = false;
                return;
            }

            var btn = tab.Button;
            var pos = btn.PointToScreen(Point.Empty);
            var local = _tabPanel.PointToClient(pos);

            _underline.SetBounds(
                local.X + _tabPanel.Left + Padding.Left,
                Height - 3,
                btn.Width,
                2);
            _underline.Visible = true;
            _underline.BringToFront();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (!string.IsNullOrEmpty(_activeKey))
                UpdateUnderline(_activeKey);
        }

        // ── Helpers ──

        private static int MeasureTabWidth(string label)
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero))
            {
                var size = g.MeasureString(label, new Font("Segoe UI", 9f, FontStyle.Bold));
                return (int)size.Width + 24; // padding
            }
        }

        private sealed class TabInfo
        {
            public string Key;
            public string Label;
            public Button Button;
        }
    }
}