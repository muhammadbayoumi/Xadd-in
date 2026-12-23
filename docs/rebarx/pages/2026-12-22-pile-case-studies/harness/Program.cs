using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using mbi.cad;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

// #1513's case studies. Each case is one RebarX project. It is built by main's PileSchedule.Build, and every pile type
// it exports goes through the calls the Drawing tab's Export makes (RebarXDrawingTab.SheetOf and Run): SheetNotes.Lines,
// RebarXSheet2.Of, SheetPdf.Write with Segoe UI, then SheetCad.WriteDwg and WriteDxf. Nothing on the sheets is placed by
// this harness. A type the export refuses is recorded with the exception's type and message, as the tab logs it.
//
// Writes, under <out>:
//   <case>/<case>-<type>.pdf, .dwg, .dxf  the files the Export button would write
//   facts.json                             every input, the schedule's issues, bars, zones, laps, rings, spacers, CSL
//                                          tubes and levels, and each sheet's viewports with every text it prints
//
// Usage: Harness <out folder>
internal static class Program
{
    private static readonly string FontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf");

    private static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : "out";
        Directory.CreateDirectory(outDir);
        var font = new TrueTypeFont(File.ReadAllBytes(FontPath));
        var all = new List<object>();
        foreach (Case c in Cases.All())
        {
            Console.WriteLine(c.Id + ": " + c.Title);
            all.Add(Run(c, font, outDir));
        }
        File.WriteAllText(Path.Combine(outDir, "facts.json"), Json.Write(O("cases", all)), new UTF8Encoding(false));
        Console.WriteLine("ok");
        return 0;
    }

    private static object Run(Case c, TrueTypeFont font, string outDir)
    {
        string dir = Path.Combine(outDir, c.Id);
        Directory.CreateDirectory(dir);
        PileProject project = c.Project;
        PileSchedule schedule = PileSchedule.Build(project);

        var types = new List<object>();
        foreach (PileTypeSchedule type in schedule.Types)
        {
            var exported = new Dictionary<string, object>();
            bool wanted = c.Export == null || c.Export.Contains(type.Mark);
            if (wanted)
            {
                try
                {
                    IReadOnlyList<string> notes = SheetNotes.Lines(type, project.Preferences, c.ProjectNotes);
                    Sheet sheet = RebarXSheet2.Of(type, c.Title_, notes, c.Parties, c.Revisions, c.References,
                                                  schedule.KeyPlan(type), 3, c.Id);
                    string name = c.Id + "-" + type.Mark;
                    File.WriteAllBytes(Path.Combine(dir, name + ".pdf"), SheetPdf.Write(sheet, font));
                    using (var s = File.Create(Path.Combine(dir, name + ".dwg"))) SheetCad.WriteDwg(s, sheet);
                    using (var s = File.Create(Path.Combine(dir, name + ".dxf"))) SheetCad.WriteDxf(s, sheet);
                    exported["file"] = c.Id + "/" + name + ".pdf";
                    exported["notes"] = notes.ToList();
                    exported["details_left_out"] = RebarXSheet2.DetailsLeftOut(type);
                    exported["elevation_ratio"] = RebarXSheet2.ElevationRatioOf(type);
                    exported["exaggeration"] = RebarXSheet2.ElevationExaggeration(type);
                    exported["sheet"] = Describe(sheet);
                }
                catch (Exception ex)
                {
                    exported["refused"] = ex.GetType().Name + ": " + ex.Message;
                }
            }
            types.Add(TypeFacts(type, project, schedule, exported));
        }

        return O("id", c.Id, "title", c.Title, "purpose", c.Purpose,
                 "preferences", PrefsFacts(project.Preferences),
                 "inputs", O("types", project.Types.Select(t => O("mark", t.Mark, "diameter", t.Diameter, "cover", t.Cover,
                                                                     "cage", t.CageLength, "piles", t.Piles,
                                                                     "bottom_cover", t.BottomCover, "csl", t.CslTubes,
                                                                     "test", t.TestPile == TestPile.Yes)).ToList(),
                             "longitudinal", project.Longitudinal.Select(z => O("type", z.Type, "from", z.From, "to", z.To, "count", z.Count, "bar", z.Bar)).ToList(),
                             "spiral", project.Spiral.Select(z => O("type", z.Type, "from", z.From, "to", z.To, "bar", z.Bar, "pitch", z.Pitch)).ToList(),
                             "rings", project.Rings.Select(z => O("type", z.Type, "from", z.From, "to", z.To, "bar", z.Bar, "spacing", z.Spacing)).ToList(),
                             "piles", project.Piles.Select(p => O("mark", p.Mark, "type", p.Type, "x", p.X, "y", p.Y, "cut_off", p.CutOff,
                                                                  "toe", p.Toe, "cap", p.Cap, "platform", p.Platform,
                                                                  "on_key_plan", p.OnKeyPlan.ToString())).ToList(),
                             "caps", project.Caps.Select(k => O("cap", k.Cap, "thickness", k.Thickness)).ToList(),
                             "project_notes", c.ProjectNotes.ToList(),
                             "revisions", c.Revisions.Count, "references", c.References.Count),
                 "complete", schedule.IsComplete,
                 "issues", schedule.Issues.Select(IssueFacts).ToList(),
                 "kg_total", schedule.KgTotal,
                 "types", types);
    }

    private static object IssueFacts(Issue i)
        => O("rule", i.RuleId, "severity", i.Severity.ToString(),
             "data", i.Data.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
             "cells", i.Cells.Select(s => s.Table + "#" + s.Row + "." + s.Column).ToList());

    private static object PrefsFacts(PilePreferences p)
        => O("stock", p.StockLength, "lap_long", p.LapLongitudinal, "lap_spiral", p.LapSpiral, "lap_ring", p.LapRing,
             "min_clear", p.MinClearSpacing, "cover", p.Cover, "projection", p.Projection, "embedment", p.Embedment,
             "bottom_cover", p.BottomCover, "size_change_lap_bar", p.SizeChangeLapBar.ToString(),
             "size_change_lap_position", p.SizeChangeLapPosition.ToString(), "added_bars_start", p.AddedBarsStart.ToString(),
             "lap_clear_spacing", p.LapClearSpacing.ToString(), "ring_distribution", p.RingDistribution.ToString(),
             "spiral_end_turns", p.SpiralEndTurns.ToString(), "rounding", p.RoundAsCode == null ? "Refused" : p.RoundAsCode.Value ? "AsCode" : "OneMm",
             "key_plan", p.KeyPlanPiles.ToString(), "test_title", p.TestPileTitle.ToString(),
             "spacer_fewest", p.SpacerFewestOrDefault, "spacer_spacing", p.SpacerSpacingOrDefault,
             "csl_diameter", p.CslTubeDiameterOrDefault, "csl_above", p.CslAboveCutOffOrDefault,
             "over_casting", p.OverCastingOrDefault, "steel", p.SteelGrade, "concrete", p.ConcreteGrade,
             "lap_mm", O("long_h12", p.LapLength(BarRole.Longitudinal, 12), "long_h16", p.LapLength(BarRole.Longitudinal, 16),
                         "long_h20", p.LapLength(BarRole.Longitudinal, 20), "long_h25", p.LapLength(BarRole.Longitudinal, 25),
                         "long_h32", p.LapLength(BarRole.Longitudinal, 32), "spiral_h10", p.LapLength(BarRole.Spiral, 10),
                         "spiral_h12", p.LapLength(BarRole.Spiral, 12), "spiral_h16", p.LapLength(BarRole.Spiral, 16),
                         "ring_h16", p.LapLength(BarRole.Ring, 16), "ring_h20", p.LapLength(BarRole.Ring, 20),
                         "ring_h25", p.LapLength(BarRole.Ring, 25)));

    private static object TypeFacts(PileTypeSchedule type, PileProject project, PileSchedule schedule, Dictionary<string, object> exported)
    {
        PilePreferences p = project.Preferences;
        int fewest = (int)p.SpacerFewestOrDefault;
        var piles = schedule.Piles.Where(s => s.TypeMark == type.Mark).ToList();
        var levels = new List<object>();
        foreach (SchedulePile s in piles.Take(3))
        {
            if (s.Row.CutOff == null || s.Row.Toe == null) continue;
            try
            {
                PileLevels l = PileLevels.Of(s.Row.CutOff.Value, s.Row.Toe.Value, type.Row.CageLength, p.OverCastingOrDefault, s.Row.Platform);
                levels.Add(O("pile", s.Row.Mark, "cut_off", l.CutOff, "toe", l.Toe, "cage_bottom", l.CageBottom,
                             "gap_below_cage", l.GapBelowCage, "top_of_concrete", l.TopOfConcrete, "bored_depth", l.BoredDepth));
            }
            catch (Exception ex) { levels.Add(O("pile", s.Row.Mark, "error", ex.Message)); }
        }
        object spacers = null, csl = null;
        try
        {
            spacers = O("per_level", Spacers.PerLevel(type.Row.Diameter, fewest),
                        "levels", Spacers.Levels(type.Row.CageLength, p.SpacerSpacingOrDefault).ToList(),
                        "per_pile", Spacers.PerPile(type.Row.Diameter, fewest, type.Row.CageLength, p.SpacerSpacingOrDefault));
            csl = O("count", CslTubes.Count(type.Row.Diameter, type.Row.CslTubes == null ? (int?)null : (int)type.Row.CslTubes.Value),
                    "length", CslTubes.Length(type.Row.CageLength, p.CslAboveCutOffOrDefault));
        }
        catch (Exception ex) { spacers = O("error", ex.Message); }

        return O("mark", type.Mark, "diameter", type.Row.Diameter, "cover", type.Cover, "cage", type.Row.CageLength,
                 "piles", type.Piles, "test", type.Row.TestPile == TestPile.Yes, "blocked", type.Blocked.Select(r => r.ToString()).ToList(),
                 "spiral_inside", type.SpiralInsideDiameter, "kg_per_pile", type.KgPerPile, "kg_total", type.KgTotal,
                 "cap", type.Cap == null ? null : O("thickness", type.Cap.Thickness, "embedment", type.Cap.Embedment, "cut_off", type.Cap.CutOff),
                 "bars", type.Bars.Select(b => O("mark", b.Mark, "role", b.Role.ToString(), "shape", b.ShapeCode, "type", b.Type,
                                                 "bar", b.Bar, "length", b.Length, "per_pile", b.PerPile, "piles", b.Piles,
                                                 "total", b.Total, "a", b.A, "b", b.B, "c", b.C, "from", b.From, "to", b.To,
                                                 "kg_total", b.KgTotal)).ToList(),
                 "zones", type.Zones.Select(z => O("table", z.Table, "row", z.Row, "from", z.From, "to", z.To,
                                                   "clear", z.ClearSpacing, "turns", z.Turns, "spiral_length", z.SpiralLength)).ToList(),
                 "long_zones", type.LongitudinalZones.Select(z => O("from", z.From, "to", z.To, "count", z.Count, "bar", z.Bar)).ToList(),
                 "spiral_zones", type.SpiralZones.Select(z => O("from", z.From, "to", z.To, "bar", z.Bar, "pitch", z.Pitch)).ToList(),
                 "ring_zones", type.RingZones.Select(z => O("from", z.From, "to", z.To, "bar", z.Bar, "spacing", z.Spacing)).ToList(),
                 "lines", type.Lines.Select(l => l.Bars.Select(b => O("mark", b.Mark, "from", b.From, "to", b.To, "bar", b.Bar)).ToList()).ToList(),
                 "laps", type.Laps.Select(l => O("from", l.From, "to", l.To)).ToList(),
                 "rings", type.Rings.Select(r => O("mark", r.Mark, "at", r.At, "bar", r.Bar, "diameter", r.Diameter)).ToList(),
                 "levels", levels, "spacers", spacers, "csl", csl, "export", exported);
    }

    private static object Describe(Sheet sheet)
    {
        var vps = new List<object>();
        foreach (Viewport v in sheet.Viewports)
        {
            var texts = new List<object>();
            var layers = new List<object>();
            foreach (Layer l in v.Scene.Layers)
            {
                layers.Add(O("id", l.Id, "count", l.Primitives.Count,
                             "kinds", l.Primitives.GroupBy(x => x.GetType().Name).ToDictionary(g => g.Key, g => (object)g.Count())));
                foreach (Primitive p in l.Primitives)
                {
                    string text = null; double size = 0; SizeUnit unit = SizeUnit.Paper;
                    if (p is Label lb) { text = lb.Text; size = lb.Size; unit = lb.Unit; }
                    else if (p is Dimension d) { text = d.Text; size = d.Size; unit = d.Unit; }
                    else if (p is ArcDimension a) { text = a.Text; size = a.Size; unit = a.Unit; }
                    if (text == null) continue;
                    texts.Add(O("layer", l.Id, "kind", p.GetType().Name, "text", text, "paper", v.Transform.PaperLength(size, unit)));
                }
            }
            Bounds b = v.Paper;
            vps.Add(O("id", v.Id, "box", new List<object> { b.MinX, b.MinY, b.MaxX, b.MaxY },
                      "ratio", 1000 / v.Transform.Scale, "exaggeration", v.Transform.VerticalExaggeration,
                      "layers", layers, "texts", texts));
        }
        return O("size", sheet.Size.Name, "w", sheet.Size.Width, "h", sheet.Size.Height, "viewports", vps);
    }

    internal static Dictionary<string, object> O(params object[] kv)
    {
        var d = new Dictionary<string, object>();
        for (int i = 0; i < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
        return d;
    }
}

