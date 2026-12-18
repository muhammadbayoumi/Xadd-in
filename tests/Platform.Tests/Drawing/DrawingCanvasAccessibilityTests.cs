using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;
using static Platform.Tests.Drawing.DrawingCanvasTests;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// The canvas's accessible object (#149, C3; design-shell.md 10, "The canvas"): a diagram named by the pane tab's
    /// caption and described by the module's summary, with one child per selectable entity in keyboard order. Each child
    /// has its name, bounds and selected state, and the default action "Go to row". Keyboard selection moves through
    /// the same children and announces the selected one. The canvas sits in a form that is never shown (mbi-skills#179).
    /// </summary>
    public class DrawingCanvasAccessibilityTests
    {
        private static readonly EntityRef P1 = new EntityRef("pile", "P1");
        private static readonly EntityRef P2 = new EntityRef("pile", "P2");
        private static readonly EntityRef P3 = new EntityRef("pile", "P3");

        // ---------- the diagram ----------

        [Fact]
        public void The_canvas_is_a_diagram_named_by_its_caption_and_described_by_the_modules_summary()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                canvas.AccessibleName = "Drawings";
                canvas.AccessibleDescription = "Pile P1 to P3, elevation";
                AccessibleObject diagram = canvas.AccessibilityObject;
                Assert.Equal(AccessibleRole.Diagram, diagram.Role);
                Assert.Equal("Drawings", diagram.Name);
                Assert.Equal("Pile P1 to P3, elevation", diagram.Description);
            }
        }

        [Fact]
        public void One_child_per_entity_in_keyboard_order_and_none_for_drawing_only_shapes()
        {
            Scene scene = Scene("v1", Square(P2, -3), Line(default(EntityRef), -4, 0, 4, 0), Square(P1, -0.5), Square(P3, 2));
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, scene))
            {
                AccessibleObject diagram = canvas.AccessibilityObject;
                Assert.Equal(3, diagram.GetChildCount());
                Assert.Equal(new[] { "pile P2", "pile P1", "pile P3" }, Children(diagram).Select(c => c.Name).ToArray());
                Assert.Null(diagram.GetChild(3));
                Assert.Null(diagram.GetChild(-1));
            }
        }

        [Fact]
        public void No_scene_has_no_children()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, null))
            {
                Assert.Equal(0, canvas.AccessibilityObject.GetChildCount());
                Assert.Null(canvas.AccessibilityObject.GetChild(0));
            }
        }

        [Fact]
        public void An_empty_scene_says_its_message_and_has_no_children()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Scene("v1")))
            {
                canvas.AccessibleDescription = "summary";
                canvas.PaintOnce().Dispose();
                Assert.Equal(0, canvas.AccessibilityObject.GetChildCount());
                Assert.Equal(DrawingCanvas.EmptyText, canvas.AccessibilityObject.Description);
            }
        }

        [Fact]
        public void A_failed_draw_says_its_message_and_offers_only_the_link_to_the_log()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                canvas.AccessibleDescription = "summary";
                canvas.FailWith = new InvalidOperationException("boom");
                canvas.PaintOnce().Dispose();
                int opened = 0;
                canvas.OpenLog += (s, e) => opened++;

                AccessibleObject diagram = canvas.AccessibilityObject;
                Assert.Equal(DrawingCanvas.FailureText, diagram.Description);
                Assert.Equal(1, diagram.GetChildCount());
                AccessibleObject link = diagram.GetChild(0);
                Assert.Equal(AccessibleRole.Link, link.Role);
                Assert.Equal(DrawingCanvas.FailureLink, link.Name);
                Assert.Equal("Open", link.DefaultAction);
                Assert.Equal(canvas.RectangleToScreen(canvas.LinkBounds), link.Bounds);
                link.DoDefaultAction();
                Assert.Equal(1, opened);
            }
        }

        // ---------- the children ----------

        [Fact]
        public void The_module_names_each_child_and_a_blank_name_falls_back_to_kind_and_key()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                canvas.EntityNames = e => e == P2 ? "  " : e == P3 ? null : "Pile " + e.Key + ", 900 mm";
                Assert.Equal(new[] { "Pile P1, 900 mm", "pile P2", "pile P3" },
                    Children(canvas.AccessibilityObject).Select(c => c.Name).ToArray());
            }
        }

        [Fact]
        public void A_child_is_a_graphic_whose_default_action_selects_it_and_goes_to_its_row()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                var asked = new List<EntityRef>();
                canvas.GoToRow += (s, e) => asked.Add(e);
                AccessibleObject child = canvas.AccessibilityObject.GetChild(1);
                Assert.Equal(AccessibleRole.Graphic, child.Role);
                Assert.Equal(DrawingCanvas.GoToRowAction, child.DefaultAction);
                Assert.Equal("Go to row", DrawingCanvas.GoToRowAction);
                Assert.Same(canvas.AccessibilityObject, child.Parent);

                child.DoDefaultAction();
                Assert.Equal(P2, canvas.Selected);
                Assert.Equal(new[] { P2 }, asked);
            }
        }

        [Fact]
        public void A_childs_bounds_are_its_entitys_bounds_on_the_screen()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                AccessibleObject child = canvas.AccessibilityObject.GetChild(2);
                Rectangle expected = canvas.RectangleToScreen(canvas.DeviceBoundsOf(P3));
                Assert.False(expected.IsEmpty);
                Assert.Equal(expected, child.Bounds);
            }
        }

        [Fact]
        public void A_child_out_of_view_is_offscreen_with_empty_bounds()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                Point at = canvas.DeviceBoundsOf(P1).Location;
                canvas.Wheel(at, 120 * 20);
                Assert.True(canvas.DeviceBoundsOf(P3).IsEmpty);

                AccessibleObject p3 = canvas.AccessibilityObject.GetChild(2);
                Assert.Equal(AccessibleStates.Offscreen, p3.State & AccessibleStates.Offscreen);
                Assert.Equal(Rectangle.Empty, p3.Bounds);
                Assert.Equal((AccessibleStates)0, canvas.AccessibilityObject.GetChild(0).State & AccessibleStates.Offscreen);
            }
        }

        [Fact]
        public void A_childs_state_says_selectable_selected_and_focused()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                AccessibleObject p1 = canvas.AccessibilityObject.GetChild(0), p2 = canvas.AccessibilityObject.GetChild(1);
                AccessibleStates both = AccessibleStates.Selectable | AccessibleStates.Focusable;
                Assert.Equal(both, p1.State & both);
                Assert.Equal((AccessibleStates)0, p1.State & (AccessibleStates.Selected | AccessibleStates.Focused));

                canvas.Select(P1);
                canvas.Focus = false;
                Assert.Equal(AccessibleStates.Selected, p1.State & (AccessibleStates.Selected | AccessibleStates.Focused));
                canvas.Focus = true;
                Assert.Equal(AccessibleStates.Selected | AccessibleStates.Focused, p1.State & (AccessibleStates.Selected | AccessibleStates.Focused));
                Assert.Equal((AccessibleStates)0, p2.State & (AccessibleStates.Selected | AccessibleStates.Focused));
            }
        }

        [Fact]
        public void Select_on_a_child_takes_or_removes_the_canvass_selection()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                AccessibleObject p1 = canvas.AccessibilityObject.GetChild(0), p2 = canvas.AccessibilityObject.GetChild(1);
                p2.Select(AccessibleSelection.TakeSelection);
                Assert.Equal(P2, canvas.Selected);
                p1.Select(AccessibleSelection.AddSelection);
                Assert.Equal(P1, canvas.Selected);

                p2.Select(AccessibleSelection.RemoveSelection);
                Assert.Equal(P1, canvas.Selected);   // P2 is not the selection: nothing to remove
                p1.Select(AccessibleSelection.RemoveSelection);
                Assert.True(canvas.Selected.IsEmpty);
            }
        }

        [Fact]
        public void The_diagram_reports_its_selected_and_focused_child()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                AccessibleObject diagram = canvas.AccessibilityObject;
                Assert.Null(diagram.GetSelected());

                canvas.Select(P3);
                Assert.Equal("pile P3", diagram.GetSelected().Name);
                canvas.Focus = true;
                Assert.Equal("pile P3", diagram.GetFocused().Name);
                canvas.Focus = false;
                Assert.Null(diagram.GetFocused());
            }
        }

        [Fact]
        public void Hit_testing_the_diagram_finds_the_entity_under_the_point()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                AccessibleObject diagram = canvas.AccessibilityObject;
                Rectangle p2 = canvas.DeviceBoundsOf(P2);
                Point onOutline = canvas.PointToScreen(new Point(p2.Left + 3, p2.Top + p2.Height / 2));
                Assert.Equal("pile P2", diagram.HitTest(onOutline.X, onOutline.Y).Name);

                Point corner = canvas.PointToScreen(new Point(2, 2));
                Assert.Same(diagram, diagram.HitTest(corner.X, corner.Y));
                Point outside = canvas.PointToScreen(new Point(-50, -50));
                Assert.Null(diagram.HitTest(outside.X, outside.Y));
            }
        }

        [Fact]
        public void Navigation_walks_the_children_in_keyboard_order()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                AccessibleObject diagram = canvas.AccessibilityObject;
                Assert.Equal("pile P1", diagram.Navigate(AccessibleNavigation.FirstChild).Name);
                Assert.Equal("pile P3", diagram.Navigate(AccessibleNavigation.LastChild).Name);

                AccessibleObject p2 = diagram.GetChild(1);
                Assert.Equal("pile P3", p2.Navigate(AccessibleNavigation.Next).Name);
                Assert.Equal("pile P1", p2.Navigate(AccessibleNavigation.Previous).Name);
                Assert.Null(diagram.GetChild(2).Navigate(AccessibleNavigation.Next));
                Assert.Null(diagram.GetChild(0).Navigate(AccessibleNavigation.Previous));
            }
        }

        // ---------- what is announced ----------

        [Fact]
        public void Keyboard_selection_announces_the_selected_child_while_the_canvas_has_focus()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                canvas.Focus = true;
                canvas.Key(Keys.Right);
                canvas.Key(Keys.Right);
                Assert.Equal(new[]
                {
                    Pair(AccessibleEvents.Selection, 0), Pair(AccessibleEvents.Focus, 0),
                    Pair(AccessibleEvents.Selection, 1), Pair(AccessibleEvents.Focus, 1),
                }, canvas.Notified);

                canvas.Notified.Clear();
                canvas.Key(Keys.Escape);
                Assert.Equal(new[] { Pair(AccessibleEvents.SelectionRemove, 1), Pair(AccessibleEvents.Focus, -1) }, canvas.Notified);
            }
        }

        [Fact]
        public void Without_focus_a_selection_from_the_table_is_told_but_takes_no_focus()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                canvas.Focus = false;
                canvas.Select(P3);
                Assert.Equal(new[] { Pair(AccessibleEvents.Selection, 2) }, canvas.Notified);
            }
        }

        [Fact]
        public void A_new_scene_tells_that_the_children_changed()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                canvas.Notified.Clear();
                canvas.Scene = Piles("v2");
                Assert.Equal(new[] { Pair(AccessibleEvents.Reorder, -1) }, canvas.Notified);
            }
        }

        // ---------- helpers ----------

        private static TestCanvas InForm(Form form, Scene scene)
        {
            TestCanvas canvas = Canvas(scene, 96, 400, 300);
            form.Controls.Add(canvas);
            canvas.Notified.Clear();
            return canvas;
        }

        private static IEnumerable<AccessibleObject> Children(AccessibleObject parent)
            => Enumerable.Range(0, parent.GetChildCount()).Select(parent.GetChild);

        private static KeyValuePair<AccessibleEvents, int> Pair(AccessibleEvents change, int child)
            => new KeyValuePair<AccessibleEvents, int>(change, child);
    }
}
