using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

// #1521's page: sheet 2's middle column under each option, for the cases of #1513 that main refuses (CS-13, CS-14,
// CS-03) and two it draws (CS-02, CS-16).
//
// Every scene is main's: ElevationScene, MainBarsScene, SectionScene and DetailsScene, placed by main's Placed and
// checked by main's Check. Only the middle column's places are this harness's: Column below is Layout.Of
// (RebarXSheet2.cs:645-727) with the three things an option changes: the sections' ratio, whether the head/toe row is
// reserved, and how many columns the sections flow into. Every constant is read from main's assembly. Before any option
// is drawn, Column at main's own setting must give the boxes RebarXSheet2.Of gives for CS-02 and CS-16, and the stack
// height Of's refusal states for the others; the harness stops if it does not.
//
// The details are drawn at 1:10 in every option: DetailsScene sizes them in paper mm at RebarXSheet2.SectionRatio
// (DetailsScene.Mm), so main's code has no other scale for them.
//
// Usage: Options1521 <out folder>
internal static class Program
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly Type S2 = typeof(RebarXSheet2);
    private static readonly Type DetailsT = S2.Assembly.GetType("mbi.rebarx.ui.drawing.DetailsScene", true);
    private static readonly Type MainBarsT = S2.Assembly.GetType("mbi.rebarx.ui.drawing.MainBarsScene", true);
    private static readonly Type LayoutT = S2.GetNestedType("Layout", BindingFlags.NonPublic);

    private static double K(string name) => Convert.ToDouble(S2.GetField(name, Any).GetValue(null), CultureInfo.InvariantCulture);

    private static readonly double Margin = K("Margin"), MainBarsLeft = K("MainBarsLeft"), MainBarsGap = K("MainBarsGap"),
        ElevationLeft = K("ElevationLeft"), ElevationAxis = K("ElevationAxis"), Room = K("Room"), RoomTop = K("RoomTop"),
        ElevationWidth = K("ElevationWidth"), MiddleGap = K("MiddleGap"), HeadWidth = K("HeadWidth"), HeadHeight = K("HeadHeight"),
        ToeWidth = K("ToeWidth"), ToeHeight = K("ToeHeight"), ToeGap = K("ToeGap"), RowHeight = K("RowHeight"),
        UnitEdge = K("UnitEdge"), UnitLeft = K("UnitLeft"), UnitTop = K("UnitTop"), UnitLead = K("UnitLead"),
        UnitUnder = K("UnitUnder"), UnitTextHeight = K("UnitTextHeight"), CallOutRoom = K("CallOutRoom"),
        StackGap = K("StackGap"), DetailsGap = K("DetailsGap"), DetailsMore = K("DetailsMore"), DetailsRoom = K("DetailsRoom"),
        SectionRatio = K("SectionRatio");

    // Option A's second scale: the next of ISO 5455's series after 1:10, as #736 cites the series for the key plan.
    private const double CoarserRatio = 20;

    private static readonly string[] Wanted = { "cs13", "cs14", "cs03", "cs02", "cs16" };

    private static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : "out";
        Directory.CreateDirectory(outDir);
        var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        // #1513's cases, from its harness's own Cases.All().
        Assembly cases = Assembly.Load("Harness");
        var all = ((IEnumerable)cases.GetType("Cases", true).GetMethod("All", Any).Invoke(null, null)).Cast<object>()
                  .ToDictionary(c => (string)Field(c, "Id"));

        var facts = new Dictionary<string, object>
        {
            ["constants"] = Map("margin", Margin, "row", RowHeight, "head_width", HeadWidth, "toe_width", ToeWidth, "toe_gap", ToeGap,
                                "stack_gap", StackGap, "unit_edge", UnitEdge, "unit_left", UnitLeft, "unit_top", UnitTop,
                                "unit_lead", UnitLead, "unit_under", UnitUnder, "unit_text", UnitTextHeight, "call_out", CallOutRoom,
                                "details_gap", DetailsGap, "details_more", DetailsMore, "details_room", DetailsRoom,
                                "section_ratio", SectionRatio, "coarser_ratio", CoarserRatio,
                                "unit_rest", UnitEdge + UnitTop + UnitUnder + 1.5 * UnitTextHeight + UnitEdge,
                                "unit_side", 2 * UnitEdge + UnitLeft + UnitLead + CallOutRoom,
                                "inside_height", SheetFrame.Inside(SheetSize.A1, Margin).Height,
                                "blocks_left", RebarXSheet2.BlocksColumn.MinX),
        };
        var list = new List<object>();
        foreach (string id in Wanted)
        {
            Console.WriteLine(id);
            list.Add(Run(all[id], font, outDir));
        }
        facts["cases"] = list;
        facts["limits"] = Limits(list);
        File.WriteAllText(Path.Combine(outDir, "facts.json"), Json(facts), new UTF8Encoding(false));
        Console.WriteLine("ok");
        return 0;
    }

    // ---- one case -----------------------------------------------------------------------------------------------------

    private sealed class Common
    {
        public PileTypeSchedule Type;
        public IReadOnlyList<SectionCut> Cuts;
        public IList Assigned;                 // Assign(cuts): each cut's details
        public double MiddleX, H;
        public Bounds Inside, Elevation, MainBars;
        public Point2 CutOff;
        public Scene Paper;
        public string Version;
    }

    private static object Run(object c, TrueTypeFont font, string outDir)
    {
        string id = (string)Field(c, "Id");
        var project = (PileProject)Field(c, "Project");
        PileSchedule schedule = PileSchedule.Build(project);
        PileTypeSchedule type = schedule.Types.Single();
        var notes = SheetNotes.Lines(type, project.Preferences, (IReadOnlyList<string>)Field(c, "ProjectNotes"));
        var title = (TitleBlock)Field(c, "Title_");
        var parties = (IReadOnlyList<Party>)Field(c, "Parties");
        var revisions = (IReadOnlyList<Revision>)Field(c, "Revisions");
        var references = (IReadOnlyList<Reference>)Field(c, "References");

        // Main's own answer.
        Sheet main = null;
        string refused = null;
        try { main = RebarXSheet2.Of(type, title, notes, parties, revisions, references, schedule.KeyPlan(type), 3, id); }
        catch (InvalidOperationException e) { refused = e.Message; }

        var k = new Common { Type = type, Version = id };
        k.Cuts = (IReadOnlyList<SectionCut>)Call(typeof(PileSections), "CutsOf", type);
        k.Assigned = (IList)Call(S2, "Assign", k.Cuts);
        SheetSize size = SheetSize.A1;
        k.H = size.Height;
        k.Inside = SheetFrame.Inside(size, Margin);
        double mainBarsRight = (double)Call(LayoutT, "MainBarsRight", type);
        double elevationX = mainBarsRight + MainBarsGap - ElevationLeft;
        k.MiddleX = elevationX + ElevationWidth + MiddleGap;
        k.MainBars = new Bounds(k.Inside.MinX, k.Inside.MinY, mainBarsRight + MainBarsGap / 2, k.Inside.MaxY);
        k.Elevation = new Bounds(mainBarsRight + MainBarsGap / 2, k.Inside.MinY, k.MiddleX - MiddleGap / 2, k.Inside.MaxY);
        k.CutOff = new Point2(elevationX + ElevationAxis, k.H - (Margin + RoomTop + Room - (double)Call(S2, "CageHeight", type)));
        k.Paper = (Scene)Call(S2, "Paper", type, title, notes, parties, revisions, references, schedule.KeyPlan(type), 3, id, size);

        // Main's rule, through this harness's Column: it must give what Of gives.
        Result today = Today(k);
        if (main != null)
        {
            if (!today.Drawn) throw new InvalidOperationException(id + ": Of draws the type and the harness's column refuses it");
            Sheet mine = Compose(k, today.Sheets[0], true, k.Paper);
            Same(id, main, mine);
        }
        else
        {
            double said = double.Parse(Regex.Match(refused, @"need ([\d.]+) mm").Groups[1].Value, CultureInfo.InvariantCulture);
            if (today.Drawn || Math.Abs(Math.Round(today.Tried, 2) - said) > 1e-9)
                throw new InvalidOperationException(id + ": the harness's column says " + today.Tried + " mm and Of says " + said);
        }

        var options = new Dictionary<string, object> { ["today"] = Facts(k, today, null, font, outDir, id + "-today") };
        options["A"] = Facts(k, today.Drawn ? today : OptionA(k), today, font, outDir, id + "-A");
        options["B"] = Facts(k, today.Drawn ? today : OptionB(k), today, font, outDir, id + "-B");
        options["C"] = Facts(k, OptionC(k), today, font, outDir, id + "-C");
        options["D"] = Facts(k, today.Drawn ? today : OptionD(k), today, font, outDir, id + "-D");

        // The details' width is the largest A of a spiral or ring at 1:10 and DetailsMore (Layout.Of :715-716); the page's
        // limits take that A as the spiral's outside diameter, D - 2 x cover, which is checked here on every case.
        double largestA = type.Bars.Where(b => b.Role != BarRole.Longitudinal && b.A.HasValue).Select(b => b.A.Value).DefaultIfEmpty(0).Max();
        if (Math.Abs(largestA - (type.Row.Diameter - 2 * Cover(type))) > 1e-9)
            throw new InvalidOperationException(id + ": the largest A is " + largestA + ", not D - 2 x cover");
        double detailsWidth = largestA / SectionRatio + DetailsMore;
        Func<double, double> wide = ratio => 2 * UnitEdge + UnitLeft + type.Row.Diameter / ratio + UnitLead + CallOutRoom + DetailsGap + detailsWidth;

        return Map("id", id, "mark", type.Mark, "diameter", type.Row.Diameter, "cage", type.Row.CageLength, "cover", Cover(type),
                   "largest_a", largestA, "details_width", detailsWidth, "wide_10", wide(SectionRatio), "wide_20", wide(CoarserRatio),
                   "two_wide", 2 * (2 * UnitEdge + UnitLeft + type.Row.Diameter / SectionRatio + UnitLead + CallOutRoom) + DetailsGap,
                   "cuts", k.Cuts.Count, "cut_letters", k.Cuts.Select(x => x.Letter.ToString()).ToList(),
                   "details_assigned", Enumerable.Range(0, k.Cuts.Count).Count(i => Count(k.Assigned[i]) > 0),
                   "middle_x", k.MiddleX, "middle_width", RebarXSheet2.BlocksColumn.MinX - k.MiddleX,
                   "refused", refused, "details_left_out", main == null ? null : RebarXSheet2.DetailsLeftOut(type),
                   "options", options);
    }

    // ---- the rules ----------------------------------------------------------------------------------------------------

    private sealed class Result
    {
        public bool Drawn;
        public string Step;                     // which step of the rule drew it, or why nothing was drawn
        public double Tried;                    // the last stack tried, when nothing was drawn
        public List<Column> Sheets = new List<Column>();
    }

    private static Result Drawn(string step, params Column[] sheets) => new Result { Drawn = true, Step = step, Sheets = sheets.ToList() };

    // Main's rule (Layout.Of): 1:10 with the details; 1:10 without them; refused.
    private static Result Today(Common k)
    {
        Column c = Place(k, All(k), SectionRatio, true, 1, true);
        if (Fits(k, c)) return Drawn("1:10 with its details", c);
        Column bare = Place(k, All(k), SectionRatio, true, 1, false);
        if (Fits(k, bare)) return Drawn("1:10, the details left out", bare);
        return new Result { Step = "refused: " + Why(k, bare), Tried = bare.Stack };
    }

    // A: as main, then the sections at 1:20 with their details; then at 1:20 without them; refused.
    private static Result OptionA(Common k)
    {
        Column c = Place(k, All(k), CoarserRatio, true, 1, true);
        if (Fits(k, c)) return Drawn("1:20 with its details", c);
        Column bare = Place(k, All(k), CoarserRatio, true, 1, false);
        if (Fits(k, bare)) return Drawn("1:20, the details left out", bare);
        return new Result { Step = "refused at 1:20: " + Why(k, bare), Tried = bare.Stack };
    }

    // B: as main, then the sections at 1:10 in two columns, the second where the details stood; the details left out.
    private static Result OptionB(Common k)
    {
        Column c = Place(k, All(k), SectionRatio, true, 2, false);
        if (Fits(k, c)) return Drawn("1:10 in two columns, the details left out", c);
        return new Result { Step = "refused: two columns " + Why(k, c), Tried = c.Stack };
    }

    // C: the head/toe row is reserved only when a head or toe detail is drawn, which no type has today (#1359, #1411).
    private static Result OptionC(Common k)
    {
        Column c = Place(k, All(k), SectionRatio, false, 1, true);
        if (Fits(k, c)) return Drawn("1:10 with its details, no head/toe row", c);
        Column bare = Place(k, All(k), SectionRatio, false, 1, false);
        if (Fits(k, bare)) return Drawn("1:10, no head/toe row, the details left out", bare);
        return new Result { Step = "refused without the row: " + Why(k, bare), Tried = bare.Stack };
    }

    // D: as main, then sheet 2 holds the row and as many sections, with their details, as fit; the rest go on a further
    // sheet at the same place.
    private static Result OptionD(Common k)
    {
        var result = new Result { Drawn = true, Step = "1:10 with its details, on more sheets" };
        int next = 0;
        bool first = true;
        while (next < k.Cuts.Count)
        {
            int take = 0;
            for (int n = k.Cuts.Count - next; n >= 1; n--)
                if (Fits(k, Place(k, Enumerable.Range(next, n), SectionRatio, first, 1, true))) { take = n; break; }
            if (take == 0)
                return new Result { Step = "refused: one section with its details is " + Why(k, Place(k, new[] { next }, SectionRatio, first, 1, true)),
                                    Tried = Place(k, new[] { next }, SectionRatio, first, 1, true).Stack };
            result.Sheets.Add(Place(k, Enumerable.Range(next, take), SectionRatio, first, 1, true));
            next += take;
            first = false;
        }
        return result;
    }

    private static IEnumerable<int> All(Common k) => Enumerable.Range(0, k.Cuts.Count);

    // ---- the middle column ----------------------------------------------------------------------------------------------

    private sealed class Unit
    {
        public int Cut;
        public Bounds Section, DetailsBox;
        public bool HasDetails, Slot;
        public double Height;
    }

    private sealed class Column
    {
        public double Ratio, Stack, UnitWidth, UnitHeight, R;
        public bool Row, Details, First;
        public int Columns;
        public List<Unit> Units = new List<Unit>();
        public List<(string Id, Bounds Box)> Slots = new List<(string, Bounds)>();
    }

    // Layout.Of's middle column (RebarXSheet2.cs:658-725) for the cuts given: the sections at 1:ratio, the head/toe row
    // reserved or not, the sections flowing down `columns` columns (the second where the first's details stood), the
    // details beside their sections or left out. In one column, each cut without details keeps its details slot, as main.
    private static Column Place(Common k, IEnumerable<int> which, double ratio, bool row, int columns, bool details)
    {
        int[] cuts = which.ToArray();
        PileTypeSchedule type = k.Type;
        var c = new Column { Ratio = ratio, Row = row, Columns = columns, Details = details, First = row };
        c.R = type.Row.Diameter / 2 / ratio;
        c.UnitWidth = 2 * UnitEdge + UnitLeft + 2 * c.R + UnitLead + CallOutRoom;
        c.UnitHeight = UnitEdge + UnitTop + 2 * c.R + UnitUnder + 1.5 * UnitTextHeight + UnitEdge;
        var heights = cuts.Select(i => details && Count(k.Assigned[i]) > 0
                                       ? Math.Max(c.UnitHeight, DetailsHeight(type, k.Assigned[i]) + 2 * DetailsRoom)
                                       : c.UnitHeight).ToList();
        int per = (cuts.Length + columns - 1) / columns;
        var stacks = Enumerable.Range(0, columns).Select(n => heights.Skip(n * per).Take(per).ToList()).Where(s => s.Count > 0).ToList();
        double top = row ? RowHeight + StackGap : 0;
        c.Stack = top + stacks.Max(s => s.Sum() + (s.Count - 1) * StackGap);

        double y0 = Margin + (k.Inside.Height - c.Stack) / 2;
        Func<double, double> up = down => k.H - down;
        double x0 = k.MiddleX;
        if (row)
        {
            c.Slots.Add((RebarXSheet2.HeadDetailSlot, new Bounds(x0, up(y0 + RowHeight), x0 + HeadWidth, up(y0 + RowHeight - HeadHeight))));
            c.Slots.Add((RebarXSheet2.ToeDetailSlot, new Bounds(x0 + HeadWidth + ToeGap, up(y0 + RowHeight),
                                                                x0 + HeadWidth + ToeGap + ToeWidth, up(y0 + RowHeight - ToeHeight))));
        }
        double largestA = type.Bars.Where(b => b.Role != BarRole.Longitudinal && b.A.HasValue).Select(b => b.A.Value).DefaultIfEmpty(0).Max();
        double detailsWidth = largestA / SectionRatio + DetailsMore;
        int at = 0;
        for (int n = 0; n < stacks.Count; n++)
        {
            double x = x0 + n * (c.UnitWidth + DetailsGap);
            double y = y0 + top;
            foreach (double u in stacks[n])
            {
                int i = cuts[at++];
                var unit = new Unit { Cut = i, Height = u, HasDetails = details && Count(k.Assigned[i]) > 0 };
                unit.Section = new Bounds(x, up(y + c.UnitHeight), x + c.UnitWidth, up(y));
                double dx = x + c.UnitWidth + DetailsGap;
                unit.DetailsBox = new Bounds(dx, up(y + u), dx + detailsWidth, up(y));
                unit.Slot = columns == 1 && !unit.HasDetails;
                if (unit.Slot) c.Slots.Add((RebarXSheet2.DetailsSlotId(k.Cuts[i]), unit.DetailsBox));
                c.Units.Add(unit);
                y += u + StackGap;
            }
        }
        return c;
    }

    // Fits the frame's height, and main's Check finds no box over another or past the frame.
    private static bool Fits(Common k, Column c) => Why(k, c) == null;

    // Why a column does not fit: "too tall" for the frame, "too wide" when main's Check finds a box over another (the
    // blocks column) or past the frame; null when it fits.
    private static string Why(Common k, Column c)
    {
        if (c.Stack > k.Inside.Height + 1e-6) return "too tall";
        try { Call(S2, "Check", Boxes(k, c, c.First), k.Inside); return null; }
        catch (InvalidOperationException) { return "too wide"; }
        catch (ArgumentException) { return "too wide"; }
    }

    // Every box a sheet keeps, as Layout.Boxes (RebarXSheet2.cs:755-764); a further sheet keeps its title block alone.
    private static List<(string, Bounds)> Boxes(Common k, Column c, bool sheet2)
    {
        var boxes = new List<(string, Bounds)>();
        if (sheet2) { boxes.Add((RebarXSheet2.ElevationId, k.Elevation)); boxes.Add((RebarXSheet2.MainBarsSlot, k.MainBars)); }
        foreach (Unit u in c.Units) boxes.Add((RebarXSheet2.SectionId(k.Cuts[u.Cut]), u.Section));
        foreach (Unit u in c.Units) if (u.HasDetails) boxes.Add((RebarXSheet2.DetailsSlotId(k.Cuts[u.Cut]), u.DetailsBox));
        boxes.AddRange(c.Slots);
        boxes.Add(("blocks", sheet2 ? RebarXSheet2.BlocksColumn : TitleBox(k)));
        return boxes;
    }

    private static Bounds TitleBox(Common k)
        => new Bounds(k.Inside.MaxX - SheetSize.A1.TitleColumnWidth, k.Inside.MinY, k.Inside.MaxX, k.Inside.MinY + SheetBlockContent.TitleBlockHeightMm());

    // ---- the sheets ---------------------------------------------------------------------------------------------------

    // A sheet as Of composes it (RebarXSheet2.cs:353-381): the paper, the elevation and the main bars on sheet 2, then
    // each section at the column's ratio and its details at 1:10.
    private static Sheet Compose(Common k, Column c, bool sheet2, Scene paper)
    {
        PileTypeSchedule type = k.Type;
        var vps = new List<Viewport> { Viewport.PaperSpace(RebarXSheet2.PaperId, paper, SheetSize.A1) };
        if (sheet2)
        {
            double ratio = RebarXSheet2.ElevationRatioOf(type), e = RebarXSheet2.ElevationExaggeration(type);
            double reach = Math.Min(k.CutOff.X - k.Elevation.MinX, k.Elevation.MaxX - k.CutOff.X) * ratio;
            Scene elevation = ElevationScene.Draw(type, k.Version, e, reach);
            vps.Add(Holding(new Viewport(RebarXSheet2.ElevationId, elevation, Placed(k.Elevation, ratio, elevation.VerticalExaggeration, k.CutOff))));
            var bars = (Scene)Call(MainBarsT, "Draw", type, k.Version, e);
            vps.Add(Holding(new Viewport(RebarXSheet2.MainBarsSlot, bars, Placed(k.MainBars, ratio, e, new Point2(MainBarsLeft, k.CutOff.Y)))));
        }
        foreach (Unit u in c.Units)
        {
            SectionCut cut = k.Cuts[u.Cut];
            var axis = new Point2(u.Section.MinX + UnitEdge + UnitLeft + c.R, u.Section.MaxY - (UnitEdge + UnitTop + c.R));
            vps.Add(Holding(new Viewport(RebarXSheet2.SectionId(cut), SectionScene.Draw(type, cut, k.Version), Placed(u.Section, c.Ratio, 1, axis))));
            if (!u.HasDetails) continue;
            object items = k.Assigned[u.Cut];
            Bounds box = u.DetailsBox;
            var origin = new Point2(box.MinX, box.MaxY - (box.Height - DetailsHeight(type, items)) / 2);
            var details = (Scene)Call(DetailsT, "Draw", type, items, k.Version);
            vps.Add(Holding(new Viewport(RebarXSheet2.DetailsSlotId(cut), details, Placed(box, SectionRatio, 1, origin))));
        }
        return new Sheet(SheetSize.A1, vps);
    }

    // A further sheet's paper (option D): the frame, its grid and the title block alone, as #1429's A3 trial drew one.
    private static Scene FurtherPaper(Common k, int n, int of)
    {
        SheetSize size = SheetSize.A1;
        Bounds box = TitleBox(k);
        var block = new SheetBlock("title", null, SheetBlockContent.TitleBlockHeightMm());
        var layers = new List<Layer>
        {
            SheetFrame.Build(size, Margin),
            SheetFrame.BuildGrid(size, Margin),
            SheetBlocks.Frames("sheet.blocks", new List<(SheetBlock, Bounds)> { (block, box) }),
            new Layer("block.title", SheetRoles.Text, SheetBlockContent.TitleBlock(box, "PILE TYPE " + k.Type.Mark + ": REINFORCEMENT DETAILS",
                "SECTIONS CONTINUED FROM SHEET 2 (OPTION D TRIAL)", "AB", "CD", "EF", null, "RX-CS-" + k.Type.Mark + "-02" + (char)('A' + n - 1),
                "AS SHOWN", "2" + (char)('A' + n - 1)), 0),
        };
        return new Scene(new Point2(0, 0), layers, 1, k.Version);
    }

    // ---- main's check of this harness ---------------------------------------------------------------------------------

    private static void Same(string id, Sheet main, Sheet mine)
    {
        var a = main.Viewports.ToList();
        var b = mine.Viewports.ToList();
        if (a.Count != b.Count) throw new InvalidOperationException(id + ": Of draws " + a.Count + " viewports, the harness " + b.Count);
        for (int i = 0; i < a.Count; i++)
        {
            Bounds p = a[i].Paper, q = b[i].Paper;
            double d = new[] { p.MinX - q.MinX, p.MinY - q.MinY, p.MaxX - q.MaxX, p.MaxY - q.MaxY }.Max(Math.Abs);
            if (a[i].Id != b[i].Id || d > 1e-9 || Math.Abs(a[i].Transform.Scale - b[i].Transform.Scale) > 1e-12)
                throw new InvalidOperationException(id + ": viewport " + i + " differs: " + a[i].Id + " and " + b[i].Id + ", " + d + " mm");
        }
        Checked.Add(id + ": " + a.Count + " viewports as Of places them");
    }

    private static readonly List<string> Checked = new List<string>();

    // ---- facts --------------------------------------------------------------------------------------------------------

    private static object Facts(Common k, Result r, Result today, TrueTypeFont font, string outDir, string name)
    {
        var files = new List<string>();
        var sheets = new List<object>();
        bool same = today != null && ReferenceEquals(r, today);
        for (int n = 0; r.Drawn && n < r.Sheets.Count; n++)
        {
            Column c = r.Sheets[n];
            bool sheet2 = n == 0;
            Sheet sheet = Compose(k, c, sheet2, sheet2 ? k.Paper : FurtherPaper(k, n, r.Sheets.Count - 1));
            string file = name + (r.Sheets.Count > 1 ? "-" + (n + 1) : "") + ".pdf";
            if (!same) { File.WriteAllBytes(Path.Combine(outDir, file), SheetPdf.Write(sheet, font)); files.Add(file); }
            sheets.Add(Map("ratio", c.Ratio, "row", c.Row, "columns", c.Columns, "details", c.Details, "stack", c.Stack,
                           "unit_width", c.UnitWidth, "unit_height", c.UnitHeight,
                           "details_drawn", c.Units.Count(u => u.HasDetails),
                           "units", c.Units.Select(u => Map("cut", k.Cuts[u.Cut].Letter.ToString(), "height", u.Height,
                                                            "section", BoxOf(u.Section), "details", u.HasDetails ? BoxOf(u.DetailsBox) : null,
                                                            "slot", u.Slot ? BoxOf(u.DetailsBox) : null)).ToList(),
                           "row_slots", c.Row ? c.Slots.Take(2).Select(s => BoxOf(s.Box)).ToList() : new List<object>(),
                           "viewports", sheet.Viewports.Count()));
        }
        return Map("drawn", r.Drawn, "step", r.Step, "tried", r.Drawn ? (object)null : r.Tried, "same_as_today", same,
                   "files", files, "sheets", sheets);
    }

    // The widest pile each rule draws, by the number of cuts, from the constants alone: the sections' units only (the
    // details left out, as each rule's last step leaves them), in the frame's height; B also in the middle column's width,
    // taken from the case given.
    private static object Limits(List<object> cases)
    {
        double h = SheetFrame.Inside(SheetSize.A1, Margin).Height;
        double rest = UnitEdge + UnitTop + UnitUnder + 1.5 * UnitTextHeight + UnitEdge;
        double side = 2 * UnitEdge + UnitLeft + UnitLead + CallOutRoom;
        var cs13 = (Dictionary<string, object>)cases.Single(x => (string)((Dictionary<string, object>)x)["id"] == "cs13");
        double w = (double)cs13["middle_width"], cover = (double)cs13["cover"];
        // The widest pile whose section, its details slot beside it (A = D - 2 x cover at 1:10), fits the column's width:
        // D/ratio + side + DetailsGap + (D - 2 cover)/10 + DetailsMore <= w.
        Func<double, double> wide = ratio => (w - side - DetailsGap - DetailsMore + 2 * cover / SectionRatio) / (1 / ratio + 1 / SectionRatio);
        double w10 = wide(SectionRatio), w20 = wide(CoarserRatio);
        var rows = new List<object>();
        for (int n = 1; n <= 5; n++)
        {
            double today = Math.Min(w10, SectionRatio * ((h - RowHeight - n * StackGap) / n - rest));
            double a = Math.Min(w20, CoarserRatio * ((h - RowHeight - n * StackGap) / n - rest));
            int lines = (n + 1) / 2;
            double bTall = SectionRatio * ((h - RowHeight - lines * StackGap) / lines - rest);
            double bWide = SectionRatio * ((w - DetailsGap) / 2 - side);
            double b = n == 1 ? today : Math.Min(bTall, bWide);
            double c = Math.Min(w10, SectionRatio * ((h - (n - 1) * StackGap) / n - rest));
            rows.Add(Map("cuts", n, "today", today, "A", Math.Max(today, a), "B", Math.Max(today, b), "C", c, "D", w10));
        }
        return Map("width_from", "cs13", "middle_width", w, "cover", cover, "wide_10", w10, "wide_20", w20, "rows", rows, "checked", Checked);
    }

    // ---- reflection and JSON ------------------------------------------------------------------------------------------

    private static object Field(object o, string name) => o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(o);

    private static object Call(Type t, string name, params object[] args)
    {
        MethodInfo m = t.GetMethods(Any).Single(x => x.Name == name && x.GetParameters().Length == args.Length);
        try { return m.Invoke(null, args); }
        catch (TargetInvocationException e) { throw e.InnerException; }
    }

    private static int Count(object items) => ((ICollection)items).Count;
    private static double Cover(PileTypeSchedule type) => type.Cover;
    private static double DetailsHeight(PileTypeSchedule type, object items) => (double)Call(DetailsT, "Height", type, items);
    private static Viewport Holding(Viewport v) => (Viewport)Call(S2, "Holding", v);
    private static PaperTransform Placed(Bounds paper, double ratio, double exaggeration, Point2 origin)
        => (PaperTransform)Call(S2, "Placed", paper, ratio, exaggeration, origin);
    private static List<object> BoxOf(Bounds b) => new List<object> { b.MinX, b.MinY, b.MaxX, b.MaxY };

    private static Dictionary<string, object> Map(params object[] kv)
    {
        var d = new Dictionary<string, object>();
        for (int i = 0; i < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
        return d;
    }

    private static string Json(object v)
    {
        switch (v)
        {
            case null: return "null";
            case string s: return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "") + "\"";
            case bool b: return b ? "true" : "false";
            case double d: return double.IsNaN(d) || double.IsInfinity(d) ? "null" : d.ToString("R", CultureInfo.InvariantCulture);
            case int i: return i.ToString(CultureInfo.InvariantCulture);
            case IDictionary m: return "{" + string.Join(",", m.Keys.Cast<string>().Select(x => Json(x) + ":" + Json(m[x]))) + "}";
            case IEnumerable e: return "[" + string.Join(",", e.Cast<object>().Select(Json)) + "]";
            default: return Json(Convert.ToString(v, CultureInfo.InvariantCulture));
        }
    }
}
