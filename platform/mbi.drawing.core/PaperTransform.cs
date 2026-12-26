using System;
using System.Drawing;

namespace mbi.platform.drawing
{
    /// <summary>
    /// Where a scene's points fall on paper, in millimetres, in double throughout: a viewport on a sheet showing a scene
    /// at a scale of 1:n, or fitted not to scale (#1106; SH-11 in the design). Paper millimetres run right and up from the
    /// sheet's lower left corner, as PDF and CAD do; the scene's y axis runs up too. <see cref="View"/> gives the same
    /// transform as a <see cref="ViewTransform"/> whose device pixel is one millimetre, so culling, clipping, flattening
    /// and a dimension's layout work on paper unchanged.
    /// </summary>
    public sealed class PaperTransform
    {
        /// <summary>
        /// The DPI at which one device pixel of <see cref="View"/> is one millimetre of paper: a DIP is then 25.4 / 96 mm,
        /// a paper size is millimetres, and a metre is <see cref="Scale"/> millimetres.
        /// </summary>
        public const double MillimetresPerInch = 25.4;

        /// <summary>Creates a paper transform.</summary>
        /// <param name="paper">The viewport's rectangle on the sheet, in millimetres from its lower left corner.</param>
        /// <param name="scale">Paper millimetres per metre of the scene across, within <see cref="ViewTransform"/>'s range.</param>
        /// <param name="verticalExaggeration">How much more y is drawn than x, as in <see cref="ViewTransform"/>.</param>
        /// <param name="worldCentre">The scene's point at the viewport's centre.</param>
        /// <exception cref="ArgumentException">The viewport is empty, or has no width or no height.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The scale or the exaggeration is out of <see cref="ViewTransform"/>'s range.</exception>
        public PaperTransform(Bounds paper, double scale, double verticalExaggeration, Point2 worldCentre)
        {
            Paper = Viewport(paper);
            View = new ViewTransform(scale, verticalExaggeration, worldCentre,
                                     new Size((int)Math.Ceiling(paper.Width), (int)Math.Ceiling(paper.Height)), MillimetresPerInch);
        }

        /// <summary>A viewport at a scale of 1:<paramref name="ratio"/>: 1:50 draws a metre 20 mm long.</summary>
        /// <param name="paper">The viewport's rectangle on the sheet, in millimetres.</param>
        /// <param name="ratio">The n of 1:n: over 0 and at most <see cref="Scene.MostSize"/>.</param>
        /// <param name="verticalExaggeration">How much more y is drawn than x.</param>
        /// <param name="worldCentre">The scene's point at the viewport's centre.</param>
        /// <exception cref="ArgumentException">The viewport is empty, or has no width or no height.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The ratio, the scale it gives or the exaggeration is out of range.</exception>
        public static PaperTransform AtRatio(Bounds paper, double ratio, double verticalExaggeration, Point2 worldCentre)
            => new PaperTransform(paper, 1000 / Require.Size(ratio, nameof(ratio)), verticalExaggeration, worldCentre);

        /// <summary>
        /// A viewport not to scale (NTS): the largest scale that shows all of <paramref name="extents"/>, centred, inside
        /// <paramref name="marginMm"/> of the viewport's edge, as <see cref="ViewTransform.Fit"/> fits a view.
        /// </summary>
        /// <param name="paper">The viewport's rectangle on the sheet, in millimetres.</param>
        /// <param name="extents">What the viewport shows; empty, or a single point, shows <see cref="ViewTransform.FitSpan"/> metres across the shorter side.</param>
        /// <param name="marginMm">The space kept free inside each edge, in millimetres: 0 or more, leaving room inside the viewport.</param>
        /// <param name="verticalExaggeration">How much more y is drawn than x.</param>
        /// <exception cref="ArgumentException">The viewport is empty, or has no width or no height.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The margin leaves no room, or the exaggeration is out of range.</exception>
        public static PaperTransform Fit(Bounds paper, Bounds extents, double marginMm, double verticalExaggeration)
        {
            Viewport(paper);
            Require.Length(marginMm, nameof(marginMm));
            if (!(2 * marginMm < paper.Width && 2 * marginMm < paper.Height))
                throw new ArgumentOutOfRangeException(nameof(marginMm), marginMm, "The margin leaves room inside the viewport.");
            double width = paper.Width - 2 * marginMm, height = paper.Height - 2 * marginMm;

            double scale;
            Point2 centre;
            if (extents.IsEmpty)
            {
                scale = Math.Min(width, height) / ViewTransform.FitSpan;
                centre = new Point2(0, 0);
            }
            else
            {
                double across = extents.Width, up = extents.Height * verticalExaggeration;
                scale = across == 0 && up == 0
                    ? Math.Min(width, height) / ViewTransform.FitSpan
                    : Math.Min(across > 0 ? width / across : double.PositiveInfinity, up > 0 ? height / up : double.PositiveInfinity);
                centre = extents.Centre;
            }

            // Held within the least and most scale, across and up, as ViewTransform.Fit holds it. An exaggeration out of
            // range is refused by the view the constructor builds.
            double ve = verticalExaggeration;
            scale = Math.Max(Math.Max(ViewTransform.LeastScale, ViewTransform.LeastScale / ve),
                             Math.Min(Math.Min(ViewTransform.MostScale, ViewTransform.MostScale / ve), scale));
            return new PaperTransform(paper, scale, verticalExaggeration, centre);
        }

