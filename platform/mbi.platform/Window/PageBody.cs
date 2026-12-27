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

        /// <summary>
        /// Takes a command key pressed anywhere in the body, before the control it was sent to, which it is given; false leaves the key
        /// to that control.
        /// </summary>
        public Func<Control, Keys, bool> CommandKey { get; set; }

        /// <inheritdoc />
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
            CommandKey?.Invoke(FromChildHandle(msg.HWnd), keyData) == true || base.ProcessCmdKey(ref msg, keyData);

        private Action<IntPtr> _look;

        /// <summary>
        /// The window's look for the bar of the part that scrolls (<see cref="IWindowFrameApi.SetExplorerLook"/>), dark in a dark
        /// pack: taken now, and by each such part as Windows makes it, one a page is filled with again included.
        /// </summary>
        internal void TakeLook(Action<IntPtr> look)
        {
            _look = look;
            foreach (ScrollPart scroll in Controls.OfType<ScrollPart>())
                if (scroll.IsHandleCreated) _look?.Invoke(scroll.Handle);
        }

        /// <summary>A part that scrolls, for the page's tables, held in one part that sizes itself to them: it takes the room under the lines at the top.</summary>
        public static Panel MakeScroll() => new ScrollPart();

        /// <summary>Whether a mouse button is down now, for tests to say.</summary>
        internal static Func<bool> MouseIsDown { get; set; } = () => MouseButtons != MouseButtons.None;

        /// <summary>The size of a part at this place that reaches the page's right and bottom edges.</summary>
        internal static void ReachEdges(PageBody page, int x, int y, ref int width, ref int height)
        {
            width = Math.Max(0, page.ClientSize.Width - x);
            height = Math.Max(0, page.ClientSize.Height - y);
        }

        private sealed class ScrollPart : Panel
        {
            public ScrollPart()
            {
                Dock = DockStyle.Fill;
                AutoScroll = true;
            }

            // Docked under the page's lines as any part, then out to the page's right and bottom edges.
            protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
            {
                if (Parent is PageBody page) ReachEdges(page, x, y, ref width, ref height);
                base.SetBoundsCore(x, y, width, height, specified);
            }

            // WinForms scrolls to the control that takes the keys, by Tab, on the window's return and as a typed value is taken. A
            // table is often higher than the page, so the page goes to its current cell, and no further than that needs (#1860). A
            // press of the mouse is on what is in view already: moving the page would take it from under the pointer.
            protected override Point ScrollToControl(Control activeControl)
            {
                if (!(activeControl is TableEditor grid) || grid.CurrentCell == null) return base.ScrollToControl(activeControl);
                if (!MouseIsDown()) TableView.ScrollPageTo(grid);
                return DisplayRectangle.Location;
            }

            protected override void OnLayout(LayoutEventArgs levent)
            {
                int inset = (Parent as PageBody)?.Inset ?? 0;
                Padding = new Padding(0, 0, inset, 0);
                // WinForms leaves a scrolling part's own bottom padding out of what it scrolls, so its content carries that room.
                foreach (Control content in Controls) content.Padding = new Padding(0, 0, 0, inset);
                base.OnLayout(levent);
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                (Parent as PageBody)?._look?.Invoke(Handle);
            }
        }
    }
}