/// <summary>One case study: a whole RebarX project and the sheet blocks the export takes from Settings.</summary>
internal sealed class Case
{
    public string Id, Title, Purpose;
    public PileProject Project;
    public string[] Export;                       // the types to export; null exports every type
    public IReadOnlyList<string> ProjectNotes = new string[0];
    public TitleBlock Title_ = new TitleBlock("[Legal owner]", "RebarX case studies (#1513)", "[Client]", "AB", "CD", "EF",
                                              TitleBlock.DefaultStatus, "RX-CS", null);
    public IReadOnlyList<Party> Parties = new[]
    {
        new Party(0, PartyRole.Contractor, "[Contractor]", null, "[Address]"),
        new Party(1, PartyRole.ContractorDesigner, "[Contractor's designer]", null, "[Address]"),
        new Party(2, PartyRole.OwnerConsultant, "[Owner's consultant]", null, "[Address]"),
        new Party(3, PartyRole.OwnerDesigner, "[Owner's designer]", null, "[Address]"),
        new Party(4, PartyRole.Pmo, "[PMO]", null, "[Address]"),
        new Party(5, PartyRole.Owner, "[Owner]", null, "[Address]"),
    };
    public IReadOnlyList<Revision> Revisions = new[] { new Revision(0, "A", "2026-12-22", "FOR APPROVAL", "AB", "CD", "EF") };
    public IReadOnlyList<Reference> References = new[] { new Reference(0, "DRAWING", "[Piling layout]"), new Reference(1, "REPORT", "[Soil report]") };
}

