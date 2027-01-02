using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>Why the site plan leaves a pile out (#1969, 2.34b).</summary>
    public enum PlanLeftOutReason
    {
        /// <summary>Its Easting or its Northing is blank.</summary>
        NoPlace,

        /// <summary>Its Easting or its Northing holds text or an error.</summary>
        NotANumber,

        /// <summary>Its Easting or its Northing is further from 0 than <see cref="SitePlan.MostPlace"/>.</summary>
        TooFar,
    }

    /// <summary>A pile the site plan leaves out, and why: nothing is dropped in silence (the owner's rule, #1839).</summary>
    public sealed class PlanLeftOut
    {
        internal PlanLeftOut(PileRow pile, EntityRef entity, PlanLeftOutReason reason)
        {
            Pile = pile;
            Entity = entity;
            Reason = reason;
        }

        /// <summary>The pile's row, as the core reads it.</summary>
        public PileRow Pile { get; }

        /// <summary>The row in the piles table, for the way to it; empty for a pile with no name.</summary>
        public EntityRef Entity { get; }

        /// <summary>Why it is left out.</summary>
        public PlanLeftOutReason Reason { get; }
    }

    /// <summary>
    /// The project's site plan: every pile at its Easting and Northing, with its name and type, as concept v26's Plan tab
    /// draws it (#1969, 2.34b; docs/rebarx/pages/2026-12-16-piles-module-concept-v26). North is up, and metres in are
    /// metres out. It is drawn from what is typed and not from the schedule, because a place is not calculated.
    /// <para>
    /// A pile is a mark that keeps its size on the screen, not a circle of its true diameter: a site 100 m wide would draw
    /// a pile of 1.2 m two pixels wide, and one whose type is wrong has no diameter. Every mark, name and line is in one
    /// colour, whatever the pile's type. The scene does not say which pile is the current one: marking is the window's.
    /// </para>
    /// <para>
    /// The fit of <see cref="LabelledFit"/> counts no marker, and no mark is cut all the same: the two lines, which it
    /// counts, stand outside the marks on every side, and its margin is wider than half a mark.
    /// </para>
    /// </summary>
    public sealed class SitePlan
    {
        /// <summary>The furthest from 0 a pile's Easting or Northing is drawn, in metres: more than twice round the Earth, and a difference of two stays inside <see cref="Scene.MostCoordinate"/>. The session's own value (#2096).</summary>
        public const double MostPlace = 1e8;

        /// <summary>The count when the plan has no room for every name.</summary>
        public const string Hidden = "{shown} of {all} names shown. Zoom in for the rest.";

        // v26's circle of radius 9 px, unfilled. The dot at its centre is not v26's: a ring is picked only near its line,
        // so with none a press in the middle would find nothing.
        private const double RingDip = 18, DotDip = 3;

        // v26's text of 10.5 px, 12 right of the centre, its baseline 4 over it. A label is placed by the foot of its box,
        // the font's descent under the baseline. Names at one place stand a line of the font apart.
        private const double EmDip = 10.5, NameAcrossDip = 12, NameUpDip = 4 - Label.DescentPerEm * EmDip;
        private const double LineDip = (Label.AscentPerEm + Label.DescentPerEm) * EmDip;

        // Names at one place: four lines at most, and then the last says how many more there are.
        private const int MostNames = 4;

        private SitePlan(Scene scene, IList<PlanLeftOut> leftOut)
        {
            Scene = scene;
            LeftOut = new ReadOnlyCollection<PlanLeftOut>(leftOut);
        }

        /// <summary>
        /// The drawing, in metres from the least Easting and the least Northing, its <see cref="mbi.platform.drawing.Scene.LocalOrigin"/>.
        /// No layer when no pile has a place.
        /// </summary>
        public Scene Scene { get; }

        /// <summary>The piles left out, in the table's order. A row with no name, no type and no place is no pile, and is not among them.</summary>
        public IReadOnlyList<PlanLeftOut> LeftOut { get; }

        internal string EmptyText => LeftOut.Count == 0 ? "No piles yet." : "No pile has an Easting and a Northing yet.";

        internal static string Note(IGrouping<PlanLeftOutReason, PlanLeftOut> group, PileInput input)
        {
            string names = string.Join(", ", group.Take(3).Select(p => Words(p.Pile.Mark) ??
                "row " + input.Find(new SourceRef(PileTables.Piles, p.Pile.Row, null)).SheetRow.ToString(CultureInfo.InvariantCulture)));
            int more = group.Count() - 3;
            if (more > 0) names += " and " + more.ToString(CultureInfo.InvariantCulture) + " more";
            return "Not on the plan: " + names + " (" + ReasonText(group.Key) + ")";
        }

        internal static string ReasonText(PlanLeftOutReason reason)
        {
            switch (reason)
            {
                case PlanLeftOutReason.NoPlace: return "no Easting or Northing";
                case PlanLeftOutReason.NotANumber: return "Easting or Northing is not a number";
                case PlanLeftOutReason.TooFar: return "Easting or Northing is over 100 000 000 m";
                default: throw new ArgumentOutOfRangeException(nameof(reason));
            }
        }

        /// <summary>Draws the site plan of what one press read.</summary>
        /// <param name="input">The project's inputs.</param>
        /// <param name="version">The fingerprint of the inputs, kept as the scene's version.</param>
        /// <exception cref="ArgumentNullException"><paramref name="input"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="version"/> is null, empty or white space.</exception>
        public static SitePlan Draw(PileInput input, string version)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (string.IsNullOrWhiteSpace(version))
                throw new ArgumentException("The version is null, empty or white space.", nameof(version));

            var piles = Locate(input, out var leftOut, out var origin, out var places);
            return new SitePlan(SceneOf(piles, version, origin, places), leftOut);
        }

        internal static List<(PileRow Row, EntityRef Entity)> Locate(PileInput input, out List<PlanLeftOut> leftOut,
            out Point2 origin, out List<Point2> places)
        {
            var piles = new List<(PileRow Row, EntityRef Entity)>();
            leftOut = new List<PlanLeftOut>();
            foreach (PileRow pile in input.Project.Piles)
            {
                PlanLeftOutReason? reason = ReasonOf(pile);
                if (reason == null) piles.Add((pile, EntityOf(input, pile)));
                else if (IsPile(pile)) leftOut.Add(new PlanLeftOut(pile, EntityOf(input, pile), reason.Value));
            }

            // Every place is taken from the origin in double before anything draws it: as a float, 2 731 118.450 is off by
            // up to 0.125 m.
            origin = piles.Count == 0 ? default : new Point2(piles.Min(p => p.Row.X.Value), piles.Min(p => p.Row.Y.Value));
            var start = origin;
            places = piles.Select(p => new Point2(p.Row.X.Value, p.Row.Y.Value).RelativeTo(start)).ToList();

            return piles;
        }

        private static PlanLeftOutReason? ReasonOf(PileRow pile)
        {
            if (!pile.HasCoordinates) return NotANumber(pile.X) || NotANumber(pile.Y) ? PlanLeftOutReason.NotANumber : PlanLeftOutReason.NoPlace;
            return Math.Abs(pile.X.Value) > MostPlace || Math.Abs(pile.Y.Value) > MostPlace ? PlanLeftOutReason.TooFar : (PlanLeftOutReason?)null;
        }

        private static bool NotANumber(double? value) => value.HasValue && (double.IsNaN(value.Value) || double.IsInfinity(value.Value));

        // Whether a row with no place on the plan is a pile at all: something of it is typed.
        private static bool IsPile(PileRow pile) => Words(pile.Mark) != null || Words(pile.Type) != null || pile.X.HasValue || pile.Y.HasValue;

        // The row a pile's shapes stand for: the key the findings and RebarXContent.GoTo use, never the typed text. A blank
        // name has none, so its shapes are seen and not picked.
        private static EntityRef EntityOf(PileInput input, PileRow pile)
        {
            string key = input.Find(new SourceRef(PileTables.Piles, pile.Row, null)).Key;
            return string.IsNullOrEmpty(key) ? default(EntityRef) : TableEntities.Row(PileTables.Piles, key);
        }

        private static Scene SceneOf(List<(PileRow Row, EntityRef Entity)> piles, string version, Point2 origin, List<Point2> places)
        {
            if (piles.Count == 0) return new Scene(new Point2(0, 0), new Layer[0], 1, version);

            var marks = new List<Primitive>();
            for (int i = 0; i < piles.Count; i++)
            {
                marks.Add(new Marker(piles[i].Entity, places[i], MarkerKind.Ring, RingDip, SizeUnit.Device, PileRoles.Annotation));
                marks.Add(new Marker(piles[i].Entity, places[i], MarkerKind.Dot, DotDip, SizeUnit.Device, PileRoles.Annotation));
            }

            return new Scene(origin, new[]
            {
                new Layer("axes", PileRoles.Annotation, Axes(places.Max(p => p.X), places.Max(p => p.Y)), 0),
                // Over the names' priority: a name often lies on the next pile's mark, and a press there means that pile.
                new Layer("piles", PileRoles.Annotation, marks, 1),
                new Layer("names", PileRoles.Annotation, Names(piles, places), 0),
            }, 1, version);
        }

        // v26's two dashed lines, left of and below the piles, lettered N and E. They stand off by its 20 px on its drawing of
        // 300 x 180, as a length on the ground, and by 1/9 m at least, so that one pile alone has them too.
        private static IReadOnlyList<Primitive> Axes(double width, double height)
        {
            double pad = Math.Max(Math.Max(width / 15, height / 9), 1.0 / 9);
            Point2 corner = new Point2(-pad, -pad), east = new Point2(width + pad, -pad), north = new Point2(-pad, height + pad);
            var dashed = new StrokeStyle(PileRoles.Annotation, LineKind.Dashed, 1, SizeUnit.Device);
            return new Primitive[]
            {
                new Polyline(default(EntityRef), new[] { corner, east }, false, dashed),
                new Polyline(default(EntityRef), new[] { corner, north }, false, dashed),
                Text(default(EntityRef), east, "E", LabelAlignment.TopRight, 0, -2),
                Text(default(EntityRef), north, "N", LabelAlignment.TopRight, -4, 0),
            };
        }

        // Each pile's name and type. "Add pile" copies the last pile's place (#2068), so piles at one place, to the millimetre
        // the table shows, are ordinary: their names stand under each other.
        private static IReadOnlyList<Primitive> Names(List<(PileRow Row, EntityRef Entity)> piles, List<Point2> places)
        {
            var names = new List<Primitive>();
            foreach (var together in Enumerable.Range(0, piles.Count).Where(i => NameOf(piles[i].Row) != null)
                                               .GroupBy(i => (Millimetre(piles[i].Row.X.Value), Millimetre(piles[i].Row.Y.Value))))
            {
                List<int> here = together.ToList();
                int named = here.Count > MostNames ? MostNames - 1 : here.Count;
                for (int line = 0; line < named; line++)
                {
                    int index = here[line];
                    var pile = piles[index];
                    string text = NameOf(pile.Row);
                    names.Add(Text(pile.Entity, places[index], text, LabelAlignment.BottomLeft, NameAcrossDip, NameUpDip - line * LineDip)
                        .WithShort(Words(pile.Row.Mark) ?? text));
                }
                if (named < here.Count)
                    names.Add(Text(default(EntityRef), places[here[0]], "+ " + (here.Count - named), LabelAlignment.BottomLeft, NameAcrossDip, NameUpDip - named * LineDip));
            }

            return names;
        }

        private static double Millimetre(double metres) => Math.Round(metres, 3, MidpointRounding.AwayFromZero);

        // "A-01 · P1", as v26 writes it: the name alone with no type, "· P1" with no name, and null with neither.
        private static string NameOf(PileRow pile)
        {
            string name = Words(pile.Mark), type = Words(pile.Type);
            return type == null ? name : name == null ? "\u00B7 " + type : name + " \u00B7 " + type;
        }

        // A cell's text on one line, or null when it holds none.
        private static string Words(string typed)
            => string.IsNullOrWhiteSpace(typed) ? null : typed.Trim().Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');

        private static Label Text(EntityRef entity, Point2 at, string text, LabelAlignment alignment, double across, double up)
            => new Label(entity, at, text, EmDip * Label.CapHeightPerEm, SizeUnit.Device, alignment, 0, PileRoles.Annotation, false, across, up);
    }
}
