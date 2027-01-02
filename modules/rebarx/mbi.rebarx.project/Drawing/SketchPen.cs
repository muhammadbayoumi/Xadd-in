using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>Draws the Settings study's figures in their original coordinates, measured down from the top.</summary>
    internal sealed class SketchPen
    {
        internal static readonly StrokeStyle Fine = new StrokeStyle(PileRoles.Annotation, LineKind.Solid, 1, SizeUnit.Device);
        internal static readonly StrokeStyle Axis = new StrokeStyle(PileRoles.Annotation, LineKind.DashDot, 0.85, SizeUnit.Device);
        internal static readonly StrokeStyle Bar = new StrokeStyle(PileRoles.Role(0), LineKind.Solid, 1.6, SizeUnit.Device);
        internal static readonly StrokeStyle Spiral = new StrokeStyle(PileRoles.Spiral, LineKind.Solid, 1.6, SizeUnit.Device);
        internal static readonly StrokeStyle InBar = new StrokeStyle(PileRoles.Spiral, LineKind.Solid, 1, SizeUnit.Device);
        private readonly List<(string Role, Primitive Shape)> shapes = new List<(string, Primitive)>();
        private readonly EntityRef chosen;

        internal SketchPen(string setting, double width = 600, double height = 168)
        {
            chosen = new EntityRef("setting", setting);
            Width = width;
            Height = height;
        }

        internal double Width { get; }
        internal double Height { get; }
        private Point2 At(double x, double y) => new Point2(x, Height - y);
        private EntityRef Mark(bool on) => on ? chosen : default;
        private static StrokeStyle Stroke(StrokeStyle style, bool on) =>
            on ? new StrokeStyle(style.Role, style.Kind, 2.3, SizeUnit.Device) : style;

        // GroupBy preserves both first appearance of a role and the order within it.
        internal Scene Scene(string version) => new Scene(default, shapes.GroupBy(item => item.Role)
            .Select(g => new Layer(g.Key, g.Key, g.Select(item => item.Shape).ToArray(), 0)).ToArray(), 1, version);

        internal void Line(StrokeStyle style, bool on, params (double X, double Y)[] points) =>
            shapes.Add((style.Role, new Polyline(Mark(on), points.Select(p => At(p.X, p.Y)).ToArray(), false, Stroke(style, on))));

        internal void Box(double x, double y, double w, double h, bool openTop = false)
        {
            var corners = new[] { At(x, y), At(x, y + h), At(x + w, y + h), At(x + w, y) };
            shapes.Add((DrawingRoles.ConcreteArea, new Polygon(default, corners, null, DrawingRoles.ConcreteArea, null)));
            shapes.Add((PileRoles.Concrete, new Polyline(default, corners, !openTop, PileStrokes.Concrete)));
        }

        internal void Circle(double x, double y, double r, StrokeStyle style, bool on = false) =>
            shapes.Add((style.Role, new Arc(Mark(on), At(x, y), r, 0, 2 * Math.PI, Stroke(style, on))));

        /// <summary>A filled circle: concrete as an area, which lets what is under it show, and a bar as solid as in a pile's section.</summary>
        internal void Disc(double x, double y, double radius, string role)
        {
            if (role != DrawingRoles.ConcreteArea)
            {
                shapes.Add((role, new Marker(default, At(x, y), MarkerKind.Dot, 2 * radius, SizeUnit.World, role)));
                return;
            }
            var points = new Point2[360]; // One corner per degree, as in SectionScene.
            for (int i = 0; i < points.Length; i++)
            {
                double angle = 2 * Math.PI * i / points.Length;
                points[i] = At(x + radius * Math.Cos(angle), y + radius * Math.Sin(angle));
            }
            shapes.Add((role, new Polygon(default, points, null, role, null)));
        }

        internal void HDim(double x, double y, double w, bool on)
        {
            Line(Fine, on, (x - 7, y), (x + w + 7, y));
            foreach (double end in new[] { x, x + w })
            {
                Line(Fine, on, (end, y + 5), (end, y - 5));
                Line(Fine, on, (end - 4, y + 4), (end + 4, y - 4));
            }
        }

        internal void VDim(double x, double y, double h, bool on)
        {
            Line(Fine, on, (x, y - 6), (x, y + h + 6));
            foreach (double end in new[] { y, y + h })
            {
                Line(Fine, on, (x - 5, end), (x + 5, end));
                Line(Fine, on, (x - 4, end + 4), (x + 4, end - 4));
            }
        }

        internal void Ring(double x, double y, double r)
        {
            Disc(x, y, r, DrawingRoles.ConcreteArea);
            Circle(x, y, r, PileStrokes.Concrete);
            Line(Axis, false, (x - r - 9, y), (x + r + 9, y));
            Line(Axis, false, (x, y - r - 8), (x, y + r + 8));
            Circle(x, y, r - 15, PileStrokes.Ring, true);
            for (int i = 0; i < 14; i++)
                Disc(x + (r - 21) * Math.Sin(i * Math.PI / 7), y + (r - 21) * Math.Cos(i * Math.PI / 7), 3.6, Bar.Role);
        }

        internal void Bars(double x, double y, double height)
        {
            foreach (int dx in new[] { 0, 7, 67, 74 }) Line(Bar, false, (x + dx, y), (x + dx, y + height));
        }

        internal void Wind(double x, double y, int times, double slope, bool on, double width = 86, double step = 14)
        {
            for (int i = 0; i < times; i++, y += step) Line(Spiral, on, (x, y), (x + width, y + slope));
        }

        internal void Text(double x, double y, string words, bool on = false, int limit = 30)
        {
            if (string.IsNullOrWhiteSpace(words)) return;
            if (words.Length > limit)
            {
                int[] starts = StringInfo.ParseCombiningCharacters(words);
                if (starts.Length > limit) words = words.Substring(0, starts[limit - 1]) + "…";
            }
            shapes.Add((PileRoles.Annotation, new Label(Mark(on), At(x, y), words, 14 * Label.CapHeightPerEm,
                SizeUnit.Device, LabelAlignment.BottomCentre, 0, PileRoles.Annotation)));
        }
    }
}
