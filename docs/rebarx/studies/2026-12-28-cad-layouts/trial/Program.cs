using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Tables;
using mbi.cad;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Layer = mbi.platform.drawing.Layer;
using Viewport = mbi.platform.drawing.Viewport;

// Trial write <tables.json> <out folder>   a case's sheets, by the ways the study compares, and read.json: what each file holds
//                                          when it is read back, beside what was written
internal static class Program
{
    private sealed class Hasher : IContentHasher { public string Sha256Hex(string text) => text; }

    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static int Main(string[] args)
    {
        if (args.Length != 3 || args[0] != "write") { Console.Error.WriteLine("Trial write <tables.json> <out folder>"); return 2; }
        byte[] segoe = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
        SheetFont.From(() => segoe);
        Write(args[1], args[2], new TrueTypeFont(segoe));
        return 0;
    }

    private static void Write(string tables, string outDir, TrueTypeFont font)
    {
        Directory.CreateDirectory(outDir);
        List<(string Mark, int Number, Sheet Sheet)> sheets = Sheets(tables, font);
        SheetSize size = SheetSize.A1;

        // The frame: the paper's edge and grid and the blocks that name the project's parties, whole; and of the block column's
        // frames and labels the ones that stand in one place on every sheet. The number, the title, the revisions, the notes,
        // the references, the legend and the key plan stay with the sheet, even where two sheets print them alike.
        var frameLayers = new HashSet<string> { "sheet.frame", "sheet.grid", "sheet.blocks", "block.contractor", "block.contractor-designer",
            "block.owner", "block.owner-consultant", "block.owner-designer", "block.pmo", "block.project" };
        List<Scene> papers = sheets.Select(s => s.Sheet.Find(RebarXSheet2.PaperId).Scene).ToList();
        HashSet<string> shared = null;
        foreach (Scene paper in papers)
        {
            var here = new HashSet<string>(paper.Layers.Where(l => frameLayers.Contains(l.Id)).SelectMany(l => l.Primitives.Select(p => l.Id + "|" + Key(p))));
            if (shared == null) shared = here;
            else
            {
                foreach (string k in shared.Except(here).Concat(here.Except(shared)))
                    if (!k.StartsWith("sheet.blocks|", StringComparison.Ordinal)) throw new InvalidOperationException("Not on every sheet: " + k);
                shared.IntersectWith(here);
            }
        }
        Scene Part(Scene paper, bool frame) => new Scene(paper.LocalOrigin, paper.Layers.Select(l => new Layer(l.Id, l.Role,
            l.Primitives.Where(p => shared.Contains(l.Id + "|" + Key(p)) == frame).ToList(), l.HitPriority)).Where(l => l.Primitives.Count > 0).ToList(), 1, "trial");
        Scene frameScene = Part(papers[0], true);
        var layers = papers.SelectMany(p => p.Layers.Select(l => l.Id)).Distinct().Select(id => (object)O("layer", id,
            "shared", shared.Count(k => k.StartsWith(id + "|", StringComparison.Ordinal)),
            "of", papers.Select(p => p.Layers.Where(l => l.Id == id).Sum(l => l.Primitives.Count)).ToList())).ToList();

        const string frameFile = "Frame A1.dwg";
        LayoutCad.Save(SheetCad.Build(new Sheet(size, new[] { Viewport.PaperSpace("frame", frameScene, size) })), Path.Combine(outDir, frameFile));

        LayoutCad.Page PageOf((string Mark, int Number, Sheet Sheet) s) => new LayoutCad.Page
        {
            Name = s.Mark + " - Sheet " + s.Number,
            Sheet = new Sheet(size, s.Sheet.Viewports.Select(v => v.Id == RebarXSheet2.PaperId ? Viewport.PaperSpace(v.Id, Part(v.Scene, false), size) : v).ToList()),
            PaperIds = new HashSet<string> { RebarXSheet2.PaperId },
        };
        var files = new List<object>();
        void File_(string name, IEnumerable<(string, int, Sheet)> of, bool xref)
        {
            List<LayoutCad.Page> pages = of.Select(PageOf).ToList();
            foreach (string kind in new[] { ".dwg", ".dxf" })
            {
                var written = new List<LayoutCad.Written>();
                string path = Path.Combine(outDir, name + kind);
                LayoutCad.Save(LayoutCad.Build(pages, size, xref ? ".\\" + frameFile : null, xref ? null : frameScene, "Frame A1", written), path);
                files.Add(ReadBack(path, written));
            }
        }
        File_("All types", sheets, true);                                                       // one file, a layout a sheet
        foreach (var type in sheets.GroupBy(s => s.Mark)) File_(type.Key, type, true);          // a file a type, a layout a sheet
        foreach (var s in sheets)
        {
            string name = s.Mark + " - Sheet " + s.Number;
            File_(name, new[] { s }, true);                                                     // a file a sheet
            File_(name + " complete", new[] { s }, false);                                      // the same without an xref
            using (FileStream f = File.Create(Path.Combine(outDir, name + " today.dwg"))) SheetCad.WriteDwg(f, s.Sheet);
            File.WriteAllBytes(Path.Combine(outDir, name + ".pdf"), SheetPdf.Write(s.Sheet, font));
        }
        // The first sheet with no typed text on its dimensions, for AutoCAD to print what it measures itself.
        CadDocument measured = LayoutCad.Build(new[] { PageOf(sheets[0]) }, size, null, frameScene, "Frame A1", null);
        foreach (ACadSharp.Entities.Dimension m in measured.Entities.OfType<ACadSharp.Entities.Dimension>()) m.Text = "";
        LayoutCad.Save(measured, Path.Combine(outDir, sheets[0].Mark + " - Sheet 2 measured.dwg"));
        File.WriteAllText(Path.Combine(outDir, "read.json"), Json.Serialize(O("frame", layers, "files", files)), new UTF8Encoding(false));
    }