internal static class Cases
{
    private const double Blank = double.NaN;

    // The project's values as a new project writes them (#310 -7584260191, #1368): laps blank so each bar takes the
    // code's lap, 100 mm least clear spacing, cover 75, projection 40 bar diameters and embedment 75 (#788), bottom cover
    // blank (75, #1304), cut lengths rounded up to 25 mm (#670), B500B (#1132).
    private static PilePreferences Prefs(double cover = 75, double projection = 40, double embedment = 75,
                                         double bottomCover = Blank, double lapLong = Blank, double lapSpiral = Blank,
                                         double lapRing = Blank,
                                         SizeChangeLapBar sizeBar = SizeChangeLapBar.Larger,
                                         SizeChangeLapPosition sizePos = SizeChangeLapPosition.UpperBarsRunDown,
                                         AddedBarsStart added = AddedBarsStart.OneLapAbove,
                                         LapClearSpacing lapClear = LapClearSpacing.PairAsOneBar,
                                         RingDistribution rings = RingDistribution.FromTopWithBottomRing,
                                         SpiralEndTurns ends = SpiralEndTurns.OneAndAHalf,
                                         bool roundAsCode = true,
                                         KeyPlanPiles keyPlan = KeyPlanPiles.Type,
                                         TestPileTitle testTitle = TestPileTitle.TestPileType)
        => new PilePreferences(12000, lapLong, lapSpiral, lapRing, 100, sizeBar, sizePos, added, lapClear, rings, ends, roundAsCode,
                               BarShapeReference.Bs8666Of2005, keyPlan, cover, projection, embedment, bottomCover,
                               concreteGrade: "C35/45", steelGrade: "B500B", testPileTitle: testTitle);

