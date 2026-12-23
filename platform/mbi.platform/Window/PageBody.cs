using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace mbi.platform.window
{
    /// <summary>
    /// A page's body that stacks its parts as concept v26's page does (<c>.main</c>, v26.html:53): the lines docked at its top
    /// stay, 14 px in from the page's sides, and what is under them stands as far in. A part that scrolls
    /// (<see cref="MakeScroll"/>) has that room inside it, so its bar stands at the page's edge and its content scrolls down to
    /// the page's foot (#1698).
    /// </summary>
    public sealed class PageBody : Panel
    {
        private int _inset;

        /// <summary>Creates an empty body, which fills its page.</summary>
        public PageBody()
        {
            Dock = DockStyle.Fill;
        }

        /// <summary>The page's room at its sides, in pixels: the page gives it, at the window's DPI.</summary>
        internal int Inset
        {
            get => _inset;
            set
            {
                if (_inset == value) return;
                _inset = value;
                Padding = new Padding(value);
                PerformLayout();
            }
        }

        /// <summary>A part that scrolls, for the page's tables, held in one part that sizes itself to them: it takes the room under the lines at the top.</summary>
        public static Panel MakeScroll() => new ScrollPart();

        /// <summary>Lays the parts out, then gives the one that scrolls the room left, out to the page's edge.</summary>
        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            ScrollPart scroll = Controls.OfType<ScrollPart>().FirstOrDefault();
            if (scroll == null) return;
            int top = Controls.Cast<Control>().Where(c => c.Visible && c.Dock == DockStyle.Top).Select(c => c.Bottom)
                              .DefaultIfEmpty(_inset).Max();
            scroll.Padding = new Padding(0, 0, _inset, 0);
            // WinForms leaves a scrolling part's own bottom padding out of what it scrolls, so its content carries that room.
            foreach (Control content in scroll.Controls) content.Padding = new Padding(0, 0, 0, _inset);
            scroll.Bounds = Rectangle.FromLTRB(_inset, top, Math.Max(_inset, ClientSize.Width), Math.Max(top, ClientSize.Height));
        }

        private sealed class ScrollPart : Panel
        {
            public ScrollPart()
            {
                AutoScroll = true;
            }
        }
    }
}
