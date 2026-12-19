using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.window;
using mbiXaddin.Infrastructure.UI;

namespace mbi.gallery
{
    /// <summary>
    /// The page a table editor is drawn in until the window gives a page body its theme and DPI (R4): a plain window whose
    /// client area is the page, the editor filling it, in the theme's background and the dialog family's body text. The
    /// window passes the editor its DPI, as the mbi window passes it to every part (design-shell 4.3). A scenario's step
    /// runs once the window is shown, as the user's own action would.
    /// <para>
    /// Windows' DataError box is modal, and would stop a hidden capture or a test (#898): the host turns it off and keeps
    /// each error in <see cref="DataErrors"/>, which a scenario that settles has none of.
    /// </para>
    /// </summary>
    public sealed class TableEditorHost : Form
    {
        private readonly Action<TableEditorHost> _step;
        private readonly Func<TableEditorHost, bool> _done;
        private readonly List<string> _dataErrors = new List<string>();
        private bool _stepped;

        public TableEditorHost(WindowTheme theme, TableEditor editor, Action<TableEditorHost> step = null, Func<TableEditorHost, bool> done = null)
        {
            if (theme == null) throw new ArgumentNullException(nameof(theme));
            Editor = editor ?? throw new ArgumentNullException(nameof(editor));
            _step = step;
            _done = done;

            Font = DialogTheme.FontBody();
            AutoScaleMode = AutoScaleMode.None;
            Text = editor.Schema.DefaultName;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            BackColor = editor.Colours.Background;
            RightToLeft = RightToLeft.No;

            editor.DataError += (s, e) =>
            {
                e.ThrowException = false;
                _dataErrors.Add("row " + e.RowIndex + ", column " + e.ColumnIndex + ": " + e.Exception?.Message);
            };
            editor.Dock = DockStyle.Fill;
            Controls.Add(editor);
            HandleCreated += (s, e) => Editor.ApplyDpi(DeviceDpi);
            DpiChanged += (s, e) => Editor.ApplyDpi(e.DeviceDpiNew);
        }

        public TableEditor Editor { get; }

        /// <summary>Every DataError the grid raised, in order; Windows' modal box is turned off.</summary>
        public IReadOnlyList<string> DataErrors => _dataErrors.AsReadOnly();

        /// <summary>The step ran, the state it reaches holds, and the grid raised no DataError.</summary>
        public bool Ready => _stepped && _dataErrors.Count == 0 && (_done == null || _done(this));

        /// <summary>The × column: the grid's one button column.</summary>
        public static DataGridViewColumn DeleteColumnOf(TableEditor editor) =>
            editor.Columns.OfType<DataGridViewButtonColumn>().Single();

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Editor.ClearSelection();
            _step?.Invoke(this);
            _stepped = true;
        }

        /// <summary>
        /// Shows the focus cues Windows hides until the keyboard is used (WM_CHANGEUISTATE, UIS_CLEAR, UISF_HIDEFOCUS), as a
        /// keyboard user sees them: a scripted capture presses no key.
        /// </summary>
        public void RevealFocusCues()
        {
            SendMessage(Handle, 0x0127, (IntPtr)((1 << 16) | 2), IntPtr.Zero);
            Editor.Invalidate();
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        protected override void Dispose(bool disposing)
        {
            Font font = disposing ? Font : null;
            base.Dispose(disposing);
            font?.Dispose();
        }
    }
}
