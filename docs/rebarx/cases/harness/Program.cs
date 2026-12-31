using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using ACadSharp.IO;
using RebarX.UI.Tests.Drawing;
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
using mbi.rebarx.ui.results;

// Cases schema <out.json>              RebarX's input tables, for make.py to write a workbook from
// Cases run <tables.json> <out folder> a workbook's tables (as run.py reads them) through RebarX: facts.json, print.json (the
//                                      colours a sheet prints in), each pile type's sheets as PDF, SVG, DWG and DXF, and its A4 bar
//                                      schedule as PDF
//
// The run takes the product's own path: TableReading.Read, PileInput.Read, PileSchedule.Build, RebarXFindings.Of,
// BbsSchedule.Of, then what the Drawing tab's Export calls (RebarXDrawingTab.SheetOf, SectionsSheetOf and Run). Two steps
// there are private to the tab and written again here: the TitleBlock made of Settings (TabRead), and the order of the
// calls. A type the export refuses is recorded with its reason.
internal static class Program
{
    private sealed class Hasher : IContentHasher
    {
        public string Sha256Hex(string text) => text;
    }

    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

    private static int Main(string[] args)
    {
        SheetFont.From(() => File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
        if (args.Length == 2 && args[0] == "schema") { Write(args[1], RebarXTables.All.Select(Schema).ToList()); return 0; }
        if (args.Length == 3 && args[0] == "run") { Run(args[1], args[2]); return 0; }
        if (args.Length == 3 && args[0] == "check-cad")
        {
            Run(args[1], args[2]);
            // Read back the three actual files, outside the handler for sheets that could not be drawn. Only a sheet's PDF has a DWG
            // beside it: the bar schedule's has none.
            foreach (string pdf in Directory.GetFiles(args[2], "*.pdf").Where(pdf => File.Exists(Path.ChangeExtension(pdf, "dwg"))))
            {
                Write(Path.ChangeExtension(pdf, "text.json"), O(
                    "pdf", CadSheetText.FromPdf(File.ReadAllBytes(pdf)),
                    "dwg", CadSheetText.FromCad(DwgReader.Read(Path.ChangeExtension(pdf, "dwg"), null)),
                    "dxf", CadSheetText.FromCad(DxfReader.Read(Path.ChangeExtension(pdf, "dxf"), null))));
            }
            return 0;
        }
        Console.Error.WriteLine("Cases schema <out.json> | Cases run|check-cad <tables.json> <out folder>");
        return 2;
    }

    private static object Schema(TableSchema t)
    {
        IReadOnlyDictionary<string, CellValue> start = t.TableId == RebarXTables.Settings.TableId ? RebarXTables.StartingSettingsRow() : null;
        return O("name", t.DefaultName, "sheet", t.Layout.SheetName, "title", t.Layout.Title, "description", t.Layout.Description,
                 "columns", t.Columns.Select(c => O("header", c.Header, "type", c.Type.ToString(), "choices", c.Choices, "format", c.NumberFormat,
                                                    "start", start == null ? null : Plain(start[c.Header]))).ToList());
    }

    private static void Run(string tablesPath, string outDir)
    {
        Directory.CreateDirectory(outDir);
        var hasher = new Hasher();
        var given = Json.Deserialize<Dictionary<string, Dictionary<string, object>>>(File.ReadAllText(tablesPath));
        var snapshots = new List<TableSnapshot>();
        foreach (TableSchema schema in RebarXTables.All)
        {
            Dictionary<string, object> t;
            if (!given.TryGetValue(schema.DefaultName, out t)) continue;
            object[] headers = ((ArrayList)t["headers"]).ToArray();
            object[][] rows = ((ArrayList)t["rows"]).Cast<ArrayList>().Select(r => r.Cast<object>().Select(Value2).ToArray()).ToArray();
            var raw = new RawTable(schema.DefaultName, (int)t["headerRow"], headers.Length, Block(new[] { headers }), rows.Length,
                                   rows.Length == 0 ? null : Block(rows), rows.Length == 0 ? null : (object)false);
            snapshots.Add(TableReading.Read(schema, raw, hasher));
        }
        var workbook = new WorkbookSnapshot(snapshots, 1, hasher);
        PileInput input = PileInput.Read(workbook);
        PileSchedule schedule = PileSchedule.Build(input.Project);
        BbsSchedule bbs = BbsSchedule.Of(input);
        var title = new TitleBlock(input.LegalOwnerName, Setting(workbook, RebarXTables.ProjectName), "", Setting(workbook, RebarXTables.DrawnBy),
                                   Setting(workbook, RebarXTables.CheckedBy), Setting(workbook, RebarXTables.ApprovedBy),
                                   TitleBlock.DefaultStatus, Setting(workbook, RebarXTables.DrawingNumberPrefix), null,
                                   Setting(workbook, RebarXTables.DocumentType), Setting(workbook, RebarXTables.DrawingTitle),
                                   Setting(workbook, RebarXTables.Scale));
        var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        var numbers = new ProjectSheets(Paper, schedule, input);
        var types = schedule.Types.Select(type => Type(type, input, schedule, title, font, outDir, numbers)).ToList();
        Write(Path.Combine(outDir, "print.json"), PackVariables.Print());
        Write(Path.Combine(outDir, "facts.json"), O(
            "findings", RebarXFindings.Of(workbook, CancellationToken.None).Findings
                                      .Select(f => O("rule", f.RuleId, "severity", f.Severity.ToString(), "title", f.Title, "detail", f.Detail)).ToList(),
            "complete", !bbs.IsPartial,
            "bbs", O("headers", bbs.Table.Columns.Select(c => c.Header).ToList(), "rows", bbs.Table.Rows.Select(r => r.Select(Plain).ToList()).ToList()),
            "preferences", O("spiral_end_turns", input.Project.Preferences.SpiralEndTurns.ToString(),
                             "lap_spiral", Finite(input.Project.Preferences.LapSpiral), "bottom_cover", Finite(input.Project.Preferences.BottomCover)),
            "types", types));
    }

    // The cases are kept on the paper they were checked on.
    private static SheetSize Paper => SheetSize.A1;

    // One type: its sheets, and the facts the case studies' review.py checks against the standards.
    private static object Type(PileTypeSchedule type, PileInput input, PileSchedule schedule, TitleBlock title, TrueTypeFont font, string outDir, ProjectSheets numbers)
    {
        PilePreferences p = input.Project.Preferences;
        var sheets = new List<object>();
        var fit = numbers[type.Mark];
        IReadOnlyList<string> notes = fit?.Notes;
        string leftOut = null, zoneWarning = null;
        IReadOnlyList<string> omitted = Array.Empty<string>();
        Action<int, Func<Sheet>> export = (number, make) =>
        {
            string name = type.Mark + " - Sheet " + number;
            try
            {
                omitted = Array.Empty<string>();
                Sheet sheet = make();
                File.WriteAllBytes(Path.Combine(outDir, name + ".pdf"), SheetPdf.Write(sheet, font));
                File.WriteAllText(Path.Combine(outDir, name + ".svg"), SheetSvg.Write(sheet, font, "sheet"));
                using (FileStream s = File.Create(Path.Combine(outDir, name + ".dwg"))) SheetCad.WriteDwg(s, sheet);
                using (FileStream s = File.Create(Path.Combine(outDir, name + ".dxf"))) SheetCad.WriteDxf(s, sheet);
                sheets.Add(O("name", name, "refused", null, "boxes_left_out", omitted));
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                sheets.Add(O("name", name, "refused", ex.GetType().Name + ": " + ex.Message));
            }
        };
        // The version is a constant, so that a sheet changes only when what it draws does.
        if (fit != null)
        {
            export(fit.First, () => { leftOut = RebarXSheet2.DetailsLeftOut(Paper, type);
                return RebarXSheet2.Of(Paper, type, title, notes, input.Parties, input.Revisions, input.References,
                    schedule.KeyPlan(type), numbers.Total, "cases", names => omitted = names, first: fit.First, zoneWarning: message => zoneWarning = message.Detail); });
            if (RebarXSheet3.Needed(Paper, type))
                export(fit.Sections, () => RebarXSheet3.Of(Paper, type, title, notes, input.Parties, input.Revisions, input.References,
                    schedule.KeyPlan(type), numbers.Total, "cases", names => omitted = names, first: fit.First));
            export(fit.Schedule, () => RebarXScheduleSheet.Of(Paper, type, title, notes, input.Parties,
                input.Revisions, input.References, schedule.KeyPlan(type), numbers.Total, "cases", names => omitted = names, first: fit.First));
        }

        // The A4 bar schedule (#2634) stands beside the sheets where the type has a page. It is no sheet, so it is not in `sheets`.
        // It is refused as a sheet's export is refused: nothing is written, and the reason is printed.
        try
        {
            byte[] pdf = BarSchedulePdf.Write(Paper, type, input.Project.Preferences, title, input.Revisions, font, number: fit?.Schedule);
            if (pdf != null) File.WriteAllBytes(Path.Combine(outDir, type.Mark + " - Bar schedule.pdf"), pdf);
        }
        catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
        {
            Console.Error.WriteLine(type.Mark + " - Bar schedule: " + ex.GetType().Name + ": " + ex.Message);
        }

        var levels = new List<object>();
        foreach (SchedulePile s in schedule.Piles.Where(s => s.TypeMark == type.Mark && s.Row.CutOff != null && s.Row.Toe != null))
        {
            try
            {
                PileLevels l = PileLevels.Of(s.Row.CutOff.Value, s.Row.Toe.Value, type.Row.CageLength, p.OverCastingOrDefault, s.Row.Platform);
                levels.Add(O("pile", s.Row.Mark, "gap_below_cage", l.GapBelowCage));
            }
            catch (ArgumentException ex) { levels.Add(O("pile", s.Row.Mark, "error", ex.Message)); }
        }
        object spacers = null;
        try
        {
            spacers = O("per_level", Spacers.PerLevel(type.Row.Diameter, (int)p.SpacerFewestOrDefault),
                        "levels", Spacers.Levels(type.Row.CageLength, p.SpacerSpacingOrDefault).ToList());
        }
        catch (ArgumentException) { }
        return O("mark", type.Mark, "diameter", type.Row.Diameter, "cover", type.Cover, "cage", type.Row.CageLength,
                 "bottom_cover", type.Row.BottomCover, "piles", type.Piles, "kg_per_pile", Finite(type.KgPerPile), "sheets", sheets,
                 "notes", notes, "details_left_out", leftOut, "zone_warning", zoneWarning,
                 "zones", type.Zones.Select(z => O("table", z.Table, "from", z.From, "to", z.To, "clear", z.ClearSpacing)).ToList(),
                 "long_zones", type.LongitudinalZones.Select(z => O("from", z.From, "to", z.To, "count", z.Count, "bar", z.Bar)).ToList(),
                 "spiral_zones", type.SpiralZones.Select(z => O("from", z.From, "to", z.To, "bar", z.Bar, "pitch", z.Pitch)).ToList(),
                 "lines", type.Lines.Select(l => l.Bars.Select(b => O("from", b.From, "to", b.To)).ToList()).ToList(),
                 "levels", levels, "spacers", spacers);
    }

    private static string Setting(WorkbookSnapshot workbook, string column)
    {
        TableSnapshot settings;
        if (!workbook.Tables.TryGetValue(RebarXTables.Settings.TableId, out settings) || settings.Rows.Count == 0) return "";
        CellValue cell = settings.Rows[0][RebarXTables.HeaderOf(RebarXTables.Settings.TableId, column)];
        return cell.Kind == CellKind.Error ? "" : cell.ToString().Trim();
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

    private static object Plain(CellValue cell)
        => cell.IsBlank ? null : cell.Kind == CellKind.Number ? cell.Number : cell.Kind == CellKind.Boolean ? cell.Boolean : (object)cell.ToString();

    private static object Finite(double? x) => x == null || double.IsNaN(x.Value) || double.IsInfinity(x.Value) ? null : (object)x.Value;

    private static Dictionary<string, object> O(params object[] kv)
    {
        var d = new Dictionary<string, object>();
        for (int i = 0; i < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
        return d;
    }

    private static void Write(string path, object value) => File.WriteAllText(path, Json.Serialize(value), new UTF8Encoding(false));
}
