using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using mbi.cad;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Xunit;
using PlatformSheet = mbi.platform.drawing.Sheet;
using SceneLayer = mbi.platform.drawing.Layer;
using Arc = mbi.platform.drawing.Arc;
using Polyline = mbi.platform.drawing.Polyline;
using Viewport = mbi.platform.drawing.Viewport;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>
    /// THROWAWAY, never merged: writes dump.json for the page that puts #1518 to the owner (2026-12-22): how wide sheet 2
    /// prints the spiral. It builds sheet 2 (<see cref="RebarXSheet2.Of(PileTypeSchedule, TitleBlock, IReadOnlyList{string}, int, string)"/>)
    /// for the owner's example P1 and for the types the sheet tests build (RebarXSheet2Tests.Type), with the spiral bars of
    /// the project's default sizes from H8 to H16, and reads, for every viewport, each spiral stroke the scene gives
    /// (its width and unit, and that width on paper), what the window's sheet view prints for it (SheetScene), and what the
    /// DXF and DWG files hold for it (SheetCad, read back by ACadSharp). Output: the DUMP_1518 environment variable's path.
    /// </summary>
    public class DumpSpiralWidths1518
    {
        // An object whose keys keep their order.
        private sealed class O : List<KeyValuePair<string, object>>
        {
            public void Add(string key, object value) => Add(new KeyValuePair<string, object>(key, value));
        }

        private static readonly TitleBlock Title = new TitleBlock("[Legal owner]", "[Project]", "[Client]", "[AB]", "[CD]", "[EF]",
                                                                  TitleBlock.DefaultStatus, "PRJ-RX", null);

        private static readonly IReadOnlyList<string> Notes = new[] { "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE." };

        // Rev 7's elevation helix, 0.12 mm on paper (docs/rebarx/pages/2026-12-21-sheet-2-content/build.py:563): an input of
        // choice 1, not a value of the model. Its back half is Helix.BackShare of it, the model's.
        private const double Rev7ElevationMm = 0.12;

        private static readonly MethodInfo NearestLineWeight =
            typeof(SheetCad).GetMethod("Nearest", BindingFlags.NonPublic | BindingFlags.Static);

        private static int Cad(double mm) => Convert.ToInt32(NearestLineWeight.Invoke(null, new object[] { mm }), CultureInfo.InvariantCulture);

        [Fact]
        public void Dump()
        {
            string path = Environment.GetEnvironmentVariable("DUMP_1518");
            if (string.IsNullOrEmpty(path)) return;
            Assert.NotNull(NearestLineWeight);

            double[] sizes = RebarXTables.DefaultBarSizes.Split(',').Select(s => double.Parse(s.Trim(), CultureInfo.InvariantCulture)).ToArray();
            double[] spiralBars = sizes.Where(d => d <= 16).ToArray();

            var cases = new List<(string Key, string Shape, PileTypeSchedule Type)> { ("p1", "example", RebarXSheet2Tests.P1()) };
            foreach (double bar in spiralBars)
            {
                cases.Add(("p1-h" + N(bar), "p1", RebarXSheet2Tests.Type(1200, 18000,
                    new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) },
                    new[] { new SpiralZoneRow(0, "P1", 0, 3000, bar, 100), new SpiralZoneRow(1, "P1", 3000, 18000, bar, 150) })));
                foreach (double diameter in new[] { 1200.0, 1500.0, 1800.0 })
                    cases.Add(("d" + N(diameter) + "-cap-h" + N(bar), "one-run-capped", RebarXSheet2Tests.Type(diameter, 18000,
                        new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                        new[] { new SpiralZoneRow(0, "P1", 0, 18000, bar, 150) }, 1500)));
            }

            var sheets = new List<object>();
            O drawn = null;
            foreach ((string key, string shape, PileTypeSchedule type) in cases)
            {
                PlatformSheet sheet = RebarXSheet2.Of(type, Title, Notes, 3, "v1");
                Scene printed = SheetScene.Of(sheet);
                CadDocument dxf = Read(sheet, "dxf"), dwg = Read(sheet, "dwg");
                var viewports = new List<object>();
                for (int index = 0; index < sheet.Viewports.Count; index++)
                {
                    Viewport viewport = sheet.Viewports[index];
                    PaperTransform paper = viewport.Transform;
                    var strokes = new List<object>();
                    foreach (var g in viewport.Scene.Layers.SelectMany(l => l.Primitives.Select(p => (Layer: l, Primitive: p)))
                                                      .Select(x => (x.Layer, x.Primitive, Stroke: StrokeOf(x.Primitive)))
                                                      .Where(x => x.Stroke.HasValue && x.Stroke.Value.Role == PileRoles.Spiral)
                                                      .GroupBy(x => (Layer: x.Layer.Id, Shape: x.Primitive.GetType().Name, Mark: x.Primitive.Entity.Key,
                                                                     Kind: x.Stroke.Value.Kind, Width: x.Stroke.Value.Width, Unit: x.Stroke.Value.Unit)))
                    {
                        double own = paper.PaperLength(g.Key.Width, g.Key.Unit);
                        strokes.Add(new O
                        {
                            { "layer", g.Key.Layer }, { "shape", g.Key.Shape }, { "mark", g.Key.Mark }, { "kind", g.Key.Kind.ToString() },
                            { "width", g.Key.Width }, { "unit", g.Key.Unit.ToString() }, { "count", g.Count() },
                            { "ownMm", own }, { "ownCad", Cad(own) }, { "weightMm", PrintPalette.WeightMm(PileRoles.Spiral) },
                        });
                    }

                    string prefix = index.ToString(CultureInfo.InvariantCulture) + ":";
                    var sheetView = printed.Layers.Where(l => l.Id.StartsWith(prefix, StringComparison.Ordinal))
                                           .SelectMany(l => l.Primitives.Select(p => (Layer: l, Stroke: StrokeOf(p))))
                                           .Where(x => x.Stroke.HasValue)
                                           .GroupBy(x => (Role: x.Stroke.Value.Role, Kind: x.Stroke.Value.Kind, Width: x.Stroke.Value.Width, Unit: x.Stroke.Value.Unit))
                                           .Select(g => (object)new O { { "role", g.Key.Role }, { "kind", g.Key.Kind.ToString() }, { "widthMm", g.Key.Width },
                                                                         { "unit", g.Key.Unit.ToString() }, { "count", g.Count() } })
                                           .ToList();

                    viewports.Add(new O
                    {
                        { "index", index }, { "id", viewport.Id }, { "ratio", paper.Ratio }, { "scale", paper.Scale },
                        { "exaggeration", paper.VerticalExaggeration }, { "scaleUp", paper.ScaleUp },
                        { "paper", new[] { viewport.Paper.MinX, viewport.Paper.MinY, viewport.Paper.MaxX, viewport.Paper.MaxY } },
                        { "spiral", strokes }, { "sheetView", sheetView },
                        { "dxf", index == 0 ? new List<object>() : CadSpirals(dxf, viewport.Paper) },
                        { "dwg", index == 0 ? new List<object>() : CadSpirals(dwg, viewport.Paper) },
                    });
                }

                sheets.Add(new O
                {
                    { "key", key }, { "shape", shape }, { "mark", type.Row.Mark }, { "diameter", type.Row.Diameter },
                    { "cap", type.Cap == null ? null : (object)type.Cap.Thickness }, { "cage", type.Row.CageLength },
                    { "zones", type.SpiralZones.Select(z => (object)new O { { "from", z.From }, { "to", z.To }, { "bar", z.Bar }, { "pitch", z.Pitch } }).ToList() },
                    { "elevationRatio", RebarXSheet2.ElevationRatioOf(type) }, { "exaggeration", RebarXSheet2.ElevationExaggeration(type) },
                    { "barLabel", BarLabels.Bar(type.SpiralZones[0].Bar, type.ShapeReference) },
                    { "viewports", viewports },
                });

                if (key == "p1") drawn = Drawn(sheet, printed);
            }

            var root = new O
            {
                { "note", "THROWAWAY dump for #1518's owner page, written by DumpSpiralWidths1518 (RebarX.UI.Tests)." },
                { "thickMm", PrintPalette.ThickMm }, { "thinMm", PrintPalette.ThinMm }, { "thickRoles", PrintPalette.ThickRoles.ToList() },
                { "backShare", Helix.BackShare }, { "sectionRatio", RebarXSheet2.SectionRatio }, { "elevationRatioFinest", RebarXSheet2.ElevationRatio },
                { "defaultBarSizes", sizes }, { "spiralBars", spiralBars },
                { "dashMm", LinePattern.Dip(LineKind.Dashed).Select(d => d * 25.4 / 96).ToList() },
                { "rev7ElevationMm", Rev7ElevationMm }, { "rev7ElevationCad", Cad(Rev7ElevationMm) },
                { "rev7ElevationBackMm", Rev7ElevationMm * Helix.BackShare }, { "rev7ElevationBackCad", Cad(Rev7ElevationMm * Helix.BackShare) },
                { "thickCad", Cad(PrintPalette.ThickMm) },
                { "cadLineWeights", Enum.GetValues(typeof(LineWeightType)).Cast<object>().Select(w => Convert.ToInt32(w, CultureInfo.InvariantCulture)).Where(w => w >= 0).OrderBy(w => w).ToList() },
                { "sheets", sheets }, { "drawn", drawn },
            };
            File.WriteAllText(path, Json(root), new UTF8Encoding(false));
        }

        private static string N(double value) => value.ToString("g", CultureInfo.InvariantCulture);

        private static StrokeStyle? StrokeOf(Primitive primitive)
        {
            switch (primitive)
            {
                case Polyline line: return line.Stroke;
                case Arc arc: return arc.Stroke;
                case Polygon area: return area.Stroke;
                default: return null;
            }
        }

        private static CadDocument Read(PlatformSheet sheet, string format)
        {
            var stream = new MemoryStream();
            if (format == "dwg") SheetCad.WriteDwg(stream, sheet);
            else SheetCad.WriteDxf(stream, sheet);
            byte[] bytes = stream.ToArray();
            return format == "dwg" ? DwgReader.Read(new MemoryStream(bytes), null) : DxfReader.Read(new MemoryStream(bytes), null);
        }

        // The spiral entities of a CAD document inside a viewport's rectangle, by kind and lineweight as the file resolves it.
        private static List<object> CadSpirals(CadDocument document, Bounds rectangle)
        {
            var found = new List<(string Type, string LineType, int Weight)>();
            foreach (Entity entity in document.Entities)
            {
                if (entity.Layer == null || entity.Layer.Name.IndexOf(PileRoles.Spiral, StringComparison.Ordinal) < 0) continue;
                CSMath.XY? first = null;
                if (entity is LwPolyline lw && lw.Vertices.Count > 0) first = lw.Vertices[0].Location;
                else if (entity is Circle circle) first = new CSMath.XY(circle.Center.X, circle.Center.Y);
                if (!first.HasValue) continue;
                if (first.Value.X < rectangle.MinX - 1e-6 || first.Value.X > rectangle.MaxX + 1e-6 ||
                    first.Value.Y < rectangle.MinY - 1e-6 || first.Value.Y > rectangle.MaxY + 1e-6) continue;
                LineWeightType weight = entity.LineWeight == LineWeightType.ByLayer ? entity.Layer.LineWeight : entity.LineWeight;
                string lineType = entity.LineType == null || entity.LineType.Name == null ? "" : entity.LineType.Name;
                found.Add((entity.GetType().Name, lineType, Convert.ToInt32(weight, CultureInfo.InvariantCulture)));
            }

            return found.GroupBy(f => f).Select(g => (object)new O
            {
                { "type", g.Key.Type }, { "lineType", g.Key.LineType }, { "weight", g.Key.Weight }, { "count", g.Count() },
            }).ToList();
        }

        // What the window's sheet view draws for the elevation and the details of the owner's example, in paper mm: the
        // page's drawings are made from it.
        private static O Drawn(PlatformSheet sheet, Scene printed)
        {
            var viewports = new List<object>();
            for (int index = 0; index < sheet.Viewports.Count; index++)
            {
                Viewport viewport = sheet.Viewports[index];
                if (viewport.Id != RebarXSheet2.ElevationId && !viewport.Id.StartsWith("details", StringComparison.Ordinal)
                    && !viewport.Id.StartsWith("detail", StringComparison.Ordinal)) continue;
                string prefix = index.ToString(CultureInfo.InvariantCulture) + ":";
                var shapes = new List<object>();
                foreach (SceneLayer layer in printed.Layers.Where(l => l.Id.StartsWith(prefix, StringComparison.Ordinal)))
                    foreach (Primitive primitive in layer.Primitives)
                    {
                        switch (primitive)
                        {
                            case Polyline line:
                                shapes.Add(new O { { "t", "line" }, { "layer", layer.Id }, { "role", line.Stroke.Role }, { "kind", line.Stroke.Kind.ToString() },
                                                   { "w", line.Stroke.Width }, { "closed", line.Closed }, { "mark", line.Entity.Key },
                                                   { "pts", line.Points.Select(p => new[] { R(p.X), R(p.Y) }).ToList() } });
                                break;
                            case Arc arc:
                                shapes.Add(new O { { "t", "arc" }, { "layer", layer.Id }, { "role", arc.Stroke.Role }, { "kind", arc.Stroke.Kind.ToString() },
                                                   { "w", arc.Stroke.Width }, { "c", new[] { R(arc.Centre.X), R(arc.Centre.Y) } }, { "r", R(arc.Radius) },
                                                   { "start", arc.StartAngle }, { "sweep", arc.SweepAngle } });
                                break;
                            case Polygon area:
                                shapes.Add(new O { { "t", "area" }, { "layer", layer.Id }, { "fill", area.FillRole }, { "pattern", area.Pattern.ToString() },
                                                   { "role", area.Stroke.HasValue ? area.Stroke.Value.Role : null },
                                                   { "w", area.Stroke.HasValue ? (object)area.Stroke.Value.Width : null },
                                                   { "outer", area.Outer.Select(p => new[] { R(p.X), R(p.Y) }).ToList() } });
                                break;
                            case Label label:
                                shapes.Add(new O { { "t", "text" }, { "layer", layer.Id }, { "text", label.Text }, { "at", new[] { R(label.Anchor.X), R(label.Anchor.Y) } },
                                                   { "size", label.Size }, { "unit", label.Unit.ToString() }, { "align", label.Alignment.ToString() },
                                                   { "angle", label.Angle }, { "role", label.Role } });
                                break;
                            case Marker marker:
                                shapes.Add(new O { { "t", "marker" }, { "layer", layer.Id }, { "kind", marker.Kind.ToString() },
                                                   { "at", new[] { R(marker.Point.X), R(marker.Point.Y) } }, { "size", marker.Size },
                                                   { "unit", marker.Unit.ToString() }, { "role", marker.Role } });
                                break;
                            default:
                                shapes.Add(new O { { "t", primitive.GetType().Name }, { "layer", layer.Id } });
                                break;
                        }
                    }

                viewports.Add(new O
                {
                    { "index", index }, { "id", viewport.Id },
                    { "paper", new[] { viewport.Paper.MinX, viewport.Paper.MinY, viewport.Paper.MaxX, viewport.Paper.MaxY } },
                    { "shapes", shapes },
                });
            }

            return new O { { "key", "p1" }, { "viewports", viewports } };
        }

        private static double R(double value) => Math.Round(value, 4);

        private static string Json(object value)
        {
            var text = new StringBuilder();
            Write(text, value);
            return text.ToString();
        }

        private static void Write(StringBuilder text, object value)
        {
            switch (value)
            {
                case null: text.Append("null"); return;
                case string s:
                    text.Append('"');
                    foreach (char c in s)
                    {
                        if (c == '"' || c == '\\') text.Append('\\').Append(c);
                        else if (c < ' ' || c > '~') text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else text.Append(c);
                    }
                    text.Append('"');
                    return;
                case bool b: text.Append(b ? "true" : "false"); return;
                case double d: text.Append(d.ToString("R", CultureInfo.InvariantCulture)); return;
                case int i: text.Append(i.ToString(CultureInfo.InvariantCulture)); return;
                case O o:
                    text.Append('{');
                    for (int k = 0; k < o.Count; k++)
                    {
                        if (k > 0) text.Append(',');
                        Write(text, o[k].Key);
                        text.Append(':');
                        Write(text, o[k].Value);
                    }
                    text.Append('}');
                    return;
                case IEnumerable list:
                    text.Append('[');
                    bool first = true;
                    foreach (object item in list)
                    {
                        if (!first) text.Append(',');
                        first = false;
                        Write(text, item);
                    }
                    text.Append(']');
                    return;
                default: throw new InvalidOperationException("No JSON for " + value.GetType().Name);
            }
        }
    }
}
