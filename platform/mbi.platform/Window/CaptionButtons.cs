using System;
using System.Drawing;
using System.Windows.Forms;

namespace mbi.platform.window
{
    /// <summary>
    /// A3: minimise, maximise or restore, and close, drawn at the top row's end because the window draws its title bar
    /// (Oxygen rule <c>app-window-draws-its-title-bar</c>, decision 0028). Each is 46 logical pixels wide, as Claude's
    /// (oxygen#5 -7483940503) and as Windows' own caption buttons, with 10-pixel glyphs: both measured on Windows' own caption
    /// in Settings, Windows 11 26300 at 150 %, 2026-12-16 (69 px apart, glyphs 15 px; #306). They are as tall as the top row, with Windows' own glyphs from Segoe Fluent Icons (Windows 11) or Segoe MDL2
    /// Assets (Windows 10): E921, E922, E923 and E8BB (titlebar-design). Rest, under the pointer, pressed and inactive
    /// follow titlebar-design: a full-height backplate under the pointer, Close's in the theme's destructive role.
    /// <para>
    /// Minimise and close are client buttons and send Windows' own commands, so Windows does what it always does:
    /// minimise hides an owned window with no taskbar button (owner, #306 -7769626550, Q1). Maximise answers
    /// <c>HTMAXBUTTON</c> in the hit test for Snap layouts (<see cref="DrawnFrame"/>), so its pointer and press arrive as
    /// non-client messages, which the frame hands here through <see cref="ICaptionSurface"/> (#619).
    /// </para>
    /// </summary>
    internal sealed class CaptionButtons : Control, ICaptionSurface
    {
        public const int ButtonWidth = 46;

        private const int SC_MINIMIZE = 0xF020;
        private const int SC_MAXIMIZE = 0xF030;
        private const int SC_RESTORE = 0xF120;
        private const int SC_CLOSE = 0xF060;

        private readonly IWindowFrameApi _api;
        private WindowTheme _theme;
        private Font _glyphs;
        private int _dpi = 96;
        private CaptionPart _hover = CaptionPart.None;
        private CaptionPart _pressed = CaptionPart.None;
        private bool _windowActive = true;

        public CaptionButtons(WindowTheme theme, IWindowFrameApi api)
        {
            _theme = theme;
            _api = api;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleRole = AccessibleRole.TitleBar;
            AccessibleName = "Window controls";
            ApplyDpi(96);
        }

        /// <summary>Whether the window is active: the glyphs take tertiary-foreground while it is not (titlebar-design).</summary>
        public bool WindowActive
        {
            get { return _windowActive; }
            set
            {
                if (_windowActive == value) return;
                _windowActive = value;
                Invalidate();
            }
        }

        /// <summary>
        /// The button drawn under the pointer: this control's own mouse messages set it for minimise and close, and the
        /// frame's non-client ones for maximise.
        /// </summary>
        public CaptionPart Hover
        {
            get { return _hover; }
            set
            {
                if (_hover == value) return;
                _hover = value;
                Invalidate();
            }
        }

        /// <summary>The button held down: drawn pressed while the pointer is still over it.</summary>
        public CaptionPart Pressed
        {
            get { return _pressed; }
            set
            {
                if (_pressed == value) return;
                _pressed = value;
                Invalidate();
            }
        }

        public void ApplyTheme(WindowTheme theme)
        {
            _theme = theme;
            Invalidate();
        }

        public void ApplyDpi(int dpi)
        {
            _dpi = dpi;
            Font old = _glyphs;
            _glyphs = new Font(GlyphFamily(), 10f * dpi / 96f, GraphicsUnit.Pixel);
            old?.Dispose();
            Invalidate();
        }

        /// <summary>The width A3 takes at the window's DPI.</summary>
        public int PixelWidth => Scale(ButtonWidth) * 3;

        /// <summary>The maximise button's bounds, in this control's client coordinates.</summary>
        public Rectangle MaximizeBounds => BoundsOf(CaptionPart.Maximize);

        /// <summary>Which button a point in client coordinates is over.</summary>
        public CaptionPart PartAt(Point p)
        {
            if (!ClientRectangle.Contains(p)) return CaptionPart.None;
            int w = Scale(ButtonWidth);
            int i = Math.Min(2, p.X / Math.Max(1, w));
            return (CaptionPart)(i + 1);
        }

        private Rectangle BoundsOf(CaptionPart part)
        {
            int w = Scale(ButtonWidth);
            return new Rectangle(((int)part - 1) * w, 0, w, Height);
        }

        private int Scale(int logical) => (int)Math.Round(logical * _dpi / 96.0);

