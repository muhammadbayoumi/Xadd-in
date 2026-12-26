using System;
using System.Drawing;

namespace mbi.platform.drawing
{
    /// <summary>
    /// Where a scene's points fall on a device, in double throughout (design-shell.md 8.2). <see cref="ToDevice"/> is the
    /// only place a float appears: GDI+'s <c>Graphics.Transform</c> never carries the scene's coordinates, because its
    /// <c>Matrix</c> elements are single precision, and grid coordinates near 2.7 million metres lose up to 0.125 m as
    /// floats. Device pixels run right and down from the device's top left corner; the scene's y axis runs up. The scale
    /// across and the scale up each stay from <see cref="LeastScale"/> to <see cref="MostScale"/>. Immutable: zooming and
    /// panning return a new transform.
    /// </summary>
    public sealed class ViewTransform
    {
        /// <summary>Creates a transform.</summary>
        /// <param name="scale">Device pixels per metre across. It, and the scale up (it times <paramref name="verticalExaggeration"/>), are each from <see cref="LeastScale"/> to <see cref="MostScale"/>.</param>
        /// <param name="verticalExaggeration">How much more y is drawn than x, within <see cref="Scene.MostExaggeration"/> of 1.</param>
        /// <param name="worldCentre">The point of the scene at the device's centre.</param>
        /// <param name="device">The device's size in pixels; a side may be 0, as in a minimised window.</param>
        /// <param name="dpi">The device's dots per inch, over 0 and at most <see cref="Scene.MostSize"/>: 96 at 100 % display scale.</param>
        /// <exception cref="ArgumentOutOfRangeException">A number is out of range, or a side of the device is negative.</exception>
        public ViewTransform(double scale, double verticalExaggeration, Point2 worldCentre, Size device, double dpi)
        {
            VerticalExaggeration = Require.Exaggeration(verticalExaggeration, nameof(verticalExaggeration));
            if (!(Require.Finite(scale, nameof(scale)) >= Least(verticalExaggeration) && scale <= Most(verticalExaggeration)))
                throw new ArgumentOutOfRangeException(nameof(scale), scale,
                    "The scale across, and the scale up, are each from " + LeastScale + " to " + MostScale + " pixels per metre.");
            if (device.Width < 0 || device.Height < 0)
                throw new ArgumentOutOfRangeException(nameof(device), device, "A device's sides are 0 or more.");
            Scale = scale;
            WorldCentre = worldCentre;
            Device = device;
            Dpi = Require.Size(dpi, nameof(dpi));
        }

        /// <summary>
        /// The fewest device pixels per metre a view draws at, across or up: a pixel spans at most 1e12 m. This session's
        /// own limit, with <see cref="MostScale"/>: far past any drawing, and between them every number a view derives
        /// from a scene stays finite.
        /// </summary>
        public const double LeastScale = 1e-12;

        /// <summary>The most device pixels per metre a view draws at, across or up: a pixel spans at least 1e-12 m.</summary>
        public const double MostScale = 1e12;

        /// <summary>
        /// The largest margin <see cref="VisibleWorld"/> and <see cref="Culling.Visible"/> take, in device pixels: 2^22. This
        /// session's own limit, half the 2^23 pixels right of or below the device's origin past which GDI+ draws nothing of a
        /// line (measured on #357), so a line clipped to the view grown by it is still drawn on any device under 2^22 pixels
        /// on each side.
        /// </summary>
        public const double MostMargin = 4194304;

        /// <summary>Device pixels per metre across.</summary>
        public double Scale { get; }

        /// <summary>How much more y is drawn than x: the scale up the y axis is this times <see cref="Scale"/>.</summary>
        public double VerticalExaggeration { get; }

        /// <summary>The point of the scene at the device's centre.</summary>
        public Point2 WorldCentre { get; }

        /// <summary>The device's size in pixels.</summary>
        public Size Device { get; }

        /// <summary>The device's dots per inch.</summary>
        public double Dpi { get; }

