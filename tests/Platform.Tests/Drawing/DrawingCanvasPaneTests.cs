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

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        // ---------- the wheel ----------

        [Fact]
        public void A_wheel_notch_the_canvas_zooms_does_not_also_scroll_the_pane()
        {
            using (Host host = new Host(DrawingCanvasTests.Piles()))
            {
                host.Wheel(-SystemInformation.MouseWheelScrollDelta);

                Assert.True(host.Canvas.View.Scale < Fitted(host.Canvas), "the canvas zoomed out");
                Assert.Equal(0, host.Pane.Wheels);
            }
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
                canvas.Bounds = new Rectangle(0, 120, 300, 480);

                Assert.Equal(pane.DisplayRectangle.Location, pane.To(canvas));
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
                // the same 20 DIP a millimetre as the metre scene's cap (#149 stage 5 item 12)
                Assert.Equal(DrawingCanvas.MostScaleDipPerMetre / 1000, DrawingCanvas.MostScaleDipPerMillimetre, 12);
            }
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

            public void Wheel(int delta)
            {
                Point screen = Canvas.PointToScreen(new Point(150, 100));
                var wParam = new IntPtr(delta << 16);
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
            public Point To(Control child) => ScrollToControl(child);
        }
    }
}
