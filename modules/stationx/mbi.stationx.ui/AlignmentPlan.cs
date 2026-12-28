using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using mbi.platform;
using mbi.platform.drawing;
using mbi.stationx.core;
using mbi.window.pages;

namespace mbi.stationx.ui
{
    /// <summary>The Plan tab, in local metres with north up. The window paints the selected element.</summary>
    internal static class AlignmentPlan
    {
        private const string Id = "plan";
        private const string Title = "Plan";
        private const string Axis = "drawing.alignment";
        private const string Annotation = "drawing.annotation";
        private const string Hidden = "{shown} of {all} stations shown. Zoom in for the rest.";
        private const string TooFar = "The coordinates exceed the plan's drawing range. Check the Alignment start and lengths.";

        // The window keeps the zoom when the scene is the same object. Keep one view for each live alignment;
        // changing the selected row then changes only the marks, and closing a project releases its geometry.
        private static readonly ConditionalWeakTable<HorizontalAlignment, Preview> Views =
            new ConditionalWeakTable<HorizontalAlignment, Preview>();

        private sealed class Preview
        {
            internal string Version;
            internal EntityRef[] Rows;
            internal DrawingView View;
            internal string Legend;
        }

        /// <summary>Row references are in element order. A preview without a table can mark an element but has no place to go.</summary>
        internal static DrawingBody Build(HorizontalAlignment alignment, int selectedIndex, string version = null,
                                          IReadOnlyList<EntityRef> elements = null, string pageId = null, string selectedName = null)
        {
            if (alignment == null)
                return Empty("Enter the Alignment start and check the horizontal elements to see the plan.");

            int count = alignment.ElementEnds.Count - 1;
            bool linked = elements != null && elements.Count == count;
            var rows = linked ? elements.ToArray() : Enumerable.Range(0, count)
                .Select(i => new EntityRef("alignment-element", i.ToString(CultureInfo.InvariantCulture))).ToArray();
            Preview preview = Views.GetValue(alignment, _ => new Preview());
            DrawingView view;
            string legend;
            lock (preview)
            {
                if (preview.View == null || preview.Version != version || !preview.Rows.SequenceEqual(rows))
                {
                    Scene scene = Draw(alignment, rows, version ?? Id, out string scale);
                    if (scene == null) return Empty(TooFar);
                    preview.View = DrawingView.Of(Id, Title, new[] { new DrawingPart(Title, scene, 0, Hidden) });
                    preview.Legend = scale;
                    preview.Rows = rows;
                    preview.Version = version;
                }
                view = preview.View;
                legend = preview.Legend;
            }

            EntityRef selected = selectedIndex >= 0 && selectedIndex < count ? rows[selectedIndex] : default(EntityRef);
            Func<EntityRef, PagePlace> picked = null;
            if (linked && !string.IsNullOrWhiteSpace(pageId))
                picked = entity => !entity.IsEmpty && rows.Contains(entity) ? PagePlace.Of(pageId, entity) : null;
            var notes = new List<BodyNote> { new BodyNote(legend) };
            if (!selected.IsEmpty && selectedName != null && picked != null)
            {
                var ends = alignment.ElementEnds;
                var text = selectedName + " · Sta " + StationDisplay.FormatStation(ends[selectedIndex].Station)
                           + " – " + StationDisplay.FormatStation(ends[selectedIndex + 1].Station);
                notes.Add(new BodyNote(text, () => picked(selected)));
            }
            return new DrawingBody(new[] { view }, Id, marked: new[] { selected }, picked: picked, notes: notes);
        }

        private static DrawingBody Empty(string why) => new DrawingBody(new[] { DrawingView.None(Id, Title, why) }, Id);

        private static Scene Draw(HorizontalAlignment alignment, EntityRef[] rows, string version, out string legend)
        {
            legend = null;
            var ends = alignment.ElementEnds;
            Point2 origin;
            if (!Place(ends[0].Point, default(Point2), out origin)) return null;
            var lines = new List<Primitive>();
            var marks = new List<Primitive>();
            var stroke = new StrokeStyle(Axis, LineKind.Solid, 2, SizeUnit.Device);
            Point2 from = default(Point2);
            for (int i = 0; i < ends.Count; i++)
            {
                AxisState start = ends[i];
                bool last = i == rows.Length;
                EntityRef row = rows[last ? i - 1 : i];
                marks.Add(new Marker(row, from, MarkerKind.Dot, 6, SizeUnit.Device, Annotation));
                if (last) break;

                AxisState end = ends[i + 1];
                double length = end.Station - start.Station;
                if (!(length > 0) || double.IsInfinity(length)) return null;
                int steps = Steps(start, end, length);
                var points = new Point2[steps + 1];
                points[0] = from;
                for (int step = 1; step < steps; step++)
                {
                    var at = alignment.At(start.Station + length * ((double)step / steps));
                    if (!at.IsOk || !Place(at.Value.Point, origin, out points[step])) return null;
                }
                if (!Place(end.Point, origin, out from)) return null;
                points[steps] = from;
                lines.Add(new Polyline(row, points, false, stroke));
            }
            var elements = new Layer("elements", Axis, lines, 1);
            var guide = new PlanGuide(alignment, origin, elements.Bounds);
            legend = guide.Legend;
            return new Scene(origin, new[]
            {
                guide.Grid(),
                guide.Ticks(),
                elements,
                new Layer("joints", Annotation, marks, 2),
                guide.Stations(rows),
                guide.Key(),
            }, 1, version);
        }

        private static bool Place(PlanPoint point, Point2 origin, out Point2 position)
        {
            double x = point.E - origin.X, y = point.N - origin.Y;
            position = default(Point2);
            if (!(Math.Abs(x) <= Scene.MostCoordinate && Math.Abs(y) <= Scene.MostCoordinate)) return false;
            position = new Point2(x, y);
            return true;
        }

        private static int Steps(AxisState start, AxisState end, double length)
        {
            // A joint's curvature belongs to the element ahead. On this element curvature is linear, so twice the
            // change in heading equals (start curvature + end curvature) * length. This also catches a reverse spiral.
            double first = start.Curvature * length;
            double last = 2 * (end.Heading - start.Heading) - first;
            double turn = Math.Max(Math.Abs(first), Math.Abs(last));
            if (turn == 0) return 1;
            // Even steps include the midpoint. About 0.025 radians per step at most, capped at 256 per element.
            return 2 * (int)Math.Min(128, Math.Ceiling(turn / 0.05));
        }
    }
}
