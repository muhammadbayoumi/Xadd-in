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

// #1521's four points, after the owner's answer of 2026-12-22 (A, the details at the sections' scale, and a sheet of
// sections only past three cuts). For each of #1513's cases it places every view of the pile type on its sheets under
// each option, at its scale, composes the sheets from main's own scenes and writes them as PDFs.
//
// Every scene is main's: ElevationScene, MainBarsScene, SectionScene and DetailsScene, placed by main's Placed, held by
// main's Holding and checked by main's Check. Only the places are this harness's. Place below is Layout.Of
// (RebarXSheet2.cs:652-733) with the sections' ratio, the details' ratio, the head/toe row and the columns as inputs.
// Before anything else is drawn, Place at main's own setting must give the boxes RebarXSheet2.Of gives for the cases it
// draws (CS-02, CS-15), and the height its refusal states for the others; the harness stops if it does not.
//
// The details at 1:20 are main's DetailsScene placed plainly at 1:20: the scene lays out its offsets in paper mm at 1:10
// (DetailsScene.Mm) and its texts in paper mm (SizeUnit.Paper), so the offsets halve and the texts do not. The page counts
// the texts that then overlap; main has no other way to draw the details at 1:20.
//
// The sections sheet is the frame, its grid and the title block alone (as #1429's A3 trial drew a further sheet). Its
// views fill columns from the top, left to right, in the room left of the title block's column (#788's sheet 3 keeps that
// column clear), with main's gaps, and the group is centred as Layout.Of centres its stack.
//
// Usage: Points1521 <out folder>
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

    // A's second scale: the next of ISO 5455's series after 1:10, as #736 cites the series for the key plan.
    private const double CoarserRatio = 20;

    // The owner's answer: past three cuts, a sheet of sections only.
    private const int MostOnSheet2 = 3;

    private static readonly string[] Wanted = { "cs02", "cs15", "cs13", "cs03", "cs14" };

    private static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : "out";
        Directory.CreateDirectory(outDir);
        var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
        Assembly cases = Assembly.Load("Harness");
        var all = ((IEnumerable)cases.GetType("Cases", true).GetMethod("All", Any).Invoke(null, null)).Cast<object>()
                  .ToDictionary(c => (string)Field(c, "Id"));
        var facts = new Dictionary<string, object>
        {
            ["constants"] = Map("row", RowHeight, "stack_gap", StackGap, "details_gap", DetailsGap, "details_more", DetailsMore,
                                "details_room", DetailsRoom, "section_ratio", SectionRatio, "coarser_ratio", CoarserRatio,
                                "most_on_sheet2", MostOnSheet2, "inside_height", SheetFrame.Inside(SheetSize.A1, Margin).Height,
                                "blocks_left", RebarXSheet2.BlocksColumn.MinX, "margin", Margin,
                                "sheet_width", SheetSize.A1.Width, "sheet_height", SheetSize.A1.Height,
                                "title_box", BoxOf(TitleBox(SheetFrame.Inside(SheetSize.A1, Margin)))),
        };
        var list = new List<object>();
        foreach (string id in Wanted)
        {
            Console.WriteLine(id);
            list.Add(Run(all[id], font, outDir));
        }
        facts["cases"] = list;
        facts["checked"] = Checked;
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
        public string Version;
        public TitleBlock Title;
        public IReadOnlyList<string> Notes;
        public IReadOnlyList<Party> Parties;
        public IReadOnlyList<Revision> Revisions;
        public IReadOnlyList<Reference> References;
        public IReadOnlyList<KeyPlanPile> KeyPlan;
    }

    private static object Run(object c, TrueTypeFont font, string outDir)
    {
        string id = (string)Field(c, "Id");
        var project = (PileProject)Field(c, "Project");
        PileSchedule schedule = PileSchedule.Build(project);
        PileTypeSchedule type = schedule.Types.Single();
        var k = new Common
        {
            Type = type, Version = id, Title = (TitleBlock)Field(c, "Title_"),
            Notes = SheetNotes.Lines(type, project.Preferences, (IReadOnlyList<string>)Field(c, "ProjectNotes")),
            Parties = (IReadOnlyList<Party>)Field(c, "Parties"), Revisions = (IReadOnlyList<Revision>)Field(c, "Revisions"),
            References = (IReadOnlyList<Reference>)Field(c, "References"), KeyPlan = schedule.KeyPlan(type),
        };

        // Main's own answer.
        Sheet main = null;
        string refused = null;
        try { main = RebarXSheet2.Of(type, k.Title, k.Notes, k.Parties, k.Revisions, k.References, k.KeyPlan, 3, id); }
        catch (InvalidOperationException e) { refused = e.Message; }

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

        // Main's rule, through this harness's Place: it must give what Of gives.
        int[] every = Enumerable.Range(0, k.Cuts.Count).ToArray();
        (Column today, string todayStep) = Sheet2(k, every, false);
        if (main != null)
        {
            if (today == null) throw new InvalidOperationException(id + ": Of draws the type and the harness's column refuses it");
            Same(id, main, Compose(k, today, true, Paper(k, 3)));
        }
        else
        {
            double said = double.Parse(Regex.Match(refused, @"need ([\d.]+) mm").Groups[1].Value, CultureInfo.InvariantCulture);
            Column tried = Place(k, every, SectionRatio, true, false, SectionRatio);
            if (today != null || Math.Abs(Math.Round(tried.Stack, 2) - said) > 1e-9)
                throw new InvalidOperationException(id + ": the harness's column says " + tried.Stack + " mm and Of says " + said);
            Checked.Add(id + ": refused, " + said.ToString("0.##", CultureInfo.InvariantCulture) + " mm as Of states it");
        }

        // The options. Each holds the other points at their recommended choice: d1 (a sections sheet past three cuts),
        // c1 (no section left on sheet 2), a1 (the details beside their sections, both at 1:10), b1 (sheet 3).
        var plans = new Dictionary<string, Plan>();
        if (main != null && k.Cuts.Count <= MostOnSheet2) plans["today"] = Sheet2Plan(k, today, todayStep);
        if (k.Cuts.Count <= MostOnSheet2)
        {
            (Column col, string step) = Sheet2(k, every, true);
            plans["rec"] = col == null ? Refused(step) : Sheet2Plan(k, col, step);
        }
        else
        {
            if (main != null) plans["today"] = Sheet2Plan(k, today, todayStep);
            plans["rec"] = WithSectionsSheet(k, Place(k, new int[0], SectionRatio, true, false, SectionRatio),
                                             PlaceSheet(k, every, SectionRatio, true, SectionRatio), "b1", "1:10, on a sections sheet");
            plans["a2"] = WithSectionsSheet(k, Place(k, new int[0], SectionRatio, true, false, SectionRatio),
                                            PlaceSheet(k, every, CoarserRatio, true, CoarserRatio), "b1", "1:20, on a sections sheet");
            plans["a3"] = WithSectionsSheet(k, PlaceDetailsOnly(k, every), PlaceSheet(k, every, SectionRatio, false, SectionRatio), "b1",
                                            "1:10, the sections on a sections sheet, the details on sheet 2");
            plans["b2"] = WithSectionsSheet(k, Place(k, new int[0], SectionRatio, true, false, SectionRatio),
                                            PlaceSheet(k, every, SectionRatio, true, SectionRatio), "b2", "as b1, numbered 2A");
            plans["b3"] = WithSectionsSheet(k, Place(k, new int[0], SectionRatio, true, false, SectionRatio),
                                            PlaceSheet(k, every, SectionRatio, true, SectionRatio), "b3", "as b1, numbered 2.1");
            int[] first = every.Take(MostOnSheet2).ToArray(), rest = every.Skip(MostOnSheet2).ToArray();
            (Column kept, string keptStep) = Sheet2(k, first, true);
            plans["c2"] = kept == null ? Refused(keptStep)
                        : WithSectionsSheet(k, kept, PlaceSheet(k, rest, SectionRatio, true, SectionRatio), "b1",
                                            "the first " + MostOnSheet2 + " on sheet 2 (" + keptStep + "), the rest on a sections sheet");
            (Column only, string onlyStep) = Sheet2(k, every, true);
            plans["d2"] = only != null ? Sheet2Plan(k, only, onlyStep) : plans["rec"];
        }

        var results = new Dictionary<string, object>();
        foreach (KeyValuePair<string, Plan> p in plans) results[p.Key] = Facts(k, p.Value, font, outDir, id + "-" + p.Key);

        double largestA = LargestA(type);
        if (Math.Abs(largestA - (type.Row.Diameter - 2 * type.Cover)) > 1e-9)
            throw new InvalidOperationException(id + ": the largest A is " + largestA + ", not D - 2 x cover");
        return Map("id", id, "mark", type.Mark, "diameter", type.Row.Diameter, "cage", type.Row.CageLength, "cover", type.Cover,
                   "piles", type.Piles, "cuts", k.Cuts.Count, "cut_letters", k.Cuts.Select(x => x.Letter.ToString()).ToList(),
                   "details_assigned", Enumerable.Range(0, k.Cuts.Count).Count(i => Count(k.Assigned[i]) > 0),
                   "details_height_10", Enumerable.Range(0, k.Cuts.Count).Select(i => Count(k.Assigned[i]) > 0 ? (object)DetailsHeight(type, k.Assigned[i]) : null).ToList(),
                   "middle_x", k.MiddleX, "middle_width", RebarXSheet2.BlocksColumn.MinX - k.MiddleX,
                   "elevation_ratio", RebarXSheet2.ElevationRatioOf(type), "refused", refused,
                   "details_left_out", main == null ? null : RebarXSheet2.DetailsLeftOut(type), "plans", results);
    }

    // ---- the rules ----------------------------------------------------------------------------------------------------

    private sealed class SheetPlan
    {
        public bool Sheet2;
        public string Paper;                    // "main" for sheet 2, else the sections sheet's numbering: b1, b2 or b3
        public int Sheets;                      // the set's sheets, as sheet 2's title block counts them
        public Column Column;
    }

    private sealed class Plan
    {
        public bool Drawn;
        public string Step;
        public List<SheetPlan> Sheets = new List<SheetPlan>();
    }

    private static Plan Refused(string step) => new Plan { Drawn = false, Step = step };

    private static Plan Sheet2Plan(Common k, Column c, string step)
        => new Plan { Drawn = true, Step = step, Sheets = { new SheetPlan { Sheet2 = true, Paper = "main", Sheets = 3, Column = c } } };

    private static Plan WithSectionsSheet(Common k, Column sheet2, Column sections, string numbering, string step)
    {
        if (Why(k, sheet2, true) != null) return Refused("sheet 2 " + Why(k, sheet2, true));
        if (Why(k, sections, false) != null) return Refused("the sections sheet is " + Why(k, sections, false));
        return new Plan
        {
            Drawn = true, Step = step,
            Sheets =
            {
                new SheetPlan { Sheet2 = true, Paper = "main", Sheets = 4, Column = sheet2 },
                new SheetPlan { Sheet2 = false, Paper = numbering, Sheets = 4, Column = sections },
            },
        };
    }

    // Sheet 2's middle column for the cuts given. Main's rule (Layout.Of): 1:10 with the details; 1:10 without them. With
    // `a`, then the owner's A: 1:20 with the details at 1:20; 1:20 without them. Null when nothing fits.
    private static (Column, string) Sheet2(Common k, int[] cuts, bool a)
    {
        Column c = Place(k, cuts, SectionRatio, true, true, SectionRatio);
        if (Fits(k, c, true)) return (c, "1:10 with its details");
        Column bare = Place(k, cuts, SectionRatio, true, false, SectionRatio);
        if (Fits(k, bare, true)) return (bare, "1:10, the details left out");
        if (!a) return (null, "refused: " + Why(k, bare, true));
        Column twenty = Place(k, cuts, CoarserRatio, true, true, CoarserRatio);
        if (Fits(k, twenty, true)) return (twenty, "1:20, its details at 1:20");
        Column twentyBare = Place(k, cuts, CoarserRatio, true, false, CoarserRatio);
        if (Fits(k, twentyBare, true)) return (twentyBare, "1:20, the details left out");
        return (null, "refused at 1:20: " + Why(k, twentyBare, true));
    }

    // ---- the places -----------------------------------------------------------------------------------------------------

    private sealed class Unit
    {
        public int Cut;
        public Bounds Section, DetailsBox;
        public bool ShowSection = true, HasDetails, Slot;
        public double Height;
    }

    private sealed class Column
    {
        public double Ratio, DetailsRatio, Stack, UnitWidth, UnitHeight, R;
        public bool Row, Details;
        public int Columns = 1;
        public List<Unit> Units = new List<Unit>();
        public List<(string Id, Bounds Box)> Slots = new List<(string, Bounds)>();
        public List<string> NotHeld = new List<string>();
    }

    private static double LargestA(PileTypeSchedule type)
        => type.Bars.Where(b => b.Role != BarRole.Longitudinal && b.A.HasValue).Select(b => b.A.Value).DefaultIfEmpty(0).Max();

    // A unit's height: the section's at its ratio, or its details' with DetailsRoom above and below when they need more.
    // The details at a ratio other than 1:10 are main's scene placed plainly: its height scales with the ratio.
    private static double UnitHeightOf(Common k, Column c, int cut, bool details)
        => details && Count(k.Assigned[cut]) > 0
           ? Math.Max(c.UnitHeight, DetailsHeight(k.Type, k.Assigned[cut]) * SectionRatio / c.DetailsRatio + 2 * DetailsRoom)
           : c.UnitHeight;

    private static Column NewColumn(Common k, double ratio, double detailsRatio, bool row, bool details)
    {
        var c = new Column { Ratio = ratio, DetailsRatio = detailsRatio, Row = row, Details = details };
        c.R = k.Type.Row.Diameter / 2 / ratio;
        c.UnitWidth = 2 * UnitEdge + UnitLeft + 2 * c.R + UnitLead + CallOutRoom;
        c.UnitHeight = UnitEdge + UnitTop + 2 * c.R + UnitUnder + 1.5 * UnitTextHeight + UnitEdge;
        return c;
    }

    private static double DetailsWidth(Common k, double detailsRatio) => LargestA(k.Type) / detailsRatio + DetailsMore;

    // Sheet 2's middle column, as Layout.Of places it (RebarXSheet2.cs:652-733), for the cuts given: the head/toe row,
    // then a unit a cut, its details beside it or its details slot reserved, the stack centred in the frame's height.
    private static Column Place(Common k, int[] cuts, double ratio, bool row, bool details, double detailsRatio)
    {
        Column c = NewColumn(k, ratio, detailsRatio, row, details);
        var heights = cuts.Select(i => UnitHeightOf(k, c, i, details)).ToList();
        double top = row ? RowHeight + StackGap : 0;
        c.Stack = cuts.Length == 0 ? (row ? RowHeight : 0) : top + heights.Sum() + (heights.Count - 1) * StackGap;
        double y = Margin + (k.Inside.Height - c.Stack) / 2;
        Func<double, double> up = down => k.H - down;
        double x0 = k.MiddleX;
        if (row) AddRow(c, x0, y, up);
        double detailsWidth = DetailsWidth(k, detailsRatio);
        y += top;
        for (int n = 0; n < cuts.Length; n++)
        {
            int i = cuts[n];
            var unit = new Unit { Cut = i, Height = heights[n], HasDetails = details && Count(k.Assigned[i]) > 0 };
            unit.Section = new Bounds(x0, up(y + c.UnitHeight), x0 + c.UnitWidth, up(y));
            double dx = x0 + c.UnitWidth + DetailsGap;
            unit.DetailsBox = new Bounds(dx, up(y + heights[n]), dx + detailsWidth, up(y));
            unit.Slot = !unit.HasDetails;
            if (unit.Slot) c.Slots.Add((RebarXSheet2.DetailsSlotId(k.Cuts[i]), unit.DetailsBox));
            c.Units.Add(unit);
            y += heights[n] + StackGap;
        }
        return c;
    }

    private static void AddRow(Column c, double x0, double y, Func<double, double> up)
    {
        c.Slots.Add((RebarXSheet2.HeadDetailSlot, new Bounds(x0, up(y + RowHeight), x0 + HeadWidth, up(y + RowHeight - HeadHeight))));
        c.Slots.Add((RebarXSheet2.ToeDetailSlot, new Bounds(x0 + HeadWidth + ToeGap, up(y + RowHeight),
                                                            x0 + HeadWidth + ToeGap + ToeWidth, up(y + RowHeight - ToeHeight))));
    }

    // Option a3's sheet 2: the head/toe row, then each cut's details at 1:10 where the sections stood, the stack centred.
    private static Column PlaceDetailsOnly(Common k, int[] cuts)
    {
        Column c = NewColumn(k, SectionRatio, SectionRatio, true, true);
        int[] with = cuts.Where(i => Count(k.Assigned[i]) > 0).ToArray();
        var heights = with.Select(i => DetailsHeight(k.Type, k.Assigned[i]) + 2 * DetailsRoom).ToList();
        c.Stack = RowHeight + StackGap + heights.Sum() + (heights.Count - 1) * StackGap;
        double y = Margin + (k.Inside.Height - c.Stack) / 2;
        Func<double, double> up = down => k.H - down;
        AddRow(c, k.MiddleX, y, up);
        y += RowHeight + StackGap;
        double width = DetailsWidth(k, SectionRatio);
        for (int n = 0; n < with.Length; n++)
        {
            var unit = new Unit { Cut = with[n], Height = heights[n], ShowSection = false, HasDetails = true };
            unit.DetailsBox = new Bounds(k.MiddleX, up(y + heights[n]), k.MiddleX + width, up(y));
            c.Units.Add(unit);
            y += heights[n] + StackGap;
        }
        return c;
    }

    // The sections sheet: each cut's unit, its details beside it or not, filling columns from the top and left to right
    // in the room left of the title block's column; columns DetailsGap apart; the group centred both ways.
    private static Column PlaceSheet(Common k, int[] cuts, double ratio, bool details, double detailsRatio)
    {
        Column c = NewColumn(k, ratio, detailsRatio, false, details);
        var heights = cuts.Select(i => UnitHeightOf(k, c, i, details)).ToList();
        Bounds room = new Bounds(k.Inside.MinX, k.Inside.MinY, TitleBox(k.Inside).MinX, k.Inside.MaxY);
        var columns = new List<List<int>>();
        var current = new List<int>();
        double used = 0;
        for (int n = 0; n < cuts.Length; n++)
        {
            double need = current.Count == 0 ? heights[n] : used + StackGap + heights[n];
            if (need > room.Height + 1e-6 && current.Count > 0)
            {
                columns.Add(current);
                current = new List<int> { n };
                used = heights[n];
            }
            else { current.Add(n); used = need; }
        }
        if (current.Count > 0) columns.Add(current);
        bool anyDetails = details && cuts.Any(i => Count(k.Assigned[i]) > 0);
        double detailsWidth = DetailsWidth(k, detailsRatio);
        double columnWidth = c.UnitWidth + (anyDetails ? DetailsGap + detailsWidth : 0);
        c.Columns = columns.Count;
        c.Stack = columns.Max(col => col.Sum(n => heights[n]) + (col.Count - 1) * StackGap);
        double width = columns.Count * columnWidth + (columns.Count - 1) * DetailsGap;
        double x0 = room.MinX + (room.Width - width) / 2;
        for (int m = 0; m < columns.Count; m++)
        {
            double x = x0 + m * (columnWidth + DetailsGap);
            double y = room.MaxY - (room.Height - c.Stack) / 2;
            foreach (int n in columns[m])
            {
                int i = cuts[n];
                var unit = new Unit { Cut = i, Height = heights[n], HasDetails = details && Count(k.Assigned[i]) > 0 };
                unit.Section = new Bounds(x, y - c.UnitHeight, x + c.UnitWidth, y);
                double dx = x + c.UnitWidth + DetailsGap;
                unit.DetailsBox = new Bounds(dx, y - heights[n], dx + detailsWidth, y);
                c.Units.Add(unit);
                y -= heights[n] + StackGap;
            }
        }
        return c;
    }

    private static bool Fits(Common k, Column c, bool sheet2) => Why(k, c, sheet2) == null;

    // Why a column does not fit: "too tall" for the frame, "too wide" when main's Check finds a box over another (the
    // blocks column, or the title block) or past the frame; null when it fits.
    private static string Why(Common k, Column c, bool sheet2)
    {
        if (c.Stack > k.Inside.Height + 1e-6) return "too tall";
        try { Call(S2, "Check", Boxes(k, c, sheet2), k.Inside); return null; }
        catch (InvalidOperationException) { return "too wide"; }
        catch (ArgumentException) { return "too wide"; }
    }

    // Every box a sheet keeps, as Layout.Boxes (RebarXSheet2.cs:762-771); a sections sheet keeps its title block alone.
    private static List<(string, Bounds)> Boxes(Common k, Column c, bool sheet2)
    {
        var boxes = new List<(string, Bounds)>();
        if (sheet2) { boxes.Add((RebarXSheet2.ElevationId, k.Elevation)); boxes.Add((RebarXSheet2.MainBarsSlot, k.MainBars)); }
        foreach (Unit u in c.Units) if (u.ShowSection) boxes.Add((RebarXSheet2.SectionId(k.Cuts[u.Cut]), u.Section));
        foreach (Unit u in c.Units) if (u.HasDetails) boxes.Add((RebarXSheet2.DetailsSlotId(k.Cuts[u.Cut]), u.DetailsBox));
        boxes.AddRange(c.Slots);
        boxes.Add(("blocks", sheet2 ? RebarXSheet2.BlocksColumn : TitleBox(k.Inside)));
        return boxes;
    }

    private static Bounds TitleBox(Bounds inside)
        => new Bounds(inside.MaxX - SheetSize.A1.TitleColumnWidth, inside.MinY, inside.MaxX, inside.MinY + SheetBlockContent.TitleBlockHeightMm());

    // ---- the sheets ---------------------------------------------------------------------------------------------------

    private static Scene Paper(Common k, int sheets)
        => (Scene)Call(S2, "Paper", k.Type, k.Title, k.Notes, k.Parties, k.Revisions, k.References, k.KeyPlan, sheets, k.Version, SheetSize.A1);

    // The sections sheet's paper: the frame, its grid and the title block, numbered as the option says. b1: the type's
    // sheet 3, as TitleBlock.DrawingNumber numbers a sheet; b2: 2A; b3: 2.1. The set has one sheet more than today.
    private static Scene SectionsPaper(Common k, string numbering)
    {
        string mark = k.Type.Mark;
        string number, sheet;
        switch (numbering)
        {
            case "b1": number = k.Title.DrawingNumber(mark, 3); sheet = "3 OF 4"; break;
            case "b2": number = k.Title.DrawingNumber(mark, 2) + "A"; sheet = "2A OF 4"; break;
            case "b3": number = k.Title.DrawingNumber(mark, 2) + ".1"; sheet = "2.1 OF 4"; break;
            default: throw new ArgumentException(numbering);
        }
        string subtitle = (string)Call(S2, "PileCount", k.Type.Piles) + " · DIA. " + Thousands(k.Type.Row.Diameter)
                          + " · CAGE " + Thousands(k.Type.Row.CageLength) + " · SECTIONS, SPIRAL AND RING DETAILS";
        SheetSize size = SheetSize.A1;
        Bounds box = TitleBox(k.Inside);
        var block = new SheetBlock("title", null, SheetBlockContent.TitleBlockHeightMm());
        var layers = new List<Layer>
        {
            SheetFrame.Build(size, Margin),
            SheetFrame.BuildGrid(size, Margin),
            SheetBlocks.Frames("sheet.blocks", new List<(SheetBlock, Bounds)> { (block, box) }),
            new Layer("block.title", SheetRoles.Text, SheetBlockContent.TitleBlock(box, "PILE TYPE " + mark + ": SECTIONS", subtitle,
                k.Title.DrawnBy, k.Title.CheckedBy, k.Title.ApprovedBy, (string)Call(S2, "IssueDate", k.Revisions), number, "AS SHOWN", sheet), 0),
        };
        return new Scene(new Point2(0, 0), layers, 1, k.Version);
    }

    private static string Thousands(double value) => value.ToString("#,0", CultureInfo.InvariantCulture);

    // A sheet as Of composes it (RebarXSheet2.cs:353-381): the paper, on sheet 2 the elevation and the main bars, then each
    // section at the column's ratio and its details at the details' ratio. A viewport main's Holding refuses is kept, and
    // its message noted, so the sheet shows what the option draws.
    private static Sheet Compose(Common k, Column c, bool sheet2, Scene paper)
    {
        PileTypeSchedule type = k.Type;
        var vps = new List<Viewport> { Viewport.PaperSpace(RebarXSheet2.PaperId, paper, SheetSize.A1) };
        if (sheet2)
        {
            double ratio = RebarXSheet2.ElevationRatioOf(type), e = RebarXSheet2.ElevationExaggeration(type);
            double reach = Math.Min(k.CutOff.X - k.Elevation.MinX, k.Elevation.MaxX - k.CutOff.X) * ratio;
            Scene elevation = ElevationScene.Draw(type, k.Version, e, reach, ratio);
            vps.Add(Holding(new Viewport(RebarXSheet2.ElevationId, elevation, Placed(k.Elevation, ratio, elevation.VerticalExaggeration, k.CutOff))));
            var bars = (Scene)Call(MainBarsT, "Draw", type, k.Version, e);
            vps.Add(Holding(new Viewport(RebarXSheet2.MainBarsSlot, bars, Placed(k.MainBars, ratio, e, new Point2(MainBarsLeft, k.CutOff.Y)))));
        }
        foreach (Unit u in c.Units)
        {
            SectionCut cut = k.Cuts[u.Cut];
            if (u.ShowSection)
            {
                var axis = new Point2(u.Section.MinX + UnitEdge + UnitLeft + c.R, u.Section.MaxY - (UnitEdge + UnitTop + c.R));
                vps.Add(Held(c, new Viewport(RebarXSheet2.SectionId(cut), SectionScene.Draw(type, cut, k.Version), Placed(u.Section, c.Ratio, 1, axis))));
            }
            if (!u.HasDetails) continue;
            object items = k.Assigned[u.Cut];
            Bounds box = u.DetailsBox;
            double drawn = DetailsHeight(type, items) * SectionRatio / c.DetailsRatio;
            var origin = new Point2(box.MinX, box.MaxY - (box.Height - drawn) / 2);
            var details = (Scene)Call(DetailsT, "Draw", type, items, k.Version);
            vps.Add(Held(c, new Viewport(RebarXSheet2.DetailsSlotId(cut), details, Placed(box, c.DetailsRatio, 1, origin))));
        }
        return new Sheet(SheetSize.A1, vps);
    }

    private static Viewport Held(Column c, Viewport v)
    {
        try { return Holding(v); }
        catch (InvalidOperationException e) { c.NotHeld.Add(e.Message); return v; }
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

    private static object Facts(Common k, Plan plan, TrueTypeFont font, string outDir, string name)
    {
        var sheets = new List<object>();
        for (int n = 0; plan.Drawn && n < plan.Sheets.Count; n++)
        {
            SheetPlan s = plan.Sheets[n];
            Column c = s.Column;
            Sheet sheet = Compose(k, c, s.Sheet2, s.Sheet2 ? Paper(k, s.Sheets) : SectionsPaper(k, s.Paper));
            string file = name + "-" + (n + 1) + ".pdf";
            File.WriteAllBytes(Path.Combine(outDir, file), SheetPdf.Write(sheet, font));
            sheets.Add(Map("sheet2", s.Sheet2, "numbering", s.Paper, "of", s.Sheets, "ratio", c.Ratio, "details_ratio", c.DetailsRatio,
                           "row", c.Row, "columns", c.Columns, "stack", c.Stack, "unit_width", c.UnitWidth, "unit_height", c.UnitHeight,
                           "details_drawn", c.Units.Count(u => u.HasDetails), "sections_drawn", c.Units.Count(u => u.ShowSection),
                           "units", c.Units.Select(u => Map("cut", k.Cuts[u.Cut].Letter.ToString(), "height", u.Height,
                                                            "section", u.ShowSection ? BoxOf(u.Section) : null,
                                                            "details", u.HasDetails ? BoxOf(u.DetailsBox) : null,
                                                            "slot", u.Slot ? BoxOf(u.DetailsBox) : null)).ToList(),
                           "row_slots", c.Row ? c.Slots.Take(2).Select(x => BoxOf(x.Box)).ToList() : new List<object>(),
                           "not_held", c.NotHeld.ToList(), "viewports", sheet.Viewports.Count(), "file", file));
        }
        return Map("drawn", plan.Drawn, "step", plan.Step, "sheets", sheets);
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
