using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

// #1429's page. The sample pile P1 (1200 mm, 18 m, 24 piles, cap PC1 1500 mm, projection 40, embedment 75; the cases of
// tests/RebarX.UI.Tests/Drawing/RebarXSheet2Tests.cs and Fixtures.cs, with the cap) through main's own code:
//
//  1. a1.pdf: sheet 2 as RebarXSheet2.Of composes it and SheetPdf writes it. Nothing placed by the harness.
//  2. a3-elevation.pdf and a3-sections.pdf (option B's trial): the same scenes (ElevationScene, MainBarsScene,
//     SectionScene), drawn by main's code, placed by this harness on A3 at the A3 scales. Every place the harness picks
//     is written to facts.json under "trial".
//  3. facts.json: every number the page shows that the C# side knows: the sheet, each viewport's box, scale and
//     exaggeration, each label's text and its paper size, the blocks' heights.
//
// Usage: Harness <out folder>
internal static class Program
{
    private static readonly StringBuilder Facts = new StringBuilder("{\n");

    private static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : ".";
        Directory.CreateDirectory(outDir);

        PileRow[] piles = Enumerable.Range(0, 24)
            .Select(i => new PileRow(i, "P" + (i + 1), "P1", 1000 + 3.6 * (i % 6), 2000 + 3.6 * (i / 6), -2.5, -20.5, cap: "PC1")).ToArray();
        var project = new PileProject(
            new PilePreferences(12000, 60, 60, 60, 100, cutLengthRounding: CutLengthRounding.OneMm, cover: 75, projection: 40, embedment: 75),
            new[] { new PileTypeRow(0, "P1", 1200, 75, 18000, 24) },
            new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) },
            new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150) },
            new[] { new RingZoneRow(0, "P1", 0, 18000, 20, 2000) },
            piles,
            new[] { new PileCapRow(0, "PC1", 1500) });
        PileSchedule schedule = PileSchedule.Build(project);
        PileTypeSchedule type = schedule.Types.Single();

        var title = new TitleBlock("[Legal owner]", "[Project]", "[Client]", "[AB]", "[CD]", "[EF]", TitleBlock.DefaultStatus, "PRJ-RX", null);
        var notes = new[]
        {
            "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE.",
            "[Note 2]",
            "[Note 3]",
        };
        var parties = new[]
        {
            new Party(0, PartyRole.Contractor, "[Contractor]", null, "[Address]"),
            new Party(1, PartyRole.ContractorDesigner, "[Contractor's designer]", null, "[Address]"),
            new Party(2, PartyRole.OwnerConsultant, "[Owner's consultant]", null, "[Address]"),
            new Party(3, PartyRole.OwnerDesigner, "[Owner's designer]", null, "[Address]"),
            new Party(4, PartyRole.Pmo, "[PMO]", null, "[Address]"),
            new Party(5, PartyRole.Owner, "[Owner]", null, "[Address]"),
        };
        var revisions = new[] { new Revision(0, "A", "2026-12-22", "FOR APPROVAL", "AB", "CD", "EF") };
        var references = new[] { new Reference(0, "DRAWING", "[Piling layout]"), new Reference(1, "REPORT", "[Soil report]") };

        Num("pile.diameter", type.Row.Diameter);
        Num("pile.cage", type.Row.CageLength);
        Num("pile.piles", type.Piles);
        Num("pile.cap", type.Cap == null ? 0 : type.Cap.Thickness);
        Num("pile.embedment", type.Cap == null ? 0 : type.Cap.Embedment);
        Num("pile.pitch", type.SpiralZones.Min(z => z.Pitch));
        foreach (SheetSize s in new[] { SheetSize.A0, SheetSize.A1, SheetSize.A2, SheetSize.A3, SheetSize.A4 })
        {
            Num("size." + s.Name + ".w", s.Width);
            Num("size." + s.Name + ".h", s.Height);
        }

        // 1. The A1 sheet, as main composes it.
        Sheet a1 = RebarXSheet2.Of(type, title, notes, parties, revisions, references, schedule.KeyPlan(type), 3, "page-1429");
        Num("rx.column", RebarXSheet2.ColumnWidthMm);
        Num("rx.elevation_ratio", RebarXSheet2.ElevationRatio);
        Num("rx.section_ratio", RebarXSheet2.SectionRatio);
        Num("rx.exaggeration", RebarXSheet2.ElevationExaggeration(type));
        Num("frame.margin", SheetFrame.DefaultMarginMm);
        Num("palette.thin", PrintPalette.ThinMm);
        Num("palette.thick", PrintPalette.ThickMm);
        Num("blocks.label_text", SheetBlocks.LabelTextMm);
        Describe("a1", a1);
        Str("a1.details_left_out", RebarXSheet2.DetailsLeftOut(type) ?? "");

        var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
        File.WriteAllBytes(Path.Combine(outDir, "a1.pdf"), SheetPdf.Write(a1, font));

        // The blocks' heights, as the composer asks SheetBlockContent for them.
        Num("blocks.title", SheetBlockContent.TitleBlockHeightMm());
        Num("blocks.project", SheetBlockContent.ProjectHeightMm());
        Num("blocks.party", SheetBlockContent.PartyHeightMm());
        Num("blocks.revisions", SheetBlockContent.RevisionsHeightMm(5, revisions.Length));
        Num("blocks.references", SheetBlockContent.ReferencesHeightMm(references.Length));
        Num("blocks.notes", SheetBlockContent.NotesHeightMm(notes.Length));
        Num("blocks.gap", SheetBlocks.GapMm);
        Num("blocks.band", SheetBlocks.LabelBandMm);

        // The blocks as the composer stacks them (RebarXSheet2.Paper): SheetBlocks.OwnerOrder without "code", the key plan
        // taking the height left over. Stacked in A1's column as main does, then asked of a column as wide on A3: what
        // SheetBlocks.Stack answers there is the platform's own word on whether they fit.
        var blocks = new List<SheetBlock>();
        foreach (string id in SheetBlocks.OwnerOrder)
        {
            if (id == "code") continue;
            blocks.Add(id == "keyplan" ? SheetBlock.Filling(id, null) : new SheetBlock(id, null, HeightOf(id, notes.Length, revisions.Length, references.Length)));
        }
        Num("blocks.count", blocks.Count);
        Num("blocks.fixed", blocks.Where(b => !b.Fills).Sum(b => b.Height) + (blocks.Count - 1) * SheetBlocks.GapMm);
        Bounds a1Column = RebarXSheet2.BlocksColumn;
        Num("blocks.a1_column", a1Column.Height);
        var a1Stack = SheetBlocks.Stack(a1Column, blocks, SheetBlocks.GapMm);
        Num("blocks.a1_keyplan", a1Stack.Single(s => s.Block.Id == "keyplan").Box.Height);
        Str("blocks.order", string.Join(",", blocks.Select(b => b.Id)));
        foreach (var s in a1Stack) Box("blocks.a1." + s.Block.Id, s.Box);
        Bounds a3Inside = SheetFrame.Inside(SheetSize.A3, SheetFrame.DefaultMarginMm);
        var a3Column = new Bounds(a3Inside.MaxX - RebarXSheet2.ColumnWidthMm, a3Inside.MinY, a3Inside.MaxX, a3Inside.MaxY);
        Num("blocks.a3_column", a3Column.Height);
        try
        {
            SheetBlocks.Stack(a3Column, blocks, SheetBlocks.GapMm);
            Str("blocks.a3_answer", "fits");
        }
        catch (ArgumentException e)
        {
            Str("blocks.a3_answer", e.Message.Split(new[] { Environment.NewLine }, StringSplitOptions.None)[0]);
        }

        // 2. Option B's trial: the same scenes at the A3 scales, on A3 sheets.
        Trial(type, font, outDir);

        Facts.Append("  \"end\": 0\n}\n");
        File.WriteAllText(Path.Combine(outDir, "facts.json"), Facts.ToString());
        Console.WriteLine("ok");
        return 0;
    }

    // ---- option B's trial ------------------------------------------------------------------------------------------
    //
    // The same scenes, drawn by main's code, at twice A1's ratios (the elevation 1:40 across, the sections 1:20), on A3
    // sheets 10 mm in. Text and line weights are the scenes' own: they are sized on paper, so they stay as on A1. The
    // harness places each scene from its measured extents on paper (its shapes, and each label's box laid out from the
    // font as SheetPdf lays it out). Every number it picks is written under "trial.".
    private const double TrialAcross = 40, TrialSection = 20, Clear = 3, Gap = 6;

    private static void Trial(PileTypeSchedule type, TrueTypeFont font, string outDir)
    {
        SheetSize size = SheetSize.A3;
        double m = SheetFrame.DefaultMarginMm;
        Bounds inside = SheetFrame.Inside(size, m);
        Num("trial.ratio_elevation", TrialAcross);
        Num("trial.ratio_section", TrialSection);
        Box("trial.inside", inside);

        // Sheet B1: the main bars and the elevation, the elevation as tall as the frame allows with Clear mm above and
        // under it: the largest exaggeration, in steps of 0.001, whose extents fit.
        double e = 0;
        Bounds elev = Bounds.Empty, bars = Bounds.Empty;
        for (int k = 600; k >= 100; k--)
        {
            double tryE = k / 1000.0;
            if (!Scene.TakesExaggeration(tryE)) continue;
            Bounds ex = Extents(ElevationScene.Draw(type, "page-1429", tryE), TrialAcross, tryE, font);
            Bounds bx = Extents(MainBars(type, tryE), TrialAcross, tryE, font);
            double top = Math.Max(ex.MaxY, bx.MaxY), bottom = Math.Min(ex.MinY, bx.MinY);
            if (top - bottom <= inside.Height - 2 * Clear) { e = tryE; elev = ex; bars = bx; break; }
        }
        if (e == 0) throw new InvalidOperationException("No exaggeration fits the elevation on A3.");
        Num("trial.exaggeration", e);
        Num("trial.along", TrialAcross / e);
        Num("trial.cage_mm", e * type.Row.CageLength * 1000 / TrialAcross / 1000);

        // Extents are relative to each scene's origin on paper. The main bars' origin stands MainBarsLeft = M + 16 in
        // (as on A1, s2:567), level with the elevation's; the elevation's shapes start Gap mm right of the main bars'.
        double barsLeft = m + 16;
        double topY = inside.MaxY - Clear - Math.Max(elev.MaxY, bars.MaxY);           // the origins' y
        var barsOrigin = new Point2(barsLeft, topY);
        double barsRight = barsLeft + bars.MaxX;
        var elevOrigin = new Point2(barsRight + Gap - elev.MinX, topY);
        double elevRight = elevOrigin.X + elev.MaxX;
        var barsBox = new Bounds(inside.MinX, inside.MinY, barsRight + Gap / 2, inside.MaxY);
        var elevBox = new Bounds(barsRight + Gap / 2, inside.MinY, elevRight + Clear, inside.MaxY);
        Num("trial.b1.bars_width", barsBox.Width);
        Num("trial.b1.elev_width", elevBox.Width);
        Num("trial.b1.elev_shapes_width", elev.Width);
        Box("trial.b1.bars_box", barsBox);
        Box("trial.b1.elev_box", elevBox);

        // The blocks: the title block alone, TitleBlockHeightMm tall and the A1 column's width, at the frame's lower right.
        double tbw = RebarXSheet2.ColumnWidthMm, tbh = SheetBlockContent.TitleBlockHeightMm();
        var titleBox = new Bounds(inside.MaxX - tbw, inside.MinY, inside.MaxX, inside.MinY + tbh);
        Box("trial.title_box", titleBox);
        Num("trial.b1.free_width", inside.MaxX - elevBox.MaxX);

        Scene elevation = ElevationScene.Draw(type, "page-1429", e);
        Scene mainBars = MainBars(type, e);
        var b1 = new List<Viewport>
        {
            Viewport.PaperSpace("paper", PaperOf(size, m, titleBox, type, "1 OF 2 (A3)"), size),
            new Viewport("elevation", elevation, At(elevBox, TrialAcross, e, elevOrigin)),
            new Viewport("main-bars", mainBars, At(barsBox, TrialAcross, e, barsOrigin)),
        };
        var sheetB1 = new Sheet(size, b1);
        File.WriteAllBytes(Path.Combine(outDir, "a3-b1.pdf"), SheetPdf.Write(sheetB1, font));
        Describe("b1", sheetB1);

        // Sheet B2: the sections at 1:20, one over the other down the left as on A1, each unit's shapes and labels
        // measured; beside each, its spiral and ring details at the same 1:20, as main stands them beside the sections at
        // 1:10 (RebarXSheet2.Assign, DetailsScene, #1373); the stack centred in the frame's height.
        const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        var cuts = (IReadOnlyList<SectionCut>)typeof(PileSections).GetMethod("CutsOf", Hidden).Invoke(null, new object[] { type });
        var units = cuts.Select(c => (Cut: c, Scene: SectionScene.Draw(type, c, "page-1429"))).ToList();
        var extents = units.Select(u => Extents(u.Scene, TrialSection, 1, font)).ToList();
        var assigned = (System.Collections.IList)typeof(RebarXSheet2).GetMethod("Assign", Hidden).Invoke(null, new object[] { cuts });
        var draw = typeof(RebarXSheet2).Assembly.GetType("mbi.rebarx.ui.drawing.DetailsScene", true).GetMethod("Draw", Hidden);
        var details = new List<Scene>();
        for (int i = 0; i < cuts.Count; i++)
            details.Add(((System.Collections.ICollection)assigned[i]).Count == 0 ? null
                        : (Scene)draw.Invoke(null, new object[] { type, assigned[i], "page-1429" }));
        var dExtents = details.Select(d => d == null ? (Bounds?)null : Extents(d, TrialSection, 1, font)).ToList();
        double unitW = extents.Max(x => x.Width) + 2 * Clear, unitH = extents.Max(x => x.Height) + 2 * Clear;
        var rowH = dExtents.Select(d => d == null ? unitH : Math.Max(unitH, d.Value.Height + 2 * Clear)).ToList();
        double stack = rowH.Sum() + (cuts.Count - 1) * 2;
        Num("trial.b2.unit_w", unitW);
        Num("trial.b2.unit_h", unitH);
        Num("trial.b2.stack", stack);
        Num("trial.b2.details", details.Count(d => d != null));
        var b2 = new List<Viewport> { Viewport.PaperSpace("paper", PaperOf(size, m, titleBox, type, "2 OF 2 (A3)"), size) };
        double y = inside.MaxY - (inside.Height - stack) / 2;
        for (int i = 0; i < units.Count; i++)
        {
            var box = new Bounds(inside.MinX + Clear, y - unitH, inside.MinX + Clear + unitW, y);
            var origin = new Point2(box.MinX + Clear - extents[i].MinX, box.MaxY - Clear - extents[i].MaxY);
            b2.Add(new Viewport("section-" + units[i].Cut.Letter, units[i].Scene, At(box, TrialSection, 1, origin)));
            Box("trial.b2.section" + i, box);
            if (details[i] != null)
            {
                Bounds d = dExtents[i].Value;
                var dbox = new Bounds(box.MaxX + Gap, y - (d.Height + 2 * Clear), box.MaxX + Gap + d.Width + 2 * Clear, y);
                var dorigin = new Point2(dbox.MinX + Clear - d.MinX, dbox.MaxY - Clear - d.MaxY);
                b2.Add(new Viewport("details-" + units[i].Cut.Letter, details[i], At(dbox, TrialSection, 1, dorigin)));
                Box("trial.b2.details" + i, dbox);
            }
            y -= rowH[i] + 2;
        }
        var sheetB2 = new Sheet(size, b2);
        File.WriteAllBytes(Path.Combine(outDir, "a3-b2.pdf"), SheetPdf.Write(sheetB2, font));
        Describe("b2", sheetB2);
    }

    // Each block's height, as RebarXSheet2.Height gives it (RevisionRows = 5, s2's constant).
    private static double HeightOf(string id, int notes, int revisions, int references)
    {
        switch (id)
        {
            case "title": return SheetBlockContent.TitleBlockHeightMm();
            case "project": return SheetBlockContent.ProjectHeightMm();
            case "revisions": return SheetBlockContent.RevisionsHeightMm(5, revisions);
            case "references": return SheetBlockContent.ReferencesHeightMm(references);
            case "notes": return SheetBlockContent.NotesHeightMm(notes);
            default: return SheetBlockContent.PartyHeightMm();
        }
    }

    // MainBarsScene is internal to the module: the harness calls its Draw through reflection, as the sheet composer calls it.
    private static Scene MainBars(PileTypeSchedule type, double exaggeration)
        => (Scene)typeof(ElevationScene).Assembly.GetType("mbi.rebarx.ui.drawing.MainBarsScene")
               .GetMethod("Draw", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
               .Invoke(null, new object[] { type, "page-1429", exaggeration });

    // The paper space of a trial sheet: the frame, its grid, and the title block alone in its box.
    private static Scene PaperOf(SheetSize size, double m, Bounds titleBox, PileTypeSchedule type, string sheet)
    {
        var block = new SheetBlock("title", null, SheetBlockContent.TitleBlockHeightMm());
        var boxes = new List<(SheetBlock, Bounds)> { (block, titleBox) };
        var layers = new List<Layer>
        {
            SheetFrame.Build(size, m),
            SheetFrame.BuildGrid(size, m),
            SheetBlocks.Frames("sheet.blocks", boxes),
            new Layer("block.title", SheetRoles.Text, SheetBlockContent.TitleBlock(titleBox, "PILE TYPE " + type.Mark + ": REINFORCEMENT DETAILS",
                "OPTION B TRIAL: THE SCENES AT A3 SCALES", "[AB]", "[CD]", "[EF]", null, "PRJ-RX-P1-02", "AS SHOWN", sheet), 0),
        };
        return new Scene(new Point2(0, 0), layers, 1, "page-1429");
    }

    // A viewport at 1:ratio across whose scene's origin falls on the paper point given (RebarXSheet2's Placed).
    private static PaperTransform At(Bounds paper, double ratio, double exaggeration, Point2 origin)
    {
        double scale = 1000 / ratio, up = scale * exaggeration;
        var centre = new Point2((paper.Centre.X - origin.X) / scale, (paper.Centre.Y - origin.Y) / up);
        return PaperTransform.AtRatio(paper, ratio, exaggeration, centre);
    }

    // A scene's extents on paper, relative to where its origin lands: every shape but the texts through its Bounds, and
    // each label's box as SheetPdf lays it out (the font's ascent and descent, its advances, the label's alignment and
    // angle). Measured in a viewport whose origin is at (0, 0) on paper.
    private static Bounds Extents(Scene scene, double ratio, double exaggeration, TrueTypeFont font)
    {
        var big = new Bounds(-2000, -2000, 2000, 2000);
        PaperTransform t = At(big, ratio, exaggeration, new Point2(0, 0));
        Bounds all = Bounds.Empty;
        foreach (Layer l in scene.Layers)
            foreach (Primitive p in l.Primitives)
            {
                if (p is Label lb)
                {
                    foreach (Point2 c in LabelCorners(lb, t, font)) all = all.Union(new Bounds(c.X, c.Y, c.X, c.Y));
                    continue;
                }
                Bounds b = p.Bounds;
                if (b.IsEmpty) continue;
                all = all.Union(Bounds.Of(new[] { t.ToPaper(new Point2(b.MinX, b.MinY)), t.ToPaper(new Point2(b.MaxX, b.MaxY)) }));
            }
        return all;
    }

    private static IEnumerable<Point2> LabelCorners(Label label, PaperTransform t, TrueTypeFont font)
    {
        double em = t.PaperLength(label.Size, label.Unit), angle = t.ToPaperAngle(label.Angle);
        string[] lines = label.Text.Replace("\r\n", "\n").Split('\n');
        double up = font.Ascent * em / font.UnitsPerEm, pitch = (font.Ascent - font.Descent) * em / font.UnitsPerEm;
        double w = lines.Max(s => s.Sum(ch => (double)font.Advance(font.GlyphOf(ch)))) * em / font.UnitsPerEm, h = pitch * lines.Length;
        (double across, double down) = Label.BoxOffset(label.Alignment);
        double left = across * w, top = -down * h, cos = Math.Cos(angle), sin = Math.Sin(angle);
        Point2 at = t.ToPaper(label.Anchor);
        Point2 Local(double x, double yy) => new Point2(at.X + x * cos - yy * sin, at.Y + x * sin + yy * cos);
        yield return Local(left, top);
        yield return Local(left + w, top);
        yield return Local(left + w, top - h);
        yield return Local(left, top - h);
    }

    private static void Box(string k, Bounds b) => Facts.Append($"  \"{k}\": [{G(b.MinX)}, {G(b.MinY)}, {G(b.MaxX)}, {G(b.MaxY)}],\n");

    // Each viewport: its box, scale and exaggeration, and every label's, dimension's and arc dimension's text with its
    // size on paper (PaperTransform.PaperLength of its size and unit).
    private static void Describe(string key, Sheet sheet)
    {
        Str(key + ".size", sheet.Size.Name);
        Num(key + ".w", sheet.Size.Width);
        Num(key + ".h", sheet.Size.Height);
        var vps = new StringBuilder("[");
        foreach (Viewport v in sheet.Viewports)
        {
            var texts = new StringBuilder("[");
            foreach (Layer l in v.Scene.Layers)
                foreach (Primitive p in l.Primitives)
                {
                    string text = null; double size = 0; SizeUnit unit = SizeUnit.Paper;
                    if (p is Label lb) { text = lb.Text; size = lb.Size; unit = lb.Unit; }
                    else if (p is Dimension d) { text = d.Text; size = d.Size; unit = d.Unit; }
                    else if (p is ArcDimension a) { text = a.Text; size = a.Size; unit = a.Unit; }
                    if (text == null) continue;
                    texts.Append($"{{\"layer\":{J(l.Id)},\"kind\":{J(p.GetType().Name)},\"text\":{J(text)},\"size\":{G(size)},\"unit\":{J(unit.ToString())},\"paper\":{G(v.Transform.PaperLength(size, unit))}}},");
                }
            if (texts.Length > 1) texts.Length--;
            texts.Append("]");
            Bounds b = v.Paper;
            vps.Append($"{{\"id\":{J(v.Id)},\"box\":[{G(b.MinX)},{G(b.MinY)},{G(b.MaxX)},{G(b.MaxY)}],\"ratio\":{G(1000 / v.Transform.Scale)},\"exaggeration\":{G(v.Transform.VerticalExaggeration)},\"texts\":{texts}}},");
        }
        if (vps.Length > 1) vps.Length--;
        vps.Append("]");
        Facts.Append($"  \"{key}.viewports\": {vps},\n");
    }

    private static string J(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "") + "\"";
    private static string G(double v) => v.ToString("R", CultureInfo.InvariantCulture);
    private static void Num(string k, double v) => Facts.Append($"  \"{k}\": {G(v)},\n");
    private static void Str(string k, string v) => Facts.Append($"  \"{k}\": {J(v)},\n");
}
