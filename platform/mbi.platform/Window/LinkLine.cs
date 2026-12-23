using System.Drawing;
using System.Windows.Forms;
using mbi.platform.drawing;

namespace mbi.platform.window
{
    /// <summary>
    /// A line of words in a body that is a link (#1439): Windows' own LinkLabel, so Tab reaches it, Enter follows it and a
    /// screen reader names it a link, in the look the window's links have (<see cref="DrawingCanvas"/>'s way to the log): the
    /// pack's link colour, underlined, on the body's own colour. The focused line has the window's focus ring in place of
    /// Windows' dotted one. The window's view makes it (<c>WindowView.CreateLink</c>) and draws it again at each theme.
    /// </summary>
    public sealed class LinkLine : LinkLabel
    {
        private Color _ring;

        internal LinkLine(string text, WindowTheme theme)
        {
            // A mark may hold an &, which is a character of it and never a key.
            UseMnemonic = false;
            AutoSize = true;
            LinkBehavior = LinkBehavior.AlwaysUnderline;
            Text = text;
            // Windows takes the & out of the name a screen reader hears, whatever UseMnemonic says.
            AccessibleName = text;
            ApplyTheme(theme);
        }

        /// <summary>The ring drawn round the focused line, for a test: empty while none is.</summary>
        internal Rectangle Ring => Focused && base.ShowFocusCues ? new Rectangle(0, 0, Width - 1, Height - 1) : Rectangle.Empty;

        internal void ApplyTheme(WindowTheme theme)
        {
            Color link = theme.Drawing.Of(DrawingPalettes.Link);
            LinkColor = link;
            ActiveLinkColor = link;
            VisitedLinkColor = link;
            _ring = theme.Focus;
            Invalidate();
        }

        /// <summary>Windows' dotted rectangle is left out: the window's ring stands in its place.</summary>
        protected override bool ShowFocusCues => false;

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Rectangle ring = Ring;
            if (ring.IsEmpty) return;
            using (var pen = new Pen(_ring)) e.Graphics.DrawRectangle(pen, ring);
        }

        /// <inheritdoc />
        protected override void OnGotFocus(System.EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnLostFocus(System.EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }
    }
}
