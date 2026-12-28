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
        public void A_fitted_label_ends_inside_the_view_at_the_font_it_is_drawn_in()
        {
            var label = Text(P1, 10, 0, "LABEL A LABEL A", LabelAlignment.MiddleLeft);
            Scene scene = Scene("v1", Line(P1, 0, 0, 10, 0), label);
            using (TestCanvas canvas = Canvas(scene, 96, 400, 200))
            using (var renderer = new SceneRenderer(canvas.Palette))
            {
                canvas.PaintOnce();
                float right = canvas.View.ToDevice(label.Anchor).X + renderer.Measure(label, canvas.View.DeviceLength(label.Em, label.Unit)).Width;
                Assert.True(right <= 400, "the label ends at " + right + " of 400 pixels");
            }
        }

        [Fact]
        public void The_fit_takes_the_labels_in()
        {
            // A label hangs off the right of the shapes: an extents-only fit would cut it.
            Scene scene = Scene("v1", Line(P1, 0, 0, 10, 0), Text(P1, 10, 0, "LABEL A", LabelAlignment.MiddleLeft));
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
                canvas.Wheel(pointer, 2 * SystemInformation.MouseWheelScrollDelta);
                canvas.Wheel(pointer, -SystemInformation.MouseWheelScrollDelta);
                Assert.Equal(before.Scale * DrawingCanvas.ZoomStep * DrawingCanvas.ZoomStep, canvas.View.Scale, 9);
            }
        }

        [Fact]
        public void Zooming_out_stops_at_the_fit_and_shows_the_fit_again()
        {
            // the owner, 2026-12-21 (#1288 Q2): «not past the fit»
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                ViewTransform fitted = canvas.View;
                canvas.Wheel(new Point(10, 10), 2 * SystemInformation.MouseWheelScrollDelta);
                canvas.Wheel(new Point(390, 290), -5 * SystemInformation.MouseWheelScrollDelta);
                canvas.PaintOnce();
                Assert.Equal(fitted.Scale, canvas.View.Scale, 9);
                Assert.Equal(fitted.WorldCentre.X, canvas.View.WorldCentre.X, 9);
                Assert.Equal(fitted.WorldCentre.Y, canvas.View.WorldCentre.Y, 9);

                canvas.Key(Keys.OemMinus);
                canvas.Wheel(new Point(10, 10), -SystemInformation.MouseWheelScrollDelta);
                canvas.PaintOnce();
                Assert.Equal(fitted.Scale, canvas.View.Scale, 9);
            }
        }

        [Theory]
        [InlineData(40, 3)]
        [InlineData(30, 7)]
        public void Small_wheel_steps_out_land_on_the_fit_itself(int delta, int steps)
        {
            // a smooth wheel or a touchpad's pinch sends parts of a notch; their rounding must not stop a hair above the fit
            // and leave the drawing off centre (#1305 gate, SHOULD-1)
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                ViewTransform fitted = canvas.View;
                for (int i = 0; i < steps; i++) canvas.Wheel(new Point(10, 10), delta);
                for (int i = 0; i < steps; i++) canvas.Wheel(new Point(390, 290), -delta);
                canvas.PaintOnce();
                Assert.Equal(fitted.Scale, canvas.View.Scale, 9);
                Assert.Equal(fitted.WorldCentre.X, canvas.View.WorldCentre.X, 9);
                Assert.Equal(fitted.WorldCentre.Y, canvas.View.WorldCentre.Y, 9);
            }
        }

        [Fact]
        public void A_fitted_view_zoomed_out_still_fits_the_canvas_when_resized()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                canvas.Key(Keys.Oemplus);
                canvas.Key(Keys.OemMinus);
                canvas.Key(Keys.OemMinus);
                canvas.Size = new Size(800, 600);
                canvas.PaintOnce();
                ViewTransform refit = ViewTransform.Fit(canvas.Scene.Extents, new Size(800, 600), 96, DrawingCanvas.FitMarginDip, 1);
                Assert.Equal(refit.Scale, canvas.View.Scale, 9);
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
                canvas.Key(Keys.Add);
                canvas.Key(Keys.Oemplus);
                canvas.Key(Keys.Subtract);
                canvas.Key(Keys.OemMinus);
                Assert.Equal(before.Scale * DrawingCanvas.ZoomStep, canvas.View.Scale, 9);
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
        public void The_back_buffer_is_released_while_a_parent_or_a_grandparent_is_hidden()
        {
            // The window, or a pane's TabPage, is hidden: WinForms tells only children whose own Visible is still true (#850).
            using (var outer = new Panel())
            using (var inner = new Panel())
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                inner.Controls.Add(canvas);
                outer.Controls.Add(inner);
                canvas.PaintOnce();
                Assert.True(canvas.HasBuffer);

                inner.Visible = false;
                Assert.False(canvas.HasBuffer);
                inner.Visible = true;
                canvas.PaintOnce();
                Assert.True(canvas.HasBuffer);

                outer.Visible = false;
                Assert.False(canvas.HasBuffer);
                outer.Visible = true;
                canvas.PaintOnce();
                Assert.True(canvas.HasBuffer);
            }
        }

        [Fact]
        public void After_a_move_the_new_parent_hiding_releases_the_buffer_and_the_old_one_no_longer_matters()
        {
            using (var old = new Panel())
            using (var now = new Panel())
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                old.Controls.Add(canvas);
                now.Controls.Add(canvas);
                canvas.PaintOnce();

                old.Visible = false;
                Assert.True(canvas.HasBuffer);
                now.Visible = false;
                Assert.False(canvas.HasBuffer);
            }
        }

        [Fact]
        public void Moves_and_regrouping_leave_each_ancestor_watched_once()
        {
            using (var top = new Panel())
            using (var a = new Panel())
            using (var b = new Panel())
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                for (int i = 0; i < 4; i++)
                {
                    (i % 2 == 0 ? a : b).Controls.Add(canvas);
                    top.Controls.Add(i % 2 == 0 ? a : b);
                }

                Assert.Equal(2, canvas.WatchedAncestors);   // b, then top
                b.Controls.Remove(canvas);
                Assert.Equal(0, canvas.WatchedAncestors);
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
        public void No_scene_says_the_words_the_module_gives_and_a_scene_takes_their_place()
        {
            const string why = "P1 has no Sheet 2: its drawings don't fit on the sheet.";
            using (TestCanvas canvas = Canvas(null, 96, 300, 200))
            {
                canvas.NoSceneText = why;
                using (Bitmap picture = canvas.PaintOnce())
                    Assert.Contains(AllPixels(picture), c => c.ToArgb() != canvas.Palette.Background.ToArgb());
                Assert.Equal(why, canvas.Message);
                Assert.False(canvas.ShowsLink);
                Assert.Null(canvas.View);
                canvas.Key(Keys.Oemplus);   // still no scene: the keys do nothing and nothing throws
                canvas.Wheel(new Point(10, 10), 120);

                canvas.Scene = new Scene(new Point2(0, 0), new Layer[0], 1, "v1");
                canvas.PaintOnce().Dispose();
                Assert.Equal(DrawingCanvas.EmptyText, canvas.Message);

                // Without the words a canvas with no scene is blank, as before.
                canvas.Scene = null;
                canvas.NoSceneText = " ";
                canvas.PaintOnce().Dispose();
                Assert.Null(canvas.Message);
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
        public void A_label_under_10_DIP_to_the_em_is_neither_drawn_nor_picked()
        {
            Assert.Equal(10, SceneRenderer.LeastLabelDip);
            // A device-sized label of 9 pixels to the em at 96 DPI.
            Scene scene = Scene("v1", new DrawingLabel(P1, new Point2(0, 0), "SMALL", 9 * DrawingLabel.CapHeightPerEm, SizeUnit.Device, LabelAlignment.Centre, 0, "drawing.annotation"),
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

        // ---------- the #819 gate's fixes ----------

        [Fact]
        public void Keys_on_an_empty_scene_leave_the_next_scene_to_open_fitted()
        {
            using (TestCanvas canvas = Canvas(new Scene(new Point2(0, 0), new Layer[0], 1, "v1"), 96, 400, 300))
            {
                canvas.PaintOnce();
                canvas.Key(Keys.Oemplus);
                canvas.Key(Keys.Right | Keys.Control);
                canvas.Scene = Piles("v2");
                canvas.PaintOnce();
                ViewTransform fresh = ViewTransform.Fit(canvas.Scene.Extents, new Size(400, 300), 96, DrawingCanvas.FitMarginDip, 1);
                Assert.Equal(fresh.Scale, canvas.View.Scale, 6);
            }
        }

        [Theory]
        [MemberData(nameof(Dpis))]
        public void A_scene_smaller_than_the_cap_shows_opens_at_the_cap_and_plus_never_zooms_out(int dpi)
        {
            // 5 mm across in a 600 px canvas would fit at over 100,000 px a metre, past the cap at every DPI here.
            Scene tiny = Scene("v1", Line(P1, 0, 0, 0.005, 0), Line(P2, 0, 0.0025, 0.005, 0.0025));
            using (TestCanvas canvas = Canvas(tiny, dpi, 600, 400))
            {
                canvas.PaintOnce();
                double most = DrawingCanvas.MostScaleDipPerMetre * dpi / 96;
                Assert.Equal(most, canvas.View.Scale, 6);
                canvas.Key(Keys.Oemplus);
                canvas.Wheel(new Point(100, 100), SystemInformation.MouseWheelScrollDelta);
                Assert.Equal(most, canvas.View.Scale, 6);
                canvas.Key(Keys.OemMinus);   // the fit is the cap here, and zooming out stops at the fit (#1288)
                canvas.PaintOnce();
                Assert.Equal(most, canvas.View.Scale, 6);
            }
        }

        [Fact]
        public void A_zoom_or_a_pan_paints_the_same_back_buffer_again_and_a_resize_makes_a_new_one()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                Bitmap first = canvas.Buffer;
                canvas.Key(Keys.Oemplus);
                canvas.PaintOnce();
                canvas.Key(Keys.Left | Keys.Control);
                canvas.PaintOnce();
                Assert.Equal(3, canvas.ScenePaints);
                Assert.Same(first, canvas.Buffer);
                canvas.Size = new Size(420, 300);
                canvas.PaintOnce();
                Assert.NotSame(first, canvas.Buffer);
                Assert.Equal(new Size(420, 300), canvas.Buffer.Size);
            }
        }

        [Fact]
        public void A_failure_in_a_reused_buffer_is_reported_and_the_next_scene_draws_whole()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 300, 200))
            {
                canvas.PaintOnce();
                canvas.FailWith = new InvalidOperationException("boom");
                canvas.Scene = Piles("v2");
                canvas.PaintOnce();
                Assert.Equal(DrawingCanvas.FailureText, canvas.Message);
                Assert.False(canvas.HasBuffer);
                canvas.FailWith = null;
                canvas.Scene = Piles("v3");
                using (Bitmap picture = canvas.PaintOnce())
                {
                    Assert.Null(canvas.Message);
                    Point at = Centre(canvas, P2);
                    Assert.NotEqual(canvas.Palette.Background.ToArgb(), picture.GetPixel(at.X, at.Y).ToArgb());
                }
            }
        }

        [Fact]
        public void The_owners_numbers_are_the_canvass_constants()
        {
            Assert.Equal(1.2, DrawingCanvas.ZoomStep);                 // stage 3 Q1
            Assert.Equal(48, DrawingCanvas.KeyPanDip);                 // stage 3 Q3
            Assert.Equal(20000, DrawingCanvas.MostScaleDipPerMetre);   // stage 5 item 12
            Assert.Equal(16, DrawingCanvas.FitMarginDip);
            Assert.Equal(0.5, DrawingCanvas.LeastFitShare);            // stage 5 round 2, must 2
            Assert.Equal(2f, DrawingCanvas.FocusRingDip);              // -7800403240
            Assert.Equal(2f, DrawingCanvas.FocusHaloDip);
            Assert.Equal(2, DrawingCanvas.HoverWidenDip);              // row 8, stage 5 item 11
            Assert.Equal(1, DrawingCanvas.HoverHaloDip);
            Assert.Equal(2, DrawingCanvas.SelectionWidenDip);          // #623 Q1
            Assert.Equal(2, DrawingCanvas.SelectionHaloDip);
        }

        [Theory]
        [MemberData(nameof(Dpis))]
        public void Ctrl_left_and_ctrl_down_pan_the_other_way(int dpi)
        {
            using (TestCanvas canvas = Canvas(Piles(), dpi, 400, 300))
            {
                canvas.PaintOnce();
                ViewTransform before = canvas.View;
                canvas.Key(Keys.Left | Keys.Control);
                Assert.Equal(-DrawingCanvas.KeyPanDip * dpi / 96, (canvas.View.WorldCentre.X - before.WorldCentre.X) * before.Scale, 3);
                canvas.Key(Keys.Down | Keys.Control);
                Assert.Equal(-DrawingCanvas.KeyPanDip * dpi / 96, (canvas.View.WorldCentre.Y - before.WorldCentre.Y) * before.ScaleUp, 3);
            }
        }

        [Fact]
        public void Hover_draws_the_entity_wider_in_its_own_colour_over_a_halo()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            using (Bitmap before = canvas.PaintOnce())
            {
                Color bar = canvas.Palette.Of("drawing.bar.1");
                Rectangle box = canvas.DeviceBoundsOf(P2);
                canvas.Move(Centre(canvas, P2), MouseButtons.None);
                using (Bitmap after = canvas.PaintOnce())
                {
                    int was = AllPixels(before, Rectangle.Inflate(box, 4, 4)).Count(c => c.ToArgb() == bar.ToArgb());
                    int now = AllPixels(after, Rectangle.Inflate(box, 4, 4)).Count(c => c.ToArgb() == bar.ToArgb());
                    Assert.True(now > was, $"{was} -> {now}");
                    // its own colour, never the selection's
                    Assert.DoesNotContain(AllPixels(after, Rectangle.Inflate(box, 4, 4)), c => c.ToArgb() == canvas.Palette.Selection.ToArgb());
                    // the other piles are untouched
                    Rectangle other = canvas.DeviceBoundsOf(P1);
                    Assert.Equal(AllPixels(before, other).Select(c => c.ToArgb()), AllPixels(after, other).Select(c => c.ToArgb()));
                }
            }
        }

        public static readonly TheoryData<int> RingDpis = new TheoryData<int> { 96, 120, 144, 168, 192 };

        [Theory]
        [MemberData(nameof(RingDpis))]
        public void The_focus_ring_and_its_halo_are_whole_pixels_at_every_dpi(int dpi)
        {
            using (TestCanvas canvas = Canvas(Piles(), dpi, 400, 300))
            {
                canvas.Focus = true;
                int ring = (int)Math.Round(DrawingCanvas.FocusRingDip * dpi / 96f), halo = (int)Math.Round(DrawingCanvas.FocusHaloDip * dpi / 96f);
                using (Bitmap edge = canvas.PaintOnce())
                {
                    for (int x = 0; x < ring; x++) Assert.Equal(canvas.Palette.Ring.ToArgb(), edge.GetPixel(x, 150).ToArgb());
                    for (int x = ring; x < ring + halo; x++) Assert.Equal(canvas.Palette.Background.ToArgb(), edge.GetPixel(x, 150).ToArgb());
                    Assert.NotEqual(canvas.Palette.Ring.ToArgb(), edge.GetPixel(ring + halo, 150).ToArgb());
                    for (int y = 0; y < ring; y++) Assert.Equal(canvas.Palette.Ring.ToArgb(), edge.GetPixel(200, 299 - y).ToArgb());
                }

                canvas.Select(P2);
                using (Bitmap round = canvas.PaintOnce())
                {
                    Rectangle box = canvas.DeviceBoundsOf(P2);
                    int y = box.Top + box.Height / 2;
                    for (int x = box.Left - halo; x < box.Left; x++) Assert.Equal(canvas.Palette.Background.ToArgb(), round.GetPixel(x, y).ToArgb());
                    for (int x = box.Left - halo - ring; x < box.Left - halo; x++) Assert.Equal(canvas.Palette.Ring.ToArgb(), round.GetPixel(x, y).ToArgb());
                    Assert.NotEqual(canvas.Palette.Ring.ToArgb(), round.GetPixel(box.Left - halo - ring - 1, y).ToArgb());
                }
            }
        }

        [Theory]
        [MemberData(nameof(Dpis))]
        public void The_fit_takes_turned_and_right_aligned_labels_in_on_every_side(int dpi)
        {
            // A label turned to run up from the top, and one hanging off the left by its right edge.
            Scene scene = Scene("v1", Line(P1, 0, 0, 10, 0), Line(P1, 0, 0, 0, 5),
                new DrawingLabel(P1, new Point2(5, 5), "UP LABEL", 14, SizeUnit.Device, LabelAlignment.MiddleLeft, Math.PI / 2, "drawing.annotation"),
                new DrawingLabel(P2, new Point2(0, 2), "LEFT", 14, SizeUnit.Device, LabelAlignment.MiddleRight, 0, "drawing.annotation"));
            int w = 400 * dpi / 96, h = 300 * dpi / 96;
            using (TestCanvas canvas = Canvas(scene, dpi, w, h))
            {
                canvas.PaintOnce();
                RectangleF drawn = canvas.DrawnBoundsForTest(canvas.View);
                float margin = (float)(DrawingCanvas.FitMarginDip * dpi / 96);
                Assert.True(drawn.Left >= margin - 1 && drawn.Top >= margin - 1, $"{drawn}");
                Assert.True(drawn.Right <= w - margin + 1 && drawn.Bottom <= h - margin + 1, $"{drawn}");
                RectangleF shapes = DeviceBox(canvas.View, new Bounds(0, 0, 10, 5));
                Assert.True(drawn.Top < shapes.Top - 20 * dpi / 96f, "the turned label stands above the shapes");
                Assert.True(drawn.Left < shapes.Left - 10 * dpi / 96f, "the right-aligned label hangs off the left");
            }
        }

        [Fact]
        public void A_canvas_sized_to_nothing_releases_its_buffer()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                Assert.True(canvas.HasBuffer);
                canvas.Size = new Size(0, 0);
                Assert.False(canvas.HasBuffer);
            }
        }

        [Fact]
        public void A_scene_with_another_exaggeration_opens_fitted_even_after_a_zoom()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.PaintOnce();
                canvas.Key(Keys.Oemplus);
                Primitive[] squares = { Square(P1, -3), Square(P2, -0.5) };
                canvas.Scene = new Scene(new Point2(0, 0), new[] { new Layer("all", "drawing.bar.1", squares, 0) }, 2, "v2");
                canvas.PaintOnce();
                Assert.Equal(2, canvas.View.VerticalExaggeration);
                ViewTransform fresh = ViewTransform.Fit(canvas.Scene.Extents, new Size(400, 300), 96, DrawingCanvas.FitMarginDip, 2);
                Assert.Equal(fresh.Scale, canvas.View.Scale, 6);
            }
        }

        // ---------- helpers ----------

        /// <summary>A canvas with a layout paints and picks what the layout gives, and asks it once for each size and each scale.</summary>
        [Fact]
        public void A_layout_is_painted_picked_and_asked_once_a_size()
        {
            var asked = new List<Size>();
            using (var canvas = new TestCanvas { Size = new Size(300, 200) })
            {
                canvas.ArrangeAnnotations = (scene, size, dpi, most, measure, zoom) =>
                {
                    asked.Add(size);
                    return (Scene("laid", Square(P2, -3)), zoom ?? LabelledFit.Of(scene, size, dpi, most, measure));
                };
                canvas.Scene = Piles();
                for (int i = 0; i < 2; i++) canvas.PaintOnce().Dispose();
                Assert.Equal("laid", canvas.Painted.Version);
                canvas.Press(Point.Round(canvas.View.ToDevice(new Point2(-2.5, 0))));   // P1 in the scene as it came
                canvas.Release(Point.Round(canvas.View.ToDevice(new Point2(-2.5, 0))));
                Assert.Equal(P2, canvas.Selected);
                Assert.Equal(new[] { new Size(300, 200) }, asked);
                canvas.Width = 400;
                canvas.PaintOnce().Dispose();
                Assert.Equal(new Size(400, 200), asked[1]);
            }
        }

        private sealed class FocusProbe : DrawingCanvas
        {
            public bool Shows => ShowsFocusCue;
        }

        internal sealed class TestCanvas : DrawingCanvas
        {
            public int ScenePaints;
            public Scene Painted;
            public Exception FailWith;
            public new bool? Focus;

            public readonly List<KeyValuePair<AccessibleEvents, int>> Notified = new List<KeyValuePair<AccessibleEvents, int>>();

            protected override bool HasKeyboardFocus => Focus ?? base.HasKeyboardFocus;

            protected override void NotifyAccessible(AccessibleEvents change, int child)
            {
                Notified.Add(new KeyValuePair<AccessibleEvents, int>(change, child));
                base.NotifyAccessible(change, child);
            }

            protected override void PaintScene(Graphics graphics, Scene drawn, ViewTransform through)
            {
                ScenePaints++;
                Painted = drawn;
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

            public Bitmap Buffer => BackBuffer;
        }

        internal static TestCanvas Canvas(Scene scene, int dpi, int width, int height)
        {
            var canvas = new TestCanvas();
            canvas.ApplyDpi(dpi);
            canvas.Size = new Size(width, height);
            canvas.Scene = scene;
            return canvas;
        }

        // Three piles in a row, each a closed square 1 m wide, 2 DIP outline, 1 m apart.
        internal static Scene Piles(string version = "v1")
            => Scene(version, Square(P1, -3), Square(P2, -0.5), Square(P3, 2));

        internal static Primitive Square(EntityRef entity, double left)
            => new Polygon(entity, new[] { new Point2(left, -0.5), new Point2(left + 1, -0.5), new Point2(left + 1, 0.5), new Point2(left, 0.5) },
                           new IReadOnlyList<Point2>[0], "drawing.concrete.area", new StrokeStyle("drawing.bar.1", LineKind.Solid, 6, SizeUnit.Device));

        internal static Scene Scene(string version, params Primitive[] primitives)
            => new Scene(new Point2(0, 0), new[] { new Layer("all", "drawing.bar.1", primitives, 0) }, 1, version);

        internal static Polyline Line(EntityRef entity, double x1, double y1, double x2, double y2)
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
