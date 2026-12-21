using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// The canvas inside a pane that scrolls (#1288): RebarX's Drawing tab stacks canvases in a panel with AutoScroll, and
    /// the owner found the zoom and the pane's scroll fighting. A real WM_MOUSEWHEEL is sent to the canvas's window, as
    /// Windows sends it, so the message's way on to the parent is tested, not only <c>OnMouseWheel</c>. No window is shown
    /// (#879): each handle is made, never a window. A hidden pane works out no scroll bars, so the wheel messages that reach
    /// it are counted, not the scroll they would make (on a shown window, one notch scrolled it 120 px, #1288).
    /// </summary>
    public class DrawingCanvasPaneTests
    {
        private const int WmMouseWheel = 0x020A;

        // The wheel message's key state for Ctrl held (WM_MOUSEWHEEL's MK_CONTROL).
        private const int MkControl = 0x0008;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        // ---------- the wheel ----------

        [Fact]
        public void A_wheel_notch_the_canvas_zooms_does_not_also_scroll_the_pane()
        {
            using (Host host = new Host(DrawingCanvasTests.Piles()))
            {
                host.Wheel(SystemInformation.MouseWheelScrollDelta);

                Assert.True(host.Canvas.View.Scale > Fitted(host.Canvas), "the canvas zoomed in");
                Assert.Equal(0, host.Pane.Wheels);
            }
        }

        [Fact]
        public void At_the_fit_zooming_out_still_stays_with_the_canvas()
        {
            using (Host host = new Host(DrawingCanvasTests.Piles()))
            {
                host.Wheel(-SystemInformation.MouseWheelScrollDelta);

                Assert.Equal(Fitted(host.Canvas), host.Canvas.View.Scale, 9);
                Assert.Equal(0, host.Pane.Wheels);
            }
        }

        // ---------- in a pane that scrolls: the wheel scrolls, Ctrl+wheel zooms (the owner, 2026-12-21, #1288 Q1) ----------

        [Fact]
        public void Where_the_plain_wheel_does_not_zoom_it_scrolls_the_pane()
        {
            using (Host host = new Host(DrawingCanvasTests.Piles()))
            {
                host.Canvas.PlainWheelZooms = false;
                host.Wheel(SystemInformation.MouseWheelScrollDelta);

                Assert.Equal(1, host.Pane.Wheels);
                Assert.Equal(Fitted(host.Canvas), host.Canvas.View.Scale, 9);
            }
        }

        [Fact]
        public void Ctrl_wheel_zooms_about_the_pointer_and_stays_with_the_canvas()
        {
            using (Host host = new Host(DrawingCanvasTests.Piles()))
            {
                host.Canvas.PlainWheelZooms = false;
                host.Wheel(-SystemInformation.MouseWheelScrollDelta);   // sets the view, at the fit
                ViewTransform before = host.Canvas.View;
                Point2 under = before.ToWorld(Host.Pointer);
                host.Wheel(SystemInformation.MouseWheelScrollDelta, MkControl);

                Assert.Equal(1, host.Pane.Wheels);   // only the plain notch reached it
                Assert.Equal(before.Scale * DrawingCanvas.ZoomStep, host.Canvas.View.Scale, 9);
                PointF still = host.Canvas.View.ToDevice(under);
                Assert.Equal(Host.Pointer.X, still.X, 3);
                Assert.Equal(Host.Pointer.Y, still.Y, 3);
            }
        }

        [Fact]
        public void Ctrl_wheel_zooms_where_the_plain_wheel_zooms_too()
        {
            using (Host host = new Host(DrawingCanvasTests.Piles()))
            {
                host.Wheel(SystemInformation.MouseWheelScrollDelta, MkControl);

                Assert.True(host.Canvas.View.Scale > Fitted(host.Canvas));
                Assert.Equal(0, host.Pane.Wheels);
            }
        }

        [Fact]
        public void The_plain_wheel_zooms_by_default_as_on_a_page_with_one_drawing()
        {
            using (var canvas = new DrawingCanvas())
                Assert.True(canvas.PlainWheelZooms);   // #149 Q1
        }

        [Fact]
        public void At_the_zoom_cap_the_wheel_still_stays_with_the_canvas()
        {
            using (Host host = new Host(DrawingCanvasTests.Piles()))
            {
                for (int i = 0; i < 80; i++) host.Wheel(SystemInformation.MouseWheelScrollDelta);

                Assert.Equal(DrawingCanvas.MostScaleDipPerMetre * host.Canvas.Dpi / 96.0, host.Canvas.View.Scale, 6);
                Assert.Equal(0, host.Pane.Wheels);
            }
        }

        [Fact]
        public void Over_an_empty_drawing_the_wheel_scrolls_the_pane()
        {
            Scene empty = new Scene(new Point2(0, 0), new[] { new Layer("all", "drawing.bar.1", new Primitive[0], 0) }, 1, "v1");
            using (Host host = new Host(empty))
            {
                host.Wheel(-SystemInformation.MouseWheelScrollDelta);

                Assert.Equal(1, host.Pane.Wheels);
            }
        }

        [Fact]
        public void With_no_scene_the_wheel_scrolls_the_pane()
        {
            using (Host host = new Host(null))
            {
                host.Wheel(-SystemInformation.MouseWheelScrollDelta);

                Assert.Equal(1, host.Pane.Wheels);
            }
        }

        // ---------- the pane keeps its place ----------

        [Fact]
        public void A_click_on_a_canvas_partly_shown_keeps_the_pane_where_it_is()
        {
            using (var pane = new ScrollTo { Size = new Size(300, 200) })
            using (var canvas = new DrawingCanvas { Bounds = new Rectangle(0, 120, 300, 480) })
            {
                pane.Controls.Add(canvas);

                Assert.Equal(pane.DisplayRectangle.Location, pane.To(canvas));
            }
        }

        [Fact]
        public void Tabbing_to_a_canvas_partly_shown_still_brings_it_in()
        {
            // one pixel shows: its focus ring and the shapes the arrows select would stay out of view (#1292 gate, SHOULD-1)
            using (var pane = new ScrollTo { Size = new Size(300, 200), Pointer = false })
            using (var canvas = new DrawingCanvas())
            {
                pane.Controls.Add(canvas);
                canvas.Bounds = new Rectangle(0, 120, 300, 480);

                Assert.NotEqual(pane.DisplayRectangle.Location, pane.To(canvas));
            }
        }

        [Fact]
        public void Tabbing_to_a_canvas_out_of_view_still_brings_it_in()
        {
            using (var pane = new ScrollTo { Size = new Size(300, 200) })
            using (var canvas = new DrawingCanvas())
            {
                pane.Controls.Add(canvas);
                canvas.Bounds = new Rectangle(0, 400, 300, 480);

                Assert.NotEqual(pane.DisplayRectangle.Location, pane.To(canvas));
            }
        }

        [Fact]
        public void A_canvas_in_a_box_in_the_pane_is_placed_by_the_box()
        {
            // The pane's client area is 183 px high once its scroll bars show. A canvas 20 px down a box at 170 starts at 190,
            // out of view, though its own top (20) alone would say it shows; at the box's top it starts at 170, in view.
            using (var form = new Form { ClientSize = new Size(300, 200), ShowInTaskbar = false })
            using (var pane = new ScrollTo { Dock = DockStyle.Fill })
            using (var box = new Panel())
            using (var canvas = new DrawingCanvas())
            {
                form.Controls.Add(pane);
                pane.Controls.Add(box);
                box.Bounds = new Rectangle(0, 170, 300, 500);
                box.Controls.Add(canvas);
                canvas.Bounds = new Rectangle(0, 20, 300, 400);
                // the handles, parent first, so WinForms' own placing of an out-of-view control has screens to work from
                foreach (Control made in new Control[] { form, pane, box, canvas }) Assert.NotEqual(IntPtr.Zero, made.Handle);
                Assert.NotEqual(pane.DisplayRectangle.Location, pane.To(canvas));

                canvas.Bounds = new Rectangle(0, 0, 300, 400);
                Assert.Equal(pane.DisplayRectangle.Location, pane.To(canvas));
            }
        }

        // ---------- the paper's cap ----------

        [Theory]
        [MemberData(nameof(DrawingCanvasTests.Dpis), MemberType = typeof(DrawingCanvasTests))]
        public void A_sheet_in_millimetres_zooms_no_further_than_a_scene_in_metres(int dpi)
        {
            using (DrawingCanvasTests.TestCanvas canvas = DrawingCanvasTests.Canvas(Paper(), dpi, 400, 300))
            {
                canvas.MostScaleDipPerUnit = DrawingCanvas.MostScaleDipPerMillimetre;
                canvas.PaintOnce();
                for (int i = 0; i < 80; i++) canvas.Wheel(new Point(200, 150), SystemInformation.MouseWheelScrollDelta);

                double most = DrawingCanvas.MostScaleDipPerMillimetre * dpi / 96.0;
                Assert.Equal(most, canvas.View.Scale, 9);
            }
        }

        [Fact]
        public void The_paper_cap_is_20_DIP_a_millimetre()
        {
            // the metre scene's 20,000 DIP a metre (#149 stage 5 item 12), carried to a sheet's millimetre (#1288)
            Assert.Equal(20, DrawingCanvas.MostScaleDipPerMillimetre);
        }

        [Fact]
        public void A_small_sheet_is_fitted_at_the_paper_cap()
        {
            // a 0.1 mm square: its fit would pass the cap
            Scene tiny = DrawingCanvasTests.Scene("v1", DrawingCanvasTests.Line(new EntityRef("pile", "P1"), 0, 0, 0.1, 0.1));
            using (DrawingCanvasTests.TestCanvas canvas = DrawingCanvasTests.Canvas(tiny, 96, 400, 300))
            {
                canvas.MostScaleDipPerUnit = DrawingCanvas.MostScaleDipPerMillimetre;
                canvas.PaintOnce();

                Assert.Equal(DrawingCanvas.MostScaleDipPerMillimetre, canvas.View.Scale, 9);
            }
        }

        [Fact]
        public void A_metre_scene_keeps_the_metre_cap_by_default()
        {
            using (var canvas = new DrawingCanvas())
                Assert.Equal(DrawingCanvas.MostScaleDipPerMetre, canvas.MostScaleDipPerUnit);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void The_cap_is_a_finite_number_over_zero(double value)
        {
            using (var canvas = new DrawingCanvas())
                Assert.Throws<ArgumentOutOfRangeException>(() => canvas.MostScaleDipPerUnit = value);
        }

        [Fact]
        public void A_view_past_a_lowered_cap_is_brought_back_to_it()
        {
            using (DrawingCanvasTests.TestCanvas canvas = DrawingCanvasTests.Canvas(DrawingCanvasTests.Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                for (int i = 0; i < 10; i++) canvas.Key(Keys.Oemplus);
                double cap = canvas.View.Scale / 2;
                canvas.MostScaleDipPerUnit = cap;
                canvas.PaintOnce();

                Assert.Equal(cap, canvas.View.Scale, 9);
            }
        }

        [Fact]
        public void A_fitted_view_fits_again_under_a_lowered_cap()
        {
            using (DrawingCanvasTests.TestCanvas canvas = DrawingCanvasTests.Canvas(DrawingCanvasTests.Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                double cap = canvas.View.Scale / 2;
                canvas.MostScaleDipPerUnit = cap;
                canvas.PaintOnce();

                Assert.Equal(cap, canvas.View.Scale, 9);
            }
        }

        // A sheet's world unit is the paper's millimetre: an A1-sized frame, 841 by 594.
        private static Scene Paper()
            => DrawingCanvasTests.Scene("v1", DrawingCanvasTests.Line(new EntityRef("sheet", "frame"), 0, 0, 841, 594));

        // Fit's scale for the canvas as it stands: the piles carry no label, so the fit is the extents'.
        private static double Fitted(DrawingCanvas canvas)
            => ViewTransform.Fit(canvas.Scene.Extents, canvas.ClientSize, canvas.Dpi, DrawingCanvas.FitMarginDip, 1).Scale;

        // A form never shown, a pane that scrolls, and a canvas taller than the pane in it, as the Drawing tab stacks them.
        private sealed class Host : IDisposable
        {
            private readonly Form form = new Form { ClientSize = new Size(300, 200), ShowInTaskbar = false };

            public Host(Scene scene)
            {
                Pane = new WheelCountingPane { Dock = DockStyle.Fill, AutoScroll = true };
                Canvas = new DrawingCanvas { Dock = DockStyle.Top, Height = 600, Scene = scene };
                Pane.Controls.Add(Canvas);
                form.Controls.Add(Pane);
                // Each handle in turn, parent first: a hidden form makes none of its children's itself.
                foreach (Control made in new Control[] { form, Pane, Canvas }) Assert.NotEqual(IntPtr.Zero, made.Handle);
            }

            public WheelCountingPane Pane { get; }

            public DrawingCanvas Canvas { get; }

            public static readonly Point Pointer = new Point(150, 100);

            public void Wheel(int delta, int keys = 0)
            {
                Point screen = Canvas.PointToScreen(Pointer);
                var wParam = new IntPtr((delta << 16) | keys);
                var lParam = new IntPtr((screen.Y << 16) | (screen.X & 0xFFFF));
                SendMessage(Canvas.Handle, WmMouseWheel, wParam, lParam);
            }

            public void Dispose() => form.Dispose();
        }

        // The pane, counting the wheel messages that reach it.
        private sealed class WheelCountingPane : Panel
        {
            public int Wheels { get; private set; }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WmMouseWheel) Wheels++;
                base.WndProc(ref m);
            }
        }

        // The place a PlaceKeepingPanel scrolls to when a child takes the focus, as WinForms asks it.
        private sealed class ScrollTo : PlaceKeepingPanel
        {
            public bool Pointer { get; set; } = true;

            protected override bool FocusFromPointer => Pointer;

            public Point To(Control child) => ScrollToControl(child);
        }
    }
}