    // What a file holds when it is read back from disk, in numbers a script can compare.
    private static object ReadBack(string path, List<LayoutCad.Written> written)
    {
        var notes = new List<string>();
        NotificationEventHandler note = (sender, e) => { if (e.NotificationType != NotificationType.NotImplemented) notes.Add(e.NotificationType + ": " + e.Message); };
        CadDocument d = path.EndsWith(".dxf", StringComparison.Ordinal) ? DxfReader.Read(path, note) : DwgReader.Read(path, note);
        var layouts = new List<object>();
        foreach (Layout l in d.Layouts.Where(l => l.IsPaperSpace).OrderBy(l => l.TabOrder))
            layouts.Add(O("name", l.Name, "paper", new[] { l.PaperWidth, l.PaperHeight }, "size", l.PaperSize, "plot", l.PlotType.ToString(),
                "entities", l.AssociatedBlock.Entities.Count,
                "xref", l.AssociatedBlock.Entities.OfType<Insert>().Select(i => i.Block.BlockEntity.XRefPath).ToList(),
                "viewports", l.Viewports.Skip(1).Select(v => O("scale", Math.Round(1 / v.ScaleFactor, 6), "width", v.Width, "height", v.Height,
                    "holds", v.SelectEntities().Count, "locked", v.Status.HasFlag(ViewportStatusFlags.ViewportZoomLocking), "plots", v.Layer.PlotFlag)).ToList()));
        // Each dimension's own measure, by its style's length factor, against the figure RebarX prints beside it.
        int same = 0, noFigure = 0;
        var differ = new List<object>();
        foreach (ACadSharp.Entities.Dimension m in d.Entities.OfType<ACadSharp.Entities.Dimension>())
        {
            double measured = m.Measurement * m.Style.LinearScaleFactor;
            string text = m.Text ?? "";
            var figures = Regex.Matches(text, @"\d[\d,]*(\.\d+)?").Cast<Match>().Select(x => double.Parse(x.Value.Replace(",", ""), Inv)).ToList();
            if (figures.Count == 0) noFigure++;
            else if (figures.Any(f => Math.Abs(f - measured) <= 0.51)) same++;
            else differ.Add(O("text", text, "measures", Math.Round(measured, 1), "style", m.Style.Name));
        }
        return O("file", Path.GetFileName(path), "bytes", new FileInfo(path).Length, "notes", notes, "written", written.Count, "model", d.Entities.Count,
                 "modelWritten", written.Sum(w => w.Entities), "layouts", layouts, "views", written.Select(w => O("layout", w.Layout, "id", w.Id, "ratio", w.Ratio, "ve", w.Exaggeration)).ToList(),
                 "dimensions", O("same", same, "noFigure", noFigure, "differ", differ));
    }

