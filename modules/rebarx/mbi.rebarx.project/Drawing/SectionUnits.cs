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
    /// A pile type's sections as sheet 2's builders lay them out, at a scale (#1521): each section's unit, its spiral and ring
    /// details beside it, and the gaps between them. Sheet 2's middle column (<see cref="RebarXSheet2"/>) and the sections
    /// sheet (<see cref="RebarXSheet3"/>) both place them so.
    /// <para>
    /// A unit is sized as s2:524-531 (units()) sizes it from s3:124-181 (unit()), placed at x0 = EDGE = 3 (s2:528, s3:46): the
    /// pile's radius R = D / 2 at the scale (s3:127); its axis at x0 + left + R across and EDGE + 10 + R down (s3:131, left = 9
    /// with dimensions); the unit w + 2 EDGE wide (s2:530), w = left + 2R + LEAD + the widest call-out (s3:166, LEAD = 6 at
    /// s3:47), and ty + 1.5 H + EDGE tall (s3:181, s2:530), ty = cy + R + 9 (s3:167, H = 3.5 at s3:45; the call-outs, beside
    /// the circle, end above it). P1 (R = 60 at 1:10): 167.04 by 150.25, the axis at (72, 73). "s2" is
    /// docs/rebarx/pages/2026-12-21-sheet-2-content/build.py and "s3" docs/rebarx/pages/2026-12-16-drawing-sheet-sections/build.py,
    /// as <see cref="RebarXSheet2"/> cites them.
    /// </para>
    /// <para>
    /// Only what is drawn follows the scale: the pile's circle and the details' bars. The rest is room for texts and gaps,
    /// in millimetres of paper at any scale, as the owner's page placed the sections at 1:20 (#1521, kept in #1549).
    /// </para>
    /// </summary>
    internal static class SectionUnits
    {
        // s3:46, s3:131, s3:47, s3:167: the unit's edge, the room left of the circle, above it, the lead to the call-outs and
        // the room under the circle to the title's line.
        private const double Edge = 3, LeastLeft = 9, Top = 10, Lead = 6, Under = 9;

        /// <summary>How far over the circle the diameter's line stands, mm of paper (s3:147), in the room the unit keeps there.</summary>
        internal const double DiameterOver = 5;

        /// <summary>How far left of the circle the cover's figure ends, mm of paper (s3:155).</summary>
        internal const double CoverOut = 1;

        // The scale's line under the title's (s3:180, 1.5 H).
        internal const double ScaleDescent = Label.DescentPerEm * RebarXSheet2.TextMm / Label.CapHeightPerEm;
        internal const double CaptionFoot = ScaleUnder + ScaleDescent;
        private const double ScaleUnder = 1.5 * RebarXSheet2.TextMm;

        // A title's width at most, in ems a character: over Segoe UI's own for «SECTION W–W», its widest (0.60).
        private const double TitleEms = 0.65;

        // Keep P1's allowance at 1:20 so the same columns still fit. At 1:10 smaller sections can use
        // up to a spiral name's width without making their unit wider than P1's.
        private const double CallOutRoom = 26.04;

        // The same room at 1:25 and smaller, where the sheets have width to spare: with 26.04 the names of a lap of two bar sizes covered the
        // edge of a 3000 mm circle (#1670). The session's own number.
        private const double CoarsestCallOutRoom = 38;

        /// <summary>
        /// The most a unit grows, mm of paper, where its names stand on the section and the sheet has the width (#2604): to the room
        /// they have at 1:25.
        /// </summary>
        internal const double MostWider = CoarsestCallOutRoom - CallOutRoom;

        /// <summary>
        /// The scales the sections and their details are tried at, as 1:this, finest first: 1:10, else 1:20 (#1521, the
        /// coordinator's ruling on its Q2), else 1:25 (the owner's choice A on #1670). Sheet 2's middle column and the sections sheet both step down them.
        /// </summary>
        internal static readonly IReadOnlyList<double> Ratios = new[] { RebarXSheet2.SectionRatio, RebarXSheet2.CoarserSectionRatio, RebarXSheet2.CoarsestSectionRatio };

        /// <summary>
        /// The scales the sections sheet goes on to where its sections fit none of <see cref="Ratios"/>: the owner's choice A on #2575
        /// («لوحة قطاعات واحدة»). Sheet 2's column does not take them.
        /// </summary>
        internal static readonly IReadOnlyList<double> SmallerRatios = new double[] { 30, 40 };

        /// <summary>A scale as the sheets write it, "1:20", in a detail's title or a refusal's words.</summary>
        internal static string Scale(double ratio) => "1:" + ratio.ToString("g", CultureInfo.InvariantCulture);

        /// <summary>Two units, or the head/toe row and a unit, stand 2 mm apart down a column (s2:591, s2:604).</summary>
        internal const double GapMm = 2;

        /// <summary>The details stand 6 mm right of their unit (s2:593); so do two columns of units on the sections sheet.</summary>
        internal const double DetailsGapMm = 6;

        // The details' box: as wide as the largest A of a spiral or a ring at the scale and 20 mm (s2:606), or the details' widest words.
        private const double DetailsMore = 20;

        // The room a unit keeps above and below its details where they make it grow (#1373, the owner's answer 2): the
        // unit's own edge (s3:46, EDGE = 3), as RebarXSheet2 chose it.
        private const double DetailsRoom = Edge;

        /// <summary>A section's unit's width, mm of paper, at 1:<paramref name="ratio"/>.</summary>
        internal static double Width(PileTypeSchedule type, double ratio)
        {
            double body = 2 * Edge + LeastLeft + 2 * Radius(type, ratio) + Lead;
            if (ratio >= RebarXSheet2.CoarsestSectionRatio) return body + CoarsestCallOutRoom;
            return body + (ratio == RebarXSheet2.SectionRatio ? Math.Max(CallOutRoom, Math.Min(41.25, 167.04 - body)) : CallOutRoom);
        }

        // The right edge of the names, from the axis, allowing for the cover figure on the left.
        internal static double NamesRight(PileTypeSchedule type, double ratio)
            => Width(type, ratio) - 2 * Edge - Left(type) - Radius(type, ratio);

        /// <summary>A section's unit's height, mm of paper, at 1:<paramref name="ratio"/>, before its details make it grow.</summary>
        internal static double Height(PileTypeSchedule type, double ratio)
            => Edge + Top + 2 * Radius(type, ratio) + Under + ScaleUnder + Edge;

        /// <summary>Minimum distance down from the common steel axis to the titles' baseline, mm of paper.</summary>
        internal static double TitleDepth(PileTypeSchedule type, double ratio) => Radius(type, ratio) + Under;

        // Centre on the pile, shifting right only if the title would pass the unit's left edge.
        internal static double TitleX(PileTypeSchedule type, double ratio, string title)
        {
            double r = Radius(type, ratio), half = TitleEms * RebarXSheet2.TitleMm / Label.CapHeightPerEm * title.Length / 2;
            return Math.Max(0, half - (Edge + Left(type) + r));
        }

        /// <summary>Section, spiral and ring use the same two centred lines, measured from the title's baseline in the scene.</summary>
        internal static Label[] Caption(EntityRef pile, Point2 baseline, string title, double ratio)
        {
            Label Line(string text, double down, double size)
                => new Label(pile, new Point2(baseline.X, baseline.Y - (down + Label.DescentPerEm * size / Label.CapHeightPerEm) * ratio / 1000),
                             text, size, SizeUnit.Paper, LabelAlignment.BottomCentre, 0, PileRoles.Annotation);
            return new[] { Line(title, 0, RebarXSheet2.TitleMm), Line("SCALE " + Scale(ratio), ScaleUnder, RebarXSheet2.TextMm) };
        }

        /// <summary>Where the section's axis stands in its unit's box, at 1:<paramref name="ratio"/>.</summary>
        internal static Point2 Axis(Bounds unit, PileTypeSchedule type, double ratio)
        {
            double r = Radius(type, ratio);
            return new Point2(unit.MinX + Edge + Left(type) + r, unit.MaxY - (Edge + Top + r));
        }

        /// <summary>
        /// The details' box's width, mm of paper, at 1:<paramref name="ratio"/>: the largest A of the type's spiral and ring
        /// bars at the scale, and 20 mm (s2:606); more where a ring's lap needs it (#1978) or a title or line is wider, as the box's edge would cut it (#1976).
        /// </summary>
        internal static double DetailsWidth(PileTypeSchedule type, double ratio)
        {
            (double body, double words, _) = DetailsScene.Widths(type, ratio);
            return Math.Max(body + DetailsMore, words);
        }

        /// <summary>The box's width for one section's details: allow for the ring and a gap where they stand in two columns (#2081).</summary>
        internal static double DetailsWidth(PileTypeSchedule type, double ratio, IReadOnlyList<DetailItem> details)
        {
            double one = DetailsWidth(type, ratio);
            double notes = details.Any(i => i.SideNotes) ? DetailsGapMm + Math.Max(90, one) : 0;
            if (DetailsScene.Columns(details).Count < 2) return one + notes;
            double right = details.Any(i => i.Shared != null) ? one : DetailsScene.Widths(type, ratio).Ring;
            return one + notes + DetailsGapMm + right;
        }

        /// <summary>
        /// A unit's height with its details beside it, at 1:<paramref name="ratio"/>: the section's own, or its details' with
        /// 3 mm above and below where they need more (#1373, the owner's answer 2).
        /// </summary>
        /// <exception cref="InvalidOperationException">A detail's zone has no bar to draw, as <see cref="DetailsScene.Height"/> refuses it.</exception>
        internal static double HeightWith(PileTypeSchedule type, IReadOnlyList<DetailItem> details, double ratio)
            => details.Count == 0 ? Height(type, ratio) : Math.Max(Height(type, ratio), DetailsHeight(type, details, ratio));

        // A row grows on either side of the common axis as needed. Drop the section by
        // the extra room above it, keeping its own box and the detail margins intact.
        internal static (double Height, double Drop) Measure(PileTypeSchedule type, IReadOnlyList<DetailItem> items, double ratio, bool row)
        {
            if (items.Count == 0) return (Height(type, ratio), 0);
            if (!row)
            {
                // With details stacked beside one section, align the bottom captions.
                double height = HeightWith(type, items, ratio);
                return (height, height - Height(type, ratio));
            }
            double axis = Edge + Top + Radius(type, ratio);
            double above = axis, below = Height(type, ratio) - axis;
            foreach (var column in DetailsScene.Columns(items))
            {
                var extent = DetailsScene.Extents(type, column, ratio);
                above = Math.Max(above, extent.Above + DetailsRoom);
                below = Math.Max(below, extent.Below + DetailsRoom - ScaleDescent);
            }
            return (above + below, above - axis);
        }

        // The height some details need with their 3 mm above and below.
        private static double DetailsHeight(PileTypeSchedule type, IReadOnlyList<DetailItem> details, double ratio)
            => DetailsScene.Height(type, details, ratio) + (details.Any(i => i.Compact) ? 4 : 2 * DetailsRoom);

        /// <summary>
        /// The details of every section in one column beside them (#1670), where the units keep their own height: each cut's box as
        /// near its section's middle as the others let it, in the cuts' order, and none for a cut without details. The places run
        /// down the sheet from its top, mm of paper. Null where the boxes together are taller than their room.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <param name="details">Each cut's details.</param>
        /// <param name="ratio">The scale, as 1:this.</param>
        /// <param name="top">Where the first unit starts.</param>
        internal static IReadOnlyList<(double Top, double Bottom)?> OneColumn(PileTypeSchedule type, IReadOnlyList<IReadOnlyList<DetailItem>> details,
                                                                              double ratio, double top)
        {
            double unit = Height(type, ratio), bottom = top + details.Count * (unit + GapMm) - GapMm;
            double[] tall = details.Select(items => items.Count == 0 ? 0 : DetailsHeight(type, items, ratio)).ToArray();
            // The last line ends above the frame's bottom centring mark where the column has the room (#1670), and never under the last section.
            double overMark = RebarXSheet2.Size.Height - SheetFrame.DefaultMarginMm - SheetFrame.CentringMarkReachMm - CentringMarks.ClearMm + DetailsRoom - ScaleDescent;
            if (tall.Sum() > bottom - top + 1e-6) return null;
            // Align the captions if a taller detail can borrow the unused space
            // above it without displacing the preceding drawing.
            if (tall.All(h => h > 0))
            {
                var aligned = new (double Top, double Bottom)?[details.Count];
                double edge = top;
                for (int i = 0; i < tall.Length; i++)
                {
                    double foot = top + i * (unit + GapMm) + unit;
                    double start = foot - tall[i];
                    if (start < edge)
                    {
                        // Split the shortage equally between adjacent blank margins.
                        if (i == 0 || edge - start > DetailsRoom) break;
                        start = (edge + start) / 2;
                        aligned[i - 1] = (aligned[i - 1].Value.Top, start);
                    }
                    aligned[i] = (start, foot);
                    edge = foot;
                }
                if (aligned.Last().HasValue) return aligned;
            }
            if (tall.Sum() <= overMark - top) bottom = Math.Min(bottom, overMark);

            var places = new (double Top, double Bottom)?[details.Count];
            double next = top;
            for (int i = 0; i < tall.Length; i++)
            {
                if (tall[i] == 0) continue;
                double at = Math.Max(next, top + i * (unit + GapMm) + (unit - tall[i]) / 2);
                places[i] = (at, next = at + tall[i]);
            }
            for (int i = tall.Length - 1; i >= 0; i--)
            {
                if (places[i] == null) continue;
                double at = Math.Min(places[i].Value.Top, bottom - tall[i]);
                places[i] = (at, at + tall[i]);
                bottom = at;
            }
            return places;
        }

        /// <summary>
        /// Place the last scale's baseline the same distance from the bottom as the section's.
        /// </summary>
        internal static Point2 DetailsOrigin(Bounds box, PileTypeSchedule type, IReadOnlyList<DetailItem> details, double ratio, double? sectionBottom = null)
        {
            // A shared margin changes the clip only. Keep the caption level with its section.
            double bottom = sectionBottom.HasValue && box.MinY > sectionBottom.Value &&
                            box.MinY - sectionBottom.Value <= DetailsRoom / 2 && box.Height < DetailsHeight(type, details, ratio)
                ? sectionBottom.Value : box.MinY;
            return new Point2(box.MinX, bottom + Edge - ScaleDescent + DetailsScene.Height(type, details, ratio));
        }

        // The room left of the circle, mm of paper: rev 7's, or more where the cover's figure is longer than that and the edge
        // hold (112.5 lost its first digit at the edge, #1877's gate). The more comes out of the call-outs' room on the right,
        // and the unit keeps its width: a wider one had sheet 3 refuse piles of 2650 and 2700 mm.
        private static double Left(PileTypeSchedule type)
            => type.Cover > 0 ? Math.Max(LeastLeft, CoverOut + DetailParts.Width(DetailParts.Length(type.Cover)) - Edge) : LeastLeft;

        // The pile's radius at the scale, mm of paper (s3:127).
        private static double Radius(PileTypeSchedule type, double ratio) => type.Row.Diameter / 2 / ratio;
    }

    /// <summary>
    /// A pile type's sections laid out on a sheet at one scale (#1521): in the cuts' order, each cut's unit and its details'
    /// box, with the details drawn there, none where they are left out (#1406) or the cut has none. The sections and their
    /// details are drawn at the same scale, the owner's answer on #1521: «التفاصيل يجب ان تكون بنفس scale».
    /// </summary>
    internal sealed class SectionsLayout
    {
        private readonly List<Unit> _units = new List<Unit>();

        /// <summary>Starts an empty layout at 1:<paramref name="ratio"/>, on the type's sheet of the number given.</summary>
        internal SectionsLayout(double ratio, int sheet, bool row = false)
        {
            Ratio = ratio;
            Sheet = sheet;
            Row = row;
        }

        /// <summary>The scale the sections and their details are drawn at, as 1:this.</summary>
        internal double Ratio { get; }

        /// <summary>The number of the type's sheet the sections are on: 2, or the sections sheet's 3.</summary>
        internal int Sheet { get; }

        /// <summary>Whether every detail column is centred on its section axis.</summary>
        internal bool Row { get; }

        /// <summary>Each cut's place, in the cuts' order.</summary>
        internal IReadOnlyList<Unit> Units => _units;

        // Further cages use the full width below a single section.
        internal readonly List<(string Id, DetailItem Item, Bounds Box)> Below = new List<(string, DetailItem, Bounds)>();
        internal IEnumerable<DetailItem> AllDetails => Units.SelectMany(u => u.Details).Concat(Below.Select(b => b.Item));

        /// <summary>
        /// Adds a cut's unit and its details' box, with the details drawn in it: none to keep the box empty, a slot. No box where the
        /// cut has no detail and the others' stand in one column (#1670).
        /// </summary>
        internal void Add(SectionCut cut, Bounds unit, IReadOnlyList<DetailItem> details, Bounds? detailsBox)
        {
            if (Row && details.Count > 0)
                unit = new Bounds(unit.MinX, detailsBox.Value.MinY, unit.MaxX, unit.MaxY);
            _units.Add(new Unit(cut, unit, details, detailsBox));
        }

        /// <summary>
        /// The boxes the layout draws in, each named as its viewport: every section's (<see cref="RebarXSheet2.SectionId"/>), then
        /// every drawn details box (<see cref="RebarXSheet2.DetailsSlotId"/>). An empty details box is a slot (<see cref="Slots"/>).
        /// </summary>
        internal IEnumerable<(string Id, Bounds Paper)> Drawn()
            => _units.Select(u => (RebarXSheet2.SectionId(u.Cut), u.Section))
                     .Concat(_units.Where(u => u.Details.Count > 0).Select(u => (RebarXSheet2.DetailsSlotId(u.Cut), u.DetailsBox.Value)))
                     .Concat(Below.Select(b => (b.Id, b.Box)));

        /// <summary>The details box of each cut that draws no detail there, reserved and empty, in the cuts' order.</summary>
        internal IEnumerable<SheetSlot> Slots()
            => _units.Where(u => u.Details.Count == 0 && u.DetailsBox != null).Select(u => new SheetSlot(RebarXSheet2.DetailsSlotId(u.Cut), u.DetailsBox.Value));

        /// <summary>Whether a bar's name stands on its section, with the units as wide as their scale has them (#2604).</summary>
        internal bool NamesCover(PileTypeSchedule type) => _units.Any(u => SectionScene.NamesCover(type, u.Cut, Ratio));

        /// <summary>The same sections in one column with every unit <paramref name="wider"/> mm wider, and the details that much further right.</summary>
        internal SectionsLayout Wider(double wider)
        {
            var layout = new SectionsLayout(Ratio, Sheet, Row);
            foreach (Unit u in _units)
                layout.Add(u.Cut, new Bounds(u.Section.MinX, u.Section.MinY, u.Section.MaxX + wider, u.Section.MaxY), u.Details,
                           u.DetailsBox is Bounds box ? new Bounds(box.MinX + wider, box.MinY, box.MaxX + wider, box.MaxY) : (Bounds?)null);
            layout.Below.AddRange(Below);
            return layout;
        }

        /// <summary>
        /// The viewports: each section, drawn by <see cref="SectionScene"/> with its axis at its unit's place, and after it its
        /// details, drawn by <see cref="DetailsScene"/> at the same scale. Each holds its drawing (<see cref="RebarXSheet2.Holding"/>).
        /// </summary>
        /// <exception cref="InvalidOperationException">A drawing passes its box, or a detail's zone has no bar to draw.</exception>
        internal IEnumerable<Viewport> Viewports(PileTypeSchedule type, string version)
        {
            foreach (Unit u in _units)
            {
                double wider = u.Section.Width - SectionUnits.Width(type, Ratio);
                double extraBelow = u.Section.Height - SectionUnits.Height(type, Ratio);
                yield return RebarXSheet2.Holding(new Viewport(RebarXSheet2.SectionId(u.Cut), SectionScene.OnSheet(type, u.Cut, Ratio, version, wider, extraBelow),
                                                               RebarXSheet2.Placed(u.Section, Ratio, 1, SectionUnits.Axis(u.Section, type, Ratio))),
                                                  Sheet);
                if (u.Details.Count == 0) continue;
                Bounds box = u.DetailsBox.Value;
                Point2 origin = Row ? new Point2(box.MinX, SectionUnits.Axis(u.Section, type, Ratio).Y)
                                    : SectionUnits.DetailsOrigin(box, type, u.Details, Ratio, u.Section.MinY);
                var scene = DetailsScene.Draw(type, u.Details, Ratio, version, Row);
                yield return RebarXSheet2.Holding(new Viewport(RebarXSheet2.DetailsSlotId(u.Cut), scene,
                                                               RebarXSheet2.Placed(box, Ratio, 1, origin)),
                                                  Sheet);
            }
            foreach (var cell in Below)
            {
                var items = new[] { cell.Item };
                var scene = DetailsScene.Draw(type, items, Ratio, version);
                var origin = SectionUnits.DetailsOrigin(cell.Box, type, items, Ratio);
                yield return RebarXSheet2.Holding(new Viewport(cell.Id, scene, RebarXSheet2.Placed(cell.Box, Ratio, 1, origin)), Sheet);
            }
        }

        /// <summary>One cut's place: its section's unit, and beside it its details' box with the details drawn there.</summary>
        internal sealed class Unit
        {
            internal Unit(SectionCut cut, Bounds section, IReadOnlyList<DetailItem> details, Bounds? detailsBox)
            {
                Cut = cut;
                Section = section;
                Details = details;
                DetailsBox = detailsBox;
            }

            /// <summary>The cut.</summary>
            internal SectionCut Cut { get; }

            /// <summary>The section's unit, on paper.</summary>
            internal Bounds Section { get; }

            /// <summary>The details drawn beside it, top first: none where its box is a slot.</summary>
            internal IReadOnlyList<DetailItem> Details { get; }

            /// <summary>Its details' box, on paper: the unit's full height, or its place in the one column of them all; null where it has none.</summary>
            internal Bounds? DetailsBox { get; }
        }
    }
}