        /// <summary>
        /// Where a point of the scene falls on the device. Clip in the scene first, so the result stays small: far outside
        /// the view, a float loses the point's precision, and past its range the result is infinite. GDI+ draws nothing of a
        /// line or an area with a point more than about 2^23 (8,388,608) pixels right of or below the device's origin, and
        /// throws an OverflowException for a point more than about 2^30 pixels from it either way, measured with
        /// anti-aliasing on and off, on x64 and x86 (#357). A line or an area clipped to the view grown by at most
        /// <see cref="MostMargin"/> stays well inside that range. Labels, markers and symbols are converted unclipped. So the
        /// canvas's zoom limit keeps their anchors inside that range, and keeps a label's font under 50,000 pixels, the
        /// largest that DrawString was measured to draw.
        /// </summary>
        public PointF ToDevice(Point2 world)
            => new PointF((float)((world.X - WorldCentre.X) * Scale + Device.Width / 2.0),
                          (float)(Device.Height / 2.0 - (world.Y - WorldCentre.Y) * ScaleUp));

        /// <summary>The point of the scene under a device position.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate of the position is not finite.</exception>
        public Point2 ToWorld(PointF device)
            => FinitePoint(WorldCentre.X + (device.X - Device.Width / 2.0) / Scale,
                           WorldCentre.Y - (device.Y - Device.Height / 2.0) / ScaleUp, device, nameof(device));

        /// <summary>A length across the device, in metres: a pick tolerance of a few pixels, say.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The length is negative, not finite, or over <see cref="Scene.MostSize"/>.</exception>
        public double DeviceToWorldLength(double devicePixels) => Require.Length(devicePixels, nameof(devicePixels)) / Scale;

        /// <summary>
        /// A size in pixels on this device (design-shell.md 8.2): device-independent pixels times DPI over 96,
        /// millimetres times DPI over 25.4, metres times <see cref="Scale"/>. A size in metres keeps its shape under a
        /// vertical exaggeration: it is drawn at the scale across in every direction, and only coordinates are exaggerated,
        /// so a label is never squashed and a pen stays round.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The size is negative, not finite or over <see cref="Scene.MostSize"/>, or the unit is undefined.</exception>
        public double DeviceLength(double size, SizeUnit unit) => PixelsOf(Require.Length(size, nameof(size)), unit);

        /// <summary><see cref="DeviceLength"/> without the size's range, for a size the drawing code derives, such as a label's reach.</summary>
        internal double PixelsOf(double size, SizeUnit unit)
        {
            switch (unit)
            {
                case SizeUnit.Device: return size * Dpi / 96;
                case SizeUnit.Paper: return size * Dpi / 25.4;
                case SizeUnit.World: return size * Scale;
                default: throw new ArgumentOutOfRangeException(nameof(unit), unit, "The unit is one of SizeUnit's.");
            }
        }

        /// <summary>
        /// The direction on the device, in radians clockwise from the device's x axis, of a direction in the scene given
        /// counter-clockwise from its x axis: the exaggeration steepens it, and the device's y axis runs down.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The angle is not finite or passes <see cref="Scene.MostAngle"/>.</exception>
        public double ToDeviceAngle(double worldAngle)
            => -Math.Atan2(Math.Sin(Require.Angle(worldAngle, nameof(worldAngle))) * VerticalExaggeration, Math.Cos(worldAngle));

        /// <summary>The part of the scene the device shows, grown by a margin in device pixels on every side.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The margin is negative, not finite, or over <see cref="MostMargin"/>.</exception>
        public Bounds VisibleWorld(double marginPixels)
        {
            Require.Margin(marginPixels, nameof(marginPixels));
            double halfWidth = (Device.Width / 2.0 + marginPixels) / Scale;
            double halfHeight = (Device.Height / 2.0 + marginPixels) / ScaleUp;
            return new Bounds(WorldCentre.X - halfWidth, WorldCentre.Y - halfHeight, WorldCentre.X + halfWidth, WorldCentre.Y + halfHeight);
        }

        /// <summary>
        /// The view zoomed by <paramref name="factor"/> about a device position, whose point of the scene stays under it. A
        /// zoom past <see cref="LeastScale"/> or <see cref="MostScale"/>, across or up, stops there.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The factor is not a finite number over 0, or a coordinate of the position is not finite.</exception>
        public ViewTransform ZoomAt(PointF device, double factor)
        {
            Require.Positive(factor, nameof(factor));
            Point2 anchor = ToWorld(device);
            double scale = Held(Scale * factor, VerticalExaggeration);
            Point2 centre = FinitePoint(anchor.X - (device.X - Device.Width / 2.0) / scale,
                                        anchor.Y + (device.Y - Device.Height / 2.0) / (scale * VerticalExaggeration), device, nameof(device));
            return new ViewTransform(scale, VerticalExaggeration, centre, Device, Dpi);
        }

