using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.drawing;
using Oxygen.Tokens;
using Xunit;
using DrawingLabel = mbi.platform.drawing.Label;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// The drawing canvas (#149, C2): the back buffer, the fit, zoom and pan, hover and selection, the keys, the empty and
    /// failed states and the focus ring. The canvas is driven through a test subclass that paints into an off-screen
    /// bitmap; no window is shown (mbi-skills#179).
    /// </summary>
    public class DrawingCanvasTests
    {
        private static readonly EntityRef P1 = new EntityRef("pile", "P1");
        private static readonly EntityRef P2 = new EntityRef("pile", "P2");
        private static readonly EntityRef P3 = new EntityRef("pile", "P3");

        public static readonly TheoryData<int> Dpis = new TheoryData<int> { 96, 144, 192 };

        // ---------- the fit ----------

        [Theory]
        [MemberData(nameof(Dpis))]
        public void A_scene_opens_fitted_with_its_extents_inside_the_margin(int dpi)
        {
            using (TestCanvas canvas = Canvas(Piles(), dpi, 400, 300))
            {
                canvas.PaintOnce();
                ViewTransform view = canvas.View;
                Assert.NotNull(view);
                RectangleF box = DeviceBox(view, canvas.Scene.Extents);
                float margin = (float)(DrawingCanvas.FitMarginDip * dpi / 96);
                Assert.True(box.Left >= margin - 1 && box.Top >= margin - 1, $"{box}");
                Assert.True(box.Right <= 400 - margin + 1 && box.Bottom <= 300 - margin + 1, $"{box}");
                // and it is fitted, not merely inside: one side touches the margin
                Assert.True(Math.Abs(box.Left - margin) < 1.5 || Math.Abs(box.Top - margin) < 1.5, $"{box}");
            }
        }

        [Fact]
        public void The_fit_takes_the_labels_in()
        {
            // A label hangs off the right of the shapes: an extents-only fit would cut it.
            Scene scene = Scene("v1", Line(P1, 0, 0, 10, 0), Text(P1, 10, 0, "A LONG LABEL TO THE RIGHT", LabelAlignment.MiddleLeft));
            using (TestCanvas canvas = Canvas(scene, 96, 300, 200))
            {
                canvas.PaintOnce();
                RectangleF drawn = canvas.DrawnBoundsForTest(canvas.View);
                float margin = (float)DrawingCanvas.FitMarginDip;
                Assert.True(drawn.Left >= margin - 1 && drawn.Right <= 300 - margin + 1, $"{drawn}");
                ViewTransform extentsOnly = ViewTransform.Fit(scene.Extents, new Size(300, 200), 96, DrawingCanvas.FitMarginDip, 1);
                Assert.True(canvas.View.Scale < extentsOnly.Scale);
            }
        }

        [Fact]
        public void Labels_never_shrink_the_shapes_below_the_least_fit_share()
        {
            Scene scene = Scene("v1", Line(P1, 0, 0, 1, 0),
                Text(P1, 1, 0, new string('W', 60), LabelAlignment.MiddleLeft));
            using (TestCanvas canvas = Canvas(scene, 96, 300, 200))
            {
                canvas.PaintOnce();
                ViewTransform extentsOnly = ViewTransform.Fit(scene.Extents, new Size(300, 200), 96, DrawingCanvas.FitMarginDip, 1);
                Assert.True(canvas.View.Scale >= DrawingCanvas.LeastFitShare * extentsOnly.Scale - 1e-9);
            }
        }

        [Fact]
        public void A_fitted_view_fits_again_when_the_canvas_is_resized()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                double before = canvas.View.Scale;
                canvas.Size = new Size(800, 600);
                canvas.PaintOnce();
                Assert.True(canvas.View.Scale > before * 1.9);
            }
        }

        [Fact]
        public void A_zoomed_view_keeps_its_scale_and_centre_when_the_canvas_is_resized()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                canvas.Key(Keys.Oemplus);
                ViewTransform zoomed = canvas.View;
                canvas.Size = new Size(800, 600);
                canvas.PaintOnce();
                Assert.Equal(zoomed.Scale, canvas.View.Scale, 9);
                Assert.Equal(zoomed.WorldCentre.X, canvas.View.WorldCentre.X, 9);
                Assert.Equal(new Size(800, 600), canvas.View.Device);
            }
        }

        [Fact]
        public void Home_and_FitToExtents_fit_again()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                double fitted = canvas.View.Scale;
                canvas.Key(Keys.Oemplus);
                Assert.NotEqual(fitted, canvas.View.Scale);
                canvas.Key(Keys.Home);
                canvas.PaintOnce();
                Assert.Equal(fitted, canvas.View.Scale, 9);
                canvas.Key(Keys.Oemplus);
                canvas.FitToExtents();
                canvas.PaintOnce();
                Assert.Equal(fitted, canvas.View.Scale, 9);
            }
        }

        // ---------- zoom and pan ----------

        [Fact]
        public void The_wheel_zooms_by_1_2_a_notch_about_the_pointer()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                ViewTransform before = canvas.View;
                var pointer = new Point(120, 90);
                Point2 under = before.ToWorld(pointer);
                canvas.Wheel(pointer, SystemInformation.MouseWheelScrollDelta);
                Assert.Equal(before.Scale * DrawingCanvas.ZoomStep, canvas.View.Scale, 9);
                PointF still = canvas.View.ToDevice(under);
                Assert.Equal(pointer.X, still.X, 3);
                Assert.Equal(pointer.Y, still.Y, 3);
                canvas.Wheel(pointer, -2 * SystemInformation.MouseWheelScrollDelta);
                Assert.Equal(before.Scale / DrawingCanvas.ZoomStep, canvas.View.Scale, 9);
            }
        }

        [Theory]
        [MemberData(nameof(Dpis))]
        public void Zooming_in_stops_at_20000_DIP_a_metre(int dpi)
        {
            using (TestCanvas canvas = Canvas(Piles(), dpi, 400, 300))
            {
                canvas.PaintOnce();
                for (int i = 0; i < 200; i++) canvas.Key(Keys.Add);
                Assert.Equal(DrawingCanvas.MostScaleDipPerMetre * dpi / 96, canvas.View.Scale, 6);
            }
        }

        [Fact]
        public void Plus_and_minus_zoom_about_the_centre()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                ViewTransform before = canvas.View;
                canvas.Key(Keys.Oemplus);
                Assert.Equal(before.Scale * DrawingCanvas.ZoomStep, canvas.View.Scale, 9);
                Assert.Equal(before.WorldCentre.X, canvas.View.WorldCentre.X, 9);
                Assert.Equal(before.WorldCentre.Y, canvas.View.WorldCentre.Y, 9);
                canvas.Key(Keys.Subtract);
                canvas.Key(Keys.OemMinus);
                Assert.Equal(before.Scale / DrawingCanvas.ZoomStep, canvas.View.Scale, 9);
            }
        }

        [Theory]
        [MemberData(nameof(Dpis))]
        public void Ctrl_arrows_pan_48_DIP_showing_what_lies_that_way(int dpi)
        {
            using (TestCanvas canvas = Canvas(Piles(), dpi, 400, 300))
            {
                canvas.PaintOnce();
                ViewTransform before = canvas.View;
                canvas.Key(Keys.Right | Keys.Control);
                double moved = (canvas.View.WorldCentre.X - before.WorldCentre.X) * before.Scale;
                Assert.Equal(DrawingCanvas.KeyPanDip * dpi / 96, moved, 3);
                canvas.Key(Keys.Up | Keys.Control);
                double up = (canvas.View.WorldCentre.Y - before.WorldCentre.Y) * before.ScaleUp;
                Assert.Equal(DrawingCanvas.KeyPanDip * dpi / 96, up, 3);
                Assert.True(canvas.Selected.IsEmpty);
            }
        }

        [Fact]
        public void A_drag_pans_and_selects_nothing()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                ViewTransform before = canvas.View;
                Point start = Centre(canvas, P1);
                canvas.Press(start);
                canvas.Move(new Point(start.X + 30, start.Y + 20), MouseButtons.Left);
                canvas.Release(new Point(start.X + 30, start.Y + 20));
                PointF moved = canvas.View.ToDevice(before.ToWorld(start));
                Assert.Equal(start.X + 30, moved.X, 3);
                Assert.Equal(start.Y + 20, moved.Y, 3);
                Assert.True(canvas.Selected.IsEmpty);
            }
        }

        [Fact]
        public void A_DPI_change_keeps_the_same_part_of_the_drawing_shown()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                canvas.Key(Keys.Oemplus);
                ViewTransform before = canvas.View;
                canvas.ApplyDpi(192);
                Assert.Equal(192, canvas.Dpi);
                Assert.Equal(before.Scale * 2, canvas.View.Scale, 9);
                Assert.Equal(before.WorldCentre.X, canvas.View.WorldCentre.X, 9);
                Assert.Equal(192, canvas.View.Dpi);
            }
        }

        // ---------- selection, hover and keys ----------

        [Fact]
        public void A_click_selects_the_entity_under_the_pointer_and_says_so()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                var said = new List<EntityRef>();
                canvas.SelectionChanged += (s, e) => said.Add(e);
                canvas.Click(Centre(canvas, P2));
                Assert.Equal(P2, canvas.Selected);
                Assert.Equal(new[] { P2 }, said);
                canvas.Click(new Point(2, 2));
                Assert.True(canvas.Selected.IsEmpty);
                Assert.Equal(2, said.Count);
            }
        }

        [Fact]
        public void The_arrows_move_the_selection_in_order_and_stay_at_either_end()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                canvas.Key(Keys.Right);
                Assert.Equal(P1, canvas.Selected);
                canvas.Key(Keys.Down);
                Assert.Equal(P2, canvas.Selected);
                canvas.Key(Keys.Right);
                canvas.Key(Keys.Right);
                Assert.Equal(P3, canvas.Selected);
                canvas.Key(Keys.Left);
                Assert.Equal(P2, canvas.Selected);
                canvas.Key(Keys.Up);
                canvas.Key(Keys.Up);
                Assert.Equal(P1, canvas.Selected);
            }
        }

        [Fact]
        public void Enter_asks_for_the_selected_entitys_row_and_Escape_clears()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                var asked = new List<EntityRef>();
                canvas.GoToRow += (s, e) => asked.Add(e);
                canvas.Key(Keys.Enter);
                Assert.Empty(asked);
                canvas.Select(P3);
                canvas.Key(Keys.Enter);
                Assert.Equal(new[] { P3 }, asked);
                canvas.Key(Keys.Escape);
                Assert.True(canvas.Selected.IsEmpty);
            }
        }

        [Fact]
        public void Select_takes_the_tables_selection_and_drops_an_entity_the_scene_lacks()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.Select(P2);
                Assert.Equal(P2, canvas.Selected);
                canvas.Select(new EntityRef("pile", "P9"));
                Assert.True(canvas.Selected.IsEmpty);
            }
        }

        [Fact]
        public void A_new_scene_keeps_a_selection_it_still_holds_and_drops_one_it_does_not()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.Select(P3);
                canvas.Scene = Piles("v2");
                Assert.Equal(P3, canvas.Selected);
                canvas.Scene = Scene("v3", Line(P1, 0, 0, 1, 0));
                Assert.True(canvas.Selected.IsEmpty);
            }
        }

        [Fact]
        public void The_pointer_over_an_entity_hovers_it_with_a_hand()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                canvas.Move(Centre(canvas, P1), MouseButtons.None);
                Assert.Equal(P1, canvas.Hovered);
                Assert.Equal(Cursors.Hand, canvas.Cursor);
                canvas.Move(new Point(2, 2), MouseButtons.None);
                Assert.True(canvas.Hovered.IsEmpty);
                Assert.Equal(Cursors.Default, canvas.Cursor);
                canvas.Move(Centre(canvas, P1), MouseButtons.None);
                canvas.Leave();
                Assert.True(canvas.Hovered.IsEmpty);
            }
        }

        // ---------- the back buffer (#799: a full draw is ~85 ms at 2,000 shapes) ----------

        [Fact]
        public void Hover_and_selection_repaint_only_over_the_back_buffer()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                Assert.Equal(1, canvas.ScenePaints);
                canvas.Move(Centre(canvas, P1), MouseButtons.None);
                canvas.PaintOnce();
                canvas.Click(Centre(canvas, P2));
                canvas.PaintOnce();
                canvas.Key(Keys.Right);
                canvas.PaintOnce();
                Assert.Equal(1, canvas.ScenePaints);
            }
        }

        [Fact]
        public void The_back_buffer_is_painted_again_when_the_scene_view_palette_or_size_changes()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                canvas.Scene = Piles("v2");
                canvas.PaintOnce();
                Assert.Equal(2, canvas.ScenePaints);
                canvas.Key(Keys.Oemplus);
                canvas.PaintOnce();
                Assert.Equal(3, canvas.ScenePaints);
                canvas.Palette = DrawingPalettes.From(PackRegistry.ClayDark);
                canvas.PaintOnce();
                Assert.Equal(4, canvas.ScenePaints);
                canvas.Size = new Size(401, 300);
                canvas.PaintOnce();
                Assert.Equal(5, canvas.ScenePaints);
                canvas.ApplyDpi(144);
                canvas.PaintOnce();
                Assert.Equal(6, canvas.ScenePaints);
            }
        }

        [Fact]
        public void The_back_buffer_is_released_while_the_canvas_is_hidden()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                Assert.True(canvas.HasBuffer);
                canvas.Visible = false;
                Assert.False(canvas.HasBuffer);
                canvas.Visible = true;
                canvas.PaintOnce();
                Assert.True(canvas.HasBuffer);
                Assert.Equal(2, canvas.ScenePaints);
            }
        }

        [Fact]
        public void The_buffer_shows_the_scene_and_the_selection_is_drawn_over_it()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            using (Bitmap before = canvas.PaintOnce())
            {
                Point at = Centre(canvas, P2);
                Color drawn = before.GetPixel(at.X, at.Y);
                Assert.NotEqual(canvas.Palette.Background.ToArgb(), drawn.ToArgb());
                canvas.Select(P2);
                using (Bitmap after = canvas.PaintOnce())
                {
                    Assert.Equal(canvas.Palette.Selection.ToArgb(), after.GetPixel(at.X, at.Y).ToArgb());
                }
            }
        }

        // ---------- empty, failed, focus ----------

        [Fact]
        public void With_no_scene_the_canvas_draws_only_its_background()
        {
            using (var canvas = new TestCanvas())
            {
                canvas.Size = new Size(100, 80);
                using (Bitmap picture = canvas.PaintOnce())
                {
                    Assert.True(AllPixels(picture).All(c => c.ToArgb() == canvas.Palette.Background.ToArgb()));
                }
                Assert.Null(canvas.View);
                canvas.Key(Keys.Oemplus);   // no scene: the keys do nothing and nothing throws
                canvas.Wheel(new Point(10, 10), 120);
            }
        }

        [Fact]
        public void An_empty_scene_says_so()
        {
            using (TestCanvas canvas = Canvas(new Scene(new Point2(0, 0), new Layer[0], 1, "v1"), 96, 300, 200))
            {
                canvas.PaintOnce();
                Assert.Equal(DrawingCanvas.EmptyText, canvas.Message);
                Assert.False(canvas.ShowsLink);
                Assert.Equal(0, canvas.ScenePaints);
            }
        }

        [Fact]
        public void A_draw_that_fails_shows_the_placeholder_and_is_reported_once_per_version()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 300, 200))
            {
                var failures = new List<Exception>();
                canvas.DrawFailed += (s, e) => failures.Add(e);
                canvas.FailWith = new InvalidOperationException("boom");
                canvas.PaintOnce();
                canvas.PaintOnce();
                canvas.Key(Keys.Oemplus);
                canvas.PaintOnce();
                Assert.Single(failures);
                Assert.Equal(DrawingCanvas.FailureText, canvas.Message);
                Assert.True(canvas.ShowsLink);
                Assert.False(canvas.HasBuffer);

                canvas.Scene = Piles("v2");
                canvas.PaintOnce();
                Assert.Equal(2, failures.Count);

                canvas.FailWith = null;
                canvas.Scene = Piles("v3");
                canvas.PaintOnce();
                Assert.Null(canvas.Message);
                Assert.True(canvas.HasBuffer);
            }
        }

        [Fact]
        public void The_failures_link_opens_the_log_by_Enter_or_by_a_click()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 300, 200))
            {
                int opened = 0;
                canvas.OpenLog += (s, e) => opened++;
                canvas.FailWith = new InvalidOperationException("boom");
                canvas.PaintOnce();
                canvas.Key(Keys.Enter);
                Assert.Equal(1, opened);
                Rectangle link = canvas.LinkBounds;
                Assert.False(link.IsEmpty);
                canvas.Move(new Point(link.X + link.Width / 2, link.Y + link.Height / 2), MouseButtons.None);
                Assert.Equal(Cursors.Hand, canvas.Cursor);
                canvas.Click(new Point(link.X + link.Width / 2, link.Y + link.Height / 2));
                Assert.Equal(2, opened);
                canvas.Click(new Point(2, 2));
                Assert.Equal(2, opened);
            }
        }

        [Fact]
        public void The_message_is_drawn_in_grayscale_never_ClearType()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 300, 200))
            {
                canvas.FailWith = new InvalidOperationException("boom");
                using (Bitmap picture = canvas.PaintOnce())
                {
                    // ClearType tints a glyph's edges: grayscale anti-aliasing blends ink and paper only.
                    Color ink = canvas.Palette.Ink, paper = canvas.Palette.Background;
                    int inked = 0;
                    foreach (Color c in AllPixels(picture))
                    {
                        if (c.ToArgb() == paper.ToArgb()) continue;
                        inked++;
                        Assert.True(OnBlend(c, ink, paper) || OnBlend(c, canvas.Palette.Of(DrawingPalettes.Link), paper), $"{c}");
                    }
                    Assert.True(inked > 50);
                }
            }
        }

        [Fact]
        public void Keyboard_focus_draws_the_ring_round_the_canvas_edge_or_the_selection()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.Focus = false;
                using (Bitmap off = canvas.PaintOnce())
                {
                    Assert.NotEqual(canvas.Palette.Ring.ToArgb(), off.GetPixel(1, 150).ToArgb());
                }

                canvas.Focus = true;
                using (Bitmap edge = canvas.PaintOnce())
                {
                    // 2 DIP inside the canvas's edge
                    Assert.Equal(canvas.Palette.Ring.ToArgb(), edge.GetPixel(0, 150).ToArgb());
                    Assert.Equal(canvas.Palette.Ring.ToArgb(), edge.GetPixel(1, 150).ToArgb());
                    Assert.Equal(canvas.Palette.Ring.ToArgb(), edge.GetPixel(200, 299).ToArgb());
                }

                canvas.Select(P2);
                using (Bitmap round = canvas.PaintOnce())
                {
                    Rectangle box = canvas.DeviceBoundsOf(P2);
                    int gap = (int)Math.Round(DrawingCanvas.FocusHaloDip);
                    // the ring's left side: one halo width out of the entity's box, with the halo between in the paper's colour
                    int x = box.Left - gap - 1;
                    int y = box.Top + box.Height / 2;
                    Assert.Equal(canvas.Palette.Ring.ToArgb(), round.GetPixel(x, y).ToArgb());
                    Assert.Equal(canvas.Palette.Background.ToArgb(), round.GetPixel(box.Left - 1, y).ToArgb());
                    Assert.NotEqual(canvas.Palette.Ring.ToArgb(), round.GetPixel(0, 150).ToArgb());
                }
            }
        }

        [Fact]
        public void The_focus_cue_follows_focus_not_ShowFocusCues()
        {
            // The canvas has no keyboard focus: no cue, whatever ShowFocusCues says.
            using (var canvas = new FocusProbe())
            {
                Assert.False(canvas.Shows);
            }
        }

        // ---------- the least label ----------

        [Fact]
        public void A_label_under_10_DIP_is_neither_drawn_nor_picked()
        {
            Assert.Equal(10, SceneRenderer.LeastLabelDip);
            // 9 DIP labels: a device-sized label of 9 pixels at 96 DPI
            Scene scene = Scene("v1", new DrawingLabel(P1, new Point2(0, 0), "SMALL", 9, SizeUnit.Device, LabelAlignment.MiddleCenter, 0, "drawing.annotation"),
                Line(P2, -50, -50, -49, -50));
            using (TestCanvas canvas = Canvas(scene, 96, 300, 200))
            {
                canvas.FitToExtents();
                using (Bitmap picture = canvas.PaintOnce())
                {
                    PointF at = canvas.View.ToDevice(new Point2(0, 0));
                    Assert.True(AllPixels(picture, Rectangle.Round(new RectangleF(at.X - 15, at.Y - 6, 30, 12)))
                        .All(c => c.ToArgb() == canvas.Palette.Background.ToArgb()));
                    canvas.Click(Point.Round(at));
                    Assert.True(canvas.Selected.IsEmpty);
                }
            }

            Assert.False(SceneRenderer.LabelDrawn(9.9, 96));
            Assert.True(SceneRenderer.LabelDrawn(10, 96));
            Assert.False(SceneRenderer.LabelDrawn(14, 144));
            Assert.True(SceneRenderer.LabelDrawn(15, 144));
            Assert.False(SceneRenderer.LabelDrawn(SceneRenderer.LargestEm + 1, 96));
        }

        // ---------- helpers ----------

        private sealed class FocusProbe : DrawingCanvas
        {
            public bool Shows => ShowsFocusCue;
        }

        internal sealed class TestCanvas : DrawingCanvas
        {
            public int ScenePaints;
            public Exception FailWith;
            public new bool? Focus;

            protected override bool ShowsFocusCue => Focus ?? base.ShowsFocusCue;

            protected override void PaintScene(Graphics graphics, Scene drawn, ViewTransform through)
            {
                ScenePaints++;
                if (FailWith != null) throw FailWith;
                base.PaintScene(graphics, drawn, through);
            }

            public Bitmap PaintOnce()
            {
                var picture = new Bitmap(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height), PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(picture)) OnPaint(new PaintEventArgs(g, ClientRectangle));
                return picture;
            }

            public void Key(Keys keys)
            {
                var e = new KeyEventArgs(keys);
                Assert.True(IsInputKey(keys) || (keys & Keys.KeyCode) == Keys.None, keys.ToString());
                OnKeyDown(e);
            }

            public void Wheel(Point at, int delta) => OnMouseWheel(new MouseEventArgs(MouseButtons.None, 0, at.X, at.Y, delta));

            public void Press(Point at) => OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, at.X, at.Y, 0));

            public void Move(Point at, MouseButtons held) => OnMouseMove(new MouseEventArgs(held, 0, at.X, at.Y, 0));

            public void Release(Point at) => OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, at.X, at.Y, 0));

            public void Click(Point at)
            {
                Press(at);
                Release(at);
            }

            public void Leave() => OnMouseLeave(EventArgs.Empty);

            public RectangleF DrawnBoundsForTest(ViewTransform at) => DrawnBounds(at);
        }

        private static TestCanvas Canvas(Scene scene, int dpi, int width, int height)
        {
            var canvas = new TestCanvas();
            canvas.ApplyDpi(dpi);
            canvas.Size = new Size(width, height);
            canvas.Scene = scene;
            return canvas;
        }

        // Three piles in a row, each a closed square 1 m wide, 2 DIP outline, 1 m apart.
        private static Scene Piles(string version = "v1")
            => Scene(version, Square(P1, -3), Square(P2, -0.5), Square(P3, 2));

        private static Primitive Square(EntityRef entity, double left)
            => new Polygon(entity, new[] { new Point2(left, -0.5), new Point2(left + 1, -0.5), new Point2(left + 1, 0.5), new Point2(left, 0.5) },
                           new IReadOnlyList<Point2>[0], "drawing.concrete.area", new StrokeStyle("drawing.bar.1", LineKind.Solid, 6, SizeUnit.Device));

        private static Scene Scene(string version, params Primitive[] primitives)
            => new Scene(new Point2(0, 0), new[] { new Layer("all", "drawing.bar.1", primitives, 0) }, 1, version);

        private static Polyline Line(EntityRef entity, double x1, double y1, double x2, double y2)
            => new Polyline(entity, new[] { new Point2(x1, y1), new Point2(x2, y2) }, false, new StrokeStyle("drawing.bar.1", LineKind.Solid, 2, SizeUnit.Device));

        private static DrawingLabel Text(EntityRef entity, double x, double y, string text, LabelAlignment alignment)
            => new DrawingLabel(entity, new Point2(x, y), text, 14, SizeUnit.Device, alignment, 0, "drawing.annotation");

        // A point on the entity's outline, where the pointer picks it.
        private static Point Centre(DrawingCanvas canvas, EntityRef entity)
        {
            Rectangle box = canvas.DeviceBoundsOf(entity);
            Assert.False(box.IsEmpty, entity.Key);
            return new Point(box.Left + 3, box.Top + box.Height / 2);
        }

        private static RectangleF DeviceBox(ViewTransform view, Bounds world)
        {
            PointF a = view.ToDevice(new Point2(world.MinX, world.MaxY)), b = view.ToDevice(new Point2(world.MaxX, world.MinY));
            return RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y);
        }

        private static IEnumerable<Color> AllPixels(Bitmap picture) => AllPixels(picture, new Rectangle(0, 0, picture.Width, picture.Height));

        private static IEnumerable<Color> AllPixels(Bitmap picture, Rectangle within)
        {
            within.Intersect(new Rectangle(0, 0, picture.Width, picture.Height));
            for (int y = within.Top; y < within.Bottom; y++)
                for (int x = within.Left; x < within.Right; x++)
                    yield return picture.GetPixel(x, y);
        }

        // Whether a colour lies on the straight blend from paper to ink, within rounding: grayscale anti-aliasing.
        private static bool OnBlend(Color c, Color ink, Color paper)
        {
            double t = Math.Abs(ink.R - paper.R) >= Math.Abs(ink.G - paper.G)
                ? (c.R - paper.R) / (double)(ink.R - paper.R)
                : (c.G - paper.G) / (double)(ink.G - paper.G);
            if (t < -0.02 || t > 1.02) return false;
            return Math.Abs(paper.R + t * (ink.R - paper.R) - c.R) <= 3
                && Math.Abs(paper.G + t * (ink.G - paper.G) - c.G) <= 3
                && Math.Abs(paper.B + t * (ink.B - paper.B) - c.B) <= 3;
        }
    }
}
