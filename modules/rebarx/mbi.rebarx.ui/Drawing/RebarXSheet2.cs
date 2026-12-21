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
    /// frame 10 mm in, the elevation in the left band, the three sections at 1:10 in the middle column, and the blocks in a
    /// 150 mm column at the right, as the owner agreed it on #1230. The places that are still open are reserved
    /// (<see cref="Slots"/>): the main bars left of the elevation, a details slot beside each section, and the pile head's
    /// and the pile toe's details in the top row. Nothing is drawn in them.
    /// <para>
    /// Every place is read from the builders of the agreed pages, cited where it is used: "s2" is
    /// docs/rebarx/pages/2026-12-21-sheet-2-content/build.py (rev 6), "s11" docs/rebarx/pages/2026-12-18-drawing-sheet-arranged/build.py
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

        /// <summary>The main bars' slot, left of the elevation (#1230 -7902353891).</summary>
        public const string MainBarsSlot = "main-bars";

        /// <summary>DETAIL: PILE HEAD's slot, at the top of the middle column (#1230 -7904392836, note 5).</summary>
        public const string HeadDetailSlot = "detail-pile-head";

        /// <summary>DETAIL: PILE TOE's slot, beside the head's (#1230 -7904580659).</summary>
        public const string ToeDetailSlot = "detail-pile-toe";

        /// <summary>The blocks column's width, mm (blk:28, RW = 150; #1106 -7902054322).</summary>
        public const double ColumnWidthMm = 150;

        /// <summary>The elevation's scale across, 1:20 (s11:354, ELEV_PILE_W = s10.D / s10.SC).</summary>
        public const double ElevationRatio = 20;

        /// <summary>The sections' scale, 1:10 (s11:129, SEC_SCALE).</summary>
        public const double SectionRatio = 10;

        // ---- the builders' places ---------------------------------------------------------------------------------------

        private const double Margin = SheetFrame.DefaultMarginMm;                          // blk:27, M = 10.0

        // The main bars' right edge: s2:567, main_bars(M + 16) returns x0 + COL_W + 7.2 for P1's two runs (COL_W = 38,
        // s2:424; the lap's text to x + 7.2, s2:459): 71.2.
        private const double MainBarsRight = Margin + 16 + 38 + 7.2;

        // The elevation stands 6 mm right of the main bars (s2:569); this session parts the gap in half between the slot and
        // the elevation's viewport.
        private const double MainBarsGap = 6;

        // Where s2:571 nests the elevation: ex = mb_right + 6 - ELEV_LEFT (s2:569), ELEV_LEFT = 8.52 (s2:217-219, its CUT-OFF
        // label's start), so 68.68.
        private const double ElevationX = MainBarsRight + MainBarsGap - 8.52;

        // In the elevation's own millimetres: the pile's axis, (LAY L + LAY R) / 2 = (83.775 + 143.775) / 2 (s11:363), and the
        // cut-off, EL_TOP = 68.4401544401544 down from its top (s2:138, s11:363), which s2:571 nests M down from the sheet's top.
        private const double ElevationAxis = (83.775 + 143.775) / 2;
        private const double ElevationCutOff = 68.4401544401544;

        // The cage's height on paper, mm: s10.ROOM_CAP, 485.56 (s11:358-366, «دا الحجم الى شكله طبيعى للخازوق اريد تعديل
        // elevation ليناسب هذا الحجم», the owner on step 11's page, 2026-12-18). Step 10 (docs/rebarx/pages/
        // 2026-12-18-drawing-sheet-by-sheet/build.py) computes it as ROOM / (1 + ABOVE / CAGE) (:93): ROOM = 524, step 1's
        // room (:92; ROOM_A, docs/rebarx/pages/2026-12-16-drawing-sheet-elevation-drawn/build.py:306, :312); ABOVE = 1500 - 75,
        // its cap's thickness less the embedment (:77-78, :84); CAGE = P1's 18000 (:66). Every type's cage takes this height,
        // so its foot stands where the builder places P1's under the cut-off above.
        internal const double CageHeight = 524 / (1 + (1500.0 - 75) / 18000);

        /// <summary>
        /// The elevation's vertical exaggeration on sheet 2: the cage <see cref="CageHeight"/> tall on paper while the pile
        /// is at 1:<see cref="ElevationRatio"/> across (s11:354-356, ELEV_PILE_W = s10.D / s10.SC, s2.ROOM = s10.ROOM_CAP).
        /// </summary>
        /// <param name="row">The pile type's row: its cage's length, mm.</param>
        /// <exception cref="ArgumentNullException"><paramref name="row"/> is null.</exception>
        public static double ElevationExaggeration(PileTypeRow row)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            return CageHeight * ElevationRatio / row.CageLength;
        }

        // The middle column: x_mid = ex + ELEV_W + 4 (s2:573, ELEV_W = 220 at s11:55), 292.68. This session parts the 4 mm gap in
        // half between the elevation's viewport and the column.
        private const double ElevationWidth = 220, MiddleGap = 4;
        private const double MiddleX = ElevationX + ElevationWidth + MiddleGap;

        // The top row: the cap section, DETAIL: PILE HEAD, 177.88 by 114.25 (its viewBox, s2:319-322), and the toe's detail,
        // 170.12 by 91 (s2:403), 6 mm right of it (s2:588), both standing on the row's foot (s2:585, s2:589). The row is the
        // taller of the two (s2:578).
        private const double HeadWidth = 177.88, HeadHeight = 114.25;
        private const double ToeWidth = 170.12, ToeHeight = 91.0, ToeGap = 6;
        private const double RowHeight = HeadHeight;

        // A section's unit at 1:10: 167.04 by 150.25 (s2:530, w + 2 EDGE and bottom + EDGE), the pile's axis at (72, 73) in it
        // (s3:131, cx = x0 + left + R, cy = EDGE + 10 + R, R = 60). The row and the units stand 2 mm apart (s2:591, s2:604).
        private const double UnitWidth = 167.04, UnitHeight = 150.25, UnitAxisX = 72, UnitAxisDown = 73, StackGap = 2;

        // The details beside each section: 6 mm right of the widest unit (s2:593), as wide as the largest A of a spiral or a ring
        // at the sections' scale and 20 mm (s2:606).
        private const double DetailsGap = 6, DetailsMore = 20;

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

        /// <summary>The slot id of a section's details, the spiral and the ring beside it: "details-" and its cut's letter.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="cut"/> is null.</exception>
        public static string DetailsSlotId(SectionCut cut)
        {
            if (cut == null) throw new ArgumentNullException(nameof(cut));
            return "details-" + cut.Letter;
        }

        /// <summary>
        /// Composes sheet 2 of a pile type: the paper space first (the frame, its grid reference and the blocks column), then
        /// the elevation and one section per cut (<see cref="PileSections.Cuts"/>), each at the builders' scale and place.
        /// </summary>
        /// <param name="type">The pile type's schedule, as the core computed it.</param>
        /// <param name="titleBlock">The title block's values, from Settings (#1184).</param>
        /// <param name="notes">The project's notes, one a line (<see cref="ProjectNotes.Lines"/>, #1186).</param>
        /// <param name="sheets">How many sheets the type has, for SHEET 2 OF n: 2 or more.</param>
        /// <param name="version">The fingerprint of the inputs, kept as each scene's version.</param>
        /// <returns>The sheet, its viewports in drawing order.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="type"/>, <paramref name="titleBlock"/> or <paramref name="notes"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// An Error stopped the type, its elevation's exaggeration on the sheet (<see cref="ElevationExaggeration"/>) is not
        /// one a scene takes, the version is blank, or the blocks do not fit the column.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="sheets"/> is less than 2.</exception>
        /// <exception cref="InvalidOperationException">The sections do not fit the middle column, or two boxes overlap or one passes the frame.</exception>
        public static Sheet Of(PileTypeSchedule type, TitleBlock titleBlock, IReadOnlyList<string> notes, int sheets, string version)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (titleBlock == null) throw new ArgumentNullException(nameof(titleBlock));
            if (notes == null) throw new ArgumentNullException(nameof(notes));
            if (sheets < 2) throw new ArgumentOutOfRangeException(nameof(sheets), sheets, "Sheet 2 is one of 2 sheets or more.");
            if (string.IsNullOrWhiteSpace(version)) throw new ArgumentException("The version is null, empty or white space.", nameof(version));
            if (PileScenes.Refusal(type) == PileLeftOutReason.Error)
                throw new ArgumentException("The pile type is not drawn: an Error stopped it.", nameof(type));
            // The sheet draws the elevation under its own exaggeration, not the Drawing tab's. A cage so long or so short that
            // this exaggeration is not one a scene takes (Scene.TakesExaggeration) gets no sheet 2: Of refuses the type, as
            // ElevationScene.Draw would, before anything is composed; the type's other drawings are not touched.
            double exaggeration = ElevationExaggeration(type.Row);
            if (!Scene.TakesExaggeration(exaggeration))
                throw new ArgumentException(string.Format(CultureInfo.InvariantCulture,
                    "The pile type is not drawn on sheet 2: its cage, {0:0.##} mm, drawn {1:0.##} mm tall at 1:{2:0} across, is a vertical exaggeration of {3:G4}, not one a scene takes.",
                    type.Row.CageLength, CageHeight, ElevationRatio, exaggeration), nameof(type));

            SheetSize size = SheetSize.A1;
            Layout layout = Layout.Of(type);
            Check(layout.Boxes(), SheetFrame.Inside(size, Margin));

            var viewports = new List<Viewport> { Viewport.PaperSpace(PaperId, Paper(type, titleBlock, notes, sheets, version, size), size) };

            Scene elevation = ElevationScene.Draw(type, version, exaggeration);
            viewports.Add(new Viewport(ElevationId, elevation, Placed(layout.Elevation, ElevationRatio, elevation.VerticalExaggeration, layout.CutOff)));

            for (int i = 0; i < layout.Cuts.Count; i++)
            {
                SectionCut cut = layout.Cuts[i];
                Bounds unit = layout.Sections[i];
                var axis = new Point2(unit.MinX + UnitAxisX, unit.MaxY - UnitAxisDown);
                viewports.Add(new Viewport(SectionId(cut), SectionScene.Draw(type, cut, version), Placed(unit, SectionRatio, 1, axis)));
            }
            return new Sheet(size, viewports);
        }

        /// <summary>
        /// The reserved slots of a pile type's sheet 2, none printed: the main bars, DETAIL: PILE HEAD, DETAIL: PILE TOE, then
        /// each section's details in the cuts' order.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The sections do not fit the middle column.</exception>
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

        private static Scene Paper(PileTypeSchedule type, TitleBlock titleBlock, IReadOnlyList<string> notes, int sheets, string version, SheetSize size)
        {
            var blocks = new List<SheetBlock>();
            foreach (string id in SheetBlocks.OwnerOrder)
            {
                // The code block is optional (the owner's item 6, #1106 -7891703007): left out, as no field of it is read yet.
                if (id == "code") continue;
                Labels.TryGetValue(id, out string label);
                blocks.Add(id == "keyplan" ? SheetBlock.Filling(id, label) : new SheetBlock(id, label, Height(id, notes.Count)));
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
                IReadOnlyList<Primitive> content = Content(block.Id, box, type, titleBlock, notes, sheets);
                if (content.Count > 0) layers.Add(new Layer("block." + block.Id, SheetRoles.Text, content, 0));
            }
            return new Scene(new Point2(0, 0), layers, 1, version);
        }

        // Each block's height from its content (SheetBlockContent's heights, the example's).
        private static double Height(string id, int notes)
        {
            switch (id)
            {
                case "title": return SheetBlockContent.TitleBlockHeightMm();
                case "project": return SheetBlockContent.ProjectHeightMm();
                case "revisions": return SheetBlockContent.RevisionsHeightMm(RevisionRows, 0);
                case "references": return SheetBlockContent.ReferencesHeightMm(0);
                case "notes": return SheetBlockContent.NotesHeightMm(notes);
                default: return SheetBlockContent.PartyHeightMm();
            }
        }

        // What each block holds. The parties, the revisions and the references are drawn from their tables once #1264 lands:
        // until then the parties are their frames alone, the revisions its header and blank rows, the references its header.
        private static IReadOnlyList<Primitive> Content(string id, Bounds box, PileTypeSchedule type, TitleBlock titleBlock,
                                                        IReadOnlyList<string> notes, int sheets)
        {
            switch (id)
            {
                case "title":
                    // blk:223-224: the title and the line under it.
                    string subtitle = type.Piles.ToString(CultureInfo.InvariantCulture) + " PILES · DIA. " + Thousands(type.Row.Diameter)
                                      + " · CAGE " + Thousands(type.Row.CageLength) + " · ELEVATION, SECTIONS AND BAR SCHEDULE";
                    return SheetBlockContent.TitleBlock(box, "PILE TYPE " + type.Mark + ": REINFORCEMENT DETAILS", subtitle,
                                                        titleBlock.DrawnBy, titleBlock.CheckedBy, titleBlock.ApprovedBy, null,
                                                        titleBlock.DrawingNumber(type.Mark, 2), "AS SHOWN",       // blk:228, SCALE
                                                        "2 OF " + sheets.ToString(CultureInfo.InvariantCulture));  // blk:228, SHEET
                case "project":
                    return SheetBlockContent.Project(box, titleBlock.Project, null, null);
                case "revisions":
                    return SheetBlockContent.Revisions(box, Array.Empty<SheetRevision>(), RevisionColumns.All, RevisionRows);
                case "references":
                    return SheetBlockContent.References(box, Array.Empty<(string, string)>());
                case "notes":
                    return SheetBlockContent.Notes(box, notes);
                default:
                    return Array.Empty<Primitive>();
            }
        }

        private static string Thousands(double value) => value.ToString("#,0", CultureInfo.InvariantCulture);

        // ---- the places of one type's sheet ------------------------------------------------------------------------------

        private sealed class Layout
        {
            public Bounds Elevation;
            public Point2 CutOff;
            public IReadOnlyList<SectionCut> Cuts;
            public List<Bounds> Sections;
            public List<SheetSlot> Slots;

            public static Layout Of(PileTypeSchedule type)
            {
                SheetSize size = SheetSize.A1;
                Bounds inside = SheetFrame.Inside(size, Margin);
                double h = size.Height;
                Func<double, double> up = down => h - down;             // a builder's y, down from the top, as the sheet's
                IReadOnlyList<SectionCut> cuts = PileSections.CutsOf(type);

                // s2:582-584: the top row and the units 2 mm apart, the stack centred in the frame's height.
                double stack = RowHeight + StackGap + cuts.Count * (UnitHeight + StackGap) - StackGap;
                if (stack > inside.Height + 1e-6)
                    throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                        "The top row and {0} sections need {1:0.##} mm and the middle column has {2:0.##} mm.", cuts.Count, stack, inside.Height));
                double y = Margin + (inside.Height - stack) / 2;

                var layout = new Layout
                {
                    Elevation = new Bounds(MainBarsRight + MainBarsGap / 2, inside.MinY, MiddleX - MiddleGap / 2, inside.MaxY),
                    CutOff = new Point2(ElevationX + ElevationAxis, up(Margin + ElevationCutOff)),
                    Cuts = cuts,
                    Sections = new List<Bounds>(),
                    Slots = new List<SheetSlot>
                    {
                        new SheetSlot(MainBarsSlot, new Bounds(inside.MinX, inside.MinY, MainBarsRight + MainBarsGap / 2, inside.MaxY)),
                        new SheetSlot(HeadDetailSlot, new Bounds(MiddleX, up(y + RowHeight), MiddleX + HeadWidth, up(y + RowHeight - HeadHeight))),
                        new SheetSlot(ToeDetailSlot, new Bounds(MiddleX + HeadWidth + ToeGap, up(y + RowHeight),
                                                                MiddleX + HeadWidth + ToeGap + ToeWidth, up(y + RowHeight - ToeHeight))),
                    },
                };

                double largestA = type.Bars.Where(b => b.Role != BarRole.Longitudinal && b.A.HasValue).Select(b => b.A.Value).DefaultIfEmpty(0).Max();
                double detailsX = MiddleX + UnitWidth + DetailsGap, detailsRight = detailsX + largestA / SectionRatio + DetailsMore;
                y += RowHeight + StackGap;
                foreach (SectionCut cut in cuts)
                {
                    layout.Sections.Add(new Bounds(MiddleX, up(y + UnitHeight), MiddleX + UnitWidth, up(y)));
                    layout.Slots.Add(new SheetSlot(DetailsSlotId(cut), new Bounds(detailsX, up(y + UnitHeight), detailsRight, up(y))));
                    y += UnitHeight + StackGap;
                }
                return layout;
            }

            // Every box the sheet prints in or keeps, the paper space aside: the elevation, the sections, the slots and the blocks column.
            public IReadOnlyList<(string Id, Bounds Paper)> Boxes()
            {
                var boxes = new List<(string, Bounds)> { (ElevationId, Elevation) };
                for (int i = 0; i < Cuts.Count; i++) boxes.Add((SectionId(Cuts[i]), Sections[i]));
                boxes.AddRange(Slots.Select(s => (s.Id, s.Paper)));
                boxes.Add(("blocks", BlocksColumn));
                return boxes;
            }
        }
    }
}
