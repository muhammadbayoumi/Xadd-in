using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.XData;
using mbi.cad;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using Xunit;
using Arc = mbi.platform.drawing.Arc;
using Dimension = mbi.platform.drawing.Dimension;
using Label = mbi.platform.drawing.Label;
using Layer = mbi.platform.drawing.Layer;
using Polyline = mbi.platform.drawing.Polyline;
using Viewport = mbi.platform.drawing.Viewport;

namespace Platform.Tests.Cad
{
    /// <summary>
    /// The sheet's DWG and DXF reopened, whole (#1201, #1106 T7): one A1 sheet, built in the test from main's builders,
    /// with a paper space of frame, grid, table and note and a 1:50 model viewport of every kind of shape, written once
    /// as DWG and once as DXF and read back by ACadSharp's own readers, as <c>SheetCadTests</c> reads a file. What comes
    /// back is held against the sheet: its layers, the entities on each by type, the dimension's value and text, every
    /// text in order, and the DWG against the DXF. Every file is written to a <see cref="MemoryStream"/> and read from a
    /// new one over its bytes; nothing opens a window.
    /// </summary>
    public class SheetCadRoundTripTests
    {
        // U+2212 MINUS SIGN and U+00D8 LATIN CAPITAL LETTER O WITH STROKE, made from their code points: the two letters a
        // hyphen or an "O" must not stand in for.
        private static readonly string Minus = char.ConvertFromUtf32(0x2212), Diameter = char.ConvertFromUtf32(0x00D8);
        private static readonly string DimensionText = Minus + "1.250", LabelText = Diameter + "16";

        private const string Bars = "drawing.rail", Concrete = "drawing.concrete", Dimensions = "drawing.dimension";

        // The model viewport: 300 by 300 mm at (100, 100) on the A1, 1:50, the scene's (0, 0) at its centre. It shows the
        // scene from -7.5 m to 7.5 m on both axes, and every shape of the scene lies whole inside it.
        private static readonly Bounds ModelPaper = new Bounds(100, 100, 400, 400);

        // The scene's dimension: from (-1, -3) to (1, -3), its line 0.5 m below them, and the module's text.
        private static readonly Dimension Measured = new Dimension(default(EntityRef), new Point2(-1, -3), new Point2(1, -3), -0.5,
                                                                    DimensionText, 3.5, SizeUnit.Paper, null, Dimensions);

        // What SheetCad.cs writes for each scene layer of the sheet, by entity type: each count a literal, and beside it
        // the line the entity is made at, in SheetCad.cs as #1252 merged it (28525364). Where a count is a builder's,
        // the builder's lines say how it comes. Every shape lies whole inside its viewport, so none is cut.
        private static readonly (string Role, string Id, Type Type, int Count, string At)[] Emitted =
        {
            // The frame: one closed polyline round the drawing area (SheetFrame.cs:48-52), which the viewport holds whole.
            (SheetRoles.Frame, "sheet.frame", typeof(LwPolyline), 1, "SheetCad.cs:258"),

            // The grid on an A1 at a 10 mm margin, 16 columns and 12 rows (SheetFrame.cs:141-155): 14 + 14 ticks along
            // the bottom and the top and 10 + 10 up the sides (SheetFrame.cs:74-77), and four centring marks
            // (SheetFrame.cs:81-84), each one two-point polyline: one LWPOLYLINE each.
            (SheetRoles.Grid, "sheet.grid", typeof(LwPolyline), 52, "SheetCad.cs:258"),
            // The grid's 16 numbers along the bottom and the same 16 along the top, and 12 letters down each side
            // (SheetFrame.cs:86-92), a label each: an MTEXT each.
            (SheetRoles.Grid, "sheet.grid", typeof(MText), 56, "SheetCad.cs:360"),

            // The table (SheetTable.cs:42-68): its border, one rule between its two rows (SheetTable.cs:55) and one
            // between the cells of each of its two rows (SheetTable.cs:65), each one polyline.
            (SheetRoles.TableBorder, "table", typeof(LwPolyline), 4, "SheetCad.cs:258"),
            // Its four cells, each with its text (SheetTable.cs:76-82).
            (SheetRoles.TableBorder, "table", typeof(MText), 4, "SheetCad.cs:360"),

            // The note: one label.
            (SheetRoles.Text, "note", typeof(MText), 1, "SheetCad.cs:360"),

            // The dimension, and the one label beside it.
            (Dimensions, "dims", typeof(DimensionAligned), 1, "SheetCad.cs:404"),
            (Dimensions, "dims", typeof(MText), 1, "SheetCad.cs:360"),

            // The bars: their one polyline, inside the viewport whole.
            (Bars, "bars", typeof(LwPolyline), 1, "SheetCad.cs:258"),
            // Their arc, inside the viewport whole and drawn round at an exaggeration of 1: a native ARC.
            (Bars, "bars", typeof(ACadSharp.Entities.Arc), 1, "SheetCad.cs:279"),
            // A HATCH a fill (SheetCad.cs:303): the solid square, the hatched square, and the north arrow's head
            // (SheetCad.cs:455-458).
            (Bars, "bars", typeof(Hatch), 3, "SheetCad.cs:317"),
            // LINEs: the cross's two arms (SheetCad.cs:439-440), and the scale bar's line and its two end ticks
            // (SheetCad.cs:466-468).
            (Bars, "bars", typeof(ACadSharp.Entities.Line), 5, "SheetCad.cs:439"),
            // The captions, each an MTEXT: the north arrow's N (SheetCad.cs:459) and the scale bar's length (SheetCad.cs:469).
            (Bars, "bars", typeof(MText), 2, "SheetCad.cs:475"),
        };

        private static Point2[] Square(double x0, double y0, double x1, double y1)
            => new[] { new Point2(x0, y0), new Point2(x1, y0), new Point2(x1, y1), new Point2(x0, y1) };

        private static StrokeStyle Stroke(string role) => new StrokeStyle(role, LineKind.Solid, 1, SizeUnit.Device);

        private static Layer GridOf(SheetSize size) => SheetFrame.BuildGrid(size, SheetFrame.DefaultMarginMm);

        private static Layer Table() => SheetTable.Build("table", new Point2(600, 120), new[]
        {
            new SheetTableRow(8, new[] { new SheetCell(60, "Mark", LabelAlignment.MiddleLeft), new SheetCell(40, "Bars", LabelAlignment.Centre) }),
            new SheetTableRow(8, new[] { new SheetCell(60, "P1", LabelAlignment.MiddleLeft), new SheetCell(40, "12" + Diameter + "16", LabelAlignment.Centre) }),
        }, 3.5);

        private static Layer Note() => new Layer("note", SheetRoles.Text, new Primitive[]
        {
            new Label(default(EntityRef), new Point2(30, 40), "Dimensions in metres", 3.5, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, SheetRoles.Text),
        }, 0);

        // The paper space of the A1: the frame, the grid, the table and the note, in that order.
        private static Viewport PaperOf(SheetSize size, params Layer[] layers)
            => Viewport.PaperSpace("paper", new Scene(new Point2(0, 0), layers, 1, "paper"), size);

        // The model viewport: its dimension and label first, so they are its first texts, then every other kind of shape.
        private static Viewport Model()
        {
            var scene = new Scene(new Point2(0, 0), new[]
            {
                new Layer("dims", Dimensions, new Primitive[]
                {
                    Measured,
                    new Label(default(EntityRef), new Point2(0, 3), LabelText, 3.5, SizeUnit.Paper, LabelAlignment.Centre, 0, Dimensions),
                }, 0),
                new Layer("bars", Bars, new Primitive[]
                {
                    new Polyline(default(EntityRef), new[] { new Point2(-5, -5), new Point2(5, -5) }, false, Stroke(Concrete)),
                    new Arc(default(EntityRef), new Point2(0, 0), 2, 0, Math.PI, Stroke(Bars)),
                    new Polygon(default(EntityRef), Square(-6, -6, -5, -5), null, Bars, null),
                    new Polygon(default(EntityRef), Square(5, 5, 6, 6), null, Bars, null, FillPattern.Hatch45),
                    new Marker(default(EntityRef), new Point2(3, 0), MarkerKind.Cross, 2, SizeUnit.Paper, Bars),
                    new Symbol(default(EntityRef), SymbolKind.NorthArrow, new Point2(-6, 5), 40),
                    new Symbol(default(EntityRef), SymbolKind.ScaleBar, new Point2(-6, -6.5), 40),
                }, 1),
            }, 1, "model");
            return new Viewport("model", scene, PaperTransform.AtRatio(ModelPaper, 50, 1, new Point2(0, 0)));
        }

        // The issue's A1: paper space with its frame, grid, table and note, and the 1:50 model viewport.
        private static Sheet TheSheet()
        {
            SheetSize size = SheetSize.A1;
            return new Sheet(size, new[] { PaperOf(size, SheetFrame.Build(size, SheetFrame.DefaultMarginMm), GridOf(size), Table(), Note()), Model() }, SamplePrint.Palette);
        }

        // Every scene layer of every viewport, in the sheet's drawing order.
        private static IEnumerable<Layer> SceneLayers(Sheet sheet) => sheet.Viewports.SelectMany(viewport => viewport.Scene.Layers);

        // The CAD layer of each of them, in that order.
        private static List<string> CadLayers(Sheet sheet)
            => SceneLayers(sheet).Select(layer => SheetCad.LayerName(SamplePrint.Palette, layer.Role, layer.Id)).ToList();

        // The sheet written as `format` and read back by ACadSharp's own reader, as SheetCadTests reads a file.
        private static CadDocument RoundTrip(string format, Sheet sheet)
        {
            var stream = new MemoryStream();
            if (format == "dwg") SheetCad.WriteDwg(stream, sheet);
            else SheetCad.WriteDxf(stream, sheet);
            byte[] bytes = stream.ToArray();
            Assert.True(bytes.Length > 0);
            return format == "dwg" ? DwgReader.Read(new MemoryStream(bytes), null) : DxfReader.Read(new MemoryStream(bytes), null);
        }

        // Entities counted by the name of their type.
        private static Dictionary<string, int> ByType(IEnumerable<Entity> entities)
            => entities.GroupBy(e => e.GetType().Name, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count());

        // Whether two countings agree: the same types, and as many of each.
        private static bool SameCounts(Dictionary<string, int> a, Dictionary<string, int> b)
            => a.Count == b.Count && a.All(pair => b.TryGetValue(pair.Key, out int count) && count == pair.Value);

        // A counting as one line, "LwPolyline 52, MText 56", its types in the order of their names; "nothing" for none.
        private static string Counts(Dictionary<string, int> counts)
            => counts.Count == 0 ? "nothing"
               : string.Join(", ", counts.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                                         .Select(pair => pair.Key + " " + pair.Value.ToString(CultureInfo.InvariantCulture)));

        // The writer's rows for one layer as one line, "LwPolyline 52 (SheetCad.cs:258), MText 56 (SheetCad.cs:360)".
        private static string Lines(IEnumerable<(string Role, string Id, Type Type, int Count, string At)> rows)
            => string.Join(", ", rows.OrderBy(row => row.Type.Name, StringComparer.Ordinal)
                                     .Select(row => row.Type.Name + " " + row.Count.ToString(CultureInfo.InvariantCulture) + " (" + row.At + ")"));

        private static string NoSpace(string text) => new string(text.Where(c => !char.IsWhiteSpace(c)).ToArray());

        // An entity's text: an MTEXT's value, or a dimension's own.
        private static string Text(Entity entity)
        {
            switch (entity)
            {
                case MText text: return text.Value;
                case DimensionAligned dimension: return dimension.Text;
                default: return "";
            }
        }

        // Every layer of a file's layer table, by name.
        private static IEnumerable<string> LayerNames(CadDocument document)
            => document.Layers.Select(layer => layer.Name).OrderBy(name => name, StringComparer.Ordinal);

        // A file's entities, counted on each of their layers by type: one line a layer.
        private static IEnumerable<string> PerLayer(CadDocument document)
            => document.Entities.GroupBy(e => e.Layer.Name).OrderBy(g => g.Key, StringComparer.Ordinal)
                       .Select(g => g.Key + ": " + Counts(ByType(g)));

        [Theory]
        [InlineData("dwg")]
        [InlineData("dxf")]
        public void Reopens_WithEveryLayerOfTheSheet(string format)
        {
            Sheet sheet = TheSheet();
            CadDocument read = RoundTrip(format, sheet);

            // The sheet's six scene layers, four in paper space and two in the model viewport, no two of one CAD layer.
            List<string> names = CadLayers(sheet);
            Assert.Equal(6, names.Count);
            Assert.Equal(6, names.Distinct(StringComparer.Ordinal).Count());

            foreach (string name in names)
                Assert.True(read.Layers.TryGetValue(name, out ACadSharp.Tables.Layer cad), "The " + format + " file has no layer " + name + ".");

            // They are every layer of the writer's the file holds.
            IEnumerable<string> written = read.Layers.Select(layer => layer.Name).Where(name => name.StartsWith("T-", StringComparison.Ordinal))
                                                .OrderBy(name => name, StringComparer.Ordinal);
            Assert.Equal(names.OrderBy(name => name, StringComparer.Ordinal), written);
        }

