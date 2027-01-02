using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using static mbi.rebarx.ui.drawing.PileEnds;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// RebarX's elevation sheet of a pile type as a platform <see cref="Sheet"/> (#1313, #1106 T5b part 1): landscape, the
    /// frame 10 mm in, the main bars in the left band, the elevation beside them, the sections in the middle column, and the
    /// blocks in a column at the right, as the owner agreed it on #1230. The main bars are a viewport of their own
    /// (<see cref="MainBarsSlot"/>, drawn by <see cref="MainBarsScene"/>: #1314 part a, the elevation sheet rev 7), no longer a reserved
    /// slot. Beside each section that shows a spiral zone first or takes a ring zone (<see cref="Assign"/>), its spiral and
    /// ring details are a viewport too, at the section's scale (<see cref="DetailsScene"/>, #1373, #1521); a section's unit
    /// grows to hold them. The places that are still open are reserved (<see cref="Slots"/>): the details slot of a section
    /// with no detail. Nothing is drawn in them. The top row holds the details of the pile's head and toe (<see cref="HeadDetailScene"/>, #1359;
    /// <see cref="ToeDetailScene"/>, #1411).
    /// <para>
    /// The sections' scale is the largest that fits the middle column (#1521, the owner's choice A): 1:10 with their
    /// details; 1:10 without them, as #1406 keeps a sheet that printed; then 1:20 with the details at 1:20; then 1:20 without
    /// them; then 1:25 the same way (#1670). At each scale the details stand in one column beside the sections before they are
    /// left out (the owner's second choice A on #1670). A type that fits none is refused. A type with more than <see cref="MostSections"/> cuts has its sections and
    /// their details on its sections sheet instead (<see cref="RebarXSheet3"/>, #1521 (c) and (d)): the middle column keeps the
    /// head/toe row alone.
    /// </para>
    /// <para>
    /// Every place is read from the builders of the agreed pages, cited where it is used: "s2" is
    /// docs/rebarx/pages/2026-12-21-sheet-2-content/build.py (rev 6; rev 7, the owner's reference page, for its main bars,
    /// s2:651-682), "s11" docs/rebarx/pages/2026-12-18-drawing-sheet-arranged/build.py
    /// (step 11), "blk" docs/rebarx/pages/2026-12-21-a1-sheet-blocks/build.py, and "s3"
    /// docs/rebarx/pages/2026-12-16-drawing-sheet-sections/build.py. A value the builders compute is the one they print for
    /// "example-p1-whole-mm", the case they draw (rev 6 run, 2026-12-21). The builders' y runs down from the sheet's top;
    /// here it runs up, so a builder's y is the sheet's height less it.
    /// </para>
    /// </summary>
    public static class RebarXSheet2
    {
        /// <summary>The paper-space viewport's id: the frame and the blocks, at 1:1.</summary>
        public const string PaperId = "paper";

        /// <summary>The elevation's viewport's id.</summary>
        public const string ElevationId = "elevation";

        /// <summary>
        /// The main bars' viewport's id: the column left of the elevation (#1230 -7902353891), a reserved slot until #1314
        /// part a drew it. The layout still keeps its box under this name, so no other viewport takes it.
        /// </summary>
        public const string MainBarsSlot = "main-bars";

        /// <summary>DETAIL: PILE HEAD's viewport's id, at the top of the middle column (#1230 -7904392836, note 5), drawn by <see cref="HeadDetailScene"/> (#1359).</summary>
        public const string HeadDetailSlot = "detail-pile-head";

        /// <summary>DETAIL: PILE TOE's viewport's id, beside the head's (#1230 -7904580659), drawn by <see cref="ToeDetailScene"/> (#1411).</summary>
        public const string ToeDetailSlot = "detail-pile-toe";

        /// <summary>
        /// The paper space's layer that sends the reader to the sections sheet, with its project sheet number, under the head and
        /// toe row of a type whose sections are there (#1521, the coordinator's ruling on its Q3, in #788's form).
        /// </summary>
        public const string SeeSectionsId = "sheet.see-sections";

        /// <summary>
        /// The elevation's finest scale across, 1:20 (s11:354, ELEV_PILE_W = s10.D / s10.SC): a type's own is this or smaller
        /// (<see cref="ElevationRatioOf"/>).
        /// </summary>
        public const double ElevationRatio = 20;

        /// <summary>The sections' scale, 1:10 (s11:129, SEC_SCALE).</summary>
        public const double SectionRatio = 10;

        /// <summary>
        /// The width the elevation sheet prints its elevation's helix at, in paper millimetres, front and back alike. This is the
        /// owner's choice D on #1518 (issuecomment-7963469031), «light in the elevation». The elevation is not to scale: its
        /// height is drawn under an exaggeration. So the bar's width at scale means nothing there, and the helix prints
        /// light, under the main bars' thick weight. 0.35 mm is the ISO 128-20 width nearest that weight times the share
        /// of their main bars that ACI MNL-66(20)'s own drawings give their ties and spiral (0.65 and 0.69, measured on
        /// #1518's page). The details are to scale and keep the bar's width (<see cref="DetailsScene"/>), as does the
        /// Drawing tab's elevation.
        /// </summary>
        public const double HelixMm = 0.35;

        /// <summary>
        /// The drawings' text on paper, mm: a view's title, and every other text (s2:113, TT and TH, «the drawings' text:
        /// 3.5 and 5 mm», step 2's Q1). All views on the elevation sheet use these text sizes.
        /// </summary>
        internal const double TitleMm = 5, TextMm = 3.5;
        internal const double UnderDimensionMm = TextMm * 5 / 7;

        /// <summary>
        /// The sections' scale where they do not fit their room at 1:10, their details' too: 1:20 (#1521, the owner's
        /// choice A, «الاختيار A الموصى به»), the next of ISO 5455's series as #736 cites it for the key plan.
        /// </summary>
        public const double CoarserSectionRatio = 20;

        /// <summary>
        /// The sections' scale where they do not fit their room at 1:20 either, their details' too: 1:25, the owner's choice A on
        /// #1670 (2026-12-27, «موافق على الاتنين»), so that piles up to 3000 mm are drawn. ISO 5455 does not list it, and its
        /// 5.1 lets a scale between the listed ones where those do not serve; the pile head's and toe's details already take it.
        /// </summary>
        public const double CoarsestSectionRatio = 25;

        /// <summary>
        /// The most cuts a type can have without a sections sheet (<see cref="RebarXSheet3.Needed"/>): a type with more has one,
        /// every section on it with its details beside it, the owner's answers (c) «لا، كلها على لوحة القطاعات» and (d)
        /// «دائمًا عند أكثر من 3» on #1521 (-7961376045).
        /// </summary>
        public const int MostSections = 3;

        // ---- the builders' places ---------------------------------------------------------------------------------------

        private const double Margin = SheetFrame.DefaultMarginMm;                          // blk:27, M = 10.0

        // The sheet's size and its frame's drawing area, the margin in from its edges: the sections sheet's too (#1521).
        internal static Bounds Inside(SheetSize size) => SheetFrame.Inside(size, Margin);

        // The blocks column's name in a box check's words.
        internal const string BlocksBoxId = "blocks";

        // The main bars, per type (s2:431-462, main_bars(x0)): drawn from x0 = M + 16 (s2:567), a column for each run, or for the
        // runs that lap each other end to end, as far apart as their words need (MainBarsScene, #1772).
        private const double MainBarsLeft = Margin + 16;

        // The elevation stands 6 mm right of the main bars (s2:569); this session parts the gap in half between the slot and
        // the elevation's viewport.
        private const double MainBarsGap = 6;

        // Where s2:571 nests the elevation: ex = mb_right + 6 - ELEV_LEFT (s2:569), ELEV_LEFT = 8.52 (s2:217-219, its CUT-OFF
        // label's start), so 68.68 for P1.
        private const double ElevationLeft = 8.52;

        // In the elevation's own millimetres: the pile's axis, (LAY L + LAY R) / 2 = (83.775 + 143.775) / 2 (s11:363).
        private const double ElevationAxis = (83.775 + 143.775) / 2;

        // The elevation's room down, per type. Step 1 keeps ROOM_A = 524 mm for the cage under TOP_M = 30 mm
        // (docs/rebarx/pages/2026-12-16-drawing-sheet-elevation-drawn/build.py:304, :306, :312). Step 10
        // (docs/rebarx/pages/2026-12-18-drawing-sheet-by-sheet/build.py) shares that room between the cap above the cut-off
        // and the cage: ROOM_CAP = ROOM / (1 + ABOVE / CAGE) (:93), CAP_BAND = ROOM - ROOM_CAP (:94), ABOVE = the cap's
        // thickness less the embedment (:85). Step 11 draws the cage ROOM_CAP tall and the cut-off TOP + CAP_BAND down
        // (s11:358-360, «دا الحجم الى شكله طبيعى للخازوق اريد تعديل elevation ليناسب هذا الحجم», the owner on step 11's page,
        // 2026-12-18), so the cap's top stands TOP down and the cage's foot ROOM under it, whatever the type.
        private const double RoomTop = 30, RoomBottom = 20;
        private static double Room(SheetSize size) => Inside(size).Height - RoomTop - RoomBottom - (Layout.NeedsStack(size) ? 11 : 0);

        // The cap step 10 takes when the model holds none: its typed inputs, 1500 mm thick, 75 mm embedment (:78-79). So P1
        // without a cap is drawn as step 11 draws it: the cage 485.56 mm tall, the cut-off 68.44 mm down (s2:138, EL_TOP).
        private const double TypedCapThickness = 1500, TypedEmbedment = 75;

        // The room kept over main bars that stand out of the cap, mm (#1813): the pile head's box and its name go there. Two runs
        // and more keep the main bars' heading there too (MainBarsScene).
        private const double OverBarsMm = 8;

        /// <summary>
        /// The cage's height on the elevation sheet, mm: step 10's ROOM / (1 + ABOVE / CAGE), the type's cap above the cut-off and its
        /// cage sharing the elevation's available room with the shaft below the cage (<see cref="PileBottom"/>, #1523). Shorter where main bars that stand far out of the cap, or far over the
        /// cut-off of a type without one, would else pass the frame's top (#1813): such a pile is warned of, not refused (#1747).
        /// </summary>
        internal static double CageHeight(SheetSize size, PileTypeSchedule type)
        {
            double above = type.Cap == null ? TypedCapThickness - TypedEmbedment : type.Cap.Thickness - type.Cap.Embedment;
            double bars = type.Lines.SelectMany(line => line.Bars).Select(bar => -bar.From).DefaultIfEmpty(0).Max();
            double over = MainBarsScene.Runs(type).Count > 1 ? MainBarsScene.HeadingRoomMm : OverBarsMm;
            return Math.Min(PileBottom.CageHeight(type, Room(size), above), PileBottom.CageHeight(type, RoomTop + Room(size) - over, Math.Max(0, bars)));
        }

        // The least a cage is drawn tall, mm: the three callouts every cage has, its bars', its spiral's and its rings', a line each. The session's own.
        private const double LeastCageMm = 3 * 1.45 * TextMm;

        /// <summary>How far the frame's top stands over the cut-off on the elevation sheet, mm: the 30 mm over the cap, and the cap's share of the room.</summary>
        internal static double AboveCutOffMm(SheetSize size, PileTypeSchedule type)
        {
            double cage = CageHeight(size, type);
            return RoomTop + Room(size) - cage * (1 + Math.Max(PileBottom.Depth(type, cage), PileBottom.SteelBelowCage(type)) / type.Row.CageLength);
        }

        // Reserve one line above the upper level triangle. The main bars'
        // heading must still fit the original allowance before using the top.
        private static double CutOffDepth(SheetSize size, PileTypeSchedule type)
            => AboveCutOffMm(size, type) + (Layout.NeedsStack(size) ? TextMm : 0);

        /// <summary>
        /// How far over the cut-off the frame's left centring mark stands on the elevation sheet, mm, negative under it. It is half the sheet's
        /// height up and ends 10 mm inside the frame (<see cref="SheetFrame"/>), where the first run's words are.
        /// </summary>
        internal static double CentringMarkMm(SheetSize size, PileTypeSchedule type) => CutOffDepth(size, type) + Margin - size.Height / 2;

        // The widest a pile is drawn, mm: the elevation's box reaches 108.24 mm right of its axis, and a callout's
        // words start 8.97 mm out from the face. Allow 55 mm for a bar label or a lap such as
        // "LAP 1400 mm (43.75d)". On the other side the cap's words fit beside a pile of this width. The session's own (#1261); the elevation says it is not to scale.
        private const double WidestPileMm = 88;

        /// <summary>The room a line of the elevation's callouts has beside the widest pile, mm of paper (<see cref="WidestPileMm"/>).</summary>
        internal const double CalloutRoomMm = 55;

        /// <summary>
        /// The elevation's scale across on the elevation sheet, as 1:this: 1:<see cref="ElevationRatio"/>, unless that would draw the pile
        /// wider than its cap is drawn thick; then just small enough that the two are equal, max(20, D / t), t being the
        /// cap's thickness at the cage's scale down (<see cref="CageHeight"/> over the cage's length). The owner's answer on
        /// #1329, «1. ≤ cap thickness» (-7909608315): «يجب وضع نسبة اكثر منطقية بحيث شكل الخازوق كعرض لا يتعدى سمك الpilecap».
        /// A type without a cap is at 1:20. With a cap or without, a pile that would leave its callouts and its cap's words less
        /// room than they take is drawn narrower (<see cref="WidestPileMm"/>). A cap still wider than the elevation's box stops at its edges (#1329's break-line
        /// answer, drawn by <see cref="ElevationScene"/>).
        /// </summary>
        /// <param name="type">The pile type's schedule: its diameter, its cage's length and its cap.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <param name="size">The project drawing paper.</param>
        public static double ElevationRatioOf(SheetSize size, PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (type.Cap == null) return Math.Max(ElevationRatio, type.Row.Diameter / WidestPileMm);
            double thick = type.Cap.Thickness * CageHeight(size, type) / type.Row.CageLength;      // mm of paper
            return Math.Max(ElevationRatio, type.Row.Diameter / Math.Min(thick, WidestPileMm));
        }

        /// <summary>
        /// The elevation's vertical exaggeration on the elevation sheet: the cage drawn step 10's ROOM_CAP tall, its share of the available
        /// room beside the type's cap, while the pile is at its scale across (<see cref="ElevationRatioOf"/>; s11:354-358,
        /// ELEV_PILE_W = s10.D / s10.SC, s2.ROOM = s10.ROOM_CAP).
        /// </summary>
        /// <param name="type">The pile type's schedule: its cage's length and its cap.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <param name="size">The project drawing paper.</param>
        public static double ElevationExaggeration(SheetSize size, PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return CageHeight(size, type) * ElevationRatioOf(size, type) / type.Row.CageLength;
        }

        // The middle column: x_mid = ex + ELEV_W + 4 (s2:573, ELEV_W = 220 at s11:55), 292.68 for P1. This session parts the
        // 4 mm gap in half between the elevation's viewport and the column.
        private const double ElevationWidth = 220, MiddleGap = 4;

        // The top row: the cap section, DETAIL: PILE HEAD, 177.88 by 114.25 (its viewBox, s2:319-322), and the toe's detail,
        // 170.12 by 91 (s2:403), 6 mm right of it (s2:588), both standing on the row's foot (s2:585, s2:589). The row is the
        // taller of the two (s2:578).
        private const double ToeGap = 6;

        /// <summary>The widest the main bars can be, mm from their first column's line, with the toe's detail beside the head's and clear of the blocks column.</summary>
        internal static double WidestMainBarsMm(SheetSize size) => BlocksColumn(size).MinX - (HeadWidth + ToeGap + ToeWidth) - MiddleGap - ElevationWidth + ElevationLeft
                                                   - MainBarsGap - MainBarsLeft;

        // What more stands between that row and the section under it where the column has the room, mm: the session's own (#1411).
        private const double DetailsClearMm = 8;

        // A section's unit and its details' box, their sizes at a scale and the gaps between them, are SectionUnits': the
        // sections sheet lays them out too (#1521). The row and the units stand SectionUnits.GapMm apart (s2:591, s2:604).

        // ---- the blocks ---------------------------------------------------------------------------------------------------

        // The revision table's rows under its header (blk:89, REV_ROWS = 5).
        private const int RevisionRows = 5;

        // Each block's label, by its id in SheetBlocks.OwnerOrder (blk:78-83, :146, :153, :167, :178, :188); the title block has none.
        internal static readonly IReadOnlyDictionary<string, string> Labels = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["contractor"] = "CONTRACTOR",
            ["contractor-designer"] = "CONTRACTOR'S DESIGNER",
            ["owner-consultant"] = "OWNER'S CONSULTANT",
            ["owner-designer"] = "OWNER'S DESIGNER",
            ["pmo"] = "PROJECT MANAGEMENT (PMO)",
            ["owner"] = "OWNER",
            ["project"] = "PROJECT",
            ["revisions"] = "REVISIONS",
            ["references"] = "REFERENCE DRAWINGS AND DOCUMENTS",
            ["notes"] = "NOTES",
            ["legend"] = "LEGEND",
            ["keyplan"] = "KEY PLAN (NTS)",
        };

        // Each party block's role, by its id in SheetBlocks.OwnerOrder (#1264): the first party of that role prints in its block.
        private static readonly IReadOnlyDictionary<string, PartyRole> PartyRoles = new Dictionary<string, PartyRole>(StringComparer.Ordinal)
        {
            ["contractor"] = PartyRole.Contractor,
            ["contractor-designer"] = PartyRole.ContractorDesigner,
            ["owner-consultant"] = PartyRole.OwnerConsultant,
            ["owner-designer"] = PartyRole.OwnerDesigner,
            ["pmo"] = PartyRole.Pmo,
            ["owner"] = PartyRole.Owner,
        };

        /// <summary>The blocks column: <see cref="SheetSize.TitleColumnWidth"/> wide against the frame's right side, the frame's height (blk:28-29, :119-124).</summary>
        public static Bounds BlocksColumn(SheetSize size)
        {
            Bounds inside = Inside(size);
            return new Bounds(inside.MaxX - size.TitleColumnWidth, inside.MinY, inside.MaxX, inside.MaxY);
        }

        /// <summary>The viewport id of a section: "section-" and its cut's letter.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="cut"/> is null.</exception>
        public static string SectionId(SectionCut cut)
        {
            if (cut == null) throw new ArgumentNullException(nameof(cut));
            return "section-" + cut.Letter;
        }

        // Read both scales from the sheet that actually prints. A detail too small for the preferred
        // scale still prints, and its reason goes to the log and the export's warnings page (#1893).
        internal static string ScaleWarning(PileTypeSchedule type, Sheet sheet, int first = 1)
        {
            if (sheet.Find(HeadDetailSlot) == null)
            {
                if (RebarXSheet3.Narrow(sheet.Size, type)?.EndsOnNext == true) return null;
                return "Sheet " + first.ToString(CultureInfo.InvariantCulture) + " leaves out the pile head and toe details because the main bars leave too little room."
                     + " Check Count and Bars per bundle in Longitudinal zones and Diameter in Pile types.";
            }
            double elevation = ElevationRatioOf(sheet.Size, type);
            string shown = elevation.ToString("0.#", CultureInfo.InvariantCulture);
            var smaller = new List<string>();
            void Check(string id, string name)
            {
                double ratio = sheet.Find(id).Transform.Ratio;
                if (ratio <= elevation + 1e-9) return;
                string scale = ratio.ToString("0.#", CultureInfo.InvariantCulture);
                // Do not round the two scales to the same number in a warning about their difference.
                for (int digits = 2; shown == scale && digits <= 9; digits++)
                    shown = elevation.ToString("0." + new string('#', digits), CultureInfo.InvariantCulture);
                smaller.Add(name + " detail at 1:" + scale);
            }
            Check(HeadDetailSlot, "head");
            Check(ToeDetailSlot, "toe");
            if (smaller.Count == 0) return null;
            return "Sheet " + first.ToString(CultureInfo.InvariantCulture) + " shows the " + string.Join(" and the ", smaller)
                   + ". The sheet has no room at the elevation's 1:" + shown
                   + " for this pile diameter and its callouts.";
        }

        /// <summary>
        /// Why the elevation sheet of a type is drawn without its spiral and ring details, or null when they are drawn or are on its
        /// sections sheet: they would make the middle column overflow at the sections' scale, so the type keeps its sheet
        /// without them (#1406; at 1:20 where even 1:10 without them does not fit, #1521).
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The type does not fit the elevation sheet even without its details, as <see cref="Of"/> refuses it.</exception>
        /// <param name="size">The project drawing paper.</param>
        public static string DetailsLeftOut(SheetSize size, PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return Layout.Of(size, type).DetailsLeftOut;
        }

        /// <summary>
        /// What the user is told of the spiral and ring details no sheet of the type draws, and why, or null where every one is
        /// drawn: those left out for want of room, on the elevation sheet all of them and on the sections sheet the fewest (#1670); and a
        /// spiral zone with the bar and pitch of its neighbour, which one section and one detail stand for (#2470).
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The type does not fit the sheet its sections are on.</exception>
        /// <param name="first">Elevation sheet number.</param>
        /// <param name="size">The project drawing paper.</param>
        internal static string DetailsWarning(SheetSize size, PileTypeSchedule type, int first = 1)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            bool own = RebarXSheet3.Needed(size, type);
            string sheet = "Sheet " + RebarXSheet3.FirstSection(size, type, first).ToString(CultureInfo.InvariantCulture) + " for pile type " + type.Mark;
            if (!own && DetailsLeftOut(size, type) != null)
                return sheet + " omits the spiral and ring details because they do not fit beside the other drawings on this sheet.";

            var cuts = PileSections.CutsOf(type);
            List<PileZoneRow> assigned = Assign(cuts, type).SelectMany(items => items).Select(i => i.Zone).Distinct().ToList();
            var drawn = own ? new HashSet<PileZoneRow>(RebarXSheet3.Pages(size, type).SelectMany(p => p.AllDetails).SelectMany(i => i.Parts).Select(i => i.Zone)) : new HashSet<PileZoneRow>(assigned);
            string Name(PileZoneRow zone) => zone is RingZoneRow ? "the " + BarLabels.Bar(zone.Bar, type.ShapeReference) + " rings"
                : string.Format(CultureInfo.InvariantCulture, "the spiral from {0:0.##} to {1:0.##} mm", zone.From, zone.To);
            string All(IEnumerable<PileZoneRow> zones) => string.Join(", ", zones.Select(Name));

            var said = new List<string>();
            List<PileZoneRow> noRoom = assigned.Where(z => !drawn.Contains(z)).ToList();
            if (noRoom.Count > 0)
                said.Add(sheet + " omits the details of " + All(noRoom) + " because they do not fit beside the sections.");
            List<SpiralZoneRow> alike = type.SpiralZones.Where(z => PileSections.SpiralBars(type, z).Any() && !cuts.Any(c => c.Spiral?.From == z.From && c.Spiral.To == z.To)).ToList();
            if (alike.Count > 0)
                said.Add(sheet + " has no detail of " + All(alike) + ": the bar and pitch are the same as in another zone, whose section and detail stand for both.");
            return said.Count == 0 ? null : string.Join(" ", said);
        }

        /// <summary>The slot id of a section's details, the spiral and the ring beside it: "details-" and its cut's letter.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="cut"/> is null.</exception>
        public static string DetailsSlotId(SectionCut cut)
        {
            if (cut == null) throw new ArgumentNullException(nameof(cut));
            return Details + cut.Letter;
        }

        /// <summary>
        /// Composes the elevation sheet of a pile type: the paper space first (the frame, its grid reference and the blocks column), then
        /// the elevation, the main bars after it (in the elevation's own world, so each bar stands level with the pile), and
        /// its sections, one per cut (<see cref="PileSections.Cuts"/>), at 1:10, or at 1:20, else 1:25, where that does not fit the middle
        /// column, with their details at the same scale where the column has room for them (DetailsLeftOut). A type of more
        /// than three cuts has none of its sections here: they are on its sections sheet (<see cref="RebarXSheet3"/>), which a
        /// line on this sheet names.
        /// </summary>
        /// <param name="type">The pile type's schedule, as the core computed it.</param>
        /// <param name="titleBlock">The title block's values, from Settings (#1184).</param>
        /// <param name="notes">The notes block's lines, one a line; one that starts with a space takes no number (<see cref="SheetNotes.Lines"/>, #1450).</param>
        /// <param name="parties">The parties, one block each by role (#1264), as PileInput.Parties reads them.</param>
        /// <param name="revisions">The revisions, oldest first, as PileInput.Revisions reads them (#1264).</param>
        /// <param name="references">The references, in the sheet's order, as PileInput.References reads them (#1264).</param>
        /// <param name="keyPlan">The piles the key plan shows (PileSchedule.KeyPlan, #736), or null to omit the block.</param>
        /// <param name="sheets">Total project sheets, including the schedule for this type.</param>
        /// <param name="first">Elevation sheet number.</param>
        /// <param name="projectWidth">Width at one em, or null to keep the project on one line.</param>
        /// <param name="version">The fingerprint of the inputs, kept as each scene's version.</param>
        /// <returns>The sheet, its viewports in drawing order.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="type"/>, <paramref name="titleBlock"/> or <paramref name="notes"/> is null,
        /// or so is <paramref name="parties"/>, <paramref name="revisions"/> or <paramref name="references"/>.</exception>
        /// <exception cref="ArgumentException">
        /// The type's drawing stops, its elevation's exaggeration on the sheet (<see cref="ElevationExaggeration"/>) is not
        /// one a scene takes, the version is blank, or one of the lists holds a null item.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="sheets"/> is less than 2, or less than 3 for a type of more than three cuts.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The type does not fit the sheet: the sections do not fit the middle column, two boxes overlap or one passes the
        /// frame, or a drawing passes its box. The message names the box.
        /// </exception>
        /// <param name="size">The project drawing paper.</param>
        /// <param name="column">Receives the placed boxes for the sheet set.</param>
        /// <param name="leftOut">Receives the names of column boxes that did not fit.</param>
        /// <param name="zoneWarning">Receives the figures left out of a crowded elevation.</param>
        public static Sheet Of(SheetSize size, PileTypeSchedule type, TitleBlock titleBlock, IReadOnlyList<string> notes, IReadOnlyList<Party> parties,
                               IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references, IReadOnlyList<KeyPlanPile> keyPlan,
                               int sheets, string version, Action<IReadOnlyList<string>> leftOut, Func<string, double> projectWidth = null, int first = 1, Action<SheetColumnLayout> column = null, Action<(string Title, string Detail)> zoneWarning = null)
        {
            if (leftOut == null) throw new ArgumentNullException(nameof(leftOut));
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (titleBlock == null) throw new ArgumentNullException(nameof(titleBlock));
            if (notes == null) throw new ArgumentNullException(nameof(notes));
            if (parties == null) throw new ArgumentNullException(nameof(parties));
            if (revisions == null) throw new ArgumentNullException(nameof(revisions));
            if (references == null) throw new ArgumentNullException(nameof(references));
            NoNullItem(parties, nameof(parties));
            NoNullItem(revisions, nameof(revisions));
            NoNullItem(references, nameof(references));
            if (keyPlan != null) NoNullItem(keyPlan, nameof(keyPlan));
            if (sheets < 2) throw new ArgumentOutOfRangeException(nameof(sheets), sheets, "The elevation is one of 2 sheets or more.");
            if (string.IsNullOrWhiteSpace(version)) throw new ArgumentException("The version is null, empty or white space.", nameof(version));
            if (PileScenes.Stops(type)) throw new ArgumentException("The pile type is not drawn: its drawing stops.", nameof(type));
            if (sheets < ProjectSheets.ScheduleOf(size, type, first))
                throw new ArgumentOutOfRangeException(nameof(sheets), sheets,
                    "The total must include the bar schedule.");
            // The sheet draws the elevation under its own exaggeration, not the Drawing tab's. A cage so long or so short that
            // this exaggeration is not one a scene takes (Scene.TakesExaggeration) gets no elevation sheet: Of refuses the type, as
            // ElevationScene.Draw would, before anything is composed; the type's other drawings are not touched.
            double ratio = ElevationRatioOf(size, type), exaggeration = ElevationExaggeration(size, type);
            if (!Scene.TakesExaggeration(exaggeration))
                throw new ArgumentException(string.Format(CultureInfo.InvariantCulture,
                    "The pile type is not drawn on the elevation sheet: its cage, {0:0.##} mm, drawn {1:0.##} mm tall at 1:{2:0.##} across, is a vertical exaggeration of {3:G4}, not one a scene takes.",
                    type.Row.CageLength, CageHeight(size, type), ratio, exaggeration), nameof(type));
            // Nor does a cage typed in metres, as 9 for 9,000: its levels and callouts would print over one another beside the long
            // shaft below it (#1523). It is refused as before that shaft was drawn, when its callouts passed the box's foot.
            if (CageHeight(size, type) < LeastCageMm)
                throw NoFit(string.Format(CultureInfo.InvariantCulture, "The cage, {0:0.##} mm, is drawn {1:0.##} mm tall, too short for its texts: the pile type does not fit the elevation sheet.",
                                          type.Row.CageLength, CageHeight(size, type)));

            Layout layout = Layout.Of(size, type, first);
            Check(layout.Boxes(), Inside(size));

            // The title block names what the sheet shows: its sections, unless they are on the type's sections sheet (#1521).
            var title = new SheetTitle(layout.Sections.Units.Count > 0 ? "ELEVATION AND SECTIONS" : "ELEVATION", first);
            var viewports = new List<Viewport>();

            // The cap reaches no further from the pile's axis than the elevation's box lets it on its nearer side (#1329's
            // break-line answer): that room on paper, in the model's millimetres at the type's scale across.
            double reach = Math.Min(layout.CutOff.X - layout.Elevation.MinX, layout.Elevation.MaxX - layout.CutOff.X) * ratio;
            // Printed at the type's scale across, so the elevation names itself as the elevation sheet writes it (#1361).
            bool refit = layout.Refit;
            Viewport[] DrawEnds(out EndNotes notesDrawn)
            {
                notesDrawn = new EndNotes(layout.Elevation.MaxX - layout.CutOff.X) {
                    Narrow = Layout.NeedsStack(size),
                    CentreX = size.Width / 2 - layout.CutOff.X,
                    MarkDepth = layout.CutOff.Y - Margin - SheetFrame.CentringMarkReachMm - CentringMarks.ClearMm
                };
                if (layout.HeadPlan == null) return Array.Empty<Viewport>();
                layout.HeadPlan.Ordered = layout.ToePlan.Ordered = refit;
                return layout.DetailViews(type, version, notesDrawn);
            }
            var ends = DrawEnds(out var shown);
            Scene elevation = ElevationScene.Build(type, version, exaggeration, reach, ratio, refit, shown);
            // Try the ordinary column first. A late bundle name or cover can put a leader
            // below the frame. Use the same tolerance as Holding, preserving sheets that fit.
            double floor = (layout.Elevation.MinY - layout.CutOff.Y - 1e-6) * ratio / exaggeration / 1000;
            if (!refit && elevation.Layers.Where(l => l.Id == "annotation").SelectMany(l => l.Primitives)
                                   .OfType<Polyline>().Any(p => p.Bounds.MinY < floor))
            {
                refit = true;
                ends = DrawEnds(out shown);
                elevation = ElevationScene.Build(type, version, exaggeration, reach, ratio, refit, shown);
            }
            // Its helix prints light, at HelixMm on paper, front and back alike (#1518).
            elevation = LightHelix(elevation);
            // The details of the pile's head and toe, and the boxes on the elevation that name them (#1359, #1411).
            ToeDetailScene.Plan toe = layout.ToePlan;
            HeadDetailScene.Plan head = layout.HeadPlan;
            if (head != null)
            {
                string link = layout.EndsOnNext ? " SEE SHEET " + (first + 1).ToString(CultureInfo.InvariantCulture) : "";
                var boxes = new[] { HeadDetailScene.OnElevation(type, head, elevation, ratio, exaggeration, reach, layout.Elevation.MaxY - layout.CutOff.Y, link),
                                    ToeDetailScene.OnElevation(size, type, toe, elevation, ratio, exaggeration, reach, link) };
                elevation = new Scene(elevation.LocalOrigin, elevation.Layers.Concat(boxes).ToList(), elevation.VerticalExaggeration, elevation.Version);
            }
            viewports.Add(Holding(new Viewport(ElevationId, elevation, Placed(layout.Elevation, ratio, elevation.VerticalExaggeration, layout.CutOff))));

            // The main bars after the elevation, in its world: the first run's line at MainBarsLeft (s2:567, x0 = M + 16), the cut-off on
            // the same level as the elevation's, so each bar stands level with the part of the pile it fills (s2:652-653).
            Bounds slot = layout.MainBars;
            viewports.Add(Holding(new Viewport(MainBarsSlot, MainBarsScene.Draw(size, type, version, exaggeration, layout.Heading),
                                              Placed(slot, ratio, exaggeration, new Point2(MainBarsLeft + (Layout.NeedsStack(size) ? 4 : 0), layout.CutOff.Y)))));

            if (!layout.EndsOnNext) viewports.AddRange(ends);

            // Each section at the column's scale, and its details beside it at the same scale (#1521), as the sections sheet
            // draws them.
            viewports.AddRange(layout.Sections.Viewports(type, version));
            HoldInk(size, viewports);
            Scene paper = Paper(type, title, titleBlock, notes, parties, revisions, references, keyPlan, sheets, version, size, projectWidth,
                                viewports.Select(v => v.Scene), leftOut, column);
            if (layout.SeeSections != null)
                paper = new Scene(paper.LocalOrigin, paper.Layers.Concat(new[] { new Layer(SeeSectionsId, SheetRoles.Text, new Primitive[] { OffTheWords(size, paper, layout.SeeSections, viewports) }, 0) }).ToList(),
                                  paper.VerticalExaggeration, paper.Version);
            viewports.Insert(0, Viewport.PaperSpace(PaperId, paper, size));
            shown.Warn(type, first, zoneWarning);
            return RebarXPrint.Sheet(size, viewports);
        }

        // The line over the elevation that sends to the sections, moved sideways by the least that leaves 2 mm between it and the
        // views' words: a long pile names its head's detail at the line's height. It stays as it is where no move does that.
        private static Label OffTheWords(SheetSize size, Scene paper, Label line, IReadOnlyList<Viewport> views)
        {
            const double clear = 2;
            var font = SheetFont.Read(out _);
            if (font == null || line.Alignment != LabelAlignment.Centre) return line;
            Bounds box = FontMeasure.OnPaper(line, Viewport.PaperSpace(PaperId, paper, size).Transform, font, fromCapitals: true).Inflate(clear, clear);
            var near = views.SelectMany(CentringMarks.Words).Where(w => w.MinY < box.MaxY && w.MaxY > box.MinY).ToList();
            double left = RebarXSheet3.Room(size).MinX + clear - box.MinX, right = size.Width / 2 - CentringMarks.ClearMm + clear - box.MaxX;
            bool Free(double move) => near.All(w => box.MaxX + move <= w.MinX + 1e-9 || box.MinX + move >= w.MaxX - 1e-9);
            double? least = near.SelectMany(w => new[] { w.MinX - box.MaxX, w.MaxX - box.MinX }).Where(m => m >= left && m <= right)
                                .Concat(new[] { 0.0 }).Where(Free).OrderBy(Math.Abs).Select(m => (double?)m).FirstOrDefault();
            return new Label(line.Entity, new Point2(line.Anchor.X + (least ?? 0), line.Anchor.Y), line.Text, line.Size, line.Unit, line.Alignment, 0, line.Role);
        }

        // The elevation as ElevationScene draws it, but every spiral line at HelixMm on paper, its kind kept: the front solid
        // and the back dashed (#1518). Every other shape is the very one Draw gave. The version names the weight, as the
        // scene is no longer the one Draw gives.
        internal static Scene LightHelix(Scene elevation)
        {
            var layers = elevation.Layers
                .Select(layer => new Layer(layer.Id, layer.Role, layer.Primitives.Select(Light).ToList(), layer.HitPriority))
                .ToList();
            return new Scene(elevation.LocalOrigin, layers, elevation.VerticalExaggeration,
                             elevation.Version + "|helix " + HelixMm.ToString("R", CultureInfo.InvariantCulture));
        }

        // A spiral line at HelixMm on paper, its kind kept; any other shape as it is.
        private static Primitive Light(Primitive primitive)
        {
            switch (primitive)
            {
                case Polyline line when line.Stroke.Role == PileRoles.Spiral:
                    return new Polyline(line.Entity, line.Points, line.Closed, Light(line.Stroke));
                case Arc arc when arc.Stroke.Role == PileRoles.Spiral:
                    return new Arc(arc.Entity, arc.Centre, arc.Radius, arc.StartAngle, arc.SweepAngle, Light(arc.Stroke));
                default:
                    return primitive;
            }
        }

        private static StrokeStyle Light(StrokeStyle stroke) => new StrokeStyle(stroke.Role, stroke.Kind, HelixMm, SizeUnit.Paper);

        /// <summary>Keep each distinct cage detail beside its first section.</summary>
        internal static IReadOnlyList<IReadOnlyList<DetailItem>> Assign(IReadOnlyList<SectionCut> cuts, PileTypeSchedule type = null)
        {
            if (cuts == null) throw new ArgumentNullException(nameof(cuts));
            NoNullItem(cuts, nameof(cuts));
            var rows = cuts.Select(cut =>
            {
                var items = new List<DetailItem>();
                if (cut.Spiral != null) items.Add(new DetailItem(DetailKind.Spiral, cut.Spiral, cut.At));
                if (cut.Ring != null) items.Add(new DetailItem(DetailKind.Ring, cut.Ring, cut.At));
                return items;
            }).ToList();
            if (type != null)
            {
                var seen = new HashSet<(int Cage, DetailKind Kind, double Bar, double? Pitch)>();
                foreach (var row in rows)
                    row.RemoveAll(item => !seen.Add((item.Cage(type), item.Kind, item.Zone.Bar,
                                                     (item.Zone as SpiralZoneRow)?.Pitch)));
            }
            return rows.Select(r => (IReadOnlyList<DetailItem>)r.OrderBy(i => type == null ? 0 : i.Cage(type)).ThenBy(i => i.Kind).ToArray()).ToArray();
        }

        // Try each cage separately before combining identical details.
        internal static IEnumerable<IReadOnlyList<IReadOnlyList<DetailItem>>> Arrangements(
            PileTypeSchedule type, IReadOnlyList<IReadOnlyList<DetailItem>> details)
        {
            yield return details;
            if (type.CageSections == CageSections.EveryCage) yield break;
            if (details.SelectMany(row => row).Any(i => i.Shared != null)) yield break;
            var compact = details.Select(_ => new List<DetailItem>()).ToArray();
            var placements = details.SelectMany((row, index) => row.Select(item => (item, index)));
            foreach (var group in placements.GroupBy(p => (p.item.Kind, Cage: p.item.Cage(type),
                Zone: p.item.Kind == DetailKind.Spiral ? p.item.Zone.Row : p.item.Zone.Bar)).OrderBy(g => g.Key.Kind))
            {
                // A repeated ring can stay beside any of its cuts. Prefer a cut with no spiral.
                var choice = group.First();
                if (choice.item.Kind == DetailKind.Ring)
                    choice = group.Where(p => compact[p.index].Count == 0).DefaultIfEmpty(group.Last()).First();
                compact[choice.index].Add(choice.item);
            }
            var unique = compact.Cast<IReadOnlyList<DetailItem>>().ToArray();
            if (unique.Sum(r => r.Count) < details.Sum(r => r.Count)) yield return unique;
            if (type.Cages.Count < 2) yield break;
            foreach (var kind in new[] { DetailKind.Spiral, DetailKind.Ring })
            {
                if (kind == DetailKind.Ring)
                    unique = unique.Select(row => (IReadOnlyList<DetailItem>)row.SelectMany(i => DetailsScene.ByDiameter(type, i)).ToList()).ToArray();
                var rows = unique.Select(r => r.ToList()).ToList();
                bool changed = false;
                foreach (var group in unique.SelectMany(r => r).Where(i => i.Kind == kind).GroupBy(i => DetailsScene.Geometry(type, i)))
                {
                    var parts = group.OrderBy(i => i.Cage(type)).ToArray();
                    if (parts.Length < 2 || parts.Select(i => i.Cage(type)).Distinct().Count() != parts.Length) continue;
                    // Prefer a cut that would otherwise be left empty, especially when
                    // the spirals of these cages already share the preceding row.
                    var first = group.OrderBy(i => rows.First(r => r.Contains(i)).Count).First();
                    foreach (var row in rows)
                    {
                        int index = row.IndexOf(first);
                        if (index >= 0) row[index] = new DetailItem(kind, first.Zone, first.At, shared: parts);
                        row.RemoveAll(i => parts.Contains(i));
                    }
                    changed = true;
                }
                if (!changed) continue;
                unique = rows.Cast<IReadOnlyList<DetailItem>>().ToArray();
                yield return unique;
            }
        }

        internal static IEnumerable<IReadOnlyList<IReadOnlyList<DetailItem>>> WithNotes(PileTypeSchedule type,
            IReadOnlyList<IReadOnlyList<DetailItem>> assigned)
        {
            foreach (var rows in Arrangements(type, assigned))
            {
                yield return rows;
                if (rows.Any(row => row.Any(i => i.Kind == DetailKind.Spiral)))
                    yield return rows.Select(row => (IReadOnlyList<DetailItem>)row.Select(i => i.NotesBeside()).ToArray()).ToArray();
            }
        }

        /// <summary>The details with every ring's in the column right of its section's spirals (<see cref="DetailItem.Beside"/>).</summary>
        internal static IReadOnlyList<IReadOnlyList<DetailItem>> RingsToTheRight(IReadOnlyList<IReadOnlyList<DetailItem>> details)
            => details.Select(items => (IReadOnlyList<DetailItem>)items.Select(i => i.Kind == DetailKind.Ring ? i.ToTheRight() : i).ToList()).ToList();

        internal static IEnumerable<IReadOnlyList<IReadOnlyList<DetailItem>>> BesideSteps(
            IReadOnlyList<IReadOnlyList<DetailItem>> details)
        {
            if (!details.Any(row => row.Any(i => i.Kind == DetailKind.Ring))) yield break;
            yield return RingsToTheRight(details);
        }

        internal static IEnumerable<IReadOnlyList<IReadOnlyList<DetailItem>>> Rows(SectionsLayout step, PileTypeSchedule type)
        {
            var kept = step.Units.SelectMany(u => u.Details).ToList();
            if (kept.Count == 0) yield break;
            var assigned = step.Units.Select(u => u.Details).ToArray();
            // A compact layout can put a repeated ring under the last cut. In a row
            // put it alongside the first matching spiral, leaving later rows their full height.
            if (type.Cages.Count <= 1 && kept.Count(i => i.Kind == DetailKind.Ring) == 1)
            {
                var ring = kept.First(i => i.Kind == DetailKind.Ring);
                var first = Array.FindIndex(assigned, r => r.Any(i => i.Kind == DetailKind.Spiral));
                if (first >= 0 && step.Units[first].Cut.Ring?.Bar == ring.Zone.Bar && !assigned[first].Contains(ring))
                {
                    var paired = assigned.Select(r => r.Where(i => i != ring).ToList()).ToList();
                    paired[first].Add(ring.ToTheRight());
                    yield return paired;
                }
            }
            yield return RingsToTheRight(assigned);
        }

        // Refuses a list of the blocks that holds a null item, naming the list, as the platform's own checks name theirs.
        internal static void NoNullItem<T>(IReadOnlyList<T> items, string name) where T : class
        {
            for (int i = 0; i < items.Count; i++)
                if (items[i] == null) throw new ArgumentException("Item " + i + " is null.", name);
        }

        /// <summary>
        /// The viewport given, once its box holds what its scene draws: every primitive but the texts, mapped to paper. A
        /// type whose drawing passes its box is refused, never clipped: the message names the box.
        /// </summary>
        /// <param name="viewport">The viewport, its box and its scene.</param>
        /// <param name="sheet">The number of the type's sheet it is on, for the message: 2 unless the sections sheet's.</param>
        /// <exception cref="InvalidOperationException">The scene's drawing passes the viewport's box.</exception>
        internal static Viewport Holding(Viewport viewport, int sheet = 1)
        {
            Bounds drawn = viewport.Scene.Layers.SelectMany(l => l.Primitives).Where(p => !(p is Label))
                                   .Aggregate(Bounds.Empty, (bounds, p) => bounds.Union(p.Bounds));
            if (drawn.IsEmpty) return viewport;
            Bounds paper = Bounds.Of(new[]
            {
                viewport.Transform.ToPaper(new Point2(drawn.MinX, drawn.MinY)),
                viewport.Transform.ToPaper(new Point2(drawn.MaxX, drawn.MaxY)),
            });
            if (!viewport.Paper.Inflate(1e-6, 1e-6).Contains(paper))
            {
                InvalidOperationException refusal = NoFit("The box \"" + viewport.Id + "\" " + Show(viewport.Paper) + " does not hold its drawing "
                            + Show(paper) + ": the pile type does not fit sheet "
                            + sheet.ToString(CultureInfo.InvariantCulture) + ".");
                // SectionUnits.DetailsWidth allows for the pile and the words of both rings and spirals (#1608).
                if (viewport.Id.StartsWith(Details, StringComparison.Ordinal)
                    && (paper.MinX < viewport.Paper.MinX - 1e-6 || paper.MaxX > viewport.Paper.MaxX + 1e-6)) refusal.Data[DetailsKey] = true;
                throw refusal;
            }
            return viewport;
        }

        /// <summary>
        /// The reserved slots of a pile type's elevation sheet, none printed: in the cuts'
        /// order, the details slot of each section that holds no detail. The main bars (<see cref="MainBarsSlot"/>), the details of the pile's head and toe
        /// (<see cref="HeadDetailSlot"/>, <see cref="ToeDetailSlot"/>, #1411) and the
        /// details beside a section (<see cref="DetailsSlotId"/>, #1373) are no longer among them: they are drawn, each in the
        /// viewport of that id, whose box the layout keeps apart from the slots.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The sections do not fit the middle column, or a detail's zone has no bar to draw.</exception>
        public static IReadOnlyList<SheetSlot> Slots(SheetSize size, PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return Layout.Of(size, type).Slots.AsReadOnly();
        }

        /// <summary>
        /// Refuses a composition whose boxes overlap or pass the frame's drawing area. Boxes that only touch do not overlap.
        /// </summary>
        /// <param name="boxes">Each box with its name.</param>
        /// <param name="inside">The frame's drawing area.</param>
        /// <exception cref="InvalidOperationException">A box passes the drawing area, or two boxes overlap: the message names them.</exception>
        internal static void Check(IReadOnlyList<(string Id, Bounds Paper)> boxes, Bounds inside)
        {
            string conflict = Conflict(boxes, inside);
            if (conflict != null) throw NoFit(conflict);
        }

        /// <summary>
        /// The refusal of a type whose drawings do not fit a sheet, marked as one (<see cref="IsNoFit"/>), so the window can say
        /// that cause and claim it for no other refusal (#1748).
        /// </summary>
        internal static InvalidOperationException NoFit(string message)
        {
            var refusal = new InvalidOperationException(message);
            refusal.Data[NoFitKey] = true;
            return refusal;
        }

        /// <summary>Whether a refusal says that the drawings do not fit the sheet (<see cref="NoFit"/>).</summary>
        internal static bool IsNoFit(Exception refusal) => refusal != null && refusal.Data.Contains(NoFitKey);

        /// <summary>Whether it says that the ring and spiral details are too wide for a pile of this diameter.</summary>
        internal static bool IsDetailsTooWide(Exception refusal) => refusal != null && refusal.Data.Contains(DetailsKey);

        private const string Details = "details-", NoFitKey = "rebarx.no-fit", DetailsKey = "rebarx.details-too-wide";

        // What Check refuses, said as it says it, or null where the boxes keep to the drawing area and apart. The sections sheet
        // checks its boxes so too.
        internal static string Conflict(IReadOnlyList<(string Id, Bounds Paper)> boxes, Bounds inside)
        {
            foreach ((string id, Bounds paper) in boxes)
                if (!inside.Contains(paper))
                    return "The box \"" + id + "\" " + Show(paper) + " passes the frame's drawing area " + Show(inside) + ".";
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                {
                    Bounds a = boxes[i].Paper, b = boxes[j].Paper;
                    double across = Math.Min(a.MaxX, b.MaxX) - Math.Max(a.MinX, b.MinX);
                    double up = Math.Min(a.MaxY, b.MaxY) - Math.Max(a.MinY, b.MinY);
                    if (across > 1e-9 && up > 1e-9)
                        return "The boxes \"" + boxes[i].Id + "\" " + Show(a) + " and \"" + boxes[j].Id + "\" " + Show(b) + " overlap.";
                }
            return null;
        }

        // CAD clips at the viewport, including text and dimension parts which
        // Holding cannot measure from the model bounds. Only take unused paper.
        internal static void HoldInk(SheetSize size, List<Viewport> views)
        {
            var room = RebarXSheet3.Room(size);
            for (int i = 0; i < views.Count; i++)
            {
                var view = views[i];
                var ink = NarrowSections.Ink(view, printed: true);
                if (view.Paper.Inflate(1e-6, 1e-6).Contains(ink)) continue;
                // Include the half-width of the printed dimension stroke at its end.
                const double halfPen = 0.25 / 2;
                var box = view.Paper.Union(ink.Inflate(halfPen, halfPen));
                if (!room.Contains(box) || views.Any(v => v != view && v.Paper.Intersects(box))) continue;
                var transform = view.Transform;
                views[i] = new Viewport(view.Id, view.Scene, Placed(box, transform.Ratio,
                    transform.VerticalExaggeration, transform.ToPaper(new Point2(0, 0))));
            }
        }

        private static string Show(Bounds b)
            => string.Format(CultureInfo.InvariantCulture, "({0:0.##}, {1:0.##})-({2:0.##}, {3:0.##})", b.MinX, b.MinY, b.MaxX, b.MaxY);

        /// <summary>A viewport's transform at 1:<paramref name="ratio"/> across, its scene's origin on the paper point given.</summary>
        internal static PaperTransform Placed(Bounds paper, double ratio, double verticalExaggeration, Point2 origin)
        {
            double scale = 1000 / ratio, up = scale * verticalExaggeration;
            var centre = new Point2((paper.Centre.X - origin.X) / scale, (paper.Centre.Y - origin.Y) / up);
            return PaperTransform.AtRatio(paper, ratio, verticalExaggeration, centre);
        }

        // ---- the paper space: the frame, its grid reference and the blocks -------------------------------------------------

        /// <summary>What a sheet's title block names: what the sheet shows and its number among the project's sheets.</summary>
        internal readonly struct SheetTitle
        {
            internal SheetTitle(string shows, int number)
            {
                Shows = shows;
                Number = number;
            }

            /// <summary>What the sheet shows, the last part of the line under the title (blk:224).</summary>
            internal string Shows { get; }

            /// <summary>The sheet's number among the project's sheets: the drawing number's and SHEET n OF m's.</summary>
            internal int Number { get; }
        }

        internal static string PartyBox(PartyRole role) => PartyRoles.First(p => p.Value == role).Key;
        internal static int RevisionCount => RevisionRows;

        internal static SheetColumnLayout StackColumn(SheetSize size, TitleBlock titleBlock, IReadOnlyList<string> notes,
            IReadOnlyList<Party> parties, IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references,
            IReadOnlyList<KeyPlanPile> keyPlan, int entries)
        {
            bool Filled(string id)
            {
                switch (id)
                {
                    case "title": return true;
                    case "project": return !string.IsNullOrWhiteSpace(titleBlock.Project);
                    case "revisions": return revisions.Count > 0;
                    case "references": return references.Count > 0;
                    case "notes": return notes.Any(n => !string.IsNullOrWhiteSpace(n));
                    case "legend": return entries > 0;
                    case "keyplan": return keyPlan != null && keyPlan.Count > 0;
                    default: return PartyRoles.TryGetValue(id, out PartyRole role) && parties.Any(p => p.Role == role);
                }
            }

            var blocks = Column(size, notes.Count, revisions, references.Count, keyPlan, out _, entries);
            return new SheetColumn(blocks.Where(b => Filled(b.Id)).Reverse().ToArray()).Stack(BlocksColumn(size));
        }

        /// <summary>
        /// A type's sheet's paper space: the frame, its grid reference and the blocks column, the title block naming the sheet
        /// as <paramref name="heading"/> says. The elevation sheet and the sections sheet (<see cref="RebarXSheet3"/>) share it, so the
        /// blocks stand in the same place on every sheet of a type (the owner on #660, -7834871397).
        /// </summary>
        internal static Scene Paper(PileTypeSchedule type, SheetTitle heading, TitleBlock titleBlock, IReadOnlyList<string> notes,
                                    IReadOnlyList<Party> parties, IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references,
                                    IReadOnlyList<KeyPlanPile> keyPlan, int sheets, string version, SheetSize size, Func<string, double> projectWidth,
                                    IEnumerable<Scene> views, Action<IReadOnlyList<string>> leftOut, Action<SheetColumnLayout> column)
        {
            if (leftOut == null) throw new ArgumentNullException(nameof(leftOut));
            var legend = SheetLegend.Of(type, views, notes);
            int lines = legend.Sum(e => SheetBlockContent.LegendLines(e.Meaning, size.TitleColumnWidth, projectWidth).Count);
            var layout = StackColumn(size, titleBlock, notes, parties, revisions, references, keyPlan, lines);
            column?.Invoke(layout);
            if (layout.LeftOut.Count > 0) leftOut(layout.LeftOut);
            // Both first-row variants have the same height. Only the final stack decides whether the name repeats.
            bool contractorShown = layout.Placed.Any(p => p.Box.Id == "contractor");
            var layers = new List<Layer> { SheetFrame.Build(size, Margin), Frames(layout) };
            foreach (var (block, box) in layout.Placed.Reverse())
            {
                IReadOnlyList<Primitive> content = block.Id == "legend" ? SheetBlockContent.Legend(box, legend, projectWidth)
                    : Content(block.Id, box, contractorShown, type, heading, titleBlock, notes, parties, revisions, references, keyPlan, sheets, size, projectWidth);
                if (block.Id == "references" || block.Id == "revisions")
                {
                    // The table's sides and bottom belong to the column. Keep its rule below the heading.
                    content = content.Select(p => p is Polyline border && border.Closed
                        ? new Polyline(border.Entity, new[] { border.Points[0], border.Points[1] }, false, border.Stroke)
                        : p).ToArray();
                }
                if (content.Count > 0) layers.Add(new Layer("block." + block.Id, SheetRoles.Text, content, 0));
            }
            layers.Insert(1, Grid(size, layout.Free, layers));
            return new Scene(new Point2(0, 0), layers, 1, version);
        }

        private static Layer Frames(SheetColumnLayout layout)
        {
            var stroke = new StrokeStyle(SheetRoles.TableBorder, LineKind.Solid, 0.5, SizeUnit.Paper);
            var parts = new List<Primitive>();
            // The sheet frame supplies the other three sides, including the free space above the boxes.
            var column = layout.Rectangles.Single();
            parts.Add(new Polyline(default, new[] { new Point2(column.MinX, column.MinY), new Point2(column.MinX, column.MaxY) }, false, stroke));
            foreach (var line in layout.Lines.Reverse())
                parts.Add(new Polyline(default, new[] { line.Start, line.End }, false, stroke));
            foreach (var (block, box) in layout.Placed.Reverse())
                if (block.Id != "title")
                    parts.Add(new Label(default, new Point2(box.MinX + SheetBlocks.LabelInsetMm, box.MaxY - 0.5),
                        block.Name, SheetBlocks.LabelCapMm, SizeUnit.Paper, LabelAlignment.TopLeft, 0, SheetRoles.BlockLabel));
            return new Layer("sheet.blocks", SheetRoles.TableBorder, parts, 0);
        }

        // Keep the mark on the centre line. Stop at the frame if extending it would strike text.
        private static Layer Grid(SheetSize size, Bounds free, List<Layer> layers)
        {
            var grid = SheetFrame.BuildGrid(size, Margin);
            var mark = grid.Primitives.OfType<Polyline>().Single(p => p.Bounds.MaxX == size.Width && p.Bounds.MinY == size.Height / 2);
            double radius = mark.Stroke.Width / 2;
            var reach = mark.Bounds.Inflate(radius, radius);
            if (!free.IsEmpty && reach.MinY > free.MinY) return grid;
            var paper = new PaperTransform(size.Paper, 1, 1, size.Paper.Centre);
            var font = SheetFont.Read(out _);
            if (font != null && !layers.SelectMany(l => l.Primitives).OfType<Label>()
                .Any(l => reach.Intersects(FontMeasure.OnPaper(l, paper, font)))) return grid;
            var shorter = new Polyline(default, new[] { mark.Points[0], new Point2(size.Width - Margin, size.Height / 2) }, false, mark.Stroke);
            return new Layer(grid.Id, SheetRoles.Grid, grid.Primitives.Select(p => p == mark ? shorter : p).ToArray(), 0);
        }

        // Reserve all original slots and gaps before filtering. This preserves list pagination and the old
        // plan height. Neither removed boxes nor removed gaps can enlarge the plan.
        internal static IReadOnlyList<SheetColumnBox> Column(SheetSize size, int notes, IReadOnlyList<Revision> revisions, int references,
                                                       IReadOnlyList<KeyPlanPile> keyPlan, out double over, int entries = SheetLegend.Most)
        {
            var blocks = new List<SheetColumnBox>();
            double least = keyPlan != null && keyPlan.Count > 0 ? KeyPlanLeastMm(keyPlan) : SheetBlocks.LabelBandMm;
            foreach (string id in SheetBlocks.OwnerOrder)
            {
                if (id == "code") continue;
                Labels.TryGetValue(id, out string label);
                double height = id == "keyplan" ? least : Height(id, notes, revisions, references, entries);
                blocks.Add(new SheetColumnBox(id, label, height));
            }
            double spare = BlocksColumn(size).Height - blocks.Sum(b => b.Height) - SheetBlocks.GapMm * (blocks.Count - 1);
            over = spare < -1e-9 ? -spare : 0;
            int plan = blocks.FindIndex(b => b.Id == "keyplan");
            blocks[plan] = new SheetColumnBox("keyplan", Labels["keyplan"], least + Math.Max(0, spare));
            return blocks;
        }

        // Each block's height from its content (SheetBlockContent's heights, the example's).
        private static double Height(string id, int notes, IReadOnlyList<Revision> revisions, int references, int entries)
        {
            switch (id)
            {
                case "title": return SheetBlockContent.IsoTitleBlockHeightMm();
                case "project": return SheetBlockContent.ProjectHeightMm();
                case "revisions": return SheetBlockContent.RevisionsHeightMm(RevisionRows, Shown(revisions).Count);
                case "references": return SheetBlockContent.ReferencesHeightMm(references);
                case "legend": return SheetBlockContent.LegendHeightMm(entries);
                case "notes": return SheetBlockContent.NotesHeightMm(notes);
                default: return SheetBlockContent.PartyHeightMm();
            }
        }

        // What each block holds: the title and the project from Settings, the parties, the revisions and the references from
        // their tables (#1264), the notes as given (SheetNotes, #1450); the key plan from the schedule's key plan piles (#736).
        private static IReadOnlyList<Primitive> Content(string id, Bounds box, bool contractorShown, PileTypeSchedule type, SheetTitle heading, TitleBlock titleBlock,
                                                        IReadOnlyList<string> notes, IReadOnlyList<Party> parties,
                                                        IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references,
                                                        IReadOnlyList<KeyPlanPile> keyPlan, int sheets, SheetSize size, Func<string, double> projectWidth)
        {
            switch (id)
            {
                case "title":
                    // blk:223-224: the title and the line under it, without a pile count where the one typed can't be used (#1839).
                    string subtitle = (type.PilesKnown() ? PileCount(type.Piles) + " \u00B7 " : "") + "DIAMETER " + Whole(type.Row.Diameter)
                                      + " \u00B7 " + heading.Shows;
                    Revision latest = revisions.LastOrDefault();
                    string owner = contractorShown && SheetFont.SameContractor(titleBlock, parties)
                        ? "" : titleBlock.PrintedOwner(text => SheetFont.Fits(text, projectWidth, 2, box.Width));
                    return SheetBlockContent.IsoTitleBlock(box, owner, titleBlock.DocumentType,
                        SheetFont.Titles(titleBlock, projectWidth, box.Width)(type.Mark).Text, subtitle, titleBlock.DrawnBy, titleBlock.CheckedBy, titleBlock.ApprovedBy,
                        titleBlock.Scale, size.Name, "mm / m", heading.Number.ToString(CultureInfo.InvariantCulture) + " OF "
                        + sheets.ToString(CultureInfo.InvariantCulture), titleBlock.DrawingNumber(type.Mark, heading.Number, latest?.Rev),
                        latest?.Rev, latest?.Date, projectWidth);
                case "project":
                    return SheetBlockContent.Project(box, titleBlock.Project, null, null, projectWidth);
                case "revisions":
                    // The last RevisionRows revisions, oldest first: the table grows upward, so the newest is the highest.
                    IReadOnlyList<SheetRevision> shown = Shown(revisions)
                        .Select(r => new SheetRevision(r.Rev, r.Date, r.Description, r.By, r.Checked, r.Approved)).ToArray();
                    return SheetBlockContent.Revisions(box, shown, RevisionColumns.All, RevisionRows, projectWidth);
                case "references":
                    return SheetBlockContent.References(box, references.Select(r => (r.Type, r.Document)).ToArray(), projectWidth);
                case "notes":
                    return SheetBlockContent.Notes(box, notes);
                case "keyplan":
                    return KeyPlan(box, type, keyPlan);
                default:
                    // Print the first party of this role.
                    if (PartyRoles.TryGetValue(id, out PartyRole role) && parties.FirstOrDefault(p => p.Role == role) is Party party)
                        return SheetBlockContent.Party(box, party.Name, party.ArabicName, party.Address, 0, projectWidth);
                    return Array.Empty<Primitive>();
            }
        }

        // The revisions the revisions block shows: its last RevisionRows, all of them when there are fewer, oldest first as the
        // list gives them.
        private static IReadOnlyList<Revision> Shown(IReadOnlyList<Revision> revisions)
            => revisions.Skip(Math.Max(0, revisions.Count - RevisionRows)).ToArray();

        // Allow 30 mm of margins and 7 mm per interval for up to four rows. A mark starts 2.6 mm above
        // its dot and its 1.8 mm capitals plus descent clear the next dot's 1.6 mm radius. In 34 mm the N
        // stands 7.5 mm above the foot, above the caption at 4 mm plus its capitals and descent.
        private static double KeyPlanLeastMm(IReadOnlyList<KeyPlanPile> keyPlan)
        {
            int rows = keyPlan.Select(k => k.Pile.Row.Y.Value).Distinct().Count();
            return Math.Max(34, 30 + 7 * (Math.Min(rows, 4) - 1));
        }

        // The key plan block (the agreed blocks page, blk:187-199; #736): each pile the schedule's key plan shows as a dot with
        // its mark, the type's own filled and any other open, scaled to fit the room and centred in it, north up; a north arrow
        // at the top right and a caption at the foot. Nothing without piles, or in a box too small for the room.
        internal static IReadOnlyList<Primitive> KeyPlan(Bounds box, PileTypeSchedule type, IReadOnlyList<KeyPlanPile> keyPlan)
        {
            if (keyPlan == null || keyPlan.Count == 0 || box.Width <= 70 || box.Height <= 30) return Array.Empty<Primitive>();
            const double cap = 1.8, arrowHeight = 9;
            double ax = box.MaxX - 18;
            double left = box.MinX + 25, right = box.MaxX - 45;
            double bw = right - left, top = box.MaxY - 14, bh = box.Height - 30;
            double minX = keyPlan.Min(k => k.Pile.Row.X.Value), maxX = keyPlan.Max(k => k.Pile.Row.X.Value);
            double minY = keyPlan.Min(k => k.Pile.Row.Y.Value), maxY = keyPlan.Max(k => k.Pile.Row.Y.Value);
            double xr = maxX - minX, yr = maxY - minY;
            double s = Math.Min(bw / Math.Max(1e-9, xr), bh / Math.Max(1e-9, yr));
            double ox = left + (bw - s * xr) / 2, oy = top - bh + (bh - s * yr) / 2;
            var primitives = new List<Primitive>();
            foreach (KeyPlanPile pile in keyPlan)
            {
                var at = new Point2(ox + (pile.Pile.Row.X.Value - minX) * s, oy + (pile.Pile.Row.Y.Value - minY) * s);
                primitives.Add(new Marker(default(EntityRef), at, pile.OwnType ? MarkerKind.Dot : MarkerKind.Ring, 3.2, SizeUnit.Paper, SheetRoles.Text));
                // Fit the mark after locating the dot. The arrow's head is wider than its N.
                string mark = pile.Pile.Row.Mark;
                if (string.IsNullOrWhiteSpace(mark)) continue;
                double y = at.Y + 2.6;
                double edge = y + cap >= box.MaxY - 13 - arrowHeight
                    ? ax - arrowHeight / 4 - SheetBlocks.LabelInsetMm : box.MaxX;
                double width = SheetFont.PrintedMm(mark) * Label.CapHeightPerEm / TextMm;
                double em = cap / Label.CapHeightPerEm;
                if (width * em > edge - box.MinX)
                    em = NameFit.Of(mark, edge - box.MinX, cap, em, 0, 1, 1, _ => width).Em;
                double half = width * em / 2;
                double x = Math.Max(box.MinX + half, Math.Min(at.X, edge - half));
                PlanText(primitives, x, y, mark, em * Label.CapHeightPerEm);
            }
            // Symbol sizes are in device-independent pixels. Keep the 9 mm head and its tip 13 mm below the top.
            primitives.Add(new Symbol(default, SymbolKind.NorthArrow, new Point2(ax, box.MaxY - 13 - arrowHeight / 2), arrowHeight * 96 / 25.4));
            int own = keyPlan.Count(k => k.OwnType);
            PlanText(primitives, box.Centre.X, box.MinY + 4, "PILE TYPE " + type.Mark + ": THIS DRAWING (" + PileCount(own) + ")", 1.8);
            return primitives.AsReadOnly();
        }

        // A count of piles in words, as the title block and the key plan's caption both give it (#1413): "1 PILE", and
        // "n PILES" for any other n.
        private static string PileCount(int piles)
            => piles.ToString(CultureInfo.InvariantCulture) + (piles == 1 ? " PILE" : " PILES");

        private static void PlanText(List<Primitive> primitives, double x, double y, string text, double cap)
        {
            if (!string.IsNullOrWhiteSpace(text))
                primitives.Add(new Label(default(EntityRef), new Point2(x, y), text, cap, SizeUnit.Paper, LabelAlignment.BottomCentre, 0, SheetRoles.Text));
        }

        private static string Whole(double value) => value.ToString("0", CultureInfo.InvariantCulture);

        // ---- the places of one type's sheet ------------------------------------------------------------------------------

        internal sealed class Layout
        {
            private readonly SheetSize _size;
            private Layout(SheetSize size) => _size = size;

            public Bounds Elevation;
            public Bounds MainBars;
            public Bounds HeadDetail, ToeDetail;
            internal HeadDetailScene.Plan HeadPlan;
            internal ToeDetailScene.Plan ToePlan;
            public Point2 CutOff;
            public SectionsLayout Sections;                               // the sections the middle column draws, at their scale
            public bool Heading;                                          // whether the main bars' title and note are drawn (#1707)
            public string DetailsLeftOut;                                 // why the details are left out, or null
            public List<SheetSlot> Slots;
            public List<double> Units;                                    // each unit's height down the column
            public double Stack;                                          // the middle column's height: the row and the units
            public bool OneColumn;                                        // whether the details stand in one column (#1670)
            internal bool Refit;
            public bool Under;                                            // whether the toe's detail stands under the head's (#2483)
            public bool DetailsPass;                                      // whether that column is too short for them
            public Label SeeSections;                                     // the line that sends to the sections sheet, or null
            public Bounds SeeSectionsBox;                                 // its room, under the head and toe row

            internal static bool NeedsStack(SheetSize size) => RebarXSheet3.Room(size).Width < ElevationWidth + HeadWidth + ToeGap + ToeWidth;
            internal bool EndsOnNext;

            // When the ordinary row is wider than the drawing room, stack the ends.
            // Keep the paper's top band for the section reference, clear of the cage.
            internal static Layout Narrow(SheetSize size, PileTypeSchedule type)
            {
                if (CageHeight(size, type) < LeastCageMm) return null;
                Bounds room = RebarXSheet3.Room(size);
                double ratio = ElevationRatioOf(size, type);
                double bars = MainBarsRight(size, type, true) + MainBarsGap / 2 + 4;
                double right = type.Row.Diameter / (2 * ratio) + ElevationScene.CalloutReachMm;
                // Allow the toe leader to start past the centred NTS title.
                double left = Math.Max(ElevationScene.LeftMm(size, type, ratio, right) + MiddleGap / 2,
                    SheetFont.PrintedMm(ToeDetailScene.Name) + SheetFont.PrintedMm(ElevationScene.NameOnSheet(type)) * TitleMm / TextMm / 2 + 8);
                double axis = bars + left;
                double edge = axis + Math.Max(left, right);
                var layout = new Layout(size)
                {
                    MainBars = new Bounds(room.MinX, room.MinY, bars, room.MaxY),
                    Sections = new SectionsLayout(SectionRatio, 1),
                    Slots = new List<SheetSlot>(),
                    Refit = true,
                    Heading = true,
                    Under = true
                };
                double x = edge + MiddleGap, end = room.MaxX - 6;
                // Keep the cuts here if a column under the two standard slots holds them.
                double below = room.MaxY - SheetFrame.CentringMarkReachMm - HeadHeight - ToeHeight - 2 * DetailsClearMm;
                if (x < end && below > room.MinY && PileSections.CutsOf(type).Count <= MostSections)
                {
                    var column = new Bounds(x, room.MinY, end, below);
                    var sections = RebarXSheet3.BelowEnds(size, type, column);
                    if (sections != null && layout.StackEnds(type, x, end, below + DetailsClearMm))
                    {
                        layout.Sections = sections;
                        layout.Slots = sections.Slots().ToList();
                    }
                }
                if (layout.Sections.Units.Count == 0 && !layout.StackEnds(type, x, end))
                {
                    layout.EndsOnNext = true;
                    edge = room.MaxX;
                    axis = (bars + edge) / 2;
                    if (!layout.StackEnds(type, room.MinX + 6, room.MaxX - 6))
                        throw NoFit("The head and toe do not fit the details sheet.");
                }
                layout.Elevation = new Bounds(bars, room.MinY, edge, room.MaxY);
                layout.CutOff = new Point2(axis, size.Height - Margin - CutOffDepth(size, type));
                return layout;
            }

            private bool StackEnds(PileTypeSchedule type, double x, double right, double? floor = null)
            {
                double width = right - x;
                double across = ElevationRatioOf(_size, type);
                if (width < HeadDetailScene.MinimumWidth(type, across)) return false;
                Bounds room = RebarXSheet3.Room(_size);
                double top = room.MaxY - 12;
                double bottom = floor ?? (room.MinY + 12);
                double height = top - bottom - DetailsClearMm;
                foreach (double ratio in DetailParts.Ratios.TakeWhile(r => r < across).Concat(new[] { across }))
                {
                    if (width < HeadDetailScene.MinimumWidth(type, ratio)) continue;
                    IEnumerable<(Bounds Head, Bounds Toe)> Slots()
                    {
                        if (EndsOnNext)
                        {
                            foreach (var w in new[] { (width - DetailsClearMm) / 2, HeadDetailScene.MinimumWidth(type, ratio), HeadDetailScene.OneLineWidth(type, ratio) })
                                if (w >= HeadDetailScene.MinimumWidth(type, ratio) && w + DetailsClearMm < width)
                                    yield return (new Bounds(x, bottom, x + w, top), new Bounds(x + w + DetailsClearMm, bottom, right, top));
                        }
                        var heights = new[] { height / 2, height - ToeHeight, HeadHeight }.AsEnumerable();
                        if (EndsOnNext) heights = heights.Concat(Enumerable.Range(0, 21).Select(i => height / 2 + (i - 10) * 4));
                        foreach (double tall in heights.Distinct())
                            yield return (new Bounds(x, top - tall, right, top), new Bounds(x, bottom, right, bottom + height - tall));
                    }
                    foreach (var slot in Slots())
                    {
                        var head = HeadDetailScene.ForStack(type, ratio, slot.Head.Width, slot.Head.Height);
                        if (head == null) continue;
                        var toe = ToeDetailScene.PlanAt(type, slot.Toe.Width, slot.Toe.Height, ratio);
                        if (toe == null) continue;
                        head.Ordered = toe.Ordered = true;
                        HeadPlan = head;
                        ToePlan = toe;
                        HeadDetail = slot.Head;
                        ToeDetail = slot.Toe;
                        try
                        {
                            if (DetailViews(type, "place").All(v => CentringMarks.Words(v).All(w => v.Paper.Contains(w)))) return true;
                        }
                        catch (InvalidOperationException ex) when (IsNoFit(ex)) { continue; }
                    }
                }
                return false;
            }

            private Layout Referenced(PileTypeSchedule type, int first)
            {
                if (Sections.Units.Count > 0) return this;
                try { RebarXSheet3.Pages(_size, type); }
                catch (InvalidOperationException ex) when (IsNoFit(ex)) { return this; }
                var copy = (Layout)MemberwiseClone();
                var cuts = PileSections.CutsOf(type);
                int start = RebarXSheet3.FirstSection(_size, type, first);
                int last = first + RebarXSheet3.Count(_size, type);
                string text = (cuts.Count == 1 ? "SECTION " + cuts[0].Letter : "SECTIONS " + cuts[0].Letter + " TO " + cuts.Last().Letter)
                    + (last == start ? ": SEE SHEET " : ": SEE SHEETS ") + start.ToString(CultureInfo.InvariantCulture)
                    + (last == start ? "" : "\u2013" + last.ToString(CultureInfo.InvariantCulture));
                // On wider drawing areas the section reference can reach the top centring mark.
                double x = Math.Min(CutOff.X, _size.Width / 2 - CentringMarks.ClearMm - 0.1 - SheetFont.PrintedMm(text) / 2);
                copy.SeeSections = new Label(default, new Point2(x, Elevation.MaxY - 6), text, TextMm, SizeUnit.Paper,
                    LabelAlignment.Centre, 0, SheetRoles.Text);
                return copy;
            }

            // Try each cage separately, then share matching details. If only the sections
            // fit at this scale, move the complete set to the type's sections sheets.
            /// <summary>Choose the sections first, then use the remaining room for the head and toe.</summary>
            public static Layout Of(SheetSize size, PileTypeSchedule type, int first = 1)
            {
                var font = SheetFont.Read(out _);
                var narrow = RebarXSheet3.Narrow(size, type);
                if (narrow != null) return narrow.Referenced(type, first);
                var step = BeforeEnlargement(size, type, font, first);
                if (font == null) return step;
                Layout best = step.LargerPair(size, type);
                if (best.Sections.Units.Count == 1 && best.Sections.AllDetails.Any(i => i.Shared != null))
                    best = SeparateCages(size, type, best, false) ?? SeparateCages(size, type, best, true) ?? best;
                // A long spiral can leave too little height for the head and toe even when
                // the sections fit. Try the ring alongside at the same scale before accepting that loss.
                if (best.Sections.Below.Count > 0 || best.HeadPlan == null || best.HeadPlan.Ratio <= ElevationRatioOf(size, type)
                    || step.Sections.Units.Count == 0 || step.DetailsLeftOut != null) return best;
                var cuts = step.Sections.Units.Select(u => u.Cut).ToArray();
                var rows = step.Sections.Units.Select(u => u.Details).ToArray();
                var alternatives = BesideSteps(rows);
                bool CanCompact(IReadOnlyList<DetailItem> row) => row.Count >= 2 && row[0].Kind == DetailKind.Spiral &&
                    row.Any(i => i.Kind == DetailKind.Ring) && DetailsScene.Geometry(type, row[0]).A / step.Sections.Ratio >= 35;
                // Try tighter gaps in paired details before reducing the head scale.
                if (rows.All(CanCompact) || rows.Any(CanCompact) && !type.Placements.Any(p => p.InCap && p.Role == BarRole.Spiral))
                    alternatives = alternatives.Concat(new[] { rows.Select(r => CanCompact(r)
                        ? r.Select(i => i.CompactPair()).ToArray() : r).ToArray() });
                foreach (var items in alternatives)
                {
                    Layout At((double Width, double Height) head, double aside)
                        => Place(size, type, cuts, items, step.Sections.Ratio, Inside(size), heading: step.Heading, aside: aside, head: head);
                    Layout candidate = OffTheMark(size, type, Inside(size), aside => At((HeadWidth, HeadHeight), aside));
                    if (candidate.Refusal(Inside(size)) != null) continue;
                    candidate = Roomier(size, candidate, type, Inside(size), At, useMargins: true);
                    candidate = (items.Any(r => r.Any(i => i.Compact)) ? candidate : RowAt(size, type, candidate) ?? candidate).LargerPair(size, type);
                    if (candidate.HeadPlan.Ratio < best.HeadPlan.Ratio
                        || candidate.HeadPlan.Ratio == best.HeadPlan.Ratio && candidate.HeadPlan.Turns && !best.HeadPlan.Turns)
                        best = candidate;
                    if (best.HeadPlan.Ratio <= ElevationRatioOf(size, type)) break;
                }
                return best;
            }

            // Try the first cage next to its cut and the remaining cages across the free paper below.
            // Compare with the finished sheet so the head and toe retain their scales.
            private static Layout SeparateCages(SheetSize size, PileTypeSchedule type, Layout original, bool single)
            {
                var cuts = new[] { original.Sections.Units.Single().Cut };
                var items = Assign(cuts, type).Single();
                var cages = items.GroupBy(i => i.Cage(type)).OrderBy(g => g.Key).ToArray();
                if (cages.Length < 2) return null;
                double ratio = original.Sections.Ratio;
                var first = single ? cages[0].Take(1).ToArray() : cages[0].ToArray();
                var top = RingsToTheRight(new IReadOnlyList<DetailItem>[] { first.Select(i => i.CompactPair()).ToArray() });
                var rows = cages.SelectMany(g => g).Except(first).Select(i => i.CompactPair()).GroupBy(i => i.Kind).Select(g => g.ToArray()).ToArray();
                double width = SectionUnits.DetailsWidth(type, ratio);
                double[] heights = rows.Select(r => r.Max(i => DetailsScene.Height(type, new[] { i }, ratio)) + 3.5).ToArray();
                double extra = heights.Sum(h => h + SectionUnits.GapMm);
                Layout At((double Width, double Height) head, double aside)
                {
                    var layout = Place(size, type, cuts, top, ratio, Inside(size), heading: original.Heading, aside: aside, head: head, row: true, extra: extra);
                    var section = layout.Sections.Units.Single();
                    double y = section.Section.MinY;
                    for (int j = 0; j < rows.Length; j++)
                    {
                        y -= SectionUnits.GapMm;
                        double x = section.Section.MinX;
                        foreach (var item in rows[j])
                        {
                            layout.Sections.Below.Add(("cage-" + item.Cage(type) + "-" + item.Kind, item, new Bounds(x, y - heights[j], x + width, y)));
                            x += width + SectionUnits.DetailsGapMm;
                        }
                        y -= heights[j];
                    }
                    return layout;
                }
                var candidate = OffTheMark(size, type, Inside(size), aside => At((HeadWidth, HeadHeight), aside));
                if (candidate.Refusal(Inside(size)) != null) return null;
                candidate = Roomier(size, candidate, type, Inside(size), At, useMargins: true).LargerPair(size, type);
                return candidate.HeadPlan.Ratio <= original.HeadPlan.Ratio && candidate.ToePlan.Ratio <= original.ToePlan.Ratio ? candidate : null;
            }

            internal Viewport[] DetailViews(PileTypeSchedule type, string version, EndNotes shown = null)
                => new[]
                {
                    Holding(new Viewport(HeadDetailSlot, HeadDetailScene.Draw(type, HeadPlan, version, shown),
                        Placed(HeadDetail, HeadPlan.Ratio, 1, HeadDetailScene.Origin(HeadDetail, HeadPlan)))),
                    Holding(new Viewport(ToeDetailSlot, ToeDetailScene.Draw(type, ToePlan, version, shown),
                        Placed(ToeDetail, ToePlan.Ratio, 1, ToeDetailScene.Origin(type, ToeDetail, ToePlan))))
                };

            internal static Layout BeforeEnlargement(SheetSize size, PileTypeSchedule type, TrueTypeFont font, int first = 1)
            {
                // Preserve the existing choice of row and section scale.
                Layout step = Chosen(size, type, first);
                // Without the sheet's font nothing can be measured to fit: the step stays, or is refused, as it is.
                if (font != null && step.Under && (step.HeadPlan.Ratio > 50 || step.HeadDetail.MaxX > BlocksColumn(size).MinX + 1e-9))
                {
                    step.Refit = true;
                    step.GrowDetails(size, type, font);
                    return step;
                }
                return RowAt(size, type, step) ?? step;
            }

            // Work from the finished sheet so that changing the pair cannot change which sections or bars print.
            private Layout LargerPair(SheetSize size, PileTypeSchedule type)
            {
                double elevation = ElevationRatioOf(size, type);
                if (HeadPlan == null) return this;
                double larger = DetailParts.Ratios.Last(r => r < elevation - 1e-9);
                // At the chosen ratio spare height can restore stop levels even if enlargement is unnecessary.
                if (HeadPlan.Ratio < elevation - 1e-9)
                    return !ToePlan.Stops && type.Laps.Count > 0 ? PairAt(size, type, HeadPlan.Ratio, false) ?? this : this;
                foreach (double ratio in new[] { larger, elevation })
                {
                    if (ratio >= HeadPlan.Ratio - 1e-9) break;
                    Layout next = PairAt(size, type, ratio, false) ?? PairAt(size, type, ratio, true);
                    if (next != null) return next;
                }
                return this;
            }

            private Layout PairAt(SheetSize size, PileTypeSchedule type, double ratio, bool under)
            {
                double x = HeadDetail.MinX, right = BlocksColumn(size).MinX - MiddleGap / 2;
                double oldHeight = HeadDetail.MaxY - ToeDetail.MinY;
                double room = Inside(size).Height - 2 * SheetFrame.CentringMarkReachMm - (Stack - oldHeight);
                double toeHeight = Math.Max(ToeHeight, ToeDetailScene.Height(type, ToePlan, ratio));
                double available = room - (under ? ToeHeight + DetailsClearMm : 0);
                if (available <= 0 || ToeHeight > room) return null;

                double least = HeadDetailScene.MinimumWidth(type, ratio);
                double width = right - x;
                // Give the head its normal width if possible, then let the toe use the spare millimetres.
                var widths = under ? new[] { Math.Min(width, HeadWidth), width } : new[] { Math.Max(HeadWidth, HeadDetailScene.OneLineWidth(type, ratio)), Math.Max(HeadWidth, least), least };
                foreach (double across in widths.Distinct())
                {
                    double toeLeft = under ? x : x + across + ToeGap;
                    if (!under && toeLeft + ToeWidth > right && x + across + ToeWidth < right)
                        toeLeft = right - ToeWidth;
                    if (toeLeft >= right) continue;
                    var head = HeadDetailScene.Enlarged(type, HeadPlan, ratio, across, available);
                    if (head == null) continue;
                    double height = Math.Max(Math.Min(HeadDetail.Height, available), HeadDetailScene.Height(type, head));
                    double limit = under ? room - height - DetailsClearMm : room;
                    foreach (double tall in new[] { Math.Min(toeHeight + (ToePlan.Stops ? 0 : 2 * DetailParts.RowMm), limit), Math.Min(toeHeight, limit), limit }.Distinct())
                    {
                        var toe = ToeDetailScene.PlanAt(type, right - toeLeft, tall, ratio, ToePlan.Cage);
                        if (toe == null || !ToeDetailScene.KeepsNotes(type, ToePlan, toe)) continue;
                        double total = under ? height + DetailsClearMm + tall : Math.Max(height, tall);
                        double down = (total - oldHeight) / 2;
                        double bottom = ToeDetail.MinY - down, foot = under ? bottom + tall + DetailsClearMm : bottom;
                        var h = new Bounds(x, foot, x + across, foot + height);
                        var t = new Bounds(toeLeft, bottom, right, bottom + tall);
                        head.Ordered = toe.Ordered = Refit;
                        bool Fits(string id, Scene scene, Bounds box, Point2 origin)
                        {
                            var view = new Viewport(id, scene, Placed(box, ratio, 1, origin));
                            return CentringMarks.Words(view).All(word => box.Contains(word));
                        }
                        if (!Fits(HeadDetailSlot, HeadDetailScene.Draw(type, head, "place"), h, HeadDetailScene.Origin(h, head))
                            || !Fits(ToeDetailSlot, ToeDetailScene.Draw(type, toe, "place"), t, ToeDetailScene.Origin(type, t, toe))) continue;
                        var next = (Layout)MemberwiseClone();
                        next.HeadPlan = head;
                        next.ToePlan = toe;
                        next.HeadDetail = h;
                        next.ToeDetail = t;
                        next.Under = under;
                        next.Stack += 2 * down;
                        next.MoveBelow(down);
                        if (next.Refusal(Inside(size)) == null) return next;
                    }
                }
                return null;
            }

            private void MoveBelow(double down)
            {
                Bounds Move(Bounds b) => new Bounds(b.MinX, b.MinY - down, b.MaxX, b.MaxY - down);
                var moved = new SectionsLayout(Sections.Ratio, 1, Sections.Row);
                foreach (var unit in Sections.Units)
                    moved.Add(unit.Cut, Move(unit.Section), unit.Details, unit.DetailsBox is Bounds b ? Move(b) : (Bounds?)null);
                foreach (var cell in Sections.Below) moved.Below.Add((cell.Id, cell.Item, Move(cell.Box)));
                Sections = moved;
                Slots = moved.Slots().ToList();
                if (SeeSections == null) return;
                SeeSectionsBox = Move(SeeSectionsBox);
                SeeSections = new Label(default(EntityRef), new Point2(SeeSectionsBox.MinX, SeeSectionsBox.MaxY),
                                        SeeSections.Text, TitleMm, SizeUnit.Paper, LabelAlignment.TopLeft, 0, SheetRoles.Text);
            }

            // With the sections on a separate sheet the stack has the full height between the marks.
            // Retain the ordinary layout through 1:50, including its exact paper coordinates.
            private void GrowDetails(SheetSize size, PileTypeSchedule type, TrueTypeFont font)
            {
                double ratio = ElevationRatioOf(size, type);
                double right = type.Row.Diameter / (2 * ratio) + ElevationScene.CalloutReachMm;
                double left = ElevationScene.LeftMm(size, type, ratio, right) + MiddleGap / 2;
                double axis = Math.Min(CutOff.X, Elevation.MinX + left);
                // The 2 mm kept clear of the blocks come off the gap beside the elevation, whose words end short of its box.
                double x = Math.Min(HeadDetail.MinX - MiddleGap / 2, axis + Math.Max(left, right));
                double width = BlocksColumn(size).MinX - MiddleGap / 2 - x;      // clear of the blocks' frame, as the ordinary stack is (#2594)
                var measure = SheetFont.Width(font);
                // Reserve the sections sheet reference even if the details have to be omitted.
                double Printed(string words) => measure(words) * TitleMm / Label.CapHeightPerEm;
                var lines = new List<string>();
                string line = "";
                foreach (string word in SeeSections.Text.Split(' '))
                {
                    if (Printed(word) > width)
                        throw NoFit("The elevation has no room for the sections reference beside the main bars and elevation.");
                    string joined = line.Length == 0 ? word : line + " " + word;
                    if (Printed(joined) <= width) line = joined;
                    else
                    {
                        lines.Add(line);
                        line = word;
                    }
                }
                lines.Add(line);
                double tall = lines.Count == 1 ? TitleMm : lines.Count * TitleMm / Label.CapHeightPerEm;
                double bottom = Inside(size).MinY + SheetFrame.CentringMarkReachMm;
                double top = Inside(size).MaxY - SheetFrame.CentringMarkReachMm;
                Stack = top - bottom;
                double height = (top - bottom - tall - SectionUnits.GapMm - DetailsClearMm) / 2;
                CutOff = new Point2(axis, CutOff.Y);
                Elevation = new Bounds(Elevation.MinX, Elevation.MinY, x, Elevation.MaxY);
                HeadPlan = null;
                ToePlan = null;
                foreach (var head in HeadDetailScene.Plans(size, type, width, height, narrow: true))
                {
                    if (head.Ratio > Math.Max(50, ratio) || head.Ratio == DetailParts.Ratios.Last()) break;
                    var toe = ToeDetailScene.PlanAt(type, width, height, head.Ratio);
                    if (toe == null) continue;
                    var slot = new Bounds(x, top - height, x + width, top);
                    var view = new Viewport(HeadDetailSlot, HeadDetailScene.Draw(type, head, "place"),
                                            Placed(slot, head.Ratio, 1, HeadDetailScene.Origin(slot, head)));
                    if (CentringMarks.Words(view).Any(word => !slot.Contains(word))) continue;
                    HeadPlan = head;
                    ToePlan = toe;
                    HeadDetail = slot;
                    double low = bottom + tall + SectionUnits.GapMm;
                    ToeDetail = new Bounds(x, low, x + width, low + height);
                    break;
                }
                double y = HeadPlan == null ? (top + bottom + tall) / 2 : bottom + tall;
                SeeSectionsBox = new Bounds(x, y - tall, x + width, y);
                SeeSections = new Label(default(EntityRef), new Point2(x, y), string.Join("\n", lines),
                                        TitleMm, SizeUnit.Paper, LabelAlignment.TopLeft, 0, SheetRoles.Text);
            }

            private static Layout RowAt(SheetSize size, PileTypeSchedule type, Layout step)
            {
                var cuts = step.Sections.Units.Select(u => u.Cut).ToArray();
                var alternatives = Rows(step.Sections, type);
                if (step.OneColumn && step.Sections.AllDetails.Any(i => i.SideNotes))
                    alternatives = alternatives.Concat(alternatives.Select(rows => rows.Select(r =>
                        (IReadOnlyList<DetailItem>)r.Select(i => i.SideNotes ? new DetailItem(i.Kind, i.Zone, i.At, i.Beside, i.Shared) : i).ToArray()).ToArray()));
                foreach (var items in alternatives)
                {
                    Layout row = OffTheMark(size, type, Inside(size), aside => Place(size, type, cuts, items, step.Sections.Ratio, Inside(size), heading: step.Heading,
                        aside: aside, head: (step.HeadDetail.Width, step.HeadDetail.Height), row: true));
                    if (row.Refusal(Inside(size)) == null && row.HeadPlan.Ratio == step.HeadPlan.Ratio && row.ToePlan.Ratio == step.ToePlan.Ratio)
                        return row;
                }
                return null;
            }


            private static Layout Chosen(SheetSize size, PileTypeSchedule type, int first)
            {
                // A heading may use spare room but cannot cost a section or either detail its scale.
                if (MainBarsRight(size, type, true) <= MainBarsRight(size, type, false)) return Fit(size, type, true, first);
                Layout bare = Fit(size, type, false, first);
                // Without a cap the heading has only the space left of the full level column.
                double available = bare.CutOff.X - bare.Elevation.MinX - (MainBarsRight(size, type, true) - MainBarsRight(size, type, false));
                if (type.Cap == null && ElevationScene.LeftMm(size, type, ElevationRatioOf(size, type), available) > available) return bare;
                try
                {
                    Layout named = Fit(size, type, true, first);
                    return named.Sections.Ratio > bare.Sections.Ratio || named.HeadPlan.Ratio > bare.HeadPlan.Ratio
                        || named.ToePlan.Ratio > bare.ToePlan.Ratio
                        || named.DetailsLeftOut != null && bare.DetailsLeftOut == null
                        || named.OneColumn && !bare.OneColumn && bare.DetailsLeftOut == null ? bare : named;       // each detail beside its own section first
                }
                catch (InvalidOperationException ex) when (IsNoFit(ex)) { return bare; }
            }

            // Probe the same column without its optional heading. If the sections themselves
            // fit but their full details do not, reserve a sections sheet at this scale.
            internal static double Overflow(SheetSize size, PileTypeSchedule type)
            {
                if (NeedsStack(size))
                {
                    try { return RebarXSheet3.Narrow(size, type)?.Sections.Units.Count == 0 ? SectionRatio : 0; }
                    catch (InvalidOperationException ex) when (IsNoFit(ex)) { return SectionRatio; }
                }
                if (type.SpiralZones.Count == 0) return 0;
                // Only a pile with a cut in every zone that would not go beside its elevation: any other pile that
                // does not fit is refused with the reason, not moved to one more sheet.
                bool HadSeparateSheet() => type.Laps.Count > 0 && PileSections.Cuts(type.Row.CageLength,
                    type.LongitudinalZones, type.SpiralZones, type.RingZones).Count > MostSections;
                try
                {
                    var trial = Fit(size, type, false, 1, true);
                    double ratio = trial.Sections.Ratio;
                    if (trial.DetailsLeftOut != null) return ratio;
                    // Three sections may fit beside a head and toe that then have no room for their own words.
                    if (trial.HeadPlan != null && HadSeparateSheet())
                    {
                        try { trial.DetailViews(type, "probe"); }
                        catch (InvalidOperationException ex) when (IsNoFit(ex)) { return ratio; }
                    }
                    return 0;
                }
                catch (InvalidOperationException ex) when (IsNoFit(ex))
                {
                    // Removing lap-only cuts can leave a formerly separate group in a column too small for it.
                    return HadSeparateSheet() ? CoarsestSectionRatio : 0;
                }
            }

            private static Layout Fit(SheetSize size, PileTypeSchedule type, bool heading, int first, bool probe = false)
            {
                Bounds inside = Inside(size);
                IReadOnlyList<SectionCut> cuts = PileSections.CutsOf(type);
                if (!probe && RebarXSheet3.Needed(size, type))
                {
                    string see = "SECTIONS " + cuts[0].Letter + " TO " + cuts[cuts.Count - 1].Letter + ": SEE SHEET "
                                 + (first + 1).ToString(CultureInfo.InvariantCulture);
                    int pages = RebarXSheet3.Count(size, type);
                    if (pages > 1) see = see.Replace("SEE SHEET ", "SEE SHEETS ") + "–" + (first + pages).ToString(CultureInfo.InvariantCulture);
                    string conflict = null;
                    // The two details side by side, or where the main bars' columns leave no width for both, the toe's under the head's:
                    // the sections are on their own sheet, so the column has the height (#2483).
                    foreach (bool under in new[] { false, true })
                    {
                        Layout alone = OffTheMark(size, type, inside, aside => Place(size, type, Array.Empty<SectionCut>(), Array.Empty<IReadOnlyList<DetailItem>>(), SectionRatio, inside, see, heading, aside: aside, under: under));
                        if ((conflict = alone.Refusal(inside)) == null)
                            return Roomier(size, alone, type, inside, (head, aside) => Place(size, type, Array.Empty<SectionCut>(), Array.Empty<IReadOnlyList<DetailItem>>(), SectionRatio, inside, see, heading, aside: aside, head: head, under: under));
                        if (under && alone.HeadDetail.MaxX > BlocksColumn(size).MinX && SheetFont.Read(out _) != null) return alone;
                    }
                    throw NoFit(conflict);
                }

                IReadOnlyList<IReadOnlyList<DetailItem>> assigned = Assign(cuts, type);
                IReadOnlyList<IReadOnlyList<DetailItem>> none = cuts.Select(_ => (IReadOnlyList<DetailItem>)Array.Empty<DetailItem>()).ToList();
                string refusal = null;
                foreach (double ratio in SectionUnits.Ratios)
                {
                    Layout with = null;
                    foreach (var details in WithNotes(type, assigned))
                    {
                        // Every detail in one column beside the sections, which keep their height (#1670); null where they do not fit it.
                        Layout Stacked()
                        {
                            Layout one = OffTheMark(size, type, inside, aside => Place(size, type, cuts, details, ratio, inside, heading: heading, aside: aside, oneColumn: true));
                            return one.Refusal(inside) == null
                                ? Roomier(size, one, type, inside, (head, aside) => Place(size, type, cuts, details, ratio, inside, heading: heading, aside: aside, head: head, oneColumn: true))
                                : null;
                        }

                        // First at 1:25, which no sheet had before: it keeps the last detail's words above the frame's centring mark.
                        bool coarsest = ratio == CoarsestSectionRatio && details.Any(items => items.Count > 0);
                        Layout column = coarsest ? Stacked() : null;
                        if (column != null) return column;

                        with = OffTheMark(size, type, inside, aside => Place(size, type, cuts, details, ratio, inside, heading: heading, aside: aside));
                        if ((refusal = with.Refusal(inside)) == null)
                            return Roomier(size, with, type, inside, (head, aside) => Place(size, type, cuts, details, ratio, inside, heading: heading, aside: aside, head: head));
                        if (details.All(items => items.Count == 0)) continue;

                        // The rings right of their spirals, up to the blocks column, before any detail is left out (#2081).
                        foreach (var right in BesideSteps(details))
                        {
                            Layout wide = OffTheMark(size, type, inside, aside => Place(size, type, cuts, right, ratio, inside, heading: heading, aside: aside));
                            if (wide.Refusal(inside) == null)
                                return Roomier(size, wide, type, inside, (head, aside) => Place(size, type, cuts, right, ratio, inside, heading: heading, aside: aside, head: head));
                        }

                        // One column at the finer scales, before any detail is left out (#1670).
                        column = coarsest ? null : Stacked();
                        if (column != null) return column;
                    }
                    // The details make the column overflow: the sections at this scale with each details box reserved and
                    // empty, and the reason kept: their height one under another, as there is no room to the right either.
                    if (!probe && type.Cages.Count > 1 && assigned.Any(r => r.Count > 0)) continue;
                    Layout without = OffTheMark(size, type, inside, aside => Place(size, type, cuts, none, ratio, inside, heading: heading, aside: aside));
                    if ((refusal = without.Refusal(inside)) != null) continue;
                    string left = string.Format(CultureInfo.InvariantCulture,
                        "The spiral and ring details do not fit the middle column{0} ({1:0.##} of {2:0.##} mm); the elevation is drawn without them.",
                        At(ratio), with.Stack, inside.Height);
                    without = Roomier(size, without, type, inside, (head, aside) => Place(size, type, cuts, none, ratio, inside, heading: heading, aside: aside, head: head));
                    without.DetailsLeftOut = left;
                    return without;
                }
                throw NoFit(refusal);
            }

            // The step with the head's box as large as its detail asks for, out of the free room round it: down the column, and across
            // to the blocks. The step's own sections and details keep their scale.
            private static Layout Roomier(SheetSize size, Layout step, PileTypeSchedule type, Bounds inside, Func<(double Width, double Height), double, Layout> place, bool useMargins = false)
            {
                // The toe can wrap its callouts. Give the head that width if the common
                // scale stays at least as large and the whole sheet still fits.
                // A broken shaft also has the UNREINFORCED dimension. Keep its measured width
                // so that wrapping the steel callouts never pushes that dimension past the edge.
                double reserved = PileBottom.Broken(type) ? step.ToeDetail.Width : ToeWidth;
                double across = BlocksColumn(size).MinX - ToeGap - step.ToeDetail.MinX - (step.Under ? HeadWidth : reserved);
                // Place can give up the optional gap. OffTheMark checks the actual words
                // against the centring marks after the head has grown.
                double down = inside.Height - step.Stack + (useMargins ? DetailsClearMm : -2 * SheetFrame.CentringMarkReachMm);
                foreach (var head in HeadDetailScene.Slots(size, type, HeadWidth, HeadHeight,
                                                          HeadWidth + Math.Max(0, across), HeadHeight + Math.Max(0, down)))
                {
                    if (head.Width <= HeadWidth && head.Height <= HeadHeight) return step;
                    // The final size changes the position of CAP TOP. Check the mark again at that size.
                    Layout roomier = OffTheMark(size, type, inside, aside => place(head, aside));
                    if (roomier.Refusal(inside) != null) continue;
                    if (roomier.HeadPlan.Ratio > step.HeadPlan.Ratio) continue;
                    return roomier;
                }
                return step;
            }

            // A step with its middle column moved right where the frame's top centring mark would run through the cap's top level in
            // the pile head's detail, until the two are clear, if the column then still fits. The mark stands in the sheet's middle
            // and reaches 10 mm into the drawing area (SheetFrame); 1.5 mm of clear paper is this session's own (#1772). Then moved,
            // to either side, by the least that takes that level and the sections' and the details' words off both marks (#2082). A step
            // that fits only with a mark in its words keeps them there.
            private static Layout OffTheMark(SheetSize size, PileTypeSchedule type, Bounds inside, Func<double, Layout> place)
            {
                const double ClearMm = 1.5, MostMm = 60;       // the most: over a ring's label, the widest words at a mark, this session's own
                double aside = 0;
                Layout step = place(0);
                if (step.Refusal(inside) != null) return step;
                Bounds? capTop = HeadDetailScene.CapTopText(size, type, step.HeadDetail, step.HeadPlan);
                double mark = size.Width / 2;
                if (capTop != null && capTop.Value.MaxY > inside.MaxY - SheetFrame.CentringMarkReachMm && capTop.Value.MaxX > mark && capTop.Value.MinX < mark + ClearMm)
                {
                    double off = mark + ClearMm - capTop.Value.MinX;
                    Layout moved = place(off);
                    if (moved.Refusal(inside) == null) (step, aside) = (moved, off);
                }

                List<Bounds> Words(Layout layout)
                {
                    List<Bounds> words = layout.Sections.Viewports(type, "place").SelectMany(CentringMarks.Words).ToList();
                    Bounds? level = HeadDetailScene.CapTopText(size, type, layout.HeadDetail, layout.HeadPlan);
                    if (level != null) words.Add(level.Value.Inflate(ClearMm - CentringMarks.ClearMm, 0));
                    return words;
                }
                List<Bounds> stand = Words(step);
                foreach (double move in new[] { CentringMarks.Move(size, stand, 0, MostMm), CentringMarks.Move(size, stand, MostMm, 0) }.Where(m => m != 0).OrderBy(Math.Abs))
                {
                    Layout moved = place(aside + move);
                    if (moved.Refusal(inside) == null && CentringMarks.Move(size, Words(moved), MostMm, MostMm) == 0) return moved;
                }
                return step;
            }

            // One step of the ladder: the head and toe row at the column's top and under it each cut's unit at 1:ratio, its
            // details beside it or their box empty, all SectionUnits.GapMm apart and centred in the frame's height (s2:582-584).
            // With see, the row has no unit under it but that line, the views' title size (TitleMm), as far under it. Without heading,
            // the main bars' column keeps no room for the heading, which is then not drawn (#1707). The middle column stands aside mm further right.
            // With under, the toe's detail stands under the head's, DetailsClearMm below it, and not beside it (#2483).
            // With oneColumn, the units keep their own height and the details stand in one column beside them (SectionUnits.OneColumn).
            private static Layout Place(SheetSize size, PileTypeSchedule type, IReadOnlyList<SectionCut> cuts, IReadOnlyList<IReadOnlyList<DetailItem>> details,
                                        double ratio, Bounds inside, string see = null, bool heading = true, double aside = 0, (double Width, double Height)? head = null,
                                        bool oneColumn = false, bool under = false, bool row = false, double extra = 0)
            {
                (double headWidth, double headHeight) = head ?? (HeadWidth, HeadHeight);
                double rowHeight = headHeight + (under ? DetailsClearMm + ToeHeight : 0);
                double h = size.Height;
                double Up(double down) => h - down;                        // a builder's y, down from the top, as the sheet's

                // The places across, from the type's main bars (s2:567-573).
                double mainBarsRight = MainBarsRight(size, type, heading);
                // The heading is often wider than the bars (#1707). It stands over the elevation's empty left first, and moves the
                // elevation only by what that lacks, so that a wide pile's sections keep their scale at the sheet's text height (#1261).
                double left = ElevationAxis - ElevationLeft + MainBarsGap / 2;       // mm: from the elevation's box to the pile's axis
                double available = left - (mainBarsRight - MainBarsRight(size, type, false));
                double needed = heading ? Math.Min(left, ElevationScene.LeftMm(size, type, ElevationRatioOf(size, type), available)) : 0;
                double elevationX = Math.Max(MainBarsRight(size, type, false), mainBarsRight + needed - left) + MainBarsGap - ElevationLeft;
                double middleX = elevationX + ElevationWidth + MiddleGap + aside;

                // A tall detail grows its unit. In a row the section moves down by the extra space above its axis.
                var sizes = details.Select(items => oneColumn ? (Height: SectionUnits.Height(type, ratio), Drop: 0.0)
                                                              : SectionUnits.Measure(type, items, ratio, row)).ToList();
                List<double> units = sizes.Select(unit => unit.Height).ToList();
                double stack = extra + rowHeight + units.Sum(u => SectionUnits.GapMm + u) + (see == null ? 0 : SectionUnits.GapMm + TitleMm);
                // The names of the head's and the toe's details stand clear of the title under them where the column keeps 10 mm free at
                // each end, as the frame's centring marks reach so far: the session's own.
                double clear = units.Count == 0 ? 0 : Math.Max(0, Math.Min(DetailsClearMm, inside.Height - stack - 2 * Margin));
                stack += clear;
                double y = Margin + (inside.Height - stack) / 2;

                // A wide pile's toe takes the free room up to the blocks, for a scale no smaller than the elevation's (#1893).
                // With three lapped runs the toe crosses the blocks by 3.68 mm. Take that from the 6 mm
                // gap beside the head, preserving the toe's width and scale. Wider rows still fail Check.
                double toeLeft = under ? middleX : middleX + headWidth + ToeGap;
                if (!under && toeLeft + ToeWidth > BlocksColumn(size).MinX && middleX + headWidth + ToeWidth < BlocksColumn(size).MinX)
                    toeLeft = BlocksColumn(size).MinX - ToeWidth;
                double toeWidth = ToeDetailScene.WidthOf(size, type, ToeWidth, ToeHeight, BlocksColumn(size).MinX - ToeGap - toeLeft);
                // Only a stack that would cross the blocks gives up its standard widths (#2594).
                // Plan both details at the same scale in the remaining column, including the line to the sections sheet.
                double seeWidth = HeadWidth;
                if (under && middleX + HeadWidth > BlocksColumn(size).MinX + 1e-9)
                {
                    var font = SheetFont.Read(out _);
                    double room = BlocksColumn(size).MinX - middleX - MiddleGap / 2;
                    if (font != null && SheetFont.Width(font)(see) * TitleMm / Label.CapHeightPerEm <= room)
                    {
                        headWidth = seeWidth = room;
                        toeWidth = Math.Min(toeWidth, room);
                    }
                }

                var layout = new Layout(size)
                {
                    // The main bars' box, their viewport's since #1314 part a: from the frame to half the 6 mm gap before the elevation
                    // (s2:567-569). No longer a slot, it is still a box no other drawing may take: Boxes() keeps it under the viewport's name.
                    MainBars = new Bounds(inside.MinX, inside.MinY, mainBarsRight + MainBarsGap / 2, inside.MaxY),
                    Elevation = new Bounds(mainBarsRight + MainBarsGap / 2, inside.MinY, middleX - MiddleGap / 2, inside.MaxY),
                    // The cut-off TOP + CAP_BAND under the frame's top (s11:360, step 10's :94).
                    CutOff = new Point2(elevationX + ElevationAxis, Up(Margin + AboveCutOffMm(size, type))),
                    Sections = new SectionsLayout(ratio, 1, row),
                    Heading = heading,
                    OneColumn = oneColumn,
                    Under = under,
                    Units = units,
                    HeadDetail = new Bounds(middleX, Up(y + headHeight), middleX + headWidth, Up(y)),
                    Stack = stack,
                    ToeDetail = new Bounds(toeLeft, Up(y + rowHeight), toeLeft + toeWidth, Up(y + rowHeight - ToeHeight)),
                    Slots = new List<SheetSlot>(),
                };

                // Plan both details before checking the frame. The scale controls text, breaks,
                // the boxes on the elevation and the transforms used by PDF and CAD.
                (layout.HeadPlan, layout.ToePlan) = PileEnds.Plans(size, type, headWidth, headHeight, toeWidth);

                double unitWidth = SectionUnits.Width(type, ratio), unitHeight = SectionUnits.Height(type, ratio);
                // Give back the gap next to the section before dropping a column or the heading.
                double widest = details.Select(items => SectionUnits.DetailsWidth(type, ratio, items)).DefaultIfEmpty(0).Max();
                double gap = Math.Max(0.5, Math.Min(SectionUnits.DetailsGapMm, BlocksColumn(size).MinX - middleX - unitWidth - widest));
                double detailsX = middleX + unitWidth + gap;
                y += rowHeight + clear;
                IReadOnlyList<(double Top, double Bottom)?> column = oneColumn ? SectionUnits.OneColumn(size, type, details, ratio, y + SectionUnits.GapMm) : null;
                layout.DetailsPass = oneColumn && column == null;
                for (int i = 0; i < cuts.Count; i++)
                {
                    y += SectionUnits.GapMm;
                    (double Top, double Bottom)? place = column == null ? (y, y + units[i]) : column[i];
                    double sectionTop = y + sizes[i].Drop;
                    layout.Sections.Add(cuts[i], new Bounds(middleX, Up(sectionTop + unitHeight), middleX + unitWidth, Up(sectionTop)), details[i],
                                        place == null ? (Bounds?)null
                                            : new Bounds(detailsX, Up(place.Value.Bottom), detailsX + SectionUnits.DetailsWidth(type, ratio, details[i]), Up(place.Value.Top)));
                    y += units[i];
                }
                layout.Slots.AddRange(layout.Sections.Slots());
                if (see != null)
                {
                    double top = y + SectionUnits.GapMm;
                    layout.SeeSections = new Label(default(EntityRef), new Point2(middleX, Up(top)), see, TitleMm, SizeUnit.Paper,
                                                   LabelAlignment.TopLeft, 0, SheetRoles.Text);
                    layout.SeeSectionsBox = new Bounds(middleX, Up(top + TitleMm), middleX + seeWidth, Up(top));
                }
                return layout;
            }

            // Why this step does not fit, said as the sheet refuses it, or null where it fits: the column too tall for the frame's
            // drawing area, naming the head's box, the sections and their scale; or two boxes that overlap or one that passes the
            // frame (Check's words).
            private string Refusal(Bounds inside)
            {
                if (Stack > inside.Height + 1e-6)
                    return string.Format(CultureInfo.InvariantCulture,
                        "The box \"{0}\" and {1} sections{2}, {3} mm tall, need {4:0.##} mm down the middle column and the frame's drawing area has {5:0.##} mm: the pile type does not fit the elevation sheet.",
                        HeadDetailSlot, Units.Count, At(Sections.Ratio), Heights(Units), Stack, inside.Height);
                return DetailsPass ? "The spiral and ring details do not fit one column." : Conflict(Boxes(), inside);
            }

            // The scale in a message where it is not the sections' first one: "" at 1:10, " at 1:20" at 1:20.
            private static string At(double ratio) => ratio == SectionRatio ? "" : " at " + SectionUnits.Scale(ratio);

            // The units' heights for a message: one height when they are all alike, as "each 150.25", or each in turn.
            private static string Heights(List<double> units)
            {
                string Show(double u) => u.ToString("0.##", CultureInfo.InvariantCulture);
                return units.Distinct().Count() <= 1 ? "each " + Show(units.FirstOrDefault()) : string.Join(", ", units.Select(Show));
            }

            // The main bars' right edge (s2:431-462): their last column, or the heading where it is wider and drawn (#1707).
            private static double MainBarsRight(SheetSize size, PileTypeSchedule type, bool heading) => MainBarsLeft + MainBarsScene.ReachMm(size, type, heading);

            // Every box the sheet prints in or keeps, the paper space aside: the main bars, the elevation, the sections, the details
            // drawn, the slots and the blocks column. The main bars' box and each drawn details box are named as their viewports
            // (MainBarsSlot, DetailsSlotId): Slots leaves them out, so Of draws in them.
            public IReadOnlyList<(string Id, Bounds Paper)> Boxes()
            {
                var boxes = new List<(string, Bounds)> { (ElevationId, Elevation), (MainBarsSlot, MainBars) };
                if (HeadPlan != null && !EndsOnNext)
                {
                    boxes.Add((HeadDetailSlot, HeadDetail));
                    boxes.Add((ToeDetailSlot, ToeDetail));
                }
                boxes.AddRange(Sections.Drawn());
                boxes.AddRange(Slots.Select(s => (s.Id, s.Paper)));
                if (SeeSections != null && !SeeSectionsBox.IsEmpty) boxes.Add((SeeSectionsId, SeeSectionsBox));
                boxes.Add((BlocksBoxId, BlocksColumn(_size)));
                return boxes;
            }
        }
    }
}