        private bool Maximized
        {
            get
            {
                Form form = FindForm();
                return form != null && form.WindowState == FormWindowState.Maximized;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(_theme.Background);
            Draw(e.Graphics, CaptionPart.Minimize, "");
            Draw(e.Graphics, CaptionPart.Maximize, Maximized ? "" : "");
            Draw(e.Graphics, CaptionPart.Close, "");
        }

        private void Draw(Graphics g, CaptionPart part, string glyph)
        {
            Rectangle r = BoundsOf(part);
            Color fore = _windowActive ? _theme.Glyph : _theme.InactiveForeground;
            bool down = _pressed == part && _hover == part;
            if (part == CaptionPart.Close && (_hover == part || down))
            {
                using (var b = new SolidBrush(_theme.CloseHover)) g.FillRectangle(b, r);
                fore = _theme.CloseHoverForeground;
            }
            else if (down || _hover == part)
            {
                using (var b = new SolidBrush(down ? _theme.Pressed : _theme.Hover)) g.FillRectangle(b, r);
                if (_theme.IsContrast) fore = SystemColors.HighlightText;
            }
            TextRenderer.DrawText(g, glyph, _glyphs, r, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Hover = PartAt(e.Location);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            Hover = CaptionPart.None;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Pressed = PartAt(e.Location);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            CaptionPart pressed = _pressed;
            Pressed = CaptionPart.None;
            if (e.Button != MouseButtons.Left || pressed == CaptionPart.None || pressed != PartAt(e.Location)) return;
            Press(pressed);
        }

        /// <summary>Sends the window Windows' own command for a button, as its caption button would.</summary>
        public void Press(CaptionPart part)
        {
            Form form = FindForm();
            if (form == null || !form.IsHandleCreated) return;
            int command;
            switch (part)
            {
                case CaptionPart.Minimize: command = SC_MINIMIZE; break;
                case CaptionPart.Maximize: command = Maximized ? SC_RESTORE : SC_MAXIMIZE; break;
                case CaptionPart.Close: command = SC_CLOSE; break;
                default: return;
            }
            _api.SystemCommand(form.Handle, command);
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new CaptionAccessible(this);

        protected override void Dispose(bool disposing)
        {
            if (disposing) _glyphs?.Dispose();
            base.Dispose(disposing);
        }

        private static string GlyphFamily()
        {
            foreach (FontFamily family in FontFamily.Families)
            {
                if (family.Name == "Segoe Fluent Icons") return family.Name;
            }
            return "Segoe MDL2 Assets";
        }

        /// <summary>The three buttons as push buttons, named as Windows names its own (UI Automation, MSAA).</summary>
        private sealed class CaptionAccessible : ControlAccessibleObject
        {
            private readonly CaptionButtons _owner;

            public CaptionAccessible(CaptionButtons owner) : base(owner)
            {
                _owner = owner;
            }

            public override int GetChildCount() => 3;

            public override AccessibleObject GetChild(int index) =>
                index >= 0 && index < 3 ? new Button(_owner, (CaptionPart)(index + 1)) : null;

            private sealed class Button : AccessibleObject
            {
                private readonly CaptionButtons _owner;
                private readonly CaptionPart _part;

                public Button(CaptionButtons owner, CaptionPart part)
                {
                    _owner = owner;
                    _part = part;
                }

                public override string Name
                {
                    get
                    {
                        switch (_part)
                        {
                            case CaptionPart.Minimize: return "Minimize";
                            case CaptionPart.Maximize: return _owner.Maximized ? "Restore" : "Maximize";
                            default: return "Close";
                        }
                    }
                }

                public override AccessibleRole Role => AccessibleRole.PushButton;

                public override string DefaultAction => "Press";

                public override AccessibleObject Parent => _owner.AccessibilityObject;

                public override Rectangle Bounds => _owner.RectangleToScreen(_owner.BoundsOf(_part));

                public override void DoDefaultAction() => _owner.Press(_part);
            }
        }
    }

    /// <summary>
    /// What the drawn frame changes on A3 from the non-client messages (#619): maximise's hover and press, since the hit
    /// test answers <c>HTMAXBUTTON</c> over it for Snap layouts, and the window's active state from <c>WM_NCACTIVATE</c>.
    /// </summary>
    internal interface ICaptionSurface
    {
        /// <summary>The button drawn under the pointer.</summary>
        CaptionPart Hover { get; set; }

        /// <summary>The button held down.</summary>
        CaptionPart Pressed { get; set; }

        /// <summary>Whether the window is active.</summary>
        bool WindowActive { get; set; }

        /// <summary>Does what the button does, as a press and release on it.</summary>
        void Press(CaptionPart part);
    }

    /// <summary>The buttons of A3, in their order from the left.</summary>
    internal enum CaptionPart
    {
        None = 0,
        Minimize = 1,
        Maximize = 2,
        Close = 3,
    }
}
