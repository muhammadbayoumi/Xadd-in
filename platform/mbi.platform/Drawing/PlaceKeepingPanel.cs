using System.Drawing;
using System.Windows.Forms;

namespace mbi.platform.drawing
{
    /// <summary>
    /// A panel that scrolls (AutoScroll) and stays where it is when a click gives the focus to a child it partly shows (#1288). A
    /// plain panel scrolls a focused child into view, and a canvas taller than the panel is brought to its top: so a click
    /// on a drawing half scrolled out, which focuses the canvas, made the pane jump by hundreds of pixels (a shown window
    /// on a hidden desktop jumped from 700 to 520). Focus that comes from the keyboard (Tab) still scrolls the child in, as a
    /// child wholly out of view always is.
    /// The body of a side-pane tab that stacks canvases uses it.
    /// </summary>
    public class PlaceKeepingPanel : Panel
    {
        /// <summary>Makes a panel that scrolls.</summary>
        public PlaceKeepingPanel()
        {
            AutoScroll = true;
        }

        /// <inheritdoc />
        protected override Point ScrollToControl(Control activeControl)
        {
            if (activeControl != null && FocusFromPointer && Shows(activeControl)) return DisplayRectangle.Location;
            return base.ScrollToControl(activeControl);
        }

        /// <summary>
        /// MOCK (#1379 stage 5 round 2, M-E3; WCAG 2.1.1): Page Up and Page Down scroll the panel by a page, and Ctrl+Home and
        /// Ctrl+End to its top and its end, whichever child has the focus: the keyboard then reaches what no child can take the
        /// focus for (a caption, the list after the last canvas), as the wheel does. A canvas keeps Home and its arrows.
        /// </summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (VerticalScroll.Visible)
            {
                int top = -AutoScrollPosition.Y, page = System.Math.Max(1, VerticalScroll.LargeChange);
                switch (keyData)
                {
                    case Keys.PageUp: AutoScrollPosition = new Point(-AutoScrollPosition.X, System.Math.Max(0, top - page)); return true;
                    case Keys.PageDown: AutoScrollPosition = new Point(-AutoScrollPosition.X, top + page); return true;
                    case Keys.Control | Keys.Home: AutoScrollPosition = new Point(-AutoScrollPosition.X, 0); return true;
                    case Keys.Control | Keys.End: AutoScrollPosition = new Point(-AutoScrollPosition.X, VerticalScroll.Maximum); return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>Whether the focus is coming from the pointer: a mouse button is down. A seam a test overrides.</summary>
        protected virtual bool FocusFromPointer => MouseButtons != MouseButtons.None;

        // Whether any of the control is inside the panel's client area: its bounds, carried up to the panel's coordinates.
        // WinForms asks only for a control inside the panel.
        private bool Shows(Control control)
        {
            Rectangle bounds = control.Bounds;
            for (Control above = control.Parent; above != null && above != this; above = above.Parent) bounds.Offset(above.Location);
            return ClientRectangle.IntersectsWith(bounds);
        }
    }
}