    // Piles on a grid, 3.6 m apart (3 D for a 1200 mm pile), from (x0, y0) in metres.
    private static IEnumerable<PileRow> Grid(string prefix, string type, int count, int perRow, double x0, double y0,
                                             double cutOff, double toe, string cap, double? platform = null,
                                             double step = 3.6, Func<int, OnKeyPlan> chosen = null, int first = 0)
        => Enumerable.Range(0, count).Select(i => new PileRow(first + i, prefix + (i + 1), type, x0 + step * (i % perRow),
                                                              y0 + step * (i / perRow), cutOff, toe,
                                                              chosen == null ? OnKeyPlan.No : chosen(i), cap, platform));

    public static IEnumerable<Case> All()
    {
        // CS-01: the smallest common pile. 600 mm, an 8 m cage inside a 12 m pile (a partial-length cage), one stock bar
        // per longitudinal bar (no lap), one spiral pitch, rings. ACI 318-25 13.4.4.1.1(c), EN 1536 7.5.2.3 and 7.7.2.
        yield return new Case
        {
            Id = "cs01", Title = "Small pile, short partial-length cage, uniform bars",
            Purpose = "D 600, cage 8 m in a 12 m pile: no stock lap, one spiral pitch, the least a cage holds.",
            Project = new PileProject(Prefs(),
                new[] { new PileTypeRow(0, "S1", 600, null, 8000, null) },
                new[] { new LongitudinalZoneRow(0, "S1", 0, 8000, 8, 16) },
                new[] { new SpiralZoneRow(0, "S1", 0, 8000, 10, 150) },
                new[] { new RingZoneRow(0, "S1", 0, 8000, 16, 3000) },
                Grid("S1-", "S1", 12, 4, 500, 800, -1.5, -13.5, "PC-S", step: 1.8),
                new[] { new PileCapRow(0, "PC-S", 900) }),
        };

        // CS-02: the sample pile P1 as every earlier page drew it (#1429's harness, the cases of RebarXSheet2Tests): 1200
        // mm, 18 m, bars curtailed 20 to 10 at 10 m, a tighter spiral pitch at the head, typed laps 60d, whole-mm rounding.
        yield return new Case
        {
            Id = "cs02", Title = "The sample pile P1 (the reference case)",
            Purpose = "D 1200, cage 18 m: bars curtailed 20 to 10, spiral 100 then 150, typed laps 60d, cap 1500.",
            Project = new PileProject(Prefs(lapLong: 60, lapSpiral: 60, lapRing: 60, roundAsCode: false),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 18000, 24) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 18000, 20, 2000) },
                Enumerable.Range(0, 24).Select(i => new PileRow(i, "P" + (i + 1), "P1", 1000 + 3.6 * (i % 6), 2000 + 3.6 * (i / 6), -2.5, -20.575, cap: "PC1")),
                new[] { new PileCapRow(0, "PC1", 1500) }),
        };

        // CS-03: a large, long pile. 1800 mm, a 36 m cage (three stock lengths, so stock laps), the bar size changing from
        // H32 to H25 at 15 m, the spiral bar changing from H16 to H12 at 6 m, a typed 150 mm bottom cover, a 2.5 m cap.
        // L/D = 20 (GEC 10 6.10: bracing from 8), 36 m to lift (GEC 10 Table 6-3).
        yield return new Case
        {
            Id = "cs03", Title = "Large diameter, long cage, bar size change, stock laps",
            Purpose = "D 1800, cage 36 m: H32 to H25 at 15 m, spiral H16 to H12, bottom cover 150, cover 100, cap 2500.",
            Project = new PileProject(Prefs(cover: 100),
                new[] { new PileTypeRow(0, "L1", 1800, 100, 36000, null, bottomCover: 150) },
                new[] { new LongitudinalZoneRow(0, "L1", 0, 15000, 28, 32), new LongitudinalZoneRow(1, "L1", 15000, 36000, 28, 25) },
                new[] { new SpiralZoneRow(0, "L1", 0, 6000, 16, 150), new SpiralZoneRow(1, "L1", 6000, 36000, 12, 200) },
                new[] { new RingZoneRow(0, "L1", 0, 36000, 25, 2500) },
                Grid("L1-", "L1", 6, 3, 300, 400, -2.0, -38.15, "PC-L", step: 5.4),
                new[] { new PileCapRow(0, "PC-L", 2500) }),
        };

        // CS-04: a congested cage. 900 mm with 24 H32: about 59 mm clear between bars, under EN 1536 7.5.2.6's 100 mm and
        // AASHTO 5.12.9.5.2's 127 mm. A 20 m cage, so the bars lap at a stock length, where the clear space is less still.
        yield return new Case
        {
            Id = "cs04", Title = "Congested cage: clear spacing under the minimum",
            Purpose = "D 900 with 24 H32 (about 59 mm clear), 20 m cage with stock laps: S-01 should stop or warn.",
            Project = new PileProject(Prefs(),
                new[] { new PileTypeRow(0, "C1", 900, 75, 20000, null) },
                new[] { new LongitudinalZoneRow(0, "C1", 0, 20000, 24, 32) },
                new[] { new SpiralZoneRow(0, "C1", 0, 20000, 12, 100) },
                new[] { new RingZoneRow(0, "C1", 0, 20000, 20, 2000) },
                Grid("C1-", "C1", 4, 2, 200, 300, -1.8, -21.875, "PC-C", step: 2.7),
                new[] { new PileCapRow(0, "PC-C", 1200) }),
        };

        // CS-05: a sparse cage. 1500 mm with 8 H20: 0.14 % of the section, under EN 1536 Table 3 (0.25 %) and ACI 318-25
        // 13.4.4.1.1(b) (0.0025 Ag), and bars about 513 mm apart, over EN 1536 7.5.2.5's 400 mm. The count is typed and no
        // pile has coordinates: no key plan.
        yield return new Case
        {
            Id = "cs05", Title = "Sparse cage: least steel and widest bar spacing exceeded",
            Purpose = "D 1500 with 8 H20 (0.14 %, bars 514 mm apart), cage 12 m = one stock bar, piles typed, no coordinates.",
            Project = new PileProject(Prefs(),
                new[] { new PileTypeRow(0, "W1", 1500, 75, 12000, 3) },
                new[] { new LongitudinalZoneRow(0, "W1", 0, 12000, 8, 20) },
                new[] { new SpiralZoneRow(0, "W1", 0, 12000, 10, 200) },
                new[] { new RingZoneRow(0, "W1", 0, 12000, 16, 3000) },
                null,
                null),
        };

        // CS-06: every Settings option away from its default, with bars added going down and a size change in one place:
        // 12 H25 over 16 H20, typed laps 50d, 40d and 30d, rings spread evenly, no end turns, whole-mm rounding, the key
        // plan showing the whole project.
        yield return new Case
        {
            Id = "cs06", Title = "Every option off its default; bars added going down",
            Purpose = "D 1000: 12 H25 over 16 H20 (count rises, size falls), typed laps 50d/40d/30d, other options.",
            Project = new PileProject(Prefs(lapLong: 50, lapSpiral: 40, lapRing: 30, sizeBar: SizeChangeLapBar.Smaller,
                                            sizePos: SizeChangeLapPosition.LowerBarsRunUp, added: AddedBarsStart.AtZoneTop,
                                            lapClear: LapClearSpacing.EachBarAlone, rings: RingDistribution.EvenWithBothEnds,
                                            ends: SpiralEndTurns.None, roundAsCode: false,
                                            keyPlan: KeyPlanPiles.Project),
                new[] { new PileTypeRow(0, "R1", 1000, 75, 16000, null), new PileTypeRow(1, "R2", 1000, 75, 16000, null) },
                new[]
                {
                    new LongitudinalZoneRow(0, "R1", 0, 6000, 12, 25), new LongitudinalZoneRow(1, "R1", 6000, 16000, 16, 20),
                    new LongitudinalZoneRow(2, "R2", 0, 16000, 14, 20),
                },
                new[] { new SpiralZoneRow(0, "R1", 0, 16000, 10, 125), new SpiralZoneRow(1, "R2", 0, 16000, 10, 150) },
                new[] { new RingZoneRow(0, "R1", 0, 16000, 20, 2000), new RingZoneRow(1, "R2", 0, 16000, 16, 2500) },
                Grid("R1-", "R1", 6, 3, 100, 100, -2.0, -18.075, "PC-R").Concat(Grid("R2-", "R2", 4, 2, 120, 100, -2.0, -18.075, "PC-R", first: 6)),
                new[] { new PileCapRow(0, "PC-R", 1200) }),
            Export = new[] { "R1" },
        };

        // CS-07: a pile with no cap (a pile under a raft, or a pile column): no projection and no embedment; piles of one
        // type at two cut-off levels and one longer pile (P-07); a working platform level on every pile; the key plan
        // showing piles chosen one by one.
        yield return new Case
        {
            Id = "cs07", Title = "No pile cap; cut-offs differ; a working platform",
            Purpose = "D 800, cage 14 m, no cap or projection, cut-offs -1.0 and -1.5, one pile 1 m longer, platform +0.5.",
            Project = new PileProject(Prefs(projection: Blank, embedment: Blank, keyPlan: KeyPlanPiles.ChosenPiles),
                new[] { new PileTypeRow(0, "N1", 800, 75, 14000, null) },
                new[] { new LongitudinalZoneRow(0, "N1", 0, 14000, 12, 20) },
                new[] { new SpiralZoneRow(0, "N1", 0, 14000, 10, 150) },
                new[] { new RingZoneRow(0, "N1", 0, 14000, 16, 2500) },
                Grid("N1-", "N1", 4, 4, 50, 60, -1.0, -15.075, null, platform: 0.5, step: 2.4, chosen: i => i < 2 ? OnKeyPlan.Yes : OnKeyPlan.No)
                    .Concat(Grid("N1-", "N1", 1, 1, 50, 62.4, -1.5, -16.575, null, platform: 0.5, first: 4).Select(p => new PileRow(4, "N1-5", "N1", p.X, p.Y, p.CutOff, p.Toe, OnKeyPlan.Yes, null, 0.5)))
                    .Concat(new[] { new PileRow(5, "N1-6", "N1", 52.4, 62.4, -1.5, -17.575, OnKeyPlan.No, null, 0.5) }),
                null),
        };

        // CS-08: a test pile: one pile, a 25 m cage (two stock laps), full-length bars, CSL tubes by the rule, a working
        // platform, no cap; the sheet titled as a test pile.
        yield return new Case
        {
            Id = "cs08", Title = "Test pile (instrumented, full-length cage)",
            Purpose = "D 1200 test pile, cage 25 m, 16 H25 full length, CSL tubes by rule, platform 0.0, no cap.",
            Project = new PileProject(Prefs(projection: Blank, embedment: Blank),
                new[] { new PileTypeRow(0, "TP", 1200, 75, 25000, null, testPile: TestPile.Yes) },
                new[] { new LongitudinalZoneRow(0, "TP", 0, 25000, 16, 25) },
                new[] { new SpiralZoneRow(0, "TP", 0, 25000, 12, 150) },
                new[] { new RingZoneRow(0, "TP", 0, 25000, 20, 3000) },
                new[] { new PileRow(0, "TP-1", "TP", 1200.0, 2400.0, -0.5, -25.575, OnKeyPlan.No, null, 0.0) },
                null),
        };

        // CS-09: a project of three types, one sheet each, with five revisions, six references, six project notes and a
        // long project name: the blocks column's growth. The key plan shows the whole project.
        yield return new Case
        {
            Id = "cs09", Title = "Three types in one project; full blocks column",
            Purpose = "Types A 600, B 900, C 1200; 5 revisions, 6 references, 6 project notes, a long project name.",
            Project = new PileProject(Prefs(keyPlan: KeyPlanPiles.Project),
                new[]
                {
                    new PileTypeRow(0, "A", 600, null, 10000, null), new PileTypeRow(1, "B", 900, null, 15000, null),
                    new PileTypeRow(2, "C", 1200, null, 20000, null),
                },
                new[]
                {
                    new LongitudinalZoneRow(0, "A", 0, 10000, 8, 16), new LongitudinalZoneRow(1, "B", 0, 15000, 12, 20),
                    new LongitudinalZoneRow(2, "C", 0, 12000, 18, 25), new LongitudinalZoneRow(3, "C", 12000, 20000, 12, 25),
                },
                new[]
                {
                    new SpiralZoneRow(0, "A", 0, 10000, 10, 150), new SpiralZoneRow(1, "B", 0, 15000, 10, 150),
                    new SpiralZoneRow(2, "C", 0, 4000, 12, 100), new SpiralZoneRow(3, "C", 4000, 20000, 12, 150),
                },
                new[]
                {
                    new RingZoneRow(0, "A", 0, 10000, 16, 2500), new RingZoneRow(1, "B", 0, 15000, 16, 2500),
                    new RingZoneRow(2, "C", 0, 20000, 20, 2000),
                },
                Grid("A-", "A", 8, 4, 0, 0, -1.2, -11.275, "PC-A", step: 1.8)
                    .Concat(Grid("B-", "B", 8, 4, 20, 0, -1.5, -16.575, "PC-B", step: 2.7, first: 8))
                    .Concat(Grid("C-", "C", 8, 4, 40, 0, -2.0, -22.075, "PC-C", first: 16)),
                new[] { new PileCapRow(0, "PC-A", 900), new PileCapRow(1, "PC-B", 1200), new PileCapRow(2, "PC-C", 1500) }),
            Title_ = new TitleBlock("[Legal owner of a long-named development company]",
                                    "RebarX case studies (#1513): a mixed-use development with a long name, phase 2, foundations package",
                                    "[Client]", "AB", "CD", "EF", TitleBlock.DefaultStatus, "RX-CS", null),
            ProjectNotes = new[]
            {
                "CONCRETE C35/45, MAXIMUM AGGREGATE 20 mm, SLUMP 180-220 mm, PLACED BY TREMIE.",
                "PILES ARE BORED UNDER BENTONITE SUPPORT FLUID.",
                "SPACERS: ROLLERS OF CONCRETE OR PLASTIC, AS THE SPECIFICATION.",
                "CAGES ARE LIFTED AT THE STIFFENER RINGS ONLY.",
                "TOLERANCES AS THE PROJECT SPECIFICATION.",
                "REFER TO THE PILING LAYOUT FOR PILE POSITIONS.",
            },
            Revisions = new[]
            {
                new Revision(0, "A", "2026-10-01", "FOR COMMENT", "AB", "CD", "EF"),
                new Revision(1, "B", "2026-10-20", "COMMENTS INCORPORATED", "AB", "CD", "EF"),
                new Revision(2, "C", "2026-11-10", "CAP LEVELS REVISED", "AB", "CD", "EF"),
                new Revision(3, "D", "2026-12-01", "BAR SIZES REVISED", "AB", "CD", "EF"),
                new Revision(4, "E", "2026-12-22", "FOR APPROVAL", "AB", "CD", "EF"),
            },
            References = new[]
            {
                new Reference(0, "DRAWING", "[Piling layout]"), new Reference(1, "DRAWING", "[Pile cap details]"),
                new Reference(2, "REPORT", "[Soil investigation report]"), new Reference(3, "SPEC", "[Piling specification]"),
                new Reference(4, "CALC", "[Pile design calculation]"), new Reference(5, "RFI", "[RFI-012 cap levels]"),
            },
        };

        // CS-10: head confinement: a 75 mm spiral pitch over the top 3 m (63 mm clear between turns, under the 127 mm of
        // AASHTO 5.12.9.5.2 and GEC 10 6.4, within ACI 318-25 25.7.3.1's 25 to 75 mm for a spiral), 150 mm below.
        yield return new Case
        {
            Id = "cs10", Title = "Tight spiral at the head (confinement zone)",
            Purpose = "D 1000, cage 15 m, 16 H25, spiral H12 at 75 over 3 m (63 mm clear) then 150.",
            Project = new PileProject(Prefs(),
                new[] { new PileTypeRow(0, "Q1", 1000, 75, 15000, null) },
                new[] { new LongitudinalZoneRow(0, "Q1", 0, 15000, 16, 25) },
                new[] { new SpiralZoneRow(0, "Q1", 0, 3000, 12, 75), new SpiralZoneRow(1, "Q1", 3000, 15000, 12, 150) },
                new[] { new RingZoneRow(0, "Q1", 0, 15000, 20, 2000) },
                Grid("Q1-", "Q1", 4, 4, 900, 900, -1.6, -16.675, "PC-Q", step: 3.0),
                new[] { new PileCapRow(0, "PC-Q", 1200) }),
        };

        // CS-11: an input error: the longitudinal zones end at 15 m in an 18 m cage (Z-01, an Error). The export must refuse
        // the type rather than write a sheet.
        yield return new Case
        {
            Id = "cs11", Title = "Input error: zones do not cover the cage",
            Purpose = "D 900, cage 18 m, longitudinal zones end at 15 m: Z-01 Error; the export must write nothing.",
            Project = new PileProject(Prefs(),
                new[] { new PileTypeRow(0, "E1", 900, 75, 18000, null) },
                new[] { new LongitudinalZoneRow(0, "E1", 0, 15000, 12, 20) },
                new[] { new SpiralZoneRow(0, "E1", 0, 18000, 10, 150) },
                new[] { new RingZoneRow(0, "E1", 0, 18000, 16, 2500) },
                Grid("E1-", "E1", 2, 2, 10, 10, -1.5, -19.575, "PC-E"),
                new[] { new PileCapRow(0, "PC-E", 1200) }),
        };

        // CS-12: a slender cage: 600 mm and 30 m (L/D = 50), six H20, a typed bottom cover of 0 (the cage reaches the toe).
        yield return new Case
        {
            Id = "cs12", Title = "Slender long cage reaching the toe",
            Purpose = "D 600, cage 30 m (L/D 50), 6 H20, bottom cover typed 0, two stock laps.",
            Project = new PileProject(Prefs(),
                new[] { new PileTypeRow(0, "V1", 600, 75, 30000, null, bottomCover: 0) },
                new[] { new LongitudinalZoneRow(0, "V1", 0, 30000, 6, 20) },
                new[] { new SpiralZoneRow(0, "V1", 0, 30000, 10, 150) },
                new[] { new RingZoneRow(0, "V1", 0, 30000, 16, 3000) },
                Grid("V1-", "V1", 2, 2, 700, 700, -1.0, -31.0, "PC-V", step: 1.8),
                new[] { new PileCapRow(0, "PC-V", 1000) }),
        };

        // CS-13 to CS-16: the middle column's height. Sheet 2 stacks the head/toe row (114.25 mm) and one 1:10 section unit
        // per cut (D/10 + 30.25 mm) in the frame's 574 mm (RebarXSheet2.Layout.Of). A cut is made per distinct mix of
        // longitudinal, spiral and ring zone (PileSections.Cuts), so the usual heavier top and tighter top spiral give three.
        yield return new Case
        {
            Id = "cs13", Title = "Large pile, three section cuts",
            Purpose = "D 1250, cage 20 m, 24 H25 then 12 H25 at 10 m, spiral H12 at 100 over 3 m then 150: three cuts.",
            Project = new PileProject(Prefs(),
                new[] { new PileTypeRow(0, "L2", 1250, 75, 20000, null) },
                new[] { new LongitudinalZoneRow(0, "L2", 0, 10000, 24, 25), new LongitudinalZoneRow(1, "L2", 10000, 20000, 12, 25) },
                new[] { new SpiralZoneRow(0, "L2", 0, 3000, 12, 100), new SpiralZoneRow(1, "L2", 3000, 20000, 12, 150) },
                new[] { new RingZoneRow(0, "L2", 0, 20000, 20, 2500) },
                Grid("L2-", "L2", 2, 2, 3500, 3500, -2.0, -22.075, "PC-L2"),
                new[] { new PileCapRow(0, "PC-L2", 1500) }),
        };

        yield return new Case
        {
            Id = "cs14", Title = "Four section cuts, D 850",
            Purpose = "D 850, cage 18 m, 16 H20 then 8 H20 at 9 m, spiral H10 at 100 to 3 m, 150 to 15 m, 100 to the toe: four cuts.",
            Project = new PileProject(Prefs(),
                new[] { new PileTypeRow(0, "F1", 850, 75, 18000, null) },
                new[] { new LongitudinalZoneRow(0, "F1", 0, 9000, 16, 20), new LongitudinalZoneRow(1, "F1", 9000, 18000, 8, 20) },
                new[] { new SpiralZoneRow(0, "F1", 0, 3000, 10, 100), new SpiralZoneRow(1, "F1", 3000, 15000, 10, 150),
                        new SpiralZoneRow(2, "F1", 15000, 18000, 10, 100) },
                new[] { new RingZoneRow(0, "F1", 0, 18000, 16, 2500) },
                Grid("F1-", "F1", 2, 2, 2500, 2500, -1.5, -19.575, "PC-F1"),
                new[] { new PileCapRow(0, "PC-F1", 1200) }),
        };

        yield return new Case
        {
            Id = "cs15", Title = "Four section cuts, D 800",
            Purpose = "As CS-14 at D 800: four cuts, just inside the middle column.",
            Project = new PileProject(Prefs(),
                new[] { new PileTypeRow(0, "F2", 800, 75, 18000, null) },
                new[] { new LongitudinalZoneRow(0, "F2", 0, 9000, 16, 20), new LongitudinalZoneRow(1, "F2", 9000, 18000, 8, 20) },
                new[] { new SpiralZoneRow(0, "F2", 0, 3000, 10, 100), new SpiralZoneRow(1, "F2", 3000, 15000, 10, 150),
                        new SpiralZoneRow(2, "F2", 15000, 18000, 10, 100) },
                new[] { new RingZoneRow(0, "F2", 0, 18000, 16, 2500) },
                Grid("F2-", "F2", 2, 2, 2500, 2500, -1.5, -19.575, "PC-F2"),
                new[] { new PileCapRow(0, "PC-F2", 1200) }),
        };

        yield return new Case
        {
            Id = "cs16", Title = "Large pile, two section cuts",
            Purpose = "D 1800 as CS-03 with one longitudinal zone: two cuts, which the middle column holds.",
            Project = new PileProject(Prefs(cover: 100),
                new[] { new PileTypeRow(0, "L3", 1800, 100, 25000, null) },
                new[] { new LongitudinalZoneRow(0, "L3", 0, 25000, 28, 32) },
                new[] { new SpiralZoneRow(0, "L3", 0, 6000, 16, 150), new SpiralZoneRow(1, "L3", 6000, 25000, 12, 200) },
                new[] { new RingZoneRow(0, "L3", 0, 25000, 25, 2500) },
                Grid("L3-", "L3", 2, 1, 5000, 5000, -2.0, -27.075, "PC-L3"),
                new[] { new PileCapRow(0, "PC-L3", 2500) }),
        };
    }
}