        /// <summary>The viewport's rectangle on the sheet, in millimetres from its lower left corner.</summary>
        public Bounds Paper { get; }

        /// <summary>Paper millimetres per metre of the scene across.</summary>
        public double Scale => View.Scale;

        /// <summary>How much more y is drawn than x.</summary>
        public double VerticalExaggeration => View.VerticalExaggeration;

        /// <summary>The scene's point at the viewport's centre.</summary>
        public Point2 WorldCentre => View.WorldCentre;

        /// <summary>Paper millimetres per metre of the scene up: <see cref="Scale"/> times <see cref="VerticalExaggeration"/>.</summary>
        public double ScaleUp => View.ScaleUp;

        /// <summary>The n of the scale 1:n: 1000 over <see cref="Scale"/>.</summary>
        public double Ratio => 1000 / Scale;

        /// <summary>
        /// The same transform as a view whose device pixel is one millimetre (<see cref="MillimetresPerInch"/> DPI), for
        /// culling, clipping, flattening and layout. Its device's size is the viewport's, rounded up to whole millimetres,
        /// so its visible world can reach up to 1 mm past the viewport: clip with <see cref="VisibleWorld"/>. Its device y
        /// runs down, so take points through <see cref="ToPaper"/>, never <see cref="ViewTransform.ToDevice"/>.
        /// </summary>
        public ViewTransform View { get; }

        /// <summary>Where a point of the scene falls on the sheet, in millimetres from its lower left corner, y up. Clip in the scene first.</summary>
        public Point2 ToPaper(Point2 world)
            => new Point2(Paper.Centre.X + (world.X - WorldCentre.X) * Scale, Paper.Centre.Y + (world.Y - WorldCentre.Y) * ScaleUp);

        /// <summary>A size in its unit as millimetres of paper: a DIP is 25.4 / 96 mm, a paper size is itself, and a metre is <see cref="Scale"/> mm across.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The size is negative, not finite or too large, or the unit is undefined.</exception>
        public double PaperLength(double size, SizeUnit unit) => View.DeviceLength(size, unit);

        /// <summary>The direction on paper, in radians anticlockwise from the sheet's x axis, of a direction in the scene: the exaggeration steepens it.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The angle is not finite or passes <see cref="Scene.MostAngle"/>.</exception>
        public double ToPaperAngle(double worldAngle)
            => Math.Atan2(Math.Sin(Require.Angle(worldAngle, nameof(worldAngle))) * VerticalExaggeration, Math.Cos(worldAngle));

        /// <summary>The part of the scene the viewport shows, grown by <paramref name="marginMm"/> of paper on every side.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The margin is negative, not finite or too large.</exception>
        public Bounds VisibleWorld(double marginMm)
        {
            Require.Length(marginMm, nameof(marginMm));
            double hx = (Paper.Width / 2 + marginMm) / Scale, hy = (Paper.Height / 2 + marginMm) / ScaleUp;
            return new Bounds(WorldCentre.X - hx, WorldCentre.Y - hy, WorldCentre.X + hx, WorldCentre.Y + hy);
        }

        // A viewport is a rectangle with a width and a height.
        private static Bounds Viewport(Bounds paper)
        {
            if (paper.IsEmpty || !(paper.Width > 0) || !(paper.Height > 0))
                throw new ArgumentException("A viewport is a rectangle with a width and a height.", nameof(paper));
            return paper;
        }
    }
}
