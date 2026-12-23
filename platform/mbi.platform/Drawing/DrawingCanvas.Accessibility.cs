using System.Drawing;
using System.Windows.Forms;

namespace mbi.platform.drawing
{
    // The canvas's accessible object (#149, C3; design-shell.md 10, "The canvas"; #149's stage 2 row 13): a diagram named
    // by the pane tab's caption (AccessibleName) and described by the module's summary (AccessibleDescription), with one
    // child per selectable entity in SceneEntities.Order. Each child has its name, bounds and state, and the default
    // action "Go to row". Keyboard selection moves through the same children and announces the selected one. While a
    // message shows in place of the drawing, the diagram's description is that message, and a failed draw's only child
    // is the link to the log.
    // Three choices the design leaves open are this session's own: a child's role is Graphic (an entity is a drawn
    // shape; MSAA's Diagram names no child role), a name the module leaves blank falls back to kind and key, and the
    // link's default action is "Open", the verb of its words "Open the Log Viewer".
    public partial class DrawingCanvas
    {
        /// <summary>The default action of the failed draw's link to the log.</summary>
        internal const string OpenAction = "Open";

        /// <inheritdoc />
        protected override AccessibleObject CreateAccessibilityInstance() => new DiagramAccessible(this);

        /// <summary>
        /// Tells assistive technology that something changed: <paramref name="child"/> is an index in
        /// <see cref="SceneEntities.Order"/>, or -1 for the canvas itself. Nothing is told before the canvas has a window:
        /// <see cref="Control.AccessibilityNotifyClients(AccessibleEvents, int)"/> makes none.
        /// </summary>
        protected virtual void NotifyAccessible(AccessibleEvents change, int child) => AccessibilityNotifyClients(change, child);

        // A new selection is told as selected and, while the canvas has focus, as focused, so a screen reader reads it.
        private void AnnounceSelection(int was)
        {
            int now = IndexOf(selected);
            if (now >= 0)
            {
                NotifyAccessible(AccessibleEvents.Selection, now);
                if (HasKeyboardFocus) NotifyAccessible(AccessibleEvents.Focus, now);
                return;
            }

            NotifyAccessible(AccessibleEvents.SelectionRemove, was);
            if (HasKeyboardFocus) NotifyAccessible(AccessibleEvents.Focus, -1);
        }

        private int IndexOf(EntityRef entity) => entities == null ? -1 : entities.PlaceOf(entity);

        private string NameOf(EntityRef entity)
        {
            string name = EntityNames?.Invoke(entity);
            return string.IsNullOrWhiteSpace(name) ? entity.Kind + " " + entity.Key : name;
        }

        // The entities a screen reader can reach: none while a message shows in place of the drawing.
        private int AccessibleEntityCount => Showing() == null ? 0 : entities.Order.Count;

        private bool ShowsFailure => What() == Shown.Failed;

        // Whether a child a screen reader still holds stands for an entity drawn now: a scene that replaced it, or a
        // failed draw, leaves the child's actions doing nothing, as the keys do then.
        private bool Live(EntityRef entity) => Showing() != null && IndexOf(entity) >= 0;

        private sealed class DiagramAccessible : ControlAccessibleObject
        {
            private readonly DrawingCanvas canvas;

            public DiagramAccessible(DrawingCanvas canvas) : base(canvas)
            {
                this.canvas = canvas;
            }

            public override AccessibleRole Role => AccessibleRole.Diagram;

            public override string Description
            {
                get
                {
                    switch (canvas.What())
                    {
                        case Shown.Nothing: return canvas.noSceneText ?? base.Description;
                        case Shown.Empty: return EmptyText;
                        case Shown.Failed: return FailureText;
                        default: return base.Description;
                    }
                }
            }

            public override int GetChildCount() => canvas.ShowsFailure ? 1 : canvas.AccessibleEntityCount;

            public override AccessibleObject GetChild(int index)
            {
                if (canvas.ShowsFailure) return index == 0 ? new LinkAccessible(canvas) : null;
                return index >= 0 && index < canvas.AccessibleEntityCount ? new EntityAccessible(canvas, index) : null;
            }

