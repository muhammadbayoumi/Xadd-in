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
    /// A pile type's sections sheet (#1521): its sheet 3, titled "PILE TYPE &lt;mark&gt;", made whenever the type has
    /// more than <see cref="RebarXSheet2.MostSections"/> cuts. Every section of the type is drawn here and none on sheet 2, each
    /// with its spiral and ring details beside it at the type's detail scale. These are the owner's answers on #1521 (2026-12-22,
    /// -7961376045): (a) «بجانب قطاعاتها 1:10», (b) «اللوحة 3 من 4», (c) «لا، كلها على لوحة القطاعات» and (d) «دائمًا عند
    /// أكثر من 3». The bar schedule's own sheet (#788) comes after it.
    /// <para>
    /// The paper space is sheet 2's: the frame, its grid reference and the blocks column, with the title block naming this
    /// sheet. So the blocks stand in the same place on every sheet of a type, as the owner said of the notes on #660
    /// (-7834871397). The sections fill the room left of the blocks column (<see cref="Room"/>) as the owner's page placed
    /// them (docs/rebarx/pages/2026-12-22-four-points-1521, the harness's PlaceSheet). Each section's unit has its details
    /// beside it, sized as on sheet 2 (<see cref="SectionUnits"/>). The units go down a column in the cuts' order, 2 mm apart,
    /// and a new column starts 6 mm to the right where the next unit would pass the room's height. The group is centred in
    /// the room both ways. The scale is 1:10, or 1:20 where 1:10 does not fit, as sheet 2's middle column takes it (#1521's
    /// choice A), else 1:25 (#1670's), else 1:30 or 1:40 (#2575's).
    /// </para>
    /// </summary>
    public static class RebarXSheet3
    {
        /// <summary>The sections sheet's number among its type's sheets: 3, the owner's answer (b) on #1521.</summary>
        public const int Number = 3;

        /// <summary>The room the sections are laid out in: the frame's drawing area left of the blocks column, 671 by 574 mm.</summary>
        public static Bounds Room
        {
            get
            {
                Bounds inside = RebarXSheet2.Inside;
                return new Bounds(inside.MinX, inside.MinY, RebarXSheet2.BlocksColumn.MinX, inside.MaxY);
            }
        }

        /// <summary>
        /// Whether a pile type has a sections sheet: it has more than <see cref="RebarXSheet2.MostSections"/> cuts (the owner's
        /// answer (d) on #1521, «دائمًا عند أكثر من 3»).
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        public static bool Needed(PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return PileSections.CutsOf(type).Count > RebarXSheet2.MostSections;
        }

        /// <summary>
        /// The number of the sheet a type's sections are drawn on: its sections sheet's, 3, where it has one (<see cref="Needed"/>),
        /// else its sheet 2. The one value a cut mark reads to name that sheet: «The cut identifies the section number and the
        /// sheet number where the section is drawn» (ACI 315R-18 §4.7; the coordinator's ruling on #1521's Q4, for #1412's marks).
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        public static int SectionsSheetOf(PileTypeSchedule type) => Needed(type) ? Number : 2;

        /// <summary>
        /// How many sheets a type has, for SHEET n OF this. Its bar schedule's sheet is its last: sheet 2 holds no bar schedule
        /// in this build (#1315, the task owner's answer 4;
        /// docs/rebarx/pages/2026-12-18-drawing-sheet-arranged/build.py:309-310),
        /// so it is sheet 3, or sheet 4 where the sections sheet comes before it (the owner's answer (b) on #1521, «اللوحة 3 من 4»).
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        public static int SheetsOf(PileTypeSchedule type) => Needed(type) ? Number + 1 : Number;

        /// <summary>
        /// The scale of a type's sections and their details on its sections sheet, as 1:this: 1:10 where they fit the room,
        /// else 1:20, else 1:25, else 1:30, else 1:40.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <exception cref="ArgumentException">The type has no sections sheet (<see cref="Needed"/>).</exception>
        /// <exception cref="InvalidOperationException">The sections do not fit the room even at 1:40, or a detail's zone has no bar to draw.</exception>
        public static double SectionRatioOf(PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (!Needed(type)) throw new ArgumentException(NoSectionsSheet, nameof(type));
            return Layout(type).Ratio;
        }

        /// <summary>
        /// Composes a pile type's sections sheet: the paper space first, as sheet 2's with the title block naming this sheet,
        /// then each section in the cuts' order, each followed by its details where it has some.
        /// </summary>
        /// <param name="type">The pile type's schedule, as the core computed it.</param>
        /// <param name="titleBlock">The title block's values, from Settings (#1184).</param>
        /// <param name="notes">The notes block's lines, as sheet 2 takes them.</param>
        /// <param name="parties">The parties, one block each by role (#1264).</param>
        /// <param name="revisions">The revisions, oldest first (#1264).</param>
        /// <param name="references">The references, in the sheet's order (#1264).</param>
        /// <param name="keyPlan">The key plan's piles, or null for none (#736).</param>
        /// <param name="sheets">How many sheets the type has, for SHEET 3 OF n: 3 or more.</param>
        /// <param name="projectWidth">Width at one em, or null to keep the project on one line.</param>
        /// <param name="version">The fingerprint of the inputs, kept as each scene's version.</param>
        /// <returns>The sheet, its viewports in drawing order.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="type"/>, <paramref name="titleBlock"/>, <paramref name="notes"/>, <paramref name="parties"/>,
        /// <paramref name="revisions"/> or <paramref name="references"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// The type's drawing stops, the type has no sections sheet (<see cref="Needed"/>), the version is blank, one of the
        /// lists holds a null item, or the blocks do not fit the column.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="sheets"/> is less than 3.</exception>
        /// <exception cref="InvalidOperationException">
        /// The sections do not fit the room even at 1:40, or a drawing passes its box: the message names the box. Or a
        /// detail's zone has no bar to draw: the message names the zone.
        /// </exception>
        public static Sheet Of(PileTypeSchedule type, TitleBlock titleBlock, IReadOnlyList<string> notes, IReadOnlyList<Party> parties,
                               IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references, IReadOnlyList<KeyPlanPile> keyPlan,
                               int sheets, string version, Func<string, double> projectWidth = null)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (titleBlock == null) throw new ArgumentNullException(nameof(titleBlock));
            if (notes == null) throw new ArgumentNullException(nameof(notes));
            if (parties == null) throw new ArgumentNullException(nameof(parties));
            if (revisions == null) throw new ArgumentNullException(nameof(revisions));
            if (references == null) throw new ArgumentNullException(nameof(references));
            RebarXSheet2.NoNullItem(parties, nameof(parties));
            RebarXSheet2.NoNullItem(revisions, nameof(revisions));
            RebarXSheet2.NoNullItem(references, nameof(references));
            if (keyPlan != null) RebarXSheet2.NoNullItem(keyPlan, nameof(keyPlan));
            if (sheets < Number)
                throw new ArgumentOutOfRangeException(nameof(sheets), sheets,
                                                      "The sections sheet is one of " + Number.ToString(CultureInfo.InvariantCulture) + " sheets or more.");
            if (string.IsNullOrWhiteSpace(version)) throw new ArgumentException("The version is null, empty or white space.", nameof(version));
            if (PileScenes.Stops(type)) throw new ArgumentException("The pile type is not drawn: its drawing stops.", nameof(type));
            if (!Needed(type)) throw new ArgumentException(NoSectionsSheet, nameof(type));

            SheetSize size = RebarXSheet2.Size;
            SectionsLayout sections = RebarXSheet2.Layout.CommonDetails(type, Layout(type));
            var heading = new RebarXSheet2.SheetTitle(Shows(sections), Number);
            var viewports = sections.Viewports(type, version).ToList();
            var paper = RebarXSheet2.Paper(type, heading, titleBlock, notes, parties, revisions, references, keyPlan,
                                          sheets, version, size, projectWidth, viewports.Select(v => v.Scene));
            viewports.Insert(0, Viewport.PaperSpace(RebarXSheet2.PaperId, paper, size));
            return new Sheet(size, viewports);
        }

        private static string NoSectionsSheet
            => "The pile type has no sections sheet: it has " + RebarXSheet2.MostSections.ToString(CultureInfo.InvariantCulture) + " cuts or fewer.";

        // The ladder: the sections and their details at 1:10, else at 1:20 (#1521's choice A, as sheet 2's middle column takes
        // it), else at 1:25 (#1670's), each with fewer spiral turns and then with the rings elsewhere before the next. Where no
        // scale holds every detail, the same again with one detail fewer at a time, the rings' first and the lowest first (the
        // session's own order), as findings never stop the drawing (#1839): RebarXSheet2.DetailsWarning names what is left out.
        // A type whose sections alone fit no scale is refused, the last step saying why.
        internal static SectionsLayout Layout(PileTypeSchedule type)
        {
            SectionsLayout step = Chosen(type);
            var cuts = step.Units.Select(u => u.Cut).ToArray();
            foreach (var items in RebarXSheet2.Rows(step, cuts))
            {
                var sections = Place(type, cuts, items, step.Ratio, out _, row: true)
                            ?? Place(type, cuts, items, step.Ratio, out _, narrow: true, row: true);
                if (sections != null) return sections;
            }
            return step;
        }

        private static SectionsLayout Chosen(PileTypeSchedule type)
        {
            IReadOnlyList<SectionCut> cuts = PileSections.CutsOf(type);
            IReadOnlyList<IReadOnlyList<DetailItem>> details = RebarXSheet2.Assign(cuts);
            List<PileZoneRow> droppable = new[] { DetailKind.Ring, DetailKind.Spiral }
                .SelectMany(kind => details.SelectMany(items => items).Where(i => i.Kind == kind).Select(i => i.Zone).Reverse()).ToList();
            string refusal = null;
            for (int left = 0; left <= droppable.Count; left++)
            {
                List<IReadOnlyList<DetailItem>> kept = Kept(left);
                foreach (double ratio in SectionUnits.Ratios)
                {
                    // The spirals' three turns, or fewer where the sheet is short of room for them, as on sheet 2 (#1374).
                    foreach (int halves in DetailItem.HalfTurnSteps)
                    {
                        SectionsLayout sections = Place(type, cuts, RebarXSheet2.With(kept, halves), ratio, out refusal);
                        if (refusal == null) return sections;
                    }

                    // Then the rings beside the cuts with the most room, as on sheet 2 (#1976).
                    foreach (int halves in DetailItem.HalfTurnSteps)
                    {
                        SectionsLayout sections = Place(type, cuts, RebarXSheet2.RingsWithMostRoom(type, RebarXSheet2.With(kept, halves), ratio), ratio, out refusal);
                        if (refusal == null) return sections;
                    }
                }

                // Then no width kept for details beside a column of sections that has none (#2575), with every detail drawn. It
                // comes after every scale, so that a sheet that printed with every detail stays as it is, and at the coarsest alone: at
                // 1:20 a wide section's names have too little room and cover its bars.
                if (left == 0 && Narrow(kept, RebarXSheet2.CoarsestSectionRatio) is SectionsLayout narrow) return narrow;
            }

            // Then, where the sections alone fit none of those, 1:30 and 1:40, the owner's choice A on #2575: one sections sheet, never
            // two, its sections at one scale. Every detail first, then one fewer at a time as above.
            for (int left = 0; left <= droppable.Count; left++)
                foreach (double ratio in SectionUnits.SmallerRatios)
                    if (Narrow(Kept(left), ratio) is SectionsLayout smaller) return smaller;
            throw RebarXSheet2.NoFit(refusal);

            List<IReadOnlyList<DetailItem>> Kept(int left)
                => details.Select(items => (IReadOnlyList<DetailItem>)items.Where(i => !droppable.Take(left).Contains(i.Zone)).ToList()).ToList();

            // No width kept beside a column without details: the spirals' turns, then the rings beside the cuts with the most room.
            SectionsLayout Narrow(IReadOnlyList<IReadOnlyList<DetailItem>> kept, double ratio)
            {
                foreach (bool most in new[] { false, true })
                    foreach (int halves in DetailItem.HalfTurnSteps)
                    {
                        IReadOnlyList<IReadOnlyList<DetailItem>> items = RebarXSheet2.With(kept, halves);
                        if (most) items = RebarXSheet2.RingsWithMostRoom(type, items, ratio);
                        SectionsLayout sections = Place(type, cuts, items, ratio, out string why, true);
                        if (why == null) return sections;
                        if (ratio > RebarXSheet2.CoarsestSectionRatio) refusal = why;
                    }
                return null;
            }
        }

        // One step of the ladder (the page's PlaceSheet): the units down a column, 2 mm apart, a new column 6 mm to the right
        // where the next unit would pass the room's height; every column as wide as a unit and its details' box, or, narrow,
        // as wide as a unit alone where none of its cuts has a detail; the group centred in the room both ways, the columns' tops level. The reason it does not fit, or null.
        private static SectionsLayout Place(PileTypeSchedule type, IReadOnlyList<SectionCut> cuts, IReadOnlyList<IReadOnlyList<DetailItem>> details,
                                            double ratio, out string refusal, bool narrow = false, double wider = 0, bool row = false)
        {
            Bounds room = Room;
            var sizes = details.Select(items => SectionUnits.Measure(type, items, ratio, row)).ToList();
            var heights = sizes.Select(size => size.Height).ToList();
            for (int i = 0; i < cuts.Count; i++)
                if (heights[i] > room.Height + 1e-6)
                {
                    refusal = string.Format(CultureInfo.InvariantCulture,
                        "The box \"{0}\" and its details, {1:0.##} mm tall at {2}, need more than the frame's drawing area has, {3:0.##} mm: the pile type does not fit its sections sheet.",
                        RebarXSheet2.SectionId(cuts[i]), heights[i], SectionUnits.Scale(ratio), room.Height);
                    return null;
                }

            var columns = new List<List<int>>();
            double used = 0;
            for (int i = 0; i < cuts.Count; i++)
            {
                if (columns.Count == 0 || used + SectionUnits.GapMm + heights[i] > room.Height + 1e-6)
                {
                    columns.Add(new List<int> { i });
                    used = heights[i];
                }
                else
                {
                    columns[columns.Count - 1].Add(i);
                    used += SectionUnits.GapMm + heights[i];
                }
            }

            double unitWidth = SectionUnits.Width(type, ratio) + wider, unitHeight = SectionUnits.Height(type, ratio);
            double one = SectionUnits.DetailsWidth(type, ratio);
            double[] widthsOfDetails = details.Select(items => SectionUnits.DetailsWidth(one, items)).ToArray();
            double stack = columns.Max(column => column.Sum(i => heights[i]) + (column.Count - 1) * SectionUnits.GapMm);
            bool Bare(List<int> column) => narrow && column.All(i => details[i].Count == 0);
            double[] widths = columns.Select(column => Bare(column) ? unitWidth : unitWidth + SectionUnits.DetailsGapMm + column.Max(i => widthsOfDetails[i])).ToArray();
            double width = widths.Sum() + (columns.Count - 1) * SectionUnits.DetailsGapMm;
            double left = room.MinX + (room.Width - width) / 2, top = room.MaxY - (room.Height - stack) / 2;

            SectionsLayout Laid(double x0)
            {
                var laid = new SectionsLayout(ratio, Number, row);
                double x = x0;
                for (int m = 0; m < columns.Count; m++)
                {
                    double y = top;
                    double detailsX = x + unitWidth + SectionUnits.DetailsGapMm;
                    foreach (int i in columns[m])
                    {
                        double sectionTop = y - sizes[i].Drop;
                        laid.Add(cuts[i], new Bounds(x, sectionTop - unitHeight, x + unitWidth, sectionTop),
                                 details[i], Bare(columns[m]) ? (Bounds?)null : new Bounds(detailsX, y - heights[i], detailsX + widthsOfDetails[i], y));
                        y -= heights[i] + SectionUnits.GapMm;
                    }
                    x += widths[m] + SectionUnits.DetailsGapMm;
                }
                return laid;
            }

            // The columns too wide for the room pass the frame or the blocks column: sheet 2's check says which box.
            SectionsLayout sections = Laid(left);
            var boxes = sections.Drawn().Concat(sections.Slots().Select(slot => (slot.Id, slot.Paper))).ToList();
            boxes.Add((RebarXSheet2.BlocksBoxId, RebarXSheet2.BlocksColumn));
            refusal = RebarXSheet2.Conflict(boxes, RebarXSheet2.Inside);
            if (refusal != null)
            {
                refusal += " The sections at " + SectionUnits.Scale(ratio) + " do not fit the pile type's sections sheet.";
                return null;
            }

            // The group stands off the room's middle by the least that takes its words off the frame's centring marks, in the room there is.
            double move = CentringMarks.Move(sections.Viewports(type, "place"), left - room.MinX, room.MaxX - left - width);
            if (move != 0) sections = Laid(left + move);

            // Where a name stands on its section, the names move out by what the room has left, at the same scale and in the same
            // columns (#2604).
            double free = Math.Min(SectionUnits.MostWider, (room.Width - width) / columns.Count - 1e-6);
            if (wider > 0 || free <= 0 || !sections.NamesCover(type)) return sections;
            return Place(type, cuts, details, ratio, out _, narrow, free, row) ?? sections;
        }

        // What the sheet shows, after the type's numbers in the line under the title: its sections, and the kinds of detail it
        // draws beside them, each named only where the sheet draws it, in the words and order of the owner's line, «SECTIONS,
        // SPIRAL AND RING DETAILS» (the coordinator's ruling on #1521, -7968882412). The line says what the layout holds, so it
        // stays true of a type with no spiral or no ring detail, whose bars may have been left out (#1839).
        internal static string Shows(SectionsLayout sections)
        {
            bool spiral = sections.Units.Any(u => u.Details.Any(d => d.Kind == DetailKind.Spiral));
            bool ring = sections.Units.Any(u => u.Details.Any(d => d.Kind == DetailKind.Ring));
            if (spiral && ring) return "SECTIONS, SPIRAL AND RING DETAILS";
            if (spiral) return "SECTIONS AND SPIRAL DETAILS";
            return ring ? "SECTIONS AND RING DETAILS" : "SECTIONS";
        }
    }
}