    // ---- the case, read as docs/rebarx/cases/harness reads it ----

    private static List<(string, int, Sheet)> Sheets(string tables, TrueTypeFont font)
    {
        var hasher = new Hasher();
        var given = Json.Deserialize<Dictionary<string, Dictionary<string, object>>>(File.ReadAllText(tables));
        var snapshots = new List<TableSnapshot>();
        foreach (TableSchema schema in RebarXTables.All)
        {
            if (!given.TryGetValue(schema.DefaultName, out Dictionary<string, object> t)) continue;
            object[] headers = ((ArrayList)t["headers"]).ToArray();
            object[][] rows = ((ArrayList)t["rows"]).Cast<ArrayList>().Select(r => r.Cast<object>()
                .Select(c => c is int || c is decimal || c is long ? Convert.ToDouble(c) : c).ToArray()).ToArray();
            snapshots.Add(TableReading.Read(schema, new RawTable(schema.DefaultName, (int)t["headerRow"], headers.Length, Block(new[] { headers }), rows.Length,
                                            rows.Length == 0 ? null : Block(rows), rows.Length == 0 ? null : (object)false), hasher));
        }
        var workbook = new WorkbookSnapshot(snapshots, 1, hasher);
        PileInput input = PileInput.Read(workbook);
        PileSchedule schedule = PileSchedule.Build(input.Project);
        string Setting(string column)
        {
            if (!workbook.Tables.TryGetValue(RebarXTables.Settings.TableId, out TableSnapshot s) || s.Rows.Count == 0) return "";
            return s.Rows[0][RebarXTables.HeaderOf(RebarXTables.Settings.TableId, column)].ToString().Trim();
        }
        var title = new TitleBlock(input.LegalOwnerName, Setting(RebarXTables.ProjectName), "", Setting(RebarXTables.DrawnBy), Setting(RebarXTables.CheckedBy),
                                   Setting(RebarXTables.ApprovedBy), TitleBlock.DefaultStatus, "", null);
        var sheets = new List<(string, int, Sheet)>();
        foreach (PileTypeSchedule type in schedule.Types)
        {
            IReadOnlyList<string> notes = RebarXListsSheet.Fit(type, schedule, input, font).Notes;
            int of = RebarXSheet3.SheetsOf(type);
            sheets.Add((type.Mark, 2, RebarXSheet2.Of(type, title, notes, input.Parties, input.Revisions, input.References, schedule.KeyPlan(type), of, "trial")));
            if (RebarXSheet3.Needed(type))
                sheets.Add((type.Mark, 3, RebarXSheet3.Of(type, title, notes, input.Parties, input.Revisions, input.References, schedule.KeyPlan(type), of, "trial")));
            int number = RebarXScheduleSheet.NumberOf(type);
            sheets.Add((type.Mark, number, RebarXScheduleSheet.Of(type, title, notes, input.Parties, input.Revisions, input.References, schedule.KeyPlan(type), number, "trial")));
        }
        return sheets;
    }

    private static object[,] Block(IReadOnlyList<object[]> rows)
    {
        var block = (object[,])Array.CreateInstance(typeof(object), new[] { rows.Count, rows[0].Length }, new[] { 1, 1 });
        for (int r = 0; r < rows.Count; r++)
            for (int c = 0; c < rows[r].Length; c++) block[r + 1, c + 1] = rows[r][c];
        return block;
    }

    // Everything a primitive holds, as text: two primitives with one key print alike.
    private static string Key(object value)
    {
        if (value == null) return "-";
        if (value is double d) return d.ToString("R", Inv);
        if (value is string || value.GetType().IsPrimitive || value.GetType().IsEnum) return Convert.ToString(value, Inv);
        if (value is IEnumerable list) return "[" + string.Join(",", list.Cast<object>().Select(Key)) + "]";
        return value.GetType().Name + "{" + string.Join(";", value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetIndexParameters().Length == 0 && p.Name != "Entity" && p.Name != "Bounds" && !(value is Point2 && p.Name != "X" && p.Name != "Y"))
            .Select(p => p.Name + "=" + Key(p.GetValue(value)))) + "}";
    }

    private static Dictionary<string, object> O(params object[] kv)
    {
        var d = new Dictionary<string, object>();
        for (int i = 0; i < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
        return d;
    }
}
