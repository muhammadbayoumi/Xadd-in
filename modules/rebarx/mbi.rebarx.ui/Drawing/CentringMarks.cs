using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>TRIAL of #2082 and #1875: how far drawings move sideways so that no word stands on the frame's centring marks.</summary>
    internal static class CentringMarks
    {
        private const double ClearMm = 1;

        /// <summary>The least move between the two limits, mm to the right, that takes every word off both marks; 0 where there is none.</summary>
        internal static double Move(IEnumerable<Viewport> views, double left, double right)
        {
            double middle = RebarXSheet2.Size.Width / 2, reach = SheetFrame.CentringMarkReachMm + ClearMm;
            var closed = views.SelectMany(Words).Where(b => b.MinY < RebarXSheet2.Inside.MinY + reach || b.MaxY > RebarXSheet2.Inside.MaxY - reach)
                .Select(b => (From: middle - ClearMm - b.MaxX, To: middle + ClearMm - b.MinX)).ToList();
            bool Free(double move) => move >= -left - 1e-9 && move <= right + 1e-9 && closed.All(c => move <= c.From + 1e-9 || move >= c.To - 1e-9);
            return new[] { 0.0 }.Concat(closed.SelectMany(c => new[] { c.From, c.To })).Where(Free).OrderBy(Math.Abs).FirstOrDefault();
        }

        // Each level word's box on paper, by the sheets' own estimate of a width.
        private static IEnumerable<Bounds> Words(Viewport view)
        {
            foreach (Primitive p in view.Scene.Layers.SelectMany(l => l.Primitives))
            {
                IEnumerable<Label> labels = p is Label one ? new[] { one } : p is Dimension d ? d.Parts(view.Transform.View).OfType<Label>()
                    : p is ArcDimension a ? a.Parts(view.Transform.View).OfType<Label>() : Enumerable.Empty<Label>();
                foreach (Label label in labels.Where(l => l.Angle == 0 && l.Unit == SizeUnit.Paper))
                {
                    Point2 at = view.Transform.ToPaper(label.Anchor);
                    double wide = DetailParts.Width(label.Text) * label.Size / RebarXSheet2.TextMm, tall = label.Size * (1 + 1.45 * (label.Text.Split('\n').Length - 1));
                    string side = label.Alignment.ToString();
                    double x = side.EndsWith("Left") ? at.X : side.EndsWith("Right") ? at.X - wide : at.X - wide / 2;
                    double y = side.StartsWith("Bottom") ? at.Y : side.StartsWith("Top") ? at.Y - 1.6 * tall : at.Y - tall / 2;
                    yield return new Bounds(x, y, x + wide, y + tall * (side.StartsWith("Bottom") || side.StartsWith("Top") ? 1.6 : 1));
                }
            }
        }
    }
}
