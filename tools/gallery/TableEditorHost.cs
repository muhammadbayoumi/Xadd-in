using System;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.window;
using mbiXaddin.Infrastructure.UI;

namespace mbi.gallery
{
    /// <summary>
    /// The page a table editor is drawn in until the window's frame exists (W-S6 is held): a plain form whose client area
    /// is the page's width and height, the editor filling it, in the theme's background and the dialog family's body font.
    /// A scenario's step runs once the form is shown, as the user's own action would.
    /// </summary>
    public sealed class TableEditorHost : Form
    {
        private readonly Action<TableEditorHost> _step;
        private readonly Func<TableEditorHost, bool> _done;
        private readonly Font _font;
        private bool _stepped;

        public TableEditorHost(EditorTheme theme, TableEditor editor, Action<TableEditorHost> step = null, Func<TableEditorHost, bool> done = null)
        {
            Theme = theme ?? throw new ArgumentNullException(nameof(theme));
            Editor = editor ?? throw new ArgumentNullException(nameof(editor));
            _step = step;
            _done = done;

            _font = DialogTheme.FontBody();
            Font = _font;
            AutoScaleMode = AutoScaleMode.None;
            Text = editor.Schema.DefaultName;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            BackColor = theme.Colours.Background;
            RightToLeft = RightToLeft.No;

            editor.Dock = DockStyle.Fill;
            Controls.Add(editor);
        }

        public EditorTheme Theme { get; }

        public TableEditor Editor { get; }

        /// <summary>The step ran and the state it reaches holds.</summary>
        public bool Ready => _stepped && (_done == null || _done(this));

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Editor.ClearSelection();
            _step?.Invoke(this);
            _stepped = true;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) _font.Dispose();
        }
    }
}
