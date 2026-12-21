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