/// <summary>A small JSON writer: strings, numbers (NaN and infinities as null), booleans, null, maps and lists.</summary>
internal static class Json
{
    public static string Write(object value)
    {
        var sb = new StringBuilder();
        Write(sb, value);
        return sb.ToString();
    }

    private static void Write(StringBuilder sb, object v)
    {
        switch (v)
        {
            case null: sb.Append("null"); return;
            case string s: Quote(sb, s); return;
            case bool b: sb.Append(b ? "true" : "false"); return;
            case double d: sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "null" : d.ToString("R", CultureInfo.InvariantCulture)); return;
            case float f: Write(sb, (double)f); return;
            case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); return;
            case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); return;
            case IDictionary<string, object> m:
                sb.Append('{');
                bool first = true;
                foreach (var kv in m)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    Quote(sb, kv.Key);
                    sb.Append(':');
                    Write(sb, kv.Value);
                }
                sb.Append('}');
                return;
            case IDictionary<string, string> ms: Write(sb, ms.ToDictionary(kv => kv.Key, kv => (object)kv.Value)); return;
            case IEnumerable e:
                sb.Append('[');
                bool f1 = true;
                foreach (object x in e)
                {
                    if (!f1) sb.Append(',');
                    f1 = false;
                    Write(sb, x);
                }
                sb.Append(']');
                return;
            default: Quote(sb, Convert.ToString(v, CultureInfo.InvariantCulture)); return;
        }
    }

    private static void Quote(StringBuilder sb, string s)
    {
        sb.Append('"');
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
    }
}
