/* ========================================================================================================
 * FILE: ControlPanelView.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * Pure navigation shell — Office-style flat tab strip.
 * Uses SystemColors exclusively — adapts to Windows Light/Dark theme automatically.
 * Zero business logic. Content lives in separate Panel classes.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    /// <summary>
    /// Implement on any tab content panel that needs to load data when activated.
    /// </summary>
    public interface IActivatable
    {
        void OnActivated();
    }

    public sealed class ControlPanelView : UserControl
    {
        private readonly List<TabDef> _tabs = new List<TabDef>();
        private readonly Panel _strip;
        private readonly Panel _indicator;
        private readonly Panel _content;
        private string _activeKey;

        private readonly Dictionary<string, Control> _cache
            = new Dictionary<string, Control>(StringComparer.OrdinalIgnoreCase);

        // ════════════════════════════════════════════════════════════
        // CONSTRUCTOR
        // ════════════════════════════════════════════════════════════

        public ControlPanelView()
        {
            SuspendLayout();
            Dock = DockStyle.Fill;
            BackColor = SystemColors.Control;

            // ── Tab strip ──
            _strip = new Panel
            {
                Dock = DockStyle.Top,
                Height = 36,
                BackColor = SystemColors.Window,
                Padding = new Padding(8, 0, 0, 0)
            };

            // Active tab indicator (blue line)
            _indicator = new Panel
            {
                Height = 2,
                BackColor = SystemColors.Highlight,
                Visible = false
            };
            _strip.Controls.Add(_indicator);

            // Bottom border
            _strip.Paint += (s, e) =>
            {
                using (var pen = new Pen(SystemColors.ControlLight))
                    e.Graphics.DrawLine(pen, 0, _strip.Height - 1, _strip.Width, _strip.Height - 1);
            };

            // ── Content ──
            _content = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = SystemColors.Window,
                Padding = Padding.Empty
            };

            Controls.Add(_content);
            Controls.Add(_strip);
            ResumeLayout(true);
        }

        // ════════════════════════════════════════════════════════════
        // PUBLIC API
        // ════════════════════════════════════════════════════════════

        public void AddTab(string key, string label, Func<Control> factory)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentNullException(nameof(key));
            if (factory == null) throw new ArgumentNullException(nameof(factory));

            var def = new TabDef { Key = key, Label = label, Factory = factory };
            _tabs.Add(def);

            var btn = new Label
            {
                Text = label,
                AutoSize = false,
                Width = TextRenderer.MeasureText(label, SystemFonts.MessageBoxFont).Width + 24,
                Height = 33,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = SystemFonts.MessageBoxFont,
                ForeColor = SystemColors.GrayText,
                Cursor = Cursors.Hand,
                BackColor = Color.Transparent,
                Location = new Point(GetNextX(), 0),
                Tag = def
            };

            btn.MouseEnter += (s, e) =>
            {
                if (_activeKey != def.Key)
                    ((Label)s).ForeColor = SystemColors.ControlText;
            };
            btn.MouseLeave += (s, e) =>
            {
                if (_activeKey != def.Key)
                    ((Label)s).ForeColor = SystemColors.GrayText;
            };
            btn.Click += (s, e) => ActivateTab(def.Key);

            def.Button = btn;
            _strip.Controls.Add(btn);
            btn.BringToFront();

            if (_tabs.Count == 1)
                ActivateTab(key);
        }

        public void ActivateTab(string key)
        {
            if (string.Equals(_activeKey, key, StringComparison.OrdinalIgnoreCase))
                return;

            var def = _tabs.Find(t =>
                string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));
            if (def == null) return;

            _content.SuspendLayout();
            try
            {
                // Hide current
                foreach (Control c in _content.Controls)
                    c.Visible = false;

                // Get or create
                if (!_cache.TryGetValue(key, out var panel))
                {
                    panel = def.Factory();
                    panel.Dock = DockStyle.Fill;
                    panel.Visible = false;
                    _cache[key] = panel;
                    _content.Controls.Add(panel);
                }

                panel.Visible = true;
                panel.BringToFront();

                // Update tab styles
                foreach (var t in _tabs)
                {
                    bool active = string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase);
                    t.Button.Font = active
                        ? new Font(SystemFonts.MessageBoxFont, FontStyle.Bold)
                        : SystemFonts.MessageBoxFont;
                    t.Button.ForeColor = active
                        ? SystemColors.ControlText
                        : SystemColors.GrayText;
                }

                // Move indicator
                _indicator.Visible = true;
                _indicator.Width = def.Button.Width;
                _indicator.Location = new Point(def.Button.Left, _strip.Height - 2);
                _indicator.BringToFront();

                _activeKey = key;

                // Notify
                if (panel is IActivatable a)
                    a.OnActivated();
            }
            finally
            {
                _content.ResumeLayout(true);
            }
        }

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        private int GetNextX()
        {
            int x = 8;
            foreach (var t in _tabs)
                if (t.Button != null)
                    x = t.Button.Right + 2;
            return x;
        }
        private sealed class TabDef
        {
            public string Key;
            public string Label;
            public Func<Control> Factory;
            public Label Button;
        }
    }
}