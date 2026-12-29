using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using mbi.cad;
using mbi.platform.designsystem;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Oxygen.Tokens;

// Colours <cases.json> <out folder> <pane width> <room for the elevation>
// Each case's first pile type as the window's Drawing pane writes it (PaneView.Write): the elevation, fitted and laid out by
// ShortFit or SceneSvg.Fit, and each section, at the pane's width. Also Sheet 2 as SVG, PDF, DWG and DXF, every pack's variables
// (PackVariables.Of) and the print's (PackVariables.Print), and the facts the page states.
internal static class Program
{
    private sealed class Hasher : IContentHasher
    {
        public string Sha256Hex(string text) => text;
    }

    private const int ElevationHeight = 480, SectionHeight = 240;      // PileDrawingBodies.ElevationHeightDip and SectionHeightDip

    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

    private static int Main(string[] args)
    {
        byte[] face = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
        SheetFont.From(() => face);
        var font = new TrueTypeFont(face);
        string outDir = args[1];
        int width = int.Parse(args[2]), room = int.Parse(args[3]);
        Directory.CreateDirectory(outDir);
        var cases = Json.Deserialize<Dictionary<string, Dictionary<string, Dictionary<string, object>>>>(File.ReadAllText(args[0]));
        var facts = new Dictionary<string, object>();
        foreach (var one in cases) facts[one.Key] = Case(one.Key, one.Value, font, outDir, width, room);
        Write(Path.Combine(outDir, "facts.json"), facts);
        Write(Path.Combine(outDir, "packs.json"), PackRegistry.All.ToDictionary(p => p.Id, p => PackVariables.Of(p)));
        Write(Path.Combine(outDir, "print.json"), PackVariables.Print());
        Write(Path.Combine(outDir, "widths.json"), DrawingRoles.All.ToDictionary(r => r, r => PrintPalette.WeightMm(r)));
        return 0;
    }

    private static object Case(string name, Dictionary<string, Dictionary<string, object>> given, TrueTypeFont font, string outDir, int width, int room)
    {
        var hasher = new Hasher();
        var snapshots = new List<TableSnapshot>();
        foreach (TableSchema schema in RebarXTables.All)
        {
            if (!given.TryGetValue(schema.DefaultName, out var t)) continue;
            object[] headers = ((ArrayList)t["headers"]).ToArray();
            object[][] rows = ((ArrayList)t["rows"]).Cast<ArrayList>().Select(r => r.Cast<object>().Select(Value2).ToArray()).ToArray();
            snapshots.Add(TableReading.Read(schema, new RawTable(schema.DefaultName, (int)t["headerRow"], headers.Length, Block(new[] { headers }), rows.Length,
                rows.Length == 0 ? null : Block(rows), rows.Length == 0 ? null : (object)false), hasher));
        }
        PileInput input = PileInput.Read(new WorkbookSnapshot(snapshots, 1, hasher));
        PileSchedule schedule = PileSchedule.Build(input.Project);
        PileDrawings drawings = PileDrawings.Draw(schedule, "colours");
        if (drawings.Types.Count == 0) throw new InvalidOperationException(name + " is not drawn: " + drawings.LeftOut[0].Reason);
        PileTypeDrawing drawing = drawings.Types[0];
        PileTypeSchedule type = schedule.Types.First(x => x.Mark == drawing.Mark);

        TextMeasure measure = FontMeasure.Of(font);
        AnnotationLayout layout = AnnotationFit.ForLayer("annotation");      // ElevationScene.WindowLayout
        int height = Math.Min(ElevationHeight, room);
        var (scene, paper) = height < ElevationHeight ? ShortFit.Of(drawing.Elevation, width, ref height, ElevationHeight, measure, font, layout)
            : SceneSvg.Fit(drawing.Elevation, width, height, measure, layout);
        File.WriteAllText(Path.Combine(outDir, name + ".elevation.svg"), SceneSvg.Write(scene, paper, font));
        foreach (PileSectionDrawing section in drawing.Sections)
        {
            var (cut, on) = SceneSvg.Fit(section.Scene, width, SectionHeight, measure, null);
            File.WriteAllText(Path.Combine(outDir, name + ".section-" + section.Cut.Letter + ".svg"), SceneSvg.Write(cut, on, font));
        }

        // Where a depth of the cage falls in the elevation's own millimetres, for the band and the close-up.
        double top = paper.Paper.MaxY - paper.ToPaper(new Point2(0, 0)).Y, metre = top - (paper.Paper.MaxY - paper.ToPaper(new Point2(0, 1)).Y);
        double half = type.Row.Diameter / 2000, left = paper.ToPaper(new Point2(-half, 0)).X, right = paper.ToPaper(new Point2(half, 0)).X;

        string sheetName = Path.Combine(outDir, name + ".sheet2");
        string sheet = null;
        try
        {
            var title = new TitleBlock(input.LegalOwnerName, "Colours", "", "", "", "", TitleBlock.DefaultStatus, "", null);
            Sheet made = RebarXSheet2.Of(type, title, RebarXListsSheet.Fit(type, schedule, input, font).Notes, input.Parties, input.Revisions,
                                         input.References, schedule.KeyPlan(type), RebarXSheet3.SheetsOf(type), "colours");
            File.WriteAllText(sheetName + ".svg", SheetSvg.Write(made, font, "s"));
            File.WriteAllBytes(sheetName + ".pdf", SheetPdf.Write(made, font));
            using (FileStream s = File.Create(sheetName + ".dwg")) SheetCad.WriteDwg(s, made);
            using (FileStream s = File.Create(sheetName + ".dxf")) SheetCad.WriteDxf(s, made);
        }
        catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException) { sheet = ex.Message; }

        return new Dictionary<string, object>
        {
            ["mark"] = type.Mark, ["diameter"] = type.Row.Diameter, ["cage"] = type.Row.CageLength, ["height"] = height, ["width"] = width,
            ["top"] = top, ["perMetre"] = metre, ["left"] = left, ["right"] = right,
            ["spiral"] = type.SpiralZones.Select(z => new Dictionary<string, object> { ["from"] = z.From, ["to"] = z.To, ["bar"] = z.Bar, ["pitch"] = z.Pitch }).ToList(),
            ["main"] = type.LongitudinalZones.Select(z => new Dictionary<string, object> { ["from"] = z.From, ["to"] = z.To, ["bar"] = z.Bar, ["count"] = z.Count }).ToList(),
            ["laps"] = type.Laps.Select(l => new Dictionary<string, object> { ["from"] = l.From, ["to"] = l.To }).ToList(),
            ["roles"] = type.Lines.SelectMany(l => l.Bars).Select(b => b.Bar).Distinct().OrderByDescending(b => b)
                            .ToDictionary(b => PileRoles.Bar(type, b), b => (object)b),
            ["sections"] = drawing.Sections.Select(s => s.Cut.Letter).ToList(), ["sheetRefused"] = sheet,
        };
    }

    // A cell as Value2 gives it: every number a double.
    private static object Value2(object cell) => cell is int || cell is decimal || cell is long ? Convert.ToDouble(cell) : cell;

    private static object[,] Block(IReadOnlyList<object[]> rows)
    {
        var block = (object[,])Array.CreateInstance(typeof(object), new[] { rows.Count, rows[0].Length }, new[] { 1, 1 });
        for (int r = 0; r < rows.Count; r++)
            for (int c = 0; c < rows[r].Length; c++) block[r + 1, c + 1] = rows[r][c];
        return block;
    }

    private static void Write(string path, object value) => File.WriteAllText(path, Json.Serialize(value), new UTF8Encoding(false));
}
