using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace mbi.platform.hosting
{
    /// <summary>A form that keeps its outer bounds when opening and restoring across different screen scales.</summary>
    public abstract class PlacementForm : Form
    {
        private const int WM_WINDOWPOSCHANGING = 0x0046;
        private const int WM_WINDOWPOSCHANGED = 0x0047;
        private const int SWP_NOSIZE = 0x0001;
        private const int SWP_NOMOVE = 0x0002;
        private bool _handlingPositionChange;

        /// <summary>Places the hidden window on its target screen before applying its saved state.</summary>
        protected void ApplyOpenPlacement(IShellWindowApi api, OpenPlacement placement)
        {
            int before = api.DpiOf(Handle);
            api.SetPlacement(Handle, placement.Normal);
            // Windows scales the requested size on a DPI change. Repeat once on the destination screen.
            if (api.DpiOf(Handle) != before) api.SetPlacement(Handle, placement.Normal);
            WindowState = placement.Maximized ? FormWindowState.Maximized : FormWindowState.Normal;
        }

        /// <inheritdoc/>
        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                // Back from minimized or maximized, WinForms sets the window's size again, with Windows' own caption and the frame
                // of the main screen's scale. So a window that draws its caption itself grew by one each time, on any screen, and
                // on another scale any window grew. Windows has already set the right size by then, so what WinForms asks for
                // meanwhile is refused.
                case WM_WINDOWPOSCHANGED:
                    bool before = _handlingPositionChange;
                    _handlingPositionChange = true;
                    try
                    {
                        base.WndProc(ref m);
                    }
                    finally
                    {
                        _handlingPositionChange = before;
                    }
                    return;

                case WM_WINDOWPOSCHANGING when _handlingPositionChange:
                    int flags = 2 * IntPtr.Size + 16;
                    Marshal.WriteInt32(m.LParam, flags, Marshal.ReadInt32(m.LParam, flags) | SWP_NOSIZE | SWP_NOMOVE);
                    break;
            }

            base.WndProc(ref m);
        }
    }
}
