using System.Drawing;
using System.Windows.Forms;

namespace mbi.platform.drawing
{
    /// <summary>
    /// A panel that scrolls (AutoScroll) and stays where it is when a child it partly shows takes the focus (#1288). A
    /// plain panel scrolls a focused child into view, and a canvas taller than the panel is brought to its top: so a click
    /// on a drawing half scrolled out, which focuses the canvas, made the pane jump by hundreds of pixels (a shown window
    /// on a hidden desktop jumped from 700 to 520). A child wholly out of view, reached with Tab, is still scrolled in.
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
            if (activeControl != null && Shows(activeControl)) return DisplayRectangle.Location;
            return base.ScrollToControl(activeControl);
        }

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
