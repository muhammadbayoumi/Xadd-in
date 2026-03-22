/* ========================================================================================================
 * FILE: UserGuideView.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * User Guide shell — dropdown-based navigation between guide pages.
 * First page: Schema Reference (system tables documentation).
 * Future pages: Workflow, ETL Inspector, etc.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public sealed class UserGuideView : UserControl
    {
        private readonly ComboBox _cmbPage;
        private readonly Panel _content;
        private readonly List<PageDef> _pages = new List<PageDef>();
        private readonly Dictionary<string, Control> _cache
            = new Dictionary<string, Control>(StringComparer.OrdinalIgnoreCase);
        private string _activeKey;

        public UserGuideView()
        {
            SuspendLayout();
            Dock = DockStyle.Fill;
            BackColor = SystemColors.Window;

            // ── Header + Dropdown ──
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = SystemColors.Window,
                Padding = new Padding(12, 8, 12, 4)
            };

            header.Controls.Add(new Label
            {
                Text = "Guide:",
                Location = new Point(12, 14),
                AutoSize = true,
                Font = SystemFonts.MessageBoxFont,
                ForeColor = SystemColors.ControlText
            });

            _cmbPage = new ComboBox
            {
                Location = new Point(56, 11),
                Width = 260,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = SystemFonts.MessageBoxFont,
                FlatStyle = FlatStyle.System
            };
            _cmbPage.SelectedIndexChanged += OnPageChanged;
            header.Controls.Add(_cmbPage);

            // Separator
            var sep = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = SystemColors.ControlLight
            };

            _content = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = SystemColors.Window
            };

            Controls.Add(_content);
            Controls.Add(sep);
            Controls.Add(header);
            ResumeLayout(true);
        }

        public void AddPage(string key, string label, Func<Control> factory)
        {
            _pages.Add(new PageDef { Key = key, Label = label, Factory = factory });
            _cmbPage.Items.Add(label);
            if (_pages.Count == 1)
                _cmbPage.SelectedIndex = 0;
        }

        private void OnPageChanged(object sender, EventArgs e)
        {
            int idx = _cmbPage.SelectedIndex;
            if (idx < 0 || idx >= _pages.Count) return;
            var def = _pages[idx];
            if (string.Equals(_activeKey, def.Key, StringComparison.OrdinalIgnoreCase)) return;

            _content.SuspendLayout();
            foreach (Control c in _content.Controls) c.Visible = false;

            if (!_cache.TryGetValue(def.Key, out var panel))
            {
                panel = def.Factory();
                panel.Dock = DockStyle.Fill;
                panel.Visible = false;
                _cache[def.Key] = panel;
                _content.Controls.Add(panel);
            }

            panel.Visible = true;
            panel.BringToFront();
            _activeKey = def.Key;

            if (panel is IActivatable a) a.OnActivated();
            _content.ResumeLayout(true);
        }

        private sealed class PageDef
        {
            public string Key;
            public string Label;
            public Func<Control> Factory;
        }
    }
}