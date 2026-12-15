using System;
using System.Drawing;
using System.Windows.Forms;

namespace SpE2
{
    /// <summary>A modeless window on Excel's thread, owned by Excel's main window, with one button.</summary>
    internal sealed class SpikeWindow : Form
    {
        public readonly Button RunButton;
        private readonly Label _status;

        public SpikeWindow(Action onRun)
        {
            Text = "SP-E2 spike window";
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(260, 90);
            RunButton = new Button { Text = "Run armed operation", Location = new Point(10, 10), Size = new Size(240, 40), Name = "spe2RunButton" };
            RunButton.Click += (s, e) => onRun();
            _status = new Label { Location = new Point(10, 58), Size = new Size(240, 24), Text = "idle" };
            Controls.Add(RunButton);
            Controls.Add(_status);
        }

        public void SetStatus(string s) { try { _status.Text = s; } catch { } }

        protected override bool ShowWithoutActivation => true;
    }

    internal sealed class Win32Owner : IWin32Window
    {
        public Win32Owner(IntPtr h) { Handle = h; }
        public IntPtr Handle { get; }
    }
}
