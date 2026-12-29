using System;
using System.Drawing;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>
    /// The view a drawing opens in: all of it, its labels included, in the middle of its pane and inside a margin (#149
    /// stage 5 round 2, must 2). <see cref="ViewTransform.Fit"/> sees only the scene's extents. A label's size is a length
    /// on the device, which stays the same at every scale, so it is no part of them, and the shapes cannot simply shrink by
    /// the share that overflows. One rule for every window: today's canvas opens a drawing with it, and so will the web
    /// window's page (#1969, 2.33).
    /// </summary>
    public static class LabelledFit
    {
        /// <summary>The margin, in DIP, a fit leaves on every side. The session's own value, kept from the mock-up the owner approved (#149 stage 6).</summary>
        public const double MarginDip = 16;

        /// <summary>
        /// The least share of the extents-only fit that the labels may shrink the shapes to: a scene whose labels need more
        /// is fitted at this share and lets its labels run past (#149 stage 5 round 2, must 2; the session's own value).
        /// </summary>
        public const double LeastShare = 0.5;

        /// <summary>
        /// The most a drawing in metres zooms in: 20,000 DIP a metre, so 1 mm is drawn 20 DIP (#149 stage 5 item 12; the
        /// session's own value). Past it nothing new is seen, and the scene's single-precision device coordinates lose their
        /// place. One cap for today's canvas and for the web window's page (<see cref="svg.SceneSvg"/>).
        /// </summary>
        public const double MostDipPerMetre = 20000;

        // The rounds a fit is found in: the session's own value, kept from the mock-up the owner approved at stage 6.
        private const int Rounds = 4;

        /// <summary>
        /// The view that shows all a scene draws. A label is sized on the device, so the scale is found in a few rounds:
        /// fit, measure every label's box, shrink by what overflows, never under <see cref="LeastShare"/> of the first fit,
        /// and centre the whole on the device. A device with no room inside the margin, and a scene with nothing in it, are
        /// fitted by the extents alone.
        /// </summary>
        /// <param name="scene">The scene.</param>
        /// <param name="device">The pane's size in pixels; a side may be 0.</param>
        /// <param name="dpi">The pane's dots per inch, over 0: 96 at 100 % display scale.</param>
        /// <param name="mostScale">The most device pixels a unit of the scene is drawn at, over 0. A scene smaller than it shows is fitted at it, in the middle.</param>
        /// <param name="measure">How the window that draws the scene measures a label's text.</param>
        /// <exception cref="ArgumentNullException"><paramref name="scene"/> or <paramref name="measure"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="dpi"/> or <paramref name="mostScale"/> is not a number over 0, or a side of the device is negative.</exception>
        public static ViewTransform Of(Scene scene, Size device, double dpi, double mostScale, TextMeasure measure)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (measure == null) throw new ArgumentNullException(nameof(measure));
            Require.Positive(mostScale, nameof(mostScale));

            ViewTransform fit = ViewTransform.Fit(scene.Extents, device, dpi, MarginDip, scene.VerticalExaggeration);
            if (fit.Scale > mostScale)
                fit = new ViewTransform(mostScale, fit.VerticalExaggeration, fit.WorldCentre, device, dpi);
            float margin = (float)(MarginDip * dpi / 96);
            float availW = device.Width - 2 * margin, availH = device.Height - 2 * margin;
            if (availW <= 1 || availH <= 1 || scene.Extents.IsEmpty) return fit;
            double first = fit.Scale;
            // The eight measurements visit the same labels. Avoid scanning all the
            // linework again, particularly when arranging a dense scene at several sizes.
            var labels = scene.Layers.SelectMany(layer => layer.Primitives).OfType<Label>().ToArray();
            for (int round = 0; round < Rounds; round++)
            {
                RectangleF all = Extent(scene, fit, measure, labels), shapes = Extent(scene, fit, null, null);
                if (all.IsEmpty) return fit;   // a level or an upright line and nothing beside it: the extents' fit is the whole
                // the labels stand out of the shapes by a device length that does not scale: the shapes get what is left
                double kw = shapes.Width > 0 ? (availW - (all.Width - shapes.Width)) / shapes.Width : double.PositiveInfinity;
                double kh = shapes.Height > 0 ? (availH - (all.Height - shapes.Height)) / shapes.Height : double.PositiveInfinity;
                double k = Math.Min(kw, kh);
                double scale = double.IsInfinity(k) ? fit.Scale : Math.Max(LeastShare * first, Math.Min(first, fit.Scale * k));
                fit = new ViewTransform(scale, fit.VerticalExaggeration, fit.WorldCentre, device, dpi);
                all = Extent(scene, fit, measure, labels);
                Point2 middle = fit.ToWorld(new PointF(all.Left + all.Width / 2, all.Top + all.Height / 2));
                fit = new ViewTransform(scale, fit.VerticalExaggeration, middle, device, dpi);
            }

            return fit;
        }

        /// <summary>
        /// The device box of everything a view draws: the scene's extents, and each label's measured box, a turned label by
        /// its corners. A label too small or too large to be drawn (<see cref="LabelSizes.Drawn"/>) is left out. Empty for a
        /// scene with nothing in it.
        /// </summary>
        /// <param name="scene">The scene.</param>
        /// <param name="at">The view it is drawn through.</param>
        /// <param name="measure">How the window that draws the scene measures a label's text.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static RectangleF Drawn(Scene scene, ViewTransform at, TextMeasure measure)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (at == null) throw new ArgumentNullException(nameof(at));
            if (measure == null) throw new ArgumentNullException(nameof(measure));
            return Extent(scene, at, measure, scene.Layers.SelectMany(layer => layer.Primitives).OfType<Label>().ToArray());
        }

        // The device box of the scene's extents, and of its labels where there is a measure for them.
        private static RectangleF Extent(Scene scene, ViewTransform view, TextMeasure measure, Label[] labels)
        {
            if (scene.Extents.IsEmpty) return RectangleF.Empty;
            PointF from = view.ToDevice(new Point2(scene.Extents.MinX, scene.Extents.MaxY)), to = view.ToDevice(new Point2(scene.Extents.MaxX, scene.Extents.MinY));
            float l = Math.Min(from.X, to.X), t = Math.Min(from.Y, to.Y), r = Math.Max(from.X, to.X), b = Math.Max(from.Y, to.Y);
            if (measure == null) return RectangleF.FromLTRB(l, t, r, b);
            foreach (Label label in labels)
            {
                double em = view.DeviceLength(label.Em, label.Unit);
                if (!LabelSizes.Drawn(em, view.Dpi)) continue;
                SizeF box = measure(label, em);
                (double across, double down) = label.BoxCorner(box.Width, box.Height, view.PixelsOf(1, label.Unit));
                float dx = (float)across, dy = (float)down;
                PointF p = view.ToDevice(label.Anchor);
                if (label.Angle == 0)
                {
                    l = Math.Min(l, p.X + dx);
                    r = Math.Max(r, p.X + (dx + box.Width));
                    t = Math.Min(t, p.Y + dy);
                    b = Math.Max(b, p.Y + (dy + box.Height));
                    continue;
                }
                double turn = view.ToDeviceAngle(label.Angle);
                float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                foreach (PointF c in new[] { new PointF(dx, dy), new PointF(dx + box.Width, dy), new PointF(dx, dy + box.Height), new PointF(dx + box.Width, dy + box.Height) })
                {
                    float x = p.X + c.X * cos - c.Y * sin, y = p.Y + c.X * sin + c.Y * cos;
                    l = Math.Min(l, x);
                    r = Math.Max(r, x);
                    t = Math.Min(t, y);
                    b = Math.Max(b, y);
                }
            }

            return RectangleF.FromLTRB(l, t, r, b);
        }
    }
}
