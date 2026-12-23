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
        public void No_scene_describes_itself_in_the_words_the_module_gives()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, null))
            {
                canvas.NoSceneText = "P1 has no Sheet 2: its drawings don't fit on the sheet.";
                Assert.Equal(canvas.NoSceneText, canvas.AccessibilityObject.Description);
                Assert.Equal(0, canvas.AccessibilityObject.GetChildCount());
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

        [Fact]
        public void An_announcement_reaches_windows_as_a_win_event_for_the_child()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                IntPtr window = canvas.Handle;   // the canvas's window, never shown: the form is never shown
                var heard = new List<Tuple<IntPtr, int, int>>();
                WinEventProc proc = (hook, change, hwnd, objectId, childId, thread, time) =>
                {
                    if (hwnd == window) heard.Add(Tuple.Create(hwnd, objectId, childId));
                };
                IntPtr handle = SetWinEventHook(EventObjectSelection, EventObjectSelection, IntPtr.Zero, proc,
                    (uint)System.Diagnostics.Process.GetCurrentProcess().Id, 0, 0);
                Assert.NotEqual(IntPtr.Zero, handle);
                try
                {
                    canvas.Select(P2);
                    for (int i = 0; i < 50 && heard.Count == 0; i++)
                    {
                        Application.DoEvents();
                        System.Threading.Thread.Sleep(10);
                    }
                }
                finally
                {
                    UnhookWinEvent(handle);
                    GC.KeepAlive(proc);
                }

                // MSAA's child id is the place in SceneEntities.Order plus one; the object is the canvas's client.
                Assert.Equal(new[] { Tuple.Create(window, ObjIdClient, 2) }, heard);
            }
        }

        [Fact]
        public void Without_a_window_nothing_is_told_and_no_window_is_made()
        {
            using (TestCanvas canvas = Canvas(Piles(), 96, 400, 300))
            {
                canvas.Notified.Clear();
                canvas.Select(P1);
                Assert.Equal(new[] { Pair(AccessibleEvents.Selection, 0) }, canvas.Notified);
                Assert.False(canvas.IsHandleCreated);
            }
        }

        [Fact]
        public void A_failed_draw_tells_that_the_children_and_the_description_changed()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                canvas.FailWith = new InvalidOperationException("boom");
                canvas.PaintOnce().Dispose();
                Assert.Equal(new[] { Pair(AccessibleEvents.Reorder, -1), Pair(AccessibleEvents.DescriptionChange, -1) }, canvas.Notified);
            }
        }

        [Fact]
        public void While_the_draw_has_failed_the_selection_is_not_a_child_and_the_link_is_the_only_one()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                canvas.Select(P1);   // the first entity: its place is the link's
                canvas.Focus = true;
                canvas.FailWith = new InvalidOperationException("boom");
                canvas.PaintOnce().Dispose();

                AccessibleObject diagram = canvas.AccessibilityObject;
                Assert.Equal(P1, canvas.Selected);
                Assert.Null(diagram.GetSelected());
                Assert.Null(diagram.GetFocused());
                Assert.Null(diagram.GetChild(1));
                Assert.Same(diagram, diagram.GetChild(0).Parent);
                Assert.Equal(AccessibleStates.Linked | AccessibleStates.Focusable, diagram.GetChild(0).State);
            }
        }

        [Fact]
        public void An_empty_scene_with_a_failed_scenes_version_says_it_is_empty_as_the_paint_does()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles("v1")))
            {
                canvas.FailWith = new InvalidOperationException("boom");
                canvas.PaintOnce().Dispose();
                canvas.FailWith = null;
                canvas.Scene = Scene("v1");
                canvas.PaintOnce().Dispose();
                Assert.Equal(DrawingCanvas.EmptyText, canvas.Message);
                Assert.Equal(DrawingCanvas.EmptyText, canvas.AccessibilityObject.Description);
                Assert.Equal(0, canvas.AccessibilityObject.GetChildCount());
            }
        }

        [Fact]
        public void Escape_without_focus_tells_only_that_the_selection_went()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                canvas.Select(P3);
                canvas.Focus = false;
                canvas.Notified.Clear();
                canvas.Key(Keys.Escape);
                Assert.Equal(new[] { Pair(AccessibleEvents.SelectionRemove, 2) }, canvas.Notified);
            }
        }

        [Fact]
        public void A_new_scene_that_drops_the_selection_tells_it_went_from_its_old_place()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                canvas.Select(P3);
                canvas.Focus = true;
                canvas.Notified.Clear();
                canvas.Scene = Scene("v2", Square(P1, -3), Square(P2, -0.5));
                Assert.True(canvas.Selected.IsEmpty);
                Assert.Equal(new[] { Pair(AccessibleEvents.SelectionRemove, 2), Pair(AccessibleEvents.Focus, -1), Pair(AccessibleEvents.Reorder, -1) },
                    canvas.Notified);
            }
        }

        [Fact]
        public void A_child_held_past_a_new_scene_that_lacks_its_entity_does_nothing()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                var asked = new List<EntityRef>();
                canvas.GoToRow += (s, e) => asked.Add(e);
                AccessibleObject p3 = canvas.AccessibilityObject.GetChild(2);
                canvas.Scene = Scene("v2", Square(P1, -3), Square(P2, -0.5));
                canvas.Select(P1);

                p3.DoDefaultAction();
                p3.Select(AccessibleSelection.TakeSelection);
                Assert.Equal(P1, canvas.Selected);
                Assert.Empty(asked);
                Assert.Null(p3.Navigate(AccessibleNavigation.Previous));
            }
        }

        [Fact]
        public void A_child_held_past_a_failed_draw_does_nothing()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                var asked = new List<EntityRef>();
                canvas.GoToRow += (s, e) => asked.Add(e);
                AccessibleObject p2 = canvas.AccessibilityObject.GetChild(1);
                canvas.FailWith = new InvalidOperationException("boom");
                canvas.PaintOnce().Dispose();

                p2.DoDefaultAction();
                p2.Select(AccessibleSelection.TakeSelection);
                Assert.True(canvas.Selected.IsEmpty);
                Assert.Empty(asked);
                Assert.Null(p2.Navigate(AccessibleNavigation.Previous));   // not the link to the log
            }
        }

        [Fact]
        public void A_child_held_past_a_new_scene_that_keeps_its_entity_acts_on_its_new_place()
        {
            using (var form = new Form())
            using (TestCanvas canvas = InForm(form, Piles()))
            {
                AccessibleObject p2 = canvas.AccessibilityObject.GetChild(1);
                canvas.Scene = Scene("v2", Square(P2, -3), Square(P3, -0.5), Square(P1, 2));
                Assert.Equal("pile P3", p2.Navigate(AccessibleNavigation.Next).Name);
                Assert.Null(p2.Navigate(AccessibleNavigation.Previous));
                p2.Select(AccessibleSelection.TakeSelection);
                Assert.Equal(P2, canvas.Selected);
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

        private const uint EventObjectSelection = 0x8006;
        private const int ObjIdClient = -4;

        private delegate void WinEventProc(IntPtr hook, uint change, IntPtr hwnd, int objectId, int childId, uint thread, uint time);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint process, uint thread, uint flags);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool UnhookWinEvent(IntPtr hook);
    }
}
