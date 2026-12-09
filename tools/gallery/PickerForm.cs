using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbiXaddin.Infrastructure.UI;

namespace mbi.gallery
{
    /// <summary>
    /// The picker: every scenario by surface and state. Open shows the surface as the product shows it (a dialog
    /// modal over the picker).
    /// </summary>
    internal sealed class PickerForm : Form
    {
        private readonly TreeView _tree;
        private readonly Font _font;

        public PickerForm(IReadOnlyList<Scenario> scenarios)
        {
            _font = DialogTheme.FontBody();

            Text = "mbi gallery";
            Font = _font;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(DialogTheme.Scale(420), DialogTheme.Scale(520));
            MinimumSize = new Size(DialogTheme.Scale(320), DialogTheme.Scale(320));

            _tree = new TreeView { Dock = DockStyle.Fill, HideSelection = false };
            foreach (IGrouping<string, Scenario> surface in scenarios.GroupBy(s => s.Surface))
            {
                TreeNode surfaceNode = _tree.Nodes.Add(surface.Key);
                foreach (Scenario scenario in surface)
                {
                    foreach (ScenarioSize size in scenario.Sizes)
                    {
                        string text = scenario.Sizes.Count > 1 ? $"{scenario.State}, {size}" : scenario.State;
                        surfaceNode.Nodes.Add(new TreeNode(text) { Tag = new Pick(scenario, size) });
                    }
                }
            }
            _tree.ExpandAll();
            _tree.NodeMouseDoubleClick += (s, e) => OpenSelected();
            _tree.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) OpenSelected(); };

            var open = new Button { Text = "Open", FlatStyle = FlatStyle.System, AutoSize = true };
            open.Click += (s, e) => OpenSelected();

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                Padding = new Padding(DialogTheme.Scale(8))
            };
            buttons.Controls.Add(open);

            Controls.Add(_tree);
            Controls.Add(buttons);
            AcceptButton = open;
        }

        private void OpenSelected()
        {
            var pick = _tree.SelectedNode?.Tag as Pick;
            if (pick == null) return;

            Form form;
            try
            {
                form = ScenarioHost.Build(pick.Scenario, pick.Size);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.ToString(), $"{pick.Scenario.Id} did not open", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (pick.Scenario.ShowMode == ShowMode.Modal)
            {
                using (form) form.ShowDialog(this);
            }
            else
            {
                form.FormClosed += (s, e) => form.Dispose();
                form.Show(this);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _font.Dispose();
            base.Dispose(disposing);
        }

        private sealed class Pick
        {
            public Pick(Scenario scenario, ScenarioSize size)
            {
                Scenario = scenario;
                Size = size;
            }

            public Scenario Scenario { get; }

            public ScenarioSize Size { get; }
        }
    }
}
