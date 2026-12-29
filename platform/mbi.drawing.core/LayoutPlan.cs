using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>
    /// Where one <see cref="ModelDrawing"/> stands in a CAD model, and how its sizes grow there: one of a
    /// <see cref="LayoutPlan"/>'s places (#2889). A writer maps every point of the scene through <see cref="ToModel(Point2)"/>
    /// and multiplies every size in paper millimetres by <see cref="TextFactor"/>.
    /// </summary>
    public sealed class DrawingPlace
    {
        // A dimension is upright when its two points are one above the other: this near, as a share of the distance up.
        private const double UprightTolerance = 1e-6;

        private readonly double across, up;

        // `ink` is the drawing's ink as InkOf gives it, in the scene's metres.
        internal DrawingPlace(ModelDrawing drawing, Point2 origin, double unitsPerMetre, Bounds ink)
        {
            Drawing = drawing;
            Origin = origin;
            TextFactor = drawing.Ratio * unitsPerMetre / 1000;
            across = unitsPerMetre;
            up = unitsPerMetre * drawing.Scene.VerticalExaggeration;
            Bounds = ToModel(ink);
        }

        /// <summary>
        /// The drawing's ink in its scene's metres: <see cref="Scene.Extents"/> grown by what each shape may draw past its
        /// bounds at the drawing's scale, a stroke's half width, a label's text and a marker's disc.
        /// </summary>
        internal static Bounds InkOf(ModelDrawing drawing)
        {
            Bounds ink = Bounds.Empty;
            foreach (Layer layer in drawing.Scene.Layers)
                foreach (Primitive primitive in layer.Primitives)
                    ink = ink.Union(Culling.Grown(primitive, drawing.PaperView));
            return ink;
        }

        /// <summary>The drawing, written once.</summary>
        public ModelDrawing Drawing { get; }

        /// <summary>
        /// The model point the scene's (0, 0) stands on, before the exaggeration: a point of the scene is this, and the
        /// point a metre across and as many metres up as its y, times the scene's vertical exaggeration.
        /// </summary>
        public Point2 Origin { get; }

        /// <summary>
        /// The text factor, in model units per paper millimetre: a size in paper millimetres times it is the size in the
        /// model, so a text keeps its height on paper through a view at the drawing's scale. A dimension style's own scale
        /// is the same number. For a model in millimetres it is the n of the scale 1:n.
        /// </summary>
        public double TextFactor { get; }

        /// <summary>The length factor of a level dimension's style in the model: 1, since across the drawing is true.</summary>
        public double LevelFactor { get; } = 1;

        /// <summary>
        /// The length factor of an upright dimension's style in the model: 1 over the scene's vertical exaggeration. A
        /// squeezed drawing measures its heights short, and a stretched one long; the factor gives a dimension the true length.
        /// </summary>
        public double UprightFactor => 1 / Drawing.Scene.VerticalExaggeration;

        /// <summary>
        /// The drawing's ink in the model: its extents grown by what each shape may draw past them at its scale. Empty for
        /// a scene with no shape. No two placed drawings' share a point.
        /// </summary>
        public Bounds Bounds { get; }

        /// <summary>Where a point of the drawing's scene stands in the model.</summary>
        /// <param name="point">The point, in metres as the scene gives them.</param>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate of the point passes <see cref="Scene.MostCoordinate"/>.</exception>
        public Point2 ToModel(Point2 point)
        {
            Require.Point(point, nameof(point));
            return new Point2(Origin.X + point.X * across, Origin.Y + point.Y * up);
        }

        /// <summary>
        /// The length factor of a dimension's style in the model, chosen by its direction: <see cref="UprightFactor"/> between
        /// two points one above the other, <see cref="LevelFactor"/> for every other. A sloping dimension of a squeezed or
        /// stretched drawing measures to no factor, so its text stays typed, as it does on paper.
        /// </summary>
        /// <param name="from">The dimension's first point, in the scene's metres.</param>
        /// <param name="to">The dimension's second point, in the scene's metres.</param>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate of a point passes <see cref="Scene.MostCoordinate"/>.</exception>
        public double DimensionFactor(Point2 from, Point2 to)
        {
            Require.Point(from, nameof(from));
            Require.Point(to, nameof(to));
            if (UprightFactor == LevelFactor) return LevelFactor;
            return Math.Abs(from.X - to.X) < UprightTolerance * Math.Abs(from.Y - to.Y) ? UprightFactor : LevelFactor;
        }

        /// <summary>A rectangle of the scene's metres, the same way as <see cref="ToModel(Point2)"/> takes a point; empty stays empty.</summary>
        internal Bounds ToModel(Bounds bounds)
            => bounds.IsEmpty ? Bounds.Empty
               : new Bounds(Origin.X + bounds.MinX * across, Origin.Y + bounds.MinY * up, Origin.X + bounds.MaxX * across, Origin.Y + bounds.MaxY * up);

        /// <summary>
        /// What a view of the drawing shows in the model at the drawing's scale: its rectangle on paper about
        /// <see cref="ToModel(Point2)"/> of the point it centres on. A view is not turned, so the rectangle stands as it does on paper.
        /// </summary>
        internal Bounds Window(SheetView view)
        {
            Point2 centre = ToModel(view.Centre);
            double halfWidth = view.Paper.Width * TextFactor / 2, halfHeight = view.Paper.Height * TextFactor / 2;
            return new Bounds(centre.X - halfWidth, centre.Y - halfHeight, centre.X + halfWidth, centre.Y + halfHeight);
        }
    }

    /// <summary>One view of a <see cref="SheetPage"/> in the model: one of a <see cref="LayoutPlan"/>'s (#2889).</summary>
    public sealed class ViewPlan
    {
        internal ViewPlan(SheetView view, DrawingPlace place)
        {
            View = view;
            Place = place;
            Centre = place.ToModel(view.Centre);
        }

        /// <summary>The view.</summary>
        public SheetView View { get; }

        /// <summary>The place of the drawing the view looks at.</summary>
        public DrawingPlace Place { get; }

        /// <summary>
        /// The model point the view centres on: the point at the centre of its rectangle on paper. A CAD viewport of the
        /// view is that rectangle, looking here, at a height of the rectangle's times <see cref="DrawingPlace.TextFactor"/>.
        /// </summary>
        public Point2 Centre { get; }
    }

    /// <summary>One page's views in the model, in the page's order: one of a <see cref="LayoutPlan"/>'s (#2889).</summary>
    public sealed class PagePlan
    {
        internal PagePlan(SheetPage page, IReadOnlyList<ViewPlan> views)
        {
            Page = page;
            Views = views;
        }

        /// <summary>The page.</summary>
        public SheetPage Page { get; }

        /// <summary>The page's views, in the page's order.</summary>
        public IReadOnlyList<ViewPlan> Views { get; }
    }

    /// <summary>
    /// A <see cref="SheetSet"/> worked out for a CAD model (#2889, the first part of #2769), so that every writer translates
    /// it and repeats no calculation.
    /// <list type="bullet">
    /// <item><see cref="Places"/>: each drawing of the set once, where it is first seen. The drawing is written there, whole,
    /// and every view of it looks there.</item>
    /// <item>Where a drawing the plan places stands: as its first view stands on its page, every page right of the one before
    /// with <see cref="SheetGapMm"/> between, and all spread by the set's largest scale. So at one scale on a sheet each view
    /// shows what its rectangle shows on paper, and the next sheet's drawings stand to the right. A drawing at its own
    /// coordinates stands where its scene's origin says, and is not moved.</item>
    /// <item>The model a drawing takes is its ink and all its views' windows. No two placed drawings' share a point, so no
    /// view shows another drawing's: where a drawing would meet one placed before it, it stands right of all of them.</item>
    /// <item><see cref="Pages"/>: each view's centre in the model, and the factors of the drawing it looks at
    /// (<see cref="DrawingPlace.TextFactor"/>, <see cref="DrawingPlace.LevelFactor"/> and <see cref="DrawingPlace.UprightFactor"/>).</item>
    /// </list>
    /// </summary>
    public sealed class LayoutPlan
    {
        /// <summary>
        /// The room kept between one page's paper and the next's, and between a drawing moved right and those before it, in
        /// paper millimetres before the spread. This session's own choice, the study's (#2769).
        /// </summary>
        public const double SheetGapMm = 50;

        private LayoutPlan(SheetSet set, IReadOnlyList<DrawingPlace> places, IReadOnlyList<PagePlan> pages)
        {
            Set = set;
            Places = places;
            Pages = pages;
        }

        /// <summary>Works a plan out from a set. The same set gives the same plan.</summary>
        /// <param name="set">The set.</param>
        /// <exception cref="ArgumentNullException"><paramref name="set"/> is null.</exception>
        public static LayoutPlan Of(SheetSet set)
        {
            if (set == null) throw new ArgumentNullException(nameof(set));
            double units = set.UnitsPerMetre, perMm = set.UnitsPerMetre / 1000;     // model units a metre, and a millimetre, of the model are

            // Every drawing once, where it is first seen, with its views; and the largest scale among them.
            var drawings = new List<Group>();
            double spread = 1;
            for (int page = 0; page < set.Pages.Count; page++)
                foreach (SheetView view in set.Pages[page].Views)
                {
                    Group group = drawings.Find(item => item.Drawing == view.Drawing);
                    if (group == null)
                    {
                        group = new Group { Drawing = view.Drawing, Ink = DrawingPlace.InkOf(view.Drawing), Views = new List<Seen>() };
                        drawings.Add(group);
                        if (view.Drawing.Ratio > spread) spread = view.Drawing.Ratio;
                    }
                    group.Views.Add(new Seen { Page = page, View = view });
                }

            double gap = SheetGapMm * spread * perMm;
            // Where each page's paper stands from the first one's edge: paper millimetres, before the spread.
            var left = new double[set.Pages.Count];
            for (int page = 1; page < left.Length; page++)
                left[page] = left[page - 1] + set.Pages[page - 1].Size.Width + SheetGapMm;

            // A drawing at its own coordinates is where its scene says, and is the first to take its room.
            var taken = new List<Bounds>();
            foreach (Group group in drawings.Where(item => item.Drawing.Placement == DrawingPlacement.OwnCoordinates))
            {
                Point2 own = group.Drawing.Scene.LocalOrigin;
                group.Place = new DrawingPlace(group.Drawing, new Point2(own.X * units, own.Y * units), units, group.Ink);
                taken.Add(group.Room());
            }

            // A placed drawing stands as its first view stands on its page; where its room would meet a drawing's before it,
            // it stands right of all of them.
            foreach (Group group in drawings.Where(item => item.Drawing.Placement == DrawingPlacement.Placed))
            {
                Seen reference = group.Views[0];
                Point2 paper = reference.View.Paper.Centre;
                group.Place = new DrawingPlace(group.Drawing,
                    new Point2((paper.X + left[reference.Page]) * spread * perMm - reference.View.Centre.X * units,
                               paper.Y * spread * perMm - reference.View.Centre.Y * units * group.Drawing.Scene.VerticalExaggeration),
                    units, group.Ink);
                Bounds room = group.Room();
                if (taken.Any(bounds => bounds.Intersects(room)))
                {
                    double right = taken.Max(bounds => bounds.MaxX);
                    group.Place = new DrawingPlace(group.Drawing,
                        new Point2(group.Place.Origin.X + right + gap - room.MinX, group.Place.Origin.Y), units, group.Ink);
                    room = group.Room();
                }
                taken.Add(room);
            }

            var placeOf = new Dictionary<ModelDrawing, DrawingPlace>();
            foreach (Group group in drawings) placeOf.Add(group.Drawing, group.Place);
            var pages = new List<PagePlan>();
            foreach (SheetPage page in set.Pages)
                pages.Add(new PagePlan(page, page.Views.Select(view => new ViewPlan(view, placeOf[view.Drawing])).ToList()));
            return new LayoutPlan(set, drawings.Select(group => group.Place).ToList(), pages);
        }

        /// <summary>The set the plan was worked out from.</summary>
        public SheetSet Set { get; }

        /// <summary>The places of the set's drawings, each once, in the order the pages name them.</summary>
        public IReadOnlyList<DrawingPlace> Places { get; }

        /// <summary>The pages, in the set's order: each view's centre in the model.</summary>
        public IReadOnlyList<PagePlan> Pages { get; }

        // One drawing while the plan is made: its ink in the scene's metres, its views and where they are, and its place.
        private sealed class Group
        {
            public ModelDrawing Drawing;
            public Bounds Ink;
            public List<Seen> Views;
            public DrawingPlace Place;

            // The model the drawing takes: its ink and every view's window.
            public Bounds Room()
            {
                Bounds room = Place.ToModel(Ink);
                foreach (Seen seen in Views) room = room.Union(Place.Window(seen.View));
                return room;
            }
        }

        // A view of a drawing and the page it is on.
        private sealed class Seen
        {
            public int Page;
            public SheetView View;
        }
    }
}