        [Theory]
        [InlineData("dwg")]
        [InlineData("dxf")]
        public void EachLayer_HoldsItsShapesCount(string format)
        {
            Sheet sheet = TheSheet();
            CadDocument read = RoundTrip(format, sheet);

            // The rows name each of the sheet's CAD layers, and no other.
            ILookup<string, (string Role, string Id, Type Type, int Count, string At)> emitted =
                Emitted.ToLookup(row => SheetCad.LayerName(SamplePrint.Palette, row.Role, row.Id));
            List<string> names = CadLayers(sheet);
            Assert.Equal(names.Distinct(StringComparer.Ordinal).Count(), emitted.Count);

            // Every layer the file differs on is reported, all in one message.
            var differences = new List<string>();
            foreach (string name in names)
            {
                Dictionary<string, int> written = emitted[name].GroupBy(row => row.Type.Name, StringComparer.Ordinal)
                                                    .ToDictionary(g => g.Key, g => g.Sum(row => row.Count));
                Dictionary<string, int> held = ByType(read.Entities.Where(e => e.Layer.Name == name));
                if (!SameCounts(written, held))
                    differences.Add(name + ": SheetCad.cs writes " + Lines(emitted[name]) + "; the file holds " + Counts(held));
            }

            // No entity is to lie on a layer the sheet has not.
            differences.AddRange(read.Entities.Where(e => !names.Contains(e.Layer.Name)).GroupBy(e => e.Layer.Name, StringComparer.Ordinal)
                                  .OrderBy(g => g.Key, StringComparer.Ordinal)
                                  .Select(g => g.Key + ": a layer the sheet has not, holding " + Counts(ByType(g))));

            Assert.True(differences.Count == 0,
                        "The " + format + " file and SheetCad.cs differ on " + differences.Count.ToString(CultureInfo.InvariantCulture)
                        + (differences.Count == 1 ? " layer:" : " layers:") + Environment.NewLine + "  " + string.Join(Environment.NewLine + "  ", differences));
        }

        [Theory]
        [InlineData("dwg")]
        [InlineData("dxf")]
        public void Dimension_ValueAndText_ReadBack(string format)
        {
            Sheet sheet = TheSheet();
            CadDocument read = RoundTrip(format, sheet);

            DimensionAligned dimension = read.Entities.OfType<DimensionAligned>().Single();

            // The two points, (-1, -3) and (1, -3), fall at (230, 190) and (270, 190) on paper: 40 mm apart.
            PaperTransform paper = sheet.Find("model").Transform;
            Point2 from = paper.ToPaper(Measured.From), to = paper.ToPaper(Measured.To);
            double distance = Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y));
            Assert.Equal(40, distance, 6);
            Assert.Equal(distance, dimension.Measurement, 6);

            // The text as the module gave it: its minus is U+2212, not a hyphen.
            Assert.Equal(DimensionText, dimension.Text);
            Assert.True(dimension.Text.Length > 0 && dimension.Text[0] == Minus[0],
                        "The dimension's text starts with " + FirstCode(dimension.Text) + ", not U+2212.");
        }

        [Theory]
        [InlineData("dwg")]
        [InlineData("dxf")]
        public void Texts_ReadBack(string format)
        {
            Sheet sheet = TheSheet();
            CadDocument read = RoundTrip(format, sheet);

            // The file's texts in the order of its entities: an MTEXT's value and, where a DIMENSION stands, its text,
            // which the file keeps in the entity and not among the model space's MTEXTs.
            string held = string.Concat(read.Entities.Select(Text));

            // SheetCad.cs:159 writes a line feed as MTEXT's \P. No text of the sheet has a line feed, a backslash or a
            // brace, so nothing else is escaped to undo here.
            Assert.Equal(NoSpace(SheetPdf.TextOf(sheet)), NoSpace(held.Replace("\\P", "")));
        }

        [Theory]
        [InlineData("dwg")]
        [InlineData("dxf")]
        public void Dwg_And_Dxf_Agree(string format)
        {
            Sheet sheet = TheSheet();

            // A row reads the file of its own format and then the other one; the two rows differ only in that order.
            CadDocument own = RoundTrip(format, sheet), other = RoundTrip(format == "dwg" ? "dxf" : "dwg", sheet);

            Assert.Equal(LayerNames(own), LayerNames(other));
            Assert.Equal(PerLayer(own), PerLayer(other));
        }

        // The concrete is a hatch 65 % transparent, and a CAD program plots it solid black over the bars unless the page setup
        // says "Plot transparency" (#1779). The setting is read back by the name and the value AutoCAD keeps it under.
        [Theory]
        [InlineData("dwg")]
        [InlineData("dxf")]
        public void EveryLayout_PlotsTransparency(string format)
        {
            CadDocument read = RoundTrip(format, TheSheet());

            Layout[] layouts = read.Layouts.ToArray();
            Assert.Contains(layouts, layout => layout.Name == Layout.ModelLayoutName);
            Assert.All(layouts, layout =>
            {
                Assert.True(layout.ExtendedData.ContainsKeyName("PLOTTRANSPARENCY"), "The " + format + " file's layout " + layout.Name + " does not plot transparency.");
                ExtendedDataRecord record = Assert.Single(layout.ExtendedData.Get("PLOTTRANSPARENCY").Records);
                Assert.Equal(1, Assert.IsType<ExtendedDataInteger32>(record).Value);
            });
        }

        // A string's first letter as its code point, "U+002D".
        private static string FirstCode(string text)
            => text.Length == 0 ? "nothing" : "U+" + ((int)text[0]).ToString("X4", CultureInfo.InvariantCulture);
    }
}
