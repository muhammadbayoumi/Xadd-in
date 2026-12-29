using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>The two details at the first scale that fits both slots.</summary>
    internal static class PileEnds
    {
        internal const double HeadWidth = 177.88, HeadHeight = 114.25;
        internal const double ToeWidth = 170.12, ToeHeight = 91.0;

        internal static (HeadDetailScene.Plan Head, ToeDetailScene.Plan Toe) Plans(
            PileTypeSchedule type, double headWidth, double headHeight, double toeWidth) =>
            HeadDetailScene.Plans(type, headWidth, headHeight)
                .Select(plan => (Head: plan, Toe: ToeDetailScene.PlanAt(type, toeWidth, ToeHeight, plan.Ratio)))
                .First(pair => pair.Toe != null);

        internal static (Viewport Head, Viewport Toe) Of(PileTypeSchedule type, string version)
        {
            var (head, toe) = Plans(type, HeadWidth, HeadHeight, ToeWidth);
            var h = new Bounds(0, 0, HeadWidth, HeadHeight);
            var t = new Bounds(0, 0, ToeWidth, ToeHeight);
            return (new Viewport(RebarXSheet2.HeadDetailSlot, InPane(HeadDetailScene.Draw(type, head, version), HeadDetailScene.Name),
                        RebarXSheet2.Placed(h, head.Ratio, 1, HeadDetailScene.Origin(h, head))),
                    new Viewport(RebarXSheet2.ToeDetailSlot, InPane(ToeDetailScene.Draw(type, toe, version), ToeDetailScene.Name),
                        RebarXSheet2.Placed(t, toe.Ratio, 1, ToeDetailScene.Origin(type, t, toe))));
        }

        // The pane scales the paper to its width. Its details have no links to zones.
        private static Scene InPane(Scene scene, string title)
        {
            Primitive Unlinked(Primitive shape)
            {
                if (shape is Label label)
                {
                    string text = label.Text.StartsWith(title + "   ", System.StringComparison.Ordinal) ? title : label.Text;
                    return new Label(default, label.Anchor, text, label.Size, label.Unit, label.Alignment,
                        label.Angle, label.Role, label.Halo, label.OffsetAcross, label.OffsetUp);
                }
                if (shape is Polygon p) return new Polygon(default, p.Outer, p.Holes, p.FillRole, p.Stroke, p.Pattern);
                if (shape is Polyline line) return new Polyline(default, line.Points, line.Closed, line.Stroke);
                if (shape is Marker m) return new Marker(default, m.Point, m.Kind, m.Size, m.Unit, m.Role);
                if (shape is Dimension d) return new Dimension(default, d.From, d.To, d.Offset, d.Text, d.Size, d.Unit,
                    d.TextAt, d.Role, d.TextSide, d.Halo, d.LineBreak);
                return shape;
            }

            var layers = scene.Layers.Select(l => new Layer(l.Id, l.Role, l.Primitives.Select(Unlinked).ToList(), l.HitPriority));
            return new Scene(scene.LocalOrigin, layers.ToList(), scene.VerticalExaggeration, scene.Version);
        }
    }
}