            public override AccessibleObject GetSelected()
            {
                int i = canvas.IndexOf(canvas.selected);
                return i >= 0 && i < canvas.AccessibleEntityCount ? GetChild(i) : null;
            }

            public override AccessibleObject GetFocused() => canvas.HasKeyboardFocus ? GetSelected() : null;

            public override AccessibleObject HitTest(int x, int y)
            {
                Point at = canvas.PointToClient(new Point(x, y));
                if (!canvas.ClientRectangle.Contains(at)) return null;
                ViewTransform view = canvas.Showing();
                int i = view == null ? -1 : canvas.IndexOf(canvas.PickAt(view, at));
                return i >= 0 ? GetChild(i) : this;
            }

        }

        private sealed class EntityAccessible : AccessibleObject
        {
            private readonly DrawingCanvas canvas;
            private readonly EntityRef entity;

            public EntityAccessible(DrawingCanvas canvas, int index)
            {
                this.canvas = canvas;
                entity = canvas.entities.Order[index];
            }

            public override string Name => canvas.NameOf(entity);

            public override AccessibleRole Role => AccessibleRole.Graphic;

            public override string DefaultAction => GoToRowAction;

            public override AccessibleObject Parent => canvas.AccessibilityObject;

            public override Rectangle Bounds
            {
                get
                {
                    Rectangle box = canvas.DeviceBoundsOf(entity);
                    return box.IsEmpty ? Rectangle.Empty : canvas.RectangleToScreen(box);
                }
            }

            public override AccessibleStates State
            {
                get
                {
                    AccessibleStates state = AccessibleStates.Selectable | AccessibleStates.Focusable;
                    if (canvas.DeviceBoundsOf(entity).IsEmpty) state |= AccessibleStates.Offscreen;
                    if (canvas.selected == entity)
                    {
                        state |= AccessibleStates.Selected;
                        if (canvas.HasKeyboardFocus) state |= AccessibleStates.Focused;
                    }

                    return state;
                }
            }

            public override void DoDefaultAction()
            {
                if (!canvas.Live(entity)) return;
                canvas.Select(entity);   // a live entity is always taken
                canvas.GoToRow?.Invoke(canvas, entity);
            }

            public override void Select(AccessibleSelection flags)
            {
                if (!canvas.Live(entity)) return;
                if ((flags & AccessibleSelection.TakeFocus) != 0 && canvas.CanFocus) canvas.Focus();
                if ((flags & (AccessibleSelection.TakeSelection | AccessibleSelection.AddSelection)) != 0) canvas.Select(entity);
                else if ((flags & AccessibleSelection.RemoveSelection) != 0 && canvas.selected == entity) canvas.Select(default(EntityRef));
            }

            public override AccessibleObject Navigate(AccessibleNavigation direction)
            {
                int index = canvas.Live(entity) ? canvas.IndexOf(entity) : -1;
                if (index < 0) return null;
                switch (direction)
                {
                    case AccessibleNavigation.Next:
                    case AccessibleNavigation.Right:
                    case AccessibleNavigation.Down:
                        return Parent.GetChild(index + 1);
                    case AccessibleNavigation.Previous:
                    case AccessibleNavigation.Left:
                    case AccessibleNavigation.Up:
                        return Parent.GetChild(index - 1);
                    default:
                        return null;
                }
            }
        }

        private sealed class LinkAccessible : AccessibleObject
        {
            private readonly DrawingCanvas canvas;

            public LinkAccessible(DrawingCanvas canvas)
            {
                this.canvas = canvas;
            }

            public override string Name => FailureLink;

            public override AccessibleRole Role => AccessibleRole.Link;

            public override string DefaultAction => OpenAction;

            public override AccessibleObject Parent => canvas.AccessibilityObject;

            public override Rectangle Bounds => canvas.LinkBounds.IsEmpty ? Rectangle.Empty : canvas.RectangleToScreen(canvas.LinkBounds);

            public override AccessibleStates State => AccessibleStates.Linked | AccessibleStates.Focusable;

            public override void DoDefaultAction() => canvas.OpenLog?.Invoke(canvas, System.EventArgs.Empty);
        }
    }
}
