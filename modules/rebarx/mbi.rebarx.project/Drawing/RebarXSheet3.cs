using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// A pile type's sections sheet (#1521), titled "PILE TYPE &lt;mark&gt;", made whenever the type has
    /// more than <see cref="RebarXSheet2.MostSections"/> cuts. Every section of the type is drawn here and none on the elevation sheet, each
    /// with its spiral and ring details beside it at the same scale. These are the owner's answers on #1521 (2026-12-22,
    /// -7961376045): (a) «بجانب قطاعاتها 1:10», (b) «اللوحة 3 من 4», (c) «لا، كلها على لوحة القطاعات» and (d) «دائمًا عند
    /// أكثر من 3». The bar schedule's own sheet (#788) comes after it.
    /// <para>
    /// The paper space is the elevation sheet's: the frame, its grid reference and the blocks column, with the title block naming this
    /// sheet. So the blocks stand in the same place on every sheet of a type, as the owner said of the notes on #660
    /// (-7834871397). The sections fill the room left of the blocks column (<see cref="Room"/>) as the owner's page placed
    /// them (docs/rebarx/pages/2026-12-22-four-points-1521, the harness's PlaceSheet). Each section's unit has its details
    /// beside it, sized as on the elevation sheet (<see cref="SectionUnits"/>). The units go down a column in the cuts' order, 2 mm apart,
    /// and a new column starts 6 mm to the right where the next unit would pass the room's height. The group is centred in
    /// the room both ways. The scale is 1:10, or 1:20 where 1:10 does not fit, as the elevation sheet's middle column takes it (#1521's
    /// choice A), else 1:25 (#1670's), else 1:30 or 1:40 (#2575's).
    /// </para>
    /// </summary>
    public static class RebarXSheet3
    {
        // Local layout role only. Printed sheet numbers come from ProjectSheets.
        internal const int Number = 2;

        /// <summary>The room the sections are laid out in: the frame's drawing area left of the blocks column.</summary>
        public static Bounds Room(SheetSize size)
        {
            Bounds inside = RebarXSheet2.Inside(size);
            return new Bounds(inside.MinX, inside.MinY, RebarXSheet2.BlocksColumn(size).MinX, inside.MaxY);
        }

        // Share the plan only for the same schedule and paper. Both keys can be collected.
        private sealed class PlanCache
        {
            internal readonly Lazy<RebarXSheet2.Layout> Stack;
            internal readonly Lazy<double> Overflow;
            internal readonly Lazy<IReadOnlyList<SectionsLayout>> Pages;

            internal PlanCache(SheetSize size, PileTypeSchedule type)
            {
                Stack = new Lazy<RebarXSheet2.Layout>(() => RebarXSheet2.Layout.Narrow(size, type));
                Overflow = new Lazy<double>(() => RebarXSheet2.Layout.Overflow(size, type));
                Pages = new Lazy<IReadOnlyList<SectionsLayout>>(() => Plan(size, type));
            }
        }

        private static readonly ConditionalWeakTable<PileTypeSchedule, ConditionalWeakTable<SheetSize, PlanCache>> Plans
            = new ConditionalWeakTable<PileTypeSchedule, ConditionalWeakTable<SheetSize, PlanCache>>();

        private static PlanCache Cache(SheetSize size, PileTypeSchedule type)
            => Plans.GetOrCreateValue(type).GetValue(size, paper => new PlanCache(paper, type));

        internal static IReadOnlyList<SectionsLayout> Pages(SheetSize size, PileTypeSchedule type)
            => Cache(size, type).Pages.Value;

        internal static RebarXSheet2.Layout Narrow(SheetSize size, PileTypeSchedule type)
            => RebarXSheet2.Layout.NeedsStack(size) ? Cache(size, type).Stack.Value : null;

        // The first continuation carries the pair if it left the elevation. Everything
        // else, including the schedule and the export names, follows that same offset.
        private static int EndPages(SheetSize size, PileTypeSchedule type)
            => Narrow(size, type)?.EndsOnNext == true ? 1 : 0;

        internal static int Count(SheetSize size, PileTypeSchedule type)
        {
            int ends = 0;
            try
            {
                if (!Needed(size, type)) return 0;
                ends = EndPages(size, type);
                return ends + Pages(size, type).Count;
            }
            // Keep a numbered refusal for the preview and the export warning.
            catch (InvalidOperationException ex) when (RebarXSheet2.IsNoFit(ex)) { return ends + 1; }
        }

        private static double MovedAt(SheetSize size, PileTypeSchedule type) => Cache(size, type).Overflow.Value;

        /// <summary>More than three cuts, or full details too tall for the elevation column.</summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <param name="size">The project drawing paper.</param>
        public static bool Needed(SheetSize size, PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return PileSections.CutsOf(type).Count > RebarXSheet2.MostSections || MovedAt(size, type) > 0;
        }

        /// <summary>
        /// The number of the sheet a type's sections are drawn on: its sections sheet where it has one (<see cref="Needed"/>),
        /// else its elevation sheet. The one value a cut mark reads to name that sheet: «The cut identifies the section number and the
        /// sheet number where the section is drawn» (ACI 315R-18 §4.7; the coordinator's ruling on #1521's Q4, for #1412's marks).
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <param name="size">The project drawing paper.</param>
        public static int SectionsSheetOf(SheetSize size, PileTypeSchedule type) => Needed(size, type) ? 2 + EndPages(size, type) : 1;

        internal static int FirstSection(SheetSize size, PileTypeSchedule type, int first)
            => first + SectionsSheetOf(size, type) - 1;

        /// <summary>
        /// Sheet count for one type through its schedule, before any continuation of the lists.</summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <param name="size">The project drawing paper.</param>
        public static int SheetsOf(SheetSize size, PileTypeSchedule type) => ProjectSheets.ScheduleOf(size, type);

        /// <summary>
        /// The scale of a type's sections and their details on its sections sheet, as 1:this: 1:10 where they fit the room,
        /// else 1:20, else 1:25, else 1:30, else 1:40.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <exception cref="ArgumentException">The type has no sections sheet (<see cref="Needed"/>).</exception>
        /// <exception cref="InvalidOperationException">The sections do not fit the room even at 1:40, or a detail's zone has no bar to draw.</exception>
        /// <param name="size">The project drawing paper.</param>
        public static double SectionRatioOf(SheetSize size, PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (!Needed(size, type)) throw new ArgumentException(NoSectionsSheet, nameof(type));
            return Layout(size, type).Ratio;
        }

        /// <summary>
        /// Composes a pile type's sections sheet: the paper space first, as the elevation sheet's with the title block naming this sheet,
        /// then each section in the cuts' order, each followed by its details where it has some.
        /// </summary>
        /// <param name="type">The pile type's schedule, as the core computed it.</param>
        /// <param name="titleBlock">The title block's values, from Settings (#1184).</param>
        /// <param name="notes">The notes block's lines, as the elevation sheet takes them.</param>
        /// <param name="parties">The parties, one block each by role (#1264).</param>
        /// <param name="revisions">The revisions, oldest first (#1264).</param>
        /// <param name="references">The references, in the sheet's order (#1264).</param>
        /// <param name="keyPlan">The key plan's piles, or null for none (#736).</param>
        /// <param name="sheets">Total project sheets, including the schedule for this type.</param>
        /// <param name="projectWidth">Width at one em, or null to keep the project on one line.</param>
        /// <param name="version">The fingerprint of the inputs, kept as each scene's version.</param>
        /// <returns>The sheet, its viewports in drawing order.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="type"/>, <paramref name="titleBlock"/>, <paramref name="notes"/>, <paramref name="parties"/>,
        /// <paramref name="revisions"/> or <paramref name="references"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// The type's drawing stops, the type has no sections sheet (<see cref="Needed"/>), the version is blank, one of the
        /// lists holds a null item.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="sheets"/> is less than 3.</exception>
        /// <exception cref="InvalidOperationException">
        /// The sections do not fit the room even at 1:40, or a drawing passes its box: the message names the box. Or a
        /// detail's zone has no bar to draw: the message names the zone.
        /// </exception>
        /// <param name="first">Elevation sheet number.</param>
        /// <param name="page">Zero-based continuation index, starting with the end details if they moved.</param>
        /// <param name="size">The project drawing paper.</param>
        /// <param name="column">Receives the placed boxes for the sheet set.</param>
        /// <param name="leftOut">Receives the names of column boxes that did not fit.</param>
        public static Sheet Of(SheetSize size, PileTypeSchedule type, TitleBlock titleBlock, IReadOnlyList<string> notes, IReadOnlyList<Party> parties,
                               IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references, IReadOnlyList<KeyPlanPile> keyPlan,
                               int sheets, string version, Action<IReadOnlyList<string>> leftOut, Func<string, double> projectWidth = null, int first = 1, int page = 0, Action<SheetColumnLayout> column = null)
        {
            if (leftOut == null) throw new ArgumentNullException(nameof(leftOut));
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
            if (sheets < ProjectSheets.ScheduleOf(size, type, first))
                throw new ArgumentOutOfRangeException(nameof(sheets), sheets,
                                                      "The sections sheet is one of 3 sheets or more. The total must include the bar schedule.");
            if (string.IsNullOrWhiteSpace(version)) throw new ArgumentException("The version is null, empty or white space.", nameof(version));
            if (PileScenes.Stops(type)) throw new ArgumentException("The pile type is not drawn: its drawing stops.", nameof(type));
            if (!Needed(size, type)) throw new ArgumentException(NoSectionsSheet, nameof(type));

            if (page < 0) throw new ArgumentOutOfRangeException(nameof(page));
            int index = page - EndPages(size, type);
            var sections = index < 0 ? null : Pages(size, type)[index];
            var heading = new RebarXSheet2.SheetTitle(index < 0 ? "PILE HEAD AND TOE DETAILS" : Shows(sections), first + 1 + page);
            var viewports = index < 0 ? Narrow(size, type).DetailViews(type, version).ToList() : sections.Viewports(type, version).ToList();
            if (index < 0) viewports = NarrowSections.CentreEnds(size, viewports);
            RebarXSheet2.HoldInk(size, viewports);
            var paper = RebarXSheet2.Paper(type, heading, titleBlock, notes, parties, revisions, references, keyPlan,
                                          sheets, version, size, projectWidth, viewports.Select(v => v.Scene), leftOut, column);
            viewports.Insert(0, Viewport.PaperSpace(RebarXSheet2.PaperId, paper, size));
            return RebarXPrint.Sheet(size, viewports);
        }

        private static string NoSectionsSheet
            => "The pile type has no sections sheet: it has " + RebarXSheet2.MostSections.ToString(CultureInfo.InvariantCulture) + " cuts or fewer.";

        internal static SectionsLayout Layout(SheetSize size, PileTypeSchedule type) => Pages(size, type)[0];

        private static SectionsLayout Align(SheetSize size, PileTypeSchedule type, SectionsLayout step)
        {
            var cuts = step.Units.Select(u => u.Cut).ToArray();
            foreach (var items in RebarXSheet2.Rows(step, type))
            {
                var sections = Place(size, type, cuts, items, step.Ratio, out _, row: true)
                            ?? Place(size, type, cuts, items, step.Ratio, out _, narrow: true, row: true);
                if (sections != null) return sections;
            }
            return step;
        }

        // On the elevation use only the section scales offered by its middle column.
        internal static SectionsLayout BelowEnds(SheetSize size, PileTypeSchedule type, Bounds column)
        {
            var cuts = PileSections.CutsOf(type);
            if (cuts.Count == 0) return null;
            var assigned = RebarXSheet2.Assign(cuts, type);
            foreach (double ratio in SectionUnits.Ratios)
            {
                if (SectionUnits.Width(type, ratio) + SectionUnits.DetailsWidth(type, ratio) + 1 > column.Width) continue;
                foreach (var variant in RebarXSheet2.WithNotes(type, assigned).Where(Separate))
                {
                    var layout = Place(size, type, cuts, variant, ratio, out _, narrow: true, area: column);
                    if (layout != null) return layout;
                }
            }
            return null;
        }

        private static bool Separate(IReadOnlyList<IReadOnlyList<DetailItem>> rows) => rows.All(r => r.All(i => i.Shared == null));

        private static IReadOnlyList<SectionsLayout> Plan(SheetSize size, PileTypeSchedule type)
        {
            var cuts = PileSections.CutsOf(type);
            if (RebarXSheet2.Layout.NeedsStack(size)) return NarrowSections.Plan(size, type);
            var assigned = RebarXSheet2.Assign(cuts, type);
            double moved = cuts.Count <= RebarXSheet2.MostSections ? MovedAt(size, type) : 0;
            string refusal = null;
            foreach (double ratio in SectionUnits.Ratios.Concat(SectionUnits.SmallerRatios))
            {
                if (ratio < moved) continue;
                SectionsLayout Fit(IReadOnlyList<SectionCut> group, IReadOnlyList<IReadOnlyList<DetailItem>> rows)
                {
                    var variants = RebarXSheet2.WithNotes(type, rows);
                    foreach (var variant in variants)
                    {
                        var layout = Place(size, type, group, variant, ratio, out refusal, ratio > RebarXSheet2.CoarsestSectionRatio);
                        if (layout != null) return Align(size, type, layout);
                        foreach (var right in RebarXSheet2.BesideSteps(variant))
                        {
                            layout = Place(size, type, group, right, ratio, out refusal);
                            if (layout != null) return Align(size, type, layout);
                        }
                    }
                    if (ratio == RebarXSheet2.CoarsestSectionRatio)
                        foreach (var variant in variants)
                        {
                            var layout = Place(size, type, group, variant, ratio, out refusal, true);
                            if (layout != null) return Align(size, type, layout);
                        }
                    return null;
                }

                var full = Fit(cuts, assigned);
                if (full != null) return new[] { full };
                // Keep the scale at which the section boxes fit. Grow the last page by
                // whole cuts, taking the longest run that fits before starting another.
                var empty = cuts.Select(c => (IReadOnlyList<DetailItem>)Array.Empty<DetailItem>()).ToArray();
                if (moved == 0 && (type.Cages.Count <= 1 || type.CageSections == CageSections.SameSteelOnce) &&
                    Place(size, type, cuts, empty, ratio, out _, ratio == SectionUnits.SmallerRatios.Last()) == null) continue;
                var pages = new List<SectionsLayout>();
                int start = 0;
                while (start < cuts.Count)
                {
                    SectionsLayout next = null;
                    for (int n = cuts.Count - start; n > 0 && next == null; n--)
                        next = Fit(cuts.Skip(start).Take(n).ToArray(), assigned.Skip(start).Take(n).ToArray());
                    if (next == null) break;
                    pages.Add(next);
                    start += next.Units.Count;
                }
                if (start == cuts.Count) return pages;
            }
            throw RebarXSheet2.NoFit(refusal);
        }
        // One step of the ladder (the page's PlaceSheet): the units down a column, 2 mm apart, a new column 6 mm to the right
        // where the next unit would pass the room's height; every column as wide as a unit and its details' box, or, narrow,
        // as wide as a unit alone where none of its cuts has a detail; the group centred in the room both ways, the columns' tops level. The reason it does not fit, or null.
        private static SectionsLayout Place(SheetSize size, PileTypeSchedule type, IReadOnlyList<SectionCut> cuts, IReadOnlyList<IReadOnlyList<DetailItem>> details,
                                            double ratio, out string refusal, bool narrow = false, bool row = false, Bounds? area = null)
        {
            Bounds room = area ?? Room(size);
            var sizes = details.Select(items => SectionUnits.Measure(type, items, ratio, row)).ToList();
            var heights = sizes.Select(unit => unit.Height).ToList();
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

            double unitWidth = SectionUnits.Width(type, ratio), unitHeight = SectionUnits.Height(type, ratio);
            // An empty slot has no RISE or pitch figures. Keep its original allowance
            // when probing which scale can carry the sections across several pages.
            double empty = DetailsScene.Widths(type, ratio).Body + 20;
            double[] widthsOfDetails = details.Select(items => items.Count == 0 ? empty : SectionUnits.DetailsWidth(type, ratio, items)).ToArray();
            double stack = columns.Max(column => column.Sum(i => heights[i]) + (column.Count - 1) * SectionUnits.GapMm);
            bool Bare(List<int> column) => narrow && column.All(i => details[i].Count == 0);
            double[] widths = columns.Select(column => Bare(column) ? unitWidth : unitWidth + SectionUnits.DetailsGapMm + column.Max(i => widthsOfDetails[i])).ToArray();
            double width = widths.Sum() + (columns.Count - 1) * SectionUnits.DetailsGapMm;
            double gap = SectionUnits.DetailsGapMm;
            if (width > room.Width && details.Any(r => r.Count != 0))
            {
                int gaps = columns.Count - 1 + columns.Count(c => !Bare(c));
                double trim = Math.Min(gap - 1, (width - room.Width) / gaps);
                gap -= trim;
                width -= trim * gaps;
                for (int m = 0; m < columns.Count; m++)
                    if (!Bare(columns[m])) widths[m] -= trim;
            }
            if (area.HasValue && width > room.Width)
            {
                refusal = "Section columns exceed the space below the end details.";
                return null;
            }
            double left = room.MinX + (room.Width - width) / 2, top = room.MaxY - (room.Height - stack) / 2;

            SectionsLayout Laid(double x0)
            {
                var laid = new SectionsLayout(ratio, Number, row);
                double x = x0;
                for (int m = 0; m < columns.Count; m++)
                {
                    double y = top;
                    double detailsX = x + unitWidth + gap;
                    foreach (int i in columns[m])
                    {
                        double sectionTop = y - sizes[i].Drop;
                        laid.Add(cuts[i], new Bounds(x, sectionTop - unitHeight, x + unitWidth, sectionTop),
                                 details[i], Bare(columns[m]) ? (Bounds?)null : new Bounds(detailsX, y - heights[i], detailsX + widthsOfDetails[i], y));
                        y -= heights[i] + SectionUnits.GapMm;
                    }
                    x += widths[m] + gap;
                }
                return laid;
            }

            // The columns too wide for the room pass the frame or the blocks column: the elevation sheet's check says which box.
            SectionsLayout sections = Laid(left);
            var boxes = sections.Drawn().Concat(sections.Slots().Select(slot => (slot.Id, slot.Paper))).ToList();
            boxes.Add((RebarXSheet2.BlocksBoxId, RebarXSheet2.BlocksColumn(size)));
            refusal = RebarXSheet2.Conflict(boxes, RebarXSheet2.Inside(size));
            if (refusal != null)
            {
                refusal += " The sections at " + SectionUnits.Scale(ratio) + " do not fit the pile type's sections sheet.";
                return null;
            }

            // The group stands off the room's middle by the least that takes its words off the frame's centring marks, in the room there is.
            var words = sections.Viewports(type, "place").SelectMany(CentringMarks.Words).ToArray();
            double move = CentringMarks.Move(size, words, left - room.MinX, room.MaxX - left - width);
            // If neither side has room, let the existing layout search try another
            // arrangement before accepting a caption across the frame mark.
            if (move == 0 && CentringMarks.Move(size, words, room.Width, room.Width) != 0)
            {
                refusal = "Section detail words cross a centring mark.";
                return null;
            }
            if (move != 0) sections = Laid(left + move);

            return sections;
        }

        // What the sheet shows, after the type's numbers in the line under the title: its sections, and the kinds of detail it
        // draws beside them, each named only where the sheet draws it, in the words and order of the owner's line, «SECTIONS,
        // SPIRAL AND RING DETAILS» (the coordinator's ruling on #1521, -7968882412). The line says what the layout holds, so it
        // stays true of a type with no spiral or no ring detail, whose bars may have been left out (#1839).
        internal static string Shows(SectionsLayout sections)
        {
            bool spiral = sections.AllDetails.Any(d => d.Kind == DetailKind.Spiral);
            bool ring = sections.AllDetails.Any(d => d.Kind == DetailKind.Ring);
            if (spiral && ring) return "SECTIONS, SPIRAL AND RING DETAILS";
            if (spiral) return "SECTIONS AND SPIRAL DETAILS";
            return ring ? "SECTIONS AND RING DETAILS" : "SECTIONS";
        }
    }
}