        /// <summary>The view moved so the drawing follows the pointer by <paramref name="deviceDelta"/> pixels.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate of the move is not finite.</exception>
        public ViewTransform PanBy(SizeF deviceDelta)
            => new ViewTransform(Scale, VerticalExaggeration,
                                 FinitePoint(WorldCentre.X - deviceDelta.Width / Scale, WorldCentre.Y + deviceDelta.Height / ScaleUp,
                                             deviceDelta, nameof(deviceDelta)),
                                 Device, Dpi);

        /// <summary>The same view on a device of another size or DPI, its centre and scale kept.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A side of the device is negative, or the DPI is out of range.</exception>
        public ViewTransform WithDevice(Size device, double dpi) => new ViewTransform(Scale, VerticalExaggeration, WorldCentre, device, dpi);

        /// <summary>
        /// The view that shows all of <paramref name="extents"/>, centred, inside a margin. A rectangle with no width or
        /// no height fits by its other side. A single point, or no extents at all, shows <see cref="FitSpan"/> metres
        /// across the shorter side, centred on the point or on (0, 0). The scale stays from <see cref="LeastScale"/> to
        /// <see cref="MostScale"/>, across and up, so extents too large or too small for them are shown at the nearest one.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">A number is out of range, or a side of the device is negative.</exception>
        public static ViewTransform Fit(Bounds extents, Size device, double dpi, double marginDip, double verticalExaggeration)
        {
            Require.Size(dpi, nameof(dpi));
            Require.Length(marginDip, nameof(marginDip));
            Require.Exaggeration(verticalExaggeration, nameof(verticalExaggeration));
            double margin = marginDip * dpi / 96;
            double width = Math.Max(device.Width - 2 * margin, 1);
            double height = Math.Max(device.Height - 2 * margin, 1);

            if (extents.IsEmpty)
                return new ViewTransform(Held(Math.Min(width, height) / FitSpan, verticalExaggeration), verticalExaggeration,
                                         new Point2(0, 0), device, dpi);

            double across = extents.Width;
            double up = extents.Height * verticalExaggeration;
            double scale = across == 0 && up == 0
                ? Math.Min(width, height) / FitSpan
                : Math.Min(across > 0 ? width / across : double.PositiveInfinity, up > 0 ? height / up : double.PositiveInfinity);
            return new ViewTransform(Held(scale, verticalExaggeration), verticalExaggeration, extents.Centre, device, dpi);
        }

        /// <summary>
        /// The metres <see cref="Fit"/> shows across the shorter side when there is nothing to measure. This session's own
        /// choice: nothing is drawn then, so the span only sets where zooming starts.
        /// </summary>
        public const double FitSpan = 1;

        /// <summary>Device pixels per metre up the y axis: <see cref="Scale"/> times <see cref="VerticalExaggeration"/>.</summary>
        public double ScaleUp => Scale * VerticalExaggeration;

        /// <summary>The least scale across for an exaggeration: the scale up is at least <see cref="LeastScale"/> too.</summary>
        private static double Least(double verticalExaggeration) => Math.Max(LeastScale, LeastScale / verticalExaggeration);

        /// <summary>The most scale across for an exaggeration: the scale up is at most <see cref="MostScale"/> too.</summary>
        private static double Most(double verticalExaggeration) => Math.Min(MostScale, MostScale / verticalExaggeration);

        private static double Held(double scale, double verticalExaggeration)
            => Math.Max(Least(verticalExaggeration), Math.Min(Most(verticalExaggeration), scale));

        /// <summary>
        /// The point a device position or move leads to. It is finite whenever they are: at <see cref="LeastScale"/> a
        /// float's largest number of pixels is 3.4e50 m, far less than a double's step near its largest value, so no sum
        /// with a finite centre overflows.
        /// </summary>
        private static Point2 FinitePoint(double x, double y, object given, string name)
        {
            if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y))
                throw new ArgumentOutOfRangeException(name, given, "The position or move is a finite number of pixels.");
            return new Point2(x, y);
        }
    }
}
