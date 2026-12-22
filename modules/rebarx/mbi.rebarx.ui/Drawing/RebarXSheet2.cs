using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// RebarX's sheet 2 of a pile type as a platform <see cref="Sheet"/> (#1313, #1106 T5b part 1): A1 landscape, the
    /// frame 10 mm in, the main bars in the left band, the elevation beside them, the three sections at 1:10 in the middle
    /// column, and the blocks in a 150 mm column at the right, as the owner agreed it on #1230. The main bars are a viewport
    /// of their own (<see cref="MainBarsSlot"/>, drawn by <see cref="MainBarsScene"/>: #1314 part a, sheet 2 rev 7), no
    /// longer a reserved slot. Beside each section that shows a spiral zone first or takes a ring zone (<see cref="Assign"/>),
    /// its spiral and ring details are a viewport too, at the sections' 1:10 (<see cref="DetailsScene"/>, #1373); a
    /// section's unit grows to hold them. The places that are still open are reserved (<see cref="Slots"/>): the details
    /// slot of a section with no detail, and the pile head's and the pile toe's details in the top row. Nothing is drawn in them.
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

        /// <summary>DETAIL: PILE HEAD's slot, at the top of the middle column (#1230 -7904392836, note 5).</summary>
        public const string HeadDetailSlot = "detail-pile-head";

        /// <summary>DETAIL: PILE TOE's slot, beside the head's (#1230 -7904580659).</summary>
        public const string ToeDetailSlot = "detail-pile-toe";

        /// <summary>The blocks column's width, mm (blk:28, RW = 150; #1106 -7902054322).</summary>
        public const double ColumnWidthMm = 150;

        /// <summary>
        /// The elevation's finest scale across, 1:20 (s11:354, ELEV_PILE_W = s10.D / s10.SC): a type's own is this or smaller
        /// (<see cref="ElevationRatioOf"/>).
        /// </summary>
        public const double ElevationRatio = 20;

        /// <summary>The sections' scale, 1:10 (s11:129, SEC_SCALE).</summary>
        public const double SectionRatio = 10;

        /// <summary>
        /// The width sheet 2 prints its elevation's helix at, in paper millimetres, front and back alike. This is the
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
        /// 3.5 and 5 mm», step 2's Q1). The one source the views sheet 2 draws read their text sizes from.
        /// </summary>
        internal const double TitleMm = 5, TextMm = 3.5;

        // ---- the builders' places ---------------------------------------------------------------------------------------

        private const double Margin = SheetFrame.DefaultMarginMm;                          // blk:27, M = 10.0

        // The main bars, per type (s2:431-462, main_bars(x0)): drawn from x0 = M + 16 (s2:567), one line COL_W = 38 apart for
        // each longitudinal run (s2:424, s2:441), a run being the type's longitudinal bars of one from, to and size, in the
        // schedule's order (s2:112-118, runs()). Each run reaches x + 1.2, its bar's line (s2:460), or x + 7.2 where it is
        // lapped, its lap's text (s2:459); the right edge is the furthest (s2:439, right = x0). P1's two lapped runs: 71.2.
        private const double MainBarsLeft = Margin + 16, BarColumn = 38, BarReach = 1.2, LapReach = 7.2;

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
        private const double Room = 524, RoomTop = 30;

        // The cap step 10 takes when the model holds none: its typed inputs, 1500 mm thick, 75 mm embedment (:78-79). So P1
        // without a cap is drawn as step 11 draws it: the cage 485.56 mm tall, the cut-off 68.44 mm down (s2:138, EL_TOP).
        private const double TypedCapThickness = 1500, TypedEmbedment = 75;

        /// <summary>
        /// The cage's height on sheet 2, mm: step 10's ROOM / (1 + ABOVE / CAGE), the type's cap above the cut-off and its
        /// cage sharing the elevation's 524 mm room.
        /// </summary>
        internal static double CageHeight(PileTypeSchedule type)
        {
            double above = type.Cap == null ? TypedCapThickness - TypedEmbedment : type.Cap.Thickness - type.Cap.Embedment;
            return Room / (1 + above / type.Row.CageLength);
        }

        /// <summary>
        /// The elevation's scale across on sheet 2, as 1:this: 1:<see cref="ElevationRatio"/>, unless that would draw the pile
        /// wider than its cap is drawn thick; then just small enough that the two are equal, max(20, D / t), t being the
        /// cap's thickness at the cage's scale down (<see cref="CageHeight"/> over the cage's length). The owner's answer on
        /// #1329, «1. ≤ cap thickness» (-7909608315): «يجب وضع نسبة اكثر منطقية بحيث شكل الخازوق كعرض لا يتعدى سمك الpilecap».
        /// A type without a cap is at 1:20. A cap still wider than the elevation's box stops at its edges (#1329's break-line
        /// answer, drawn by <see cref="ElevationScene"/>).
        /// </summary>
        /// <param name="type">The pile type's schedule: its diameter, its cage's length and its cap.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        public static double ElevationRatioOf(PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (type.Cap == null) return ElevationRatio;
            double thick = type.Cap.Thickness * CageHeight(type) / type.Row.CageLength;      // mm of paper
            return Math.Max(ElevationRatio, type.Row.Diameter / thick);
        }

        /// <summary>
        /// The elevation's vertical exaggeration on sheet 2: the cage drawn step 10's ROOM_CAP tall, its share of the 524 mm
        /// room beside the type's cap, while the pile is at its scale across (<see cref="ElevationRatioOf"/>; s11:354-358,
        /// ELEV_PILE_W = s10.D / s10.SC, s2.ROOM = s10.ROOM_CAP).
        /// </summary>
        /// <param name="type">The pile type's schedule: its cage's length and its cap.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        public static double ElevationExaggeration(PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return CageHeight(type) * ElevationRatioOf(type) / type.Row.CageLength;
        }

        // The middle column: x_mid = ex + ELEV_W + 4 (s2:573, ELEV_W = 220 at s11:55), 292.68 for P1. This session parts the
        // 4 mm gap in half between the elevation's viewport and the column.
        private const double ElevationWidth = 220, MiddleGap = 4;

        // The top row: the cap section, DETAIL: PILE HEAD, 177.88 by 114.25 (its viewBox, s2:319-322), and the toe's detail,
        // 170.12 by 91 (s2:403), 6 mm right of it (s2:588), both standing on the row's foot (s2:585, s2:589). The row is the
        // taller of the two (s2:578).
        private const double HeadWidth = 177.88, HeadHeight = 114.25;
        private const double ToeWidth = 170.12, ToeHeight = 91.0, ToeGap = 6;
        private const double RowHeight = HeadHeight;

        // A section's unit, per type, as s2:524-531 (units()) sizes it from s3:124-181 (unit()), placed at x0 = EDGE = 3
        // (s2:528, s3:46): the pile's radius R = D / 2 at the scale (s3:127); its axis at x0 + left + R across and EDGE + 10 + R
        // down (s3:131, left = 9 with dimensions); the unit w + 2 EDGE wide (s2:530), w = left + 2R + LEAD + the widest
        // call-out (s3:166, LEAD = 6 at s3:47), and ty + 1.5 H + EDGE tall (s3:181, s2:530), ty = cy + R + 9 (s3:167, H = 3.5
        // at s3:45; the call-outs, beside the circle, end above it). P1 (R = 60): 167.04 by 150.25, the axis at (72, 73).
        private const double UnitEdge = 3, UnitLeft = 9, UnitTop = 10, UnitLead = 6, UnitUnder = 9, UnitTextHeight = TextMm;

        // The widest call-out's room: the builder measures its text (s3:128-129); SectionScene draws no call-out yet, so the
        // room kept is P1's, 167.04 - 141 = 26.04 mm.
        private const double CallOutRoom = 26.04;

        // The row and the units stand 2 mm apart (s2:591, s2:604).
        private const double StackGap = 2;

        // The details beside each section: 6 mm right of the widest unit (s2:593), as wide as the largest A of a spiral or a ring
        // at the sections' scale and 20 mm (s2:606).
        private const double DetailsGap = 6, DetailsMore = 20;

        // The room a unit keeps above and below its details where they make it grow (#1373, the owner's answer 2): this
        // session's choice, the unit's own edge (s3:46, EDGE = 3).
        private const double DetailsRoom = UnitEdge;

        // ---- the blocks ---------------------------------------------------------------------------------------------------

        // The revision table's rows under its header (blk:89, REV_ROWS = 5).
        private const int RevisionRows = 5;

        // Each block's label, by its id in SheetBlocks.OwnerOrder (blk:78-83, :146, :153, :167, :178, :188); the title block has none.
        private static readonly IReadOnlyDictionary<string, string> Labels = new Dictionary<string, string>(StringComparer.Ordinal)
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

        /// <summary>The blocks column: <see cref="ColumnWidthMm"/> wide against the frame's right side, the frame's height (blk:28-29, :119-124).</summary>
        public static Bounds BlocksColumn
        {
            get
            {
                Bounds inside = SheetFrame.Inside(SheetSize.A1, Margin);
                return new Bounds(inside.MaxX - ColumnWidthMm, inside.MinY, inside.MaxX, inside.MaxY);
            }
        }

        /// <summary>The viewport id of a section: "section-" and its cut's letter.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="cut"/> is null.</exception>
        public static string SectionId(SectionCut cut)
        {
            if (cut == null) throw new ArgumentNullException(nameof(cut));
            return "section-" + cut.Letter;
        }

        /// <summary>
        /// Why sheet 2 of a type is drawn without its spiral and ring details, or null when they are drawn: they would make the
        /// middle column overflow, so the type keeps its sheet without them (#1406).
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The type does not fit sheet 2 even without its details, as <see cref="Of(PileTypeSchedule, TitleBlock, IReadOnlyList{string}, int, string)"/> refuses it.</exception>
        public static string DetailsLeftOut(PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return Layout.Of(type).DetailsLeftOut;
        }

        /// <summary>The slot id of a section's details, the spiral and the ring beside it: "details-" and its cut's letter.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="cut"/> is null.</exception>
        public static string DetailsSlotId(SectionCut cut)
        {
            if (cut == null) throw new ArgumentNullException(nameof(cut));
            return "details-" + cut.Letter;
        }

        /// <summary>
        /// Composes sheet 2 of a pile type: the paper space first (the frame, its grid reference and the blocks column), then
        /// the elevation, the main bars after it (in the elevation's own world, so each bar stands level with the pile), and
        /// one section per cut (<see cref="PileSections.Cuts"/>), each at the builders' scale and place.
        /// </summary>
        /// <param name="type">The pile type's schedule, as the core computed it.</param>
        /// <param name="titleBlock">The title block's values, from Settings (#1184).</param>
        /// <param name="notes">The notes block's lines, one a line; one that starts with a space takes no number (<see cref="SheetNotes.Lines"/>, #1450).</param>
        /// <param name="sheets">How many sheets the type has, for SHEET 2 OF n: 2 or more.</param>
        /// <param name="version">The fingerprint of the inputs, kept as each scene's version.</param>
        /// <returns>The sheet, its viewports in drawing order.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="type"/>, <paramref name="titleBlock"/> or <paramref name="notes"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// An Error stopped the type, its elevation's exaggeration on the sheet (<see cref="ElevationExaggeration"/>) is not
        /// one a scene takes, the version is blank, or the blocks do not fit the column.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="sheets"/> is less than 2.</exception>
        /// <exception cref="InvalidOperationException">
        /// The type does not fit the sheet: the sections do not fit the middle column, two boxes overlap or one passes the
        /// frame, or a drawing passes its box. The message names the box. Or a detail's zone has no bar to draw: the message
        /// names the zone.
        /// </exception>
        public static Sheet Of(PileTypeSchedule type, TitleBlock titleBlock, IReadOnlyList<string> notes, int sheets, string version)
            => Of(type, titleBlock, notes, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), sheets, version);

        /// <summary>
        /// Composes sheet 2 of a pile type: the paper space first (the frame, its grid reference and the blocks column), then
        /// the elevation, the main bars after it (in the elevation's own world, so each bar stands level with the pile), and
        /// one section per cut (<see cref="PileSections.Cuts"/>), each at the builders' scale and place.
        /// </summary>
        /// <param name="type">The pile type's schedule, as the core computed it.</param>
        /// <param name="titleBlock">The title block's values, from Settings (#1184).</param>
        /// <param name="notes">The notes block's lines, one a line; one that starts with a space takes no number (<see cref="SheetNotes.Lines"/>, #1450).</param>
        /// <param name="parties">The parties, one block each by role (#1264), as PileInput.Parties reads them.</param>
        /// <param name="revisions">The revisions, oldest first, as PileInput.Revisions reads them (#1264).</param>
        /// <param name="references">The references, in the sheet's order, as PileInput.References reads them (#1264).</param>
        /// <param name="sheets">How many sheets the type has, for SHEET 2 OF n: 2 or more.</param>
        /// <param name="version">The fingerprint of the inputs, kept as each scene's version.</param>
        /// <returns>The sheet, its viewports in drawing order.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="type"/>, <paramref name="titleBlock"/> or <paramref name="notes"/> is null,
        /// or so is <paramref name="parties"/>, <paramref name="revisions"/> or <paramref name="references"/>.</exception>
        /// <exception cref="ArgumentException">
        /// An Error stopped the type, its elevation's exaggeration on the sheet (<see cref="ElevationExaggeration"/>) is not
        /// one a scene takes, the version is blank, one of the three lists holds a null item, or the blocks do not fit the column.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="sheets"/> is less than 2.</exception>
        /// <exception cref="InvalidOperationException">
        /// The type does not fit the sheet: the sections do not fit the middle column, two boxes overlap or one passes the
        /// frame, or a drawing passes its box. The message names the box. Or a detail's zone has no bar to draw: the message
        /// names the zone.
        /// </exception>
        public static Sheet Of(PileTypeSchedule type, TitleBlock titleBlock, IReadOnlyList<string> notes, IReadOnlyList<Party> parties,
                               IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references, int sheets, string version)
            => Of(type, titleBlock, notes, parties, revisions, references, null, sheets, version);

        /// <summary>
        /// Composes sheet 2 of a pile type: the paper space first (the frame, its grid reference and the blocks column), then
        /// the elevation, the main bars after it (in the elevation's own world, so each bar stands level with the pile), and
        /// one section per cut (<see cref="PileSections.Cuts"/>), each at the builders' scale and place.
        /// </summary>
        /// <param name="type">The pile type's schedule, as the core computed it.</param>
        /// <param name="titleBlock">The title block's values, from Settings (#1184).</param>
        /// <param name="notes">The notes block's lines, one a line; one that starts with a space takes no number (<see cref="SheetNotes.Lines"/>, #1450).</param>
        /// <param name="parties">The parties, one block each by role (#1264), as PileInput.Parties reads them.</param>
        /// <param name="revisions">The revisions, oldest first, as PileInput.Revisions reads them (#1264).</param>
        /// <param name="references">The references, in the sheet's order, as PileInput.References reads them (#1264).</param>
        /// <param name="keyPlan">The piles the key plan shows (PileSchedule.KeyPlan, #736), or null for none: the block is then empty.</param>
        /// <param name="sheets">How many sheets the type has, for SHEET 2 OF n: 2 or more.</param>
        /// <param name="version">The fingerprint of the inputs, kept as each scene's version.</param>
        /// <returns>The sheet, its viewports in drawing order.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="type"/>, <paramref name="titleBlock"/> or <paramref name="notes"/> is null,
        /// or so is <paramref name="parties"/>, <paramref name="revisions"/> or <paramref name="references"/>.</exception>
        /// <exception cref="ArgumentException">
        /// An Error stopped the type, its elevation's exaggeration on the sheet (<see cref="ElevationExaggeration"/>) is not
        /// one a scene takes, the version is blank, one of the lists holds a null item, or the blocks do not fit the column.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="sheets"/> is less than 2.</exception>
        /// <exception cref="InvalidOperationException">
        /// The type does not fit the sheet: the sections do not fit the middle column, two boxes overlap or one passes the
        /// frame, or a drawing passes its box. The message names the box.
        /// </exception>
        public static Sheet Of(PileTypeSchedule type, TitleBlock titleBlock, IReadOnlyList<string> notes, IReadOnlyList<Party> parties,
                               IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references, IReadOnlyList<KeyPlanPile> keyPlan,
                               int sheets, string version)
        {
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
            if (sheets < 2) throw new ArgumentOutOfRangeException(nameof(sheets), sheets, "Sheet 2 is one of 2 sheets or more.");
            if (string.IsNullOrWhiteSpace(version)) throw new ArgumentException("The version is null, empty or white space.", nameof(version));
            if (PileScenes.Refusal(type) == PileLeftOutReason.Error)
                throw new ArgumentException("The pile type is not drawn: an Error stopped it.", nameof(type));
            // The sheet draws the elevation under its own exaggeration, not the Drawing tab's. A cage so long or so short that
            // this exaggeration is not one a scene takes (Scene.TakesExaggeration) gets no sheet 2: Of refuses the type, as
            // ElevationScene.Draw would, before anything is composed; the type's other drawings are not touched.
            double ratio = ElevationRatioOf(type), exaggeration = ElevationExaggeration(type);
            if (!Scene.TakesExaggeration(exaggeration))
                throw new ArgumentException(string.Format(CultureInfo.InvariantCulture,
                    "The pile type is not drawn on sheet 2: its cage, {0:0.##} mm, drawn {1:0.##} mm tall at 1:{2:0.##} across, is a vertical exaggeration of {3:G4}, not one a scene takes.",
                    type.Row.CageLength, CageHeight(type), ratio, exaggeration), nameof(type));

            SheetSize size = SheetSize.A1;
            Layout layout = Layout.Of(type);
            Check(layout.Boxes(), SheetFrame.Inside(size, Margin));

            var viewports = new List<Viewport> { Viewport.PaperSpace(PaperId, Paper(type, titleBlock, notes, parties, revisions, references, keyPlan, sheets, version, size), size) };

            // The cap reaches no further from the pile's axis than the elevation's box lets it on its nearer side (#1329's
            // break-line answer): that room on paper, in the model's millimetres at the type's scale across.
            double reach = Math.Min(layout.CutOff.X - layout.Elevation.MinX, layout.Elevation.MaxX - layout.CutOff.X) * ratio;
            // Printed at the type's scale across, so the elevation names itself as sheet 2 writes it (#1361).
            Scene elevation = ElevationScene.Draw(type, version, exaggeration, reach, ratio);
            // Its helix prints light, at HelixMm on paper, front and back alike (#1518).
            elevation = LightHelix(elevation);
            viewports.Add(Holding(new Viewport(ElevationId, elevation, Placed(layout.Elevation, ratio, elevation.VerticalExaggeration, layout.CutOff))));

            // The main bars after the elevation, in its world: the first run's line at MainBarsLeft (s2:567, x0 = M + 16), the cut-off on
            // the same level as the elevation's, so each bar stands level with the part of the pile it fills (s2:652-653).
            Bounds slot = layout.MainBars;
            viewports.Add(Holding(new Viewport(MainBarsSlot, MainBarsScene.Draw(type, version, exaggeration),
                                              Placed(slot, ratio, exaggeration, new Point2(MainBarsLeft, layout.CutOff.Y)))));

            for (int i = 0; i < layout.Cuts.Count; i++)
            {
                SectionCut cut = layout.Cuts[i];
                Bounds unit = layout.Sections[i];
                var axis = new Point2(unit.MinX + layout.UnitAxisX, unit.MaxY - layout.UnitAxisDown);
                viewports.Add(Holding(new Viewport(SectionId(cut), SectionScene.Draw(type, cut, version), Placed(unit, SectionRatio, 1, axis))));

                // Its details at 1:10, their top-left at the slot's left, centred in the slot's height as s2:855 centres them.
                IReadOnlyList<DetailItem> items = layout.Details[i];
                if (items.Count == 0) continue;
                Bounds box = layout.DetailsBoxes[i];
                var origin = new Point2(box.MinX, box.MaxY - (box.Height - DetailsScene.Height(type, items)) / 2);
                viewports.Add(Holding(new Viewport(DetailsSlotId(cut), DetailsScene.Draw(type, items, version), Placed(box, SectionRatio, 1, origin))));
            }
            return new Sheet(size, viewports);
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

        /// <summary>
        /// Which details stand beside which section (s2:791-811, assign()): each spiral zone beside the first cut it shows in,
        /// then each ring zone, in the cuts' order, beside the first cut that holds no detail yet, or the last cut when every
        /// cut has one. A zone is told by its start and end. A ring's detail carries the level of the cut it stands beside
        /// when that cut shows its zone, or else of the first cut that does, so its mark is one the zone holds there.
        /// </summary>
        /// <param name="cuts">The type's cuts, in order down the cage (<see cref="PileSections.CutsOf"/>).</param>
        /// <returns>One list a cut, in the cuts' order: its details, top first; empty for a cut with none.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="cuts"/> is null.</exception>
        internal static IReadOnlyList<IReadOnlyList<DetailItem>> Assign(IReadOnlyList<SectionCut> cuts)
        {
            if (cuts == null) throw new ArgumentNullException(nameof(cuts));
            var rows = cuts.Select(_ => new List<DetailItem>()).ToList();
            var spirals = new HashSet<(double, double)>();
            for (int i = 0; i < cuts.Count; i++)
            {
                SpiralZoneRow zone = cuts[i].Spiral;
                if (zone != null && spirals.Add((zone.From, zone.To))) rows[i].Add(new DetailItem(DetailKind.Spiral, zone, cuts[i].At));
            }

            var seen = new HashSet<(double, double)>();
            var rings = new List<(RingZoneRow Zone, double At)>();
            foreach (SectionCut cut in cuts)
                if (cut.Ring != null && seen.Add((cut.Ring.From, cut.Ring.To))) rings.Add((cut.Ring, cut.At));
            foreach ((RingZoneRow zone, double first) in rings)
            {
                int free = rows.FindIndex(r => r.Count == 0);
                if (free < 0) free = cuts.Count - 1;
                RingZoneRow there = cuts[free].Ring;
                double at = there != null && there.From == zone.From && there.To == zone.To ? cuts[free].At : first;
                rows[free].Add(new DetailItem(DetailKind.Ring, zone, at));
            }
            return rows.Select(r => (IReadOnlyList<DetailItem>)r.AsReadOnly()).ToList().AsReadOnly();
        }

        // Refuses a list of the blocks that holds a null item, naming the list, as the platform's own checks name theirs.
        private static void NoNullItem<T>(IReadOnlyList<T> items, string name) where T : class
        {
            for (int i = 0; i < items.Count; i++)
                if (items[i] == null) throw new ArgumentException("Item " + i + " is null.", name);
        }

        /// <summary>
        /// The viewport given, once its box holds what its scene draws: every primitive but the texts, mapped to paper. A
        /// type whose drawing passes its box is refused, never clipped: the message names the box.
        /// </summary>
        /// <exception cref="InvalidOperationException">The scene's drawing passes the viewport's box.</exception>
        internal static Viewport Holding(Viewport viewport)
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
                throw new InvalidOperationException("The box \"" + viewport.Id + "\" " + Show(viewport.Paper) + " does not hold its drawing "
                                                    + Show(paper) + ": the pile type does not fit sheet 2.");
            return viewport;
        }

        /// <summary>
        /// The reserved slots of a pile type's sheet 2, none printed: DETAIL: PILE HEAD, DETAIL: PILE TOE, then, in the cuts'
        /// order, the details slot of each section that holds no detail. The main bars (<see cref="MainBarsSlot"/>) and the
        /// details beside a section (<see cref="DetailsSlotId"/>, #1373) are no longer among them: they are drawn, each in the
        /// viewport of that id, whose box the layout keeps apart from the slots.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The sections do not fit the middle column, or a detail's zone has no bar to draw.</exception>
        public static IReadOnlyList<SheetSlot> Slots(PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return Layout.Of(type).Slots.AsReadOnly();
        }

        /// <summary>
        /// Refuses a composition whose boxes overlap or pass the frame's drawing area. Boxes that only touch do not overlap.
        /// </summary>
        /// <param name="boxes">Each box with its name.</param>
        /// <param name="inside">The frame's drawing area.</param>
        /// <exception cref="InvalidOperationException">A box passes the drawing area, or two boxes overlap: the message names them.</exception>
        internal static void Check(IReadOnlyList<(string Id, Bounds Paper)> boxes, Bounds inside)
        {
            foreach ((string id, Bounds paper) in boxes)
                if (!inside.Contains(paper))
                    throw new InvalidOperationException("The box \"" + id + "\" " + Show(paper) + " passes the frame's drawing area " + Show(inside) + ".");
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                {
                    Bounds a = boxes[i].Paper, b = boxes[j].Paper;
                    double across = Math.Min(a.MaxX, b.MaxX) - Math.Max(a.MinX, b.MinX);
                    double up = Math.Min(a.MaxY, b.MaxY) - Math.Max(a.MinY, b.MinY);
                    if (across > 1e-9 && up > 1e-9)
                        throw new InvalidOperationException("The boxes \"" + boxes[i].Id + "\" " + Show(a) + " and \"" + boxes[j].Id + "\" " + Show(b) + " overlap.");
                }
        }

        private static string Show(Bounds b)
            => string.Format(CultureInfo.InvariantCulture, "({0:0.##}, {1:0.##})-({2:0.##}, {3:0.##})", b.MinX, b.MinY, b.MaxX, b.MaxY);

        // A viewport at 1:ratio across whose scene's origin falls on the paper point given.
        private static PaperTransform Placed(Bounds paper, double ratio, double verticalExaggeration, Point2 origin)
        {
            double scale = 1000 / ratio, up = scale * verticalExaggeration;
            var centre = new Point2((paper.Centre.X - origin.X) / scale, (paper.Centre.Y - origin.Y) / up);
            return PaperTransform.AtRatio(paper, ratio, verticalExaggeration, centre);
        }

        // ---- the paper space: the frame, its grid reference and the blocks -------------------------------------------------

        private static Scene Paper(PileTypeSchedule type, TitleBlock titleBlock, IReadOnlyList<string> notes, IReadOnlyList<Party> parties,
                                   IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references, IReadOnlyList<KeyPlanPile> keyPlan,
                                   int sheets, string version, SheetSize size)
        {
            var blocks = new List<SheetBlock>();
            foreach (string id in SheetBlocks.OwnerOrder)
            {
                // The code block is optional (the owner's item 6, #1106 -7891703007): left out, as no field of it is read yet.
                if (id == "code") continue;
                Labels.TryGetValue(id, out string label);
                blocks.Add(id == "keyplan" ? SheetBlock.Filling(id, label) : new SheetBlock(id, label, Height(id, notes.Count, revisions, references)));
            }
            IReadOnlyList<(SheetBlock Block, Bounds Box)> boxes = SheetBlocks.Stack(BlocksColumn, blocks, SheetBlocks.GapMm);

            var layers = new List<Layer>
            {
                SheetFrame.Build(size, Margin),
                SheetFrame.BuildGrid(size, Margin),
                SheetBlocks.Frames("sheet.blocks", boxes),
            };
            foreach ((SheetBlock block, Bounds box) in boxes)
            {
                IReadOnlyList<Primitive> content = Content(block.Id, box, type, titleBlock, notes, parties, revisions, references, keyPlan, sheets);
                if (content.Count > 0) layers.Add(new Layer("block." + block.Id, SheetRoles.Text, content, 0));
            }
            return new Scene(new Point2(0, 0), layers, 1, version);
        }

        // Each block's height from its content (SheetBlockContent's heights, the example's).
        private static double Height(string id, int notes, IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references)
        {
            switch (id)
            {
                case "title": return SheetBlockContent.TitleBlockHeightMm();
                case "project": return SheetBlockContent.ProjectHeightMm();
                case "revisions": return SheetBlockContent.RevisionsHeightMm(RevisionRows, Shown(revisions).Count);
                case "references": return SheetBlockContent.ReferencesHeightMm(references.Count);
                case "notes": return SheetBlockContent.NotesHeightMm(notes);
                default: return SheetBlockContent.PartyHeightMm();
            }
        }

        // What each block holds: the title and the project from Settings, the parties, the revisions and the references from
        // their tables (#1264), the notes as given (SheetNotes, #1450); the key plan from the schedule's key plan piles (#736).
        private static IReadOnlyList<Primitive> Content(string id, Bounds box, PileTypeSchedule type, TitleBlock titleBlock,
                                                        IReadOnlyList<string> notes, IReadOnlyList<Party> parties,
                                                        IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references,
                                                        IReadOnlyList<KeyPlanPile> keyPlan, int sheets)
        {
            switch (id)
            {
                case "title":
                    // blk:223-224: the title and the line under it.
                    string subtitle = PileCount(type.Piles) + " · DIA. " + Thousands(type.Row.Diameter)
                                      + " · CAGE " + Thousands(type.Row.CageLength) + " · ELEVATION, SECTIONS AND BAR SCHEDULE";
                    return SheetBlockContent.TitleBlock(box, "PILE TYPE " + type.Mark + ": REINFORCEMENT DETAILS", subtitle,
                                                        titleBlock.DrawnBy, titleBlock.CheckedBy, titleBlock.ApprovedBy, IssueDate(revisions),
                                                        titleBlock.DrawingNumber(type.Mark, 2), "AS SHOWN",       // blk:228, SCALE
                                                        "2 OF " + sheets.ToString(CultureInfo.InvariantCulture));  // blk:228, SHEET
                case "project":
                    return SheetBlockContent.Project(box, titleBlock.Project, null, null);
                case "revisions":
                    // The last RevisionRows revisions, oldest first: the table grows upward, so the newest is the highest.
                    IReadOnlyList<SheetRevision> shown = Shown(revisions)
                        .Select(r => new SheetRevision(r.Rev, r.Date, r.Description, r.By, r.Checked, r.Approved)).ToArray();
                    return SheetBlockContent.Revisions(box, shown, RevisionColumns.All, RevisionRows);
                case "references":
                    return SheetBlockContent.References(box, references.Select(r => (r.Type, r.Document)).ToArray());
                case "notes":
                    return SheetBlockContent.Notes(box, notes);
                case "keyplan":
                    return KeyPlan(box, type, keyPlan);
                default:
                    // A party block prints the first party of its role, and is its frame alone without one. Its logos come from a
                    // Logos folder later (#1106): none yet. An id that is no party's prints nothing.
                    if (PartyRoles.TryGetValue(id, out PartyRole role) && parties.FirstOrDefault(p => p.Role == role) is Party party)
                        return SheetBlockContent.Party(box, party.Name, party.ArabicName, party.Address, 0);
                    return Array.Empty<Primitive>();
            }
        }

        // The revisions the revisions block shows: its last RevisionRows, all of them when there are fewer, oldest first as the
        // list gives them.
        private static IReadOnlyList<Revision> Shown(IReadOnlyList<Revision> revisions)
            => revisions.Skip(Math.Max(0, revisions.Count - RevisionRows)).ToArray();

        // The title block's DATE: the newest revision's date, the list's last, as the sheet prints it; blank with no revision.
        // ISO 7200's identification zone dates the current revision (the owner's zones, #1106 -7902135497; ruling A on #755).
        private static string IssueDate(IReadOnlyList<Revision> revisions)
            => revisions.Count > 0 ? revisions[revisions.Count - 1].Date : null;

        // The key plan block (the agreed blocks page, blk:187-199; #736): each pile the schedule's key plan shows as a dot with
        // its mark, the type's own filled and any other open, scaled to fit the room and centred in it, north up; a north arrow
        // at the top right and a caption at the foot. Nothing without piles, or in a box too small for the room.
        private static IReadOnlyList<Primitive> KeyPlan(Bounds box, PileTypeSchedule type, IReadOnlyList<KeyPlanPile> keyPlan)
        {
            if (keyPlan == null || keyPlan.Count == 0 || box.Width <= 70 || box.Height <= 30) return Array.Empty<Primitive>();
            double left = box.MinX + 25, bw = box.Width - 70, top = box.MaxY - 14, bh = box.Height - 30;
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
                PlanText(primitives, at.X, at.Y + 2.6, pile.Pile.Row.Mark, 1.8);
            }
            double ax = box.MaxX - 18;
            primitives.Add(new Polygon(default(EntityRef), new[]
            {
                new Point2(ax, box.MaxY - 13), new Point2(ax + 3, box.MaxY - 22), new Point2(ax, box.MaxY - 19.5), new Point2(ax - 3, box.MaxY - 22),
            }, null, SheetRoles.Text, null));
            PlanText(primitives, ax, box.MaxY - 26.5, "N", 3.5);
            int own = keyPlan.Count(k => k.OwnType);
            PlanText(primitives, box.Centre.X, box.MinY + 5, "PILE TYPE " + type.Mark + ": THIS DRAWING (" + PileCount(own) + ")", 2.2);
            return primitives.AsReadOnly();
        }

        // A count of piles in words, as the title block and the key plan's caption both give it (#1413): "1 PILE", and
        // "n PILES" for any other n.
        private static string PileCount(int piles)
            => piles.ToString(CultureInfo.InvariantCulture) + (piles == 1 ? " PILE" : " PILES");

        private static void PlanText(List<Primitive> primitives, double x, double y, string text, double size)
        {
            if (!string.IsNullOrWhiteSpace(text))
                primitives.Add(new Label(default(EntityRef), new Point2(x, y), text, size, SizeUnit.Paper, LabelAlignment.BottomCentre, 0, SheetRoles.Text));
        }

        private static string Thousands(double value) => value.ToString("#,0", CultureInfo.InvariantCulture);

        // ---- the places of one type's sheet ------------------------------------------------------------------------------

        private sealed class Layout
        {
            public Bounds Elevation;
            public Bounds MainBars;
            public Point2 CutOff;
            public IReadOnlyList<SectionCut> Cuts;
            public List<Bounds> Sections;
            public IReadOnlyList<IReadOnlyList<DetailItem>> Details;      // each cut's details (Assign)
            public List<Bounds> DetailsBoxes;                             // each cut's details box, its unit's full height
            public string DetailsLeftOut;                                 // why the details are left out, or null
            public List<SheetSlot> Slots;
            public double UnitAxisX, UnitAxisDown;

            public static Layout Of(PileTypeSchedule type)
            {
                SheetSize size = SheetSize.A1;
                Bounds inside = SheetFrame.Inside(size, Margin);
                double h = size.Height;
                Func<double, double> up = down => h - down;             // a builder's y, down from the top, as the sheet's
                IReadOnlyList<SectionCut> cuts = PileSections.CutsOf(type);

                // The places across, from the type's main bars (s2:567-573).
                double mainBarsRight = MainBarsRight(type);
                double elevationX = mainBarsRight + MainBarsGap - ElevationLeft;
                double middleX = elevationX + ElevationWidth + MiddleGap;

                // The units, from the type's diameter (s3:127-131, s3:166-181, s2:530).
                double r = type.Row.Diameter / 2 / SectionRatio;
                double unitWidth = 2 * UnitEdge + UnitLeft + 2 * r + UnitLead + CallOutRoom;
                double unitHeight = UnitEdge + UnitTop + 2 * r + UnitUnder + 1.5 * UnitTextHeight + UnitEdge;

                // Each unit holds its section, unitHeight tall at its top, and beside it its details (#1373): a unit grows past
                // unitHeight when its details, with DetailsRoom above and below, need more (the owner's answer 2 on #1373), so a
                // type of one section keeps its sheet 2.
                IReadOnlyList<IReadOnlyList<DetailItem>> details = Assign(cuts);
                List<double> units = details.Select(items => items.Count == 0 ? unitHeight
                                                             : Math.Max(unitHeight, DetailsScene.Height(type, items) + 2 * DetailsRoom)).ToList();

                // s2:582-584: the top row and the units 2 mm apart, the stack centred in the frame's height.
                double stack = RowHeight + StackGap + units.Sum(u => u + StackGap) - StackGap;

                // Where the details make the middle column overflow, the type keeps the sheet it had before them: every unit
                // unitHeight tall, each details slot reserved and empty, and the reason kept (the coordinator's ruling on #1406,
                // 2026-12-22, so no sheet that printed is taken away; how to draw them there waits for the owner).
                string leftOut = null;
                if (stack > inside.Height + 1e-6 && details.Any(items => items.Count > 0))
                {
                    leftOut = string.Format(CultureInfo.InvariantCulture,
                        "The spiral and ring details do not fit the middle column ({0:0.##} of {1:0.##} mm); sheet 2 is drawn without them.",
                        stack, inside.Height);
                    details = cuts.Select(_ => (IReadOnlyList<DetailItem>)new DetailItem[0]).ToList();
                    units = cuts.Select(_ => unitHeight).ToList();
                    stack = RowHeight + StackGap + units.Sum(u => u + StackGap) - StackGap;
                }
                if (stack > inside.Height + 1e-6)
                    throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                        "The box \"{0}\" and {1} sections, {2} mm tall, need {3:0.##} mm down the middle column and the frame's drawing area has {4:0.##} mm: the pile type does not fit sheet 2.",
                        HeadDetailSlot, cuts.Count, Heights(units), stack, inside.Height));
                double y = Margin + (inside.Height - stack) / 2;

                var layout = new Layout
                {
                    // The main bars' box, their viewport's since #1314 part a: from the frame to half the 6 mm gap before the elevation
                    // (s2:567-569). No longer a slot, it is still a box no other drawing may take: Boxes() keeps it under the viewport's name.
                    MainBars = new Bounds(inside.MinX, inside.MinY, mainBarsRight + MainBarsGap / 2, inside.MaxY),
                    Elevation = new Bounds(mainBarsRight + MainBarsGap / 2, inside.MinY, middleX - MiddleGap / 2, inside.MaxY),
                    // The cut-off TOP + CAP_BAND under the frame's top (s11:360, step 10's :94).
                    CutOff = new Point2(elevationX + ElevationAxis, up(Margin + RoomTop + Room - CageHeight(type))),
                    UnitAxisX = UnitEdge + UnitLeft + r,
                    UnitAxisDown = UnitEdge + UnitTop + r,
                    Cuts = cuts,
                    Sections = new List<Bounds>(),
                    Details = details,
                    DetailsLeftOut = leftOut,
                    DetailsBoxes = new List<Bounds>(),
                    Slots = new List<SheetSlot>
                    {
                        new SheetSlot(HeadDetailSlot, new Bounds(middleX, up(y + RowHeight), middleX + HeadWidth, up(y + RowHeight - HeadHeight))),
                        new SheetSlot(ToeDetailSlot, new Bounds(middleX + HeadWidth + ToeGap, up(y + RowHeight),
                                                                middleX + HeadWidth + ToeGap + ToeWidth, up(y + RowHeight - ToeHeight))),
                    },
                };

                double largestA = type.Bars.Where(b => b.Role != BarRole.Longitudinal && b.A.HasValue).Select(b => b.A.Value).DefaultIfEmpty(0).Max();
                double detailsX = middleX + unitWidth + DetailsGap, detailsRight = detailsX + largestA / SectionRatio + DetailsMore;
                y += RowHeight + StackGap;
                for (int i = 0; i < cuts.Count; i++)
                {
                    layout.Sections.Add(new Bounds(middleX, up(y + unitHeight), middleX + unitWidth, up(y)));
                    var box = new Bounds(detailsX, up(y + units[i]), detailsRight, up(y));
                    layout.DetailsBoxes.Add(box);
                    if (details[i].Count == 0) layout.Slots.Add(new SheetSlot(DetailsSlotId(cuts[i]), box));
                    y += units[i] + StackGap;
                }
                return layout;
            }

            // The units' heights for a message: one height when they are all alike, as "each 150.25", or each in turn.
            private static string Heights(List<double> units)
            {
                string Show(double u) => u.ToString("0.##", CultureInfo.InvariantCulture);
                return units.Distinct().Count() <= 1 ? "each " + Show(units.FirstOrDefault()) : string.Join(", ", units.Select(Show));
            }

            // The main bars' right edge (s2:431-462): x0 + i COL_W for the i-th run, and 1.2 past it, or 7.2 where the run is
            // lapped. A run is lapped where its longest bar is shorter than the run: it takes more than one stock bar.
            private static double MainBarsRight(PileTypeSchedule type)
            {
                double right = MainBarsLeft;
                int i = 0;
                foreach (IGrouping<(double From, double To, double Bar), ScheduleBar> run in
                         type.Bars.Where(b => b.Role == BarRole.Longitudinal).GroupBy(b => (b.From, b.To, b.Bar)))
                {
                    bool lapped = run.Max(b => b.Length) < run.Key.To - run.Key.From;
                    right = Math.Max(right, MainBarsLeft + i * BarColumn + (lapped ? LapReach : BarReach));
                    i++;
                }
                return right;
            }

            // Every box the sheet prints in or keeps, the paper space aside: the main bars, the elevation, the sections, the details
            // drawn, the slots and the blocks column. The main bars' box and each drawn details box are named as their viewports
            // (MainBarsSlot, DetailsSlotId): Slots leaves them out, so Of draws in them.
            public IReadOnlyList<(string Id, Bounds Paper)> Boxes()
            {
                var boxes = new List<(string, Bounds)> { (ElevationId, Elevation), (MainBarsSlot, MainBars) };
                for (int i = 0; i < Cuts.Count; i++) boxes.Add((SectionId(Cuts[i]), Sections[i]));
                for (int i = 0; i < Cuts.Count; i++)
                    if (Details[i].Count > 0) boxes.Add((DetailsSlotId(Cuts[i]), DetailsBoxes[i]));
                boxes.AddRange(Slots.Select(s => (s.Id, s.Paper)));
                boxes.Add(("blocks", BlocksColumn));
                return boxes;
            }
        }
    }
}
