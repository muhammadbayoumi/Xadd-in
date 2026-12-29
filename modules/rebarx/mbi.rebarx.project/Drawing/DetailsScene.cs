using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>What a detail beside a section draws: a spiral zone's spiral, or the rings of one bar size.</summary>
    internal enum DetailKind
    {
        /// <summary>A spiral zone's spiral: its true helix, three turns of its pitch.</summary>
        Spiral,

        /// <summary>A type's rings of one bar size: the widest and its lap, and a line for each mark.</summary>
        Ring,
    }

    /// <summary>
    /// One detail beside a section of sheet 2 (#1373): its kind, its zone, and the level of the cut it is drawn for. A ring's
    /// zone gives the bar size only: its detail names every ring mark of that size (the owner's «A تفصيلة واحدة», #1744).
    /// </summary>
    internal sealed class DetailItem
    {
        /// <summary>Creates a detail.</summary>
        /// <param name="kind">Spiral or ring.</param>
        /// <param name="zone">A <see cref="SpiralZoneRow"/> for a spiral, a <see cref="RingZoneRow"/> for a ring.</param>
        /// <param name="at">The cut's level, mm down from the top of the cage (<see cref="SectionCut.At"/>).</param>
        /// <param name="halves">How many half turns a spiral's helix is drawn with (<see cref="HalfTurns"/>).</param>
        /// <param name="beside">Whether it stands right of the details under one another (<see cref="Beside"/>).</param>
        /// <exception cref="ArgumentNullException"><paramref name="zone"/> is null.</exception>
        /// <exception cref="ArgumentException">The zone is not of the kind's rows.</exception>
        internal DetailItem(DetailKind kind, PileZoneRow zone, double at, int halves = FullHalfTurns, bool beside = false)
        {
            if (zone == null) throw new ArgumentNullException(nameof(zone));
            if (kind == DetailKind.Spiral ? !(zone is SpiralZoneRow) : !(zone is RingZoneRow))
                throw new ArgumentException("A " + kind.ToString().ToLowerInvariant() + " detail takes a " + kind.ToString().ToLowerInvariant() + " zone.", nameof(zone));
            Kind = kind;
            Zone = zone;
            At = at;
            HalfTurns = halves;
            Beside = beside;
        }

        /// <summary>A spiral's half turns where there is room: rev 7's three turns (s2:711).</summary>
        internal const int FullHalfTurns = 6;

        /// <summary>
        /// The half turns a spiral is drawn with, most first: three turns; where the column has no room for them, two; and one and
        /// a half, the fewest that show the pitch between two turns. The session's own steps (#1374).
        /// </summary>
        internal static readonly IReadOnlyList<int> HalfTurnSteps = new[] { FullHalfTurns, 4, 3 };

        /// <summary>How many half turns the spiral's helix is drawn with.</summary>
        internal int HalfTurns { get; }

        /// <summary>The same detail with another number of half turns.</summary>
        internal DetailItem With(int halves) => new DetailItem(Kind, Zone, At, halves, Beside);

        /// <summary>
        /// Whether it stands in a column of its own, right of the section's other details, where they are too tall for the sheet
        /// under one another (#2081). A detail with none to stand beside stands as the others do.
        /// </summary>
        internal bool Beside { get; }

        /// <summary>The same detail in the column on the right.</summary>
        internal DetailItem ToTheRight() => new DetailItem(Kind, Zone, At, HalfTurns, true);

        /// <summary>Spiral or ring.</summary>
        internal DetailKind Kind { get; }

        /// <summary>A spiral's zone; for a ring, the first zone of its bar size a cut shows.</summary>
        internal PileZoneRow Zone { get; }

        /// <summary>The cut's level, mm down from the top of the cage.</summary>
        internal double At { get; }

        /// <summary>The kind and the zone's stretch, such as "spiral 0-3000".</summary>
        public override string ToString()
            => string.Format(CultureInfo.InvariantCulture, "{0} {1:g}-{2:g}", Kind.ToString().ToLowerInvariant(), Zone.From, Zone.To);
    }

    /// <summary>
    /// The spiral and ring details beside a pile type's sections (#1373, part b of #1314, #1106 T5b part 2), at their
    /// sections' scale (#1521, the owner's answer: «التفاصيل يجب ان تكون بنفس scale»), as the owner's reference page draws
    /// them at 1:10: docs/rebarx/pages/2026-12-21-sheet-2-content/build.py, cited as "s2" (rev 7), spiral_detail() at
    /// s2:707-738 and ring_detail() at s2:741-776. Where the sheet has room, spirals and rings stand in separate columns
    /// centred on the section axis. Within a column the details stand 6 mm of paper apart (s2:855-858).
    /// <para>
    /// The world is metres at the scale given, 1:ratio, y up, no exaggeration: a millimetre of paper is ratio / 1000 m. The
    /// bars are drawn at that scale: a helix A / ratio wide and B / ratio a turn, a ring A / ratio across, the helix's line the
    /// bar's own width at the scale. Every length the page gives on paper keeps its millimetres of paper at any scale: the
    /// title's, the A and B lines', the labels' and their steps, the ring's lap and label; so do every text and the faint and
    /// ring lines (<see cref="SizeUnit.Paper"/>). Each title prints the scale it is drawn at. At 1:10 it draws what s2 draws.
    /// The marks, the sizes and the lengths come from the schedule: nothing is cut again.
    /// </para>
    /// </summary>
    internal static class DetailsScene
    {
        // s2:855-858: the details 6 mm apart, one under the other.
        private const double GapMm = 6;

        // s2:113, TT and TH: the titles and every other text, sheet 2's.
        private const double TitleMm = RebarXSheet2.TitleMm, TextMm = RebarXSheet2.TextMm;

        // s2:714 and s2:746: the title's line 4.5 mm under the detail's top, its body 9 mm under it.
        private const double TitleDownMm = 4.5, BodyTopMm = 9;

        // The splice's row over the turns, and its words' line over the first turn, mm; the piece beside, in bars from middle to middle
        // (a bar's width between them, so the two print as two). Over a thick bar the words rise
        // until they stand SpliceClearMm over it, reckoned at SpliceWordsHalfMm beside the middle. The session's own.
        private const double SpliceRowMm = 5.5, SpliceWordsMm = 2.5, SpliceApart = 2, SpliceClearMm = 0.8, SpliceWordsHalfMm = 14;

        // s2:715: the faint lines at the helix's edges, 1 mm past its top and its foot, 0.18 mm.
        private const double FaintPastMm = 1, FaintMm = 0.18;

        // s2:722-732: A's line 7 mm under the foot, B's 2.5 mm right of the helix, the first label 9.5 mm under A's line
        // and each next 5.2 mm under it; the detail ends 2 mm over the line after the last label (s2:738).
        private const double ADownMm = 7, BRightMm = 2.5, LabelsUnderAMm = 9.5, LabelStepMm = 5.2, SpiralFootMm = 2;

        // s2:747-772: the ring 0.6 mm, the lap 1 mm inside it, the lap's dimension 9 mm outside, the label 6.5 mm under the
        // ring's foot, and the detail ending 1.5 mm under the label's line (s2:776). Each next mark's line is 5 mm lower (#1976).
        private const double RingWidthMm = 0.6, LapInsideMm = 1, LapOutMm = 9, RingLabelUnderMm = 6.5, RingFootMm = 1.5, RingLineMm = 5;

        // The lap's extension lines and ticks end 6 DIP past its arc (DimensionLayout.OvershootDip), 1.6 mm; a label's capitals
        // stand 4.8 mm over its foot: 3.5 mm, and Segoe UI's 0.251 em under the baseline.
        private const double LapEndMm = 1.6, LabelTopMm = 4.8;

        private const double FullTurn = 2 * Math.PI;

        private static readonly Point2 Origin = new Point2(0, 0);

        /// <summary>
        /// Draws a section's details, one under the other in each column (<see cref="Columns"/>), at the scale of the section they stand beside.
        /// </summary>
        /// <param name="type">The pile type's schedule: its spiral and ring bars.</param>
        /// <param name="items">The details, in their order down: one or more.</param>
        /// <param name="ratio">The scale, as 1:this: the section's (<see cref="RebarXSheet2.SectionRatio"/>, or 1:20 where the sections step down to it).</param>
        /// <param name="version">The fingerprint of the inputs, kept as the scene's version.</param>
        /// <param name="row">Centre each column on the section axis at y = 0. Otherwise start at y = 0.</param>
        /// <returns>
        /// The scene: "details" with the helixes, the rings and the laps, "details.dims" with the dimensions and the faint
        /// lines, and "details.texts" with the titles and the labels.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> or <paramref name="items"/> is null, or an item is.</exception>
        /// <exception cref="ArgumentException"><paramref name="items"/> is empty, or the version is blank.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="ratio"/> is not a scale: more than 0 and finite.</exception>
        /// <exception cref="InvalidOperationException">
        /// A spiral zone has no spiral bar of its stretch, or the type no ring bar of a ring zone's size: the message names
        /// the zone.
        /// </exception>
        internal static Scene Draw(PileTypeSchedule type, IReadOnlyList<DetailItem> items, double ratio, string version, bool row = false)
        {
            Require(type, items, ratio);
            var paper = new Paper(ratio);
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            var bars = new List<Primitive>();
            var dims = new List<Primitive>();
            var texts = new List<Primitive>();
            foreach (DetailItem[] column in Columns(items))
            {
                double top = row ? Extents(type, column, ratio).Above : 0;
                foreach (DetailItem item in column)
                {
                    double height = item.Kind == DetailKind.Spiral
                        ? DrawSpiral(type, item, paper, top, pile, bars, dims, texts)
                        : DrawRing(type, item, paper, top, pile, bars, dims, texts);
                    top -= height + GapMm;
                }
                paper = new Paper(ratio, SectionUnits.DetailsWidth(type, ratio) + SectionUnits.DetailsGapMm);
            }

            // The bars' layer takes the first detail's role; each stroke keeps its own.
            string barsRole = items[0].Kind == DetailKind.Spiral ? PileRoles.Spiral : PileRoles.Ring;
            var layers = new List<Layer>
            {
                new Layer("details", barsRole, bars, 2),
                new Layer("details.dims", PileRoles.Annotation, dims, 1),
                new Layer("details.texts", PileRoles.Annotation, texts, 1),
            };
            return new Scene(Origin, layers, 1, version);
        }

        /// <summary>
        /// The details' height on paper, mm, at the scale given, from the formulas <see cref="Draw"/> places them by (s2:738,
        /// s2:776): each detail's, from its top to its foot, and the 6 mm between them; the taller column's where they stand in two.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> or <paramref name="items"/> is null, or an item is.</exception>
        /// <exception cref="ArgumentException"><paramref name="items"/> is empty.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="ratio"/> is not a scale: more than 0 and finite.</exception>
        /// <exception cref="InvalidOperationException">A zone has no bar to draw, as <see cref="Draw"/> refuses it.</exception>
        internal static double Height(PileTypeSchedule type, IReadOnlyList<DetailItem> items, double ratio)
        {
            Require(type, items, ratio);
            return Columns(items).Max(column => GapMm * (column.Length - 1) + column.Sum(item => Size(type, item, ratio).Height));
        }

        /// <summary>
        /// The details as they stand, each column from its top: those under one another, then those to their right
        /// (<see cref="DetailItem.Beside"/>), if any.
        /// </summary>
        internal static IReadOnlyList<DetailItem[]> Columns(IReadOnlyList<DetailItem> items)
        {
            DetailItem[] first = items.Where(i => !i.Beside).ToArray(), right = items.Where(i => i.Beside).ToArray();
            return first.Length == 0 ? new[] { right } : right.Length == 0 ? new[] { first } : new[] { first, right };
        }

        // Distances from the section axis to the column edges. Centre the steel, allowing the
        // titles above and the mark lines below to take different amounts of space.
        internal static (double Above, double Below) Extents(PileTypeSchedule type, DetailItem[] column, double ratio)
        {
            var sizes = column.Select(item => Size(type, item, ratio)).ToArray();
            double height = sizes.Sum(size => size.Height) + GapMm * (sizes.Length - 1);
            double above = (height + sizes.First().Top - sizes.Last().Bottom) / 2;
            return (above, height - above);
        }

        // Top and bottom are the margins outside the steel, in millimetres on paper.
        private static (double Height, double Top, double Bottom) Size(PileTypeSchedule type, DetailItem item, double ratio)
            => item.Kind == DetailKind.Spiral ? SpiralSize(type, item, ratio) : RingSize(type, Rings(type, item), ratio);

        private static void Require(PileTypeSchedule type, IReadOnlyList<DetailItem> items, double ratio)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (items == null) throw new ArgumentNullException(nameof(items));
            if (items.Count == 0) throw new ArgumentException("A section's details are one or more.", nameof(items));
            if (items.Any(i => i == null)) throw new ArgumentNullException(nameof(items), "A detail is null.");
            if (!(ratio > 0) || double.IsPositiveInfinity(ratio))
                throw new ArgumentOutOfRangeException(nameof(ratio), ratio, "The scale is 1:a number more than 0 and finite.");
        }

        // ---- the spiral (s2:707-738) ---------------------------------------------------------------------------------------

        // The zone's spiral bars: the bars the core made in it, in mark order (s2:710).
        private static List<BarPlacement> Spirals(PileTypeSchedule type, SpiralZoneRow zone)
        {
            List<BarPlacement> bars = PileSections.SpiralBars(type, zone).ToList();
            if (bars.Count == 0 || !bars[0].Bar.A.HasValue || !bars[0].Bar.B.HasValue)
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                    "The spiral zone {0:g} to {1:g} mm has no spiral bar of its A and B in the schedule: its detail is not drawn.", zone.From, zone.To));
            return bars;
        }

        // A spiral detail's title, and a mark's line under it.
        private static string SpiralTitle(List<BarPlacement> bars, double ratio) => "SPIRAL " + BarLabels.Numbers(bars.Select(b => b.Mark).Distinct()) + new Paper(ratio).Scale;

        private static IEnumerable<(string Mark, string Text)> SpiralLines(PileTypeSchedule type, IEnumerable<BarPlacement> bars)
        {
            foreach (var group in bars.GroupBy(p => p.Bar))
            {
                ScheduleBar bar = group.Key;
                string count = group.Sum(p => p.PerPile).ToString(CultureInfo.InvariantCulture);
                yield return (bar.Mark, BarLabels.Of(bar.Mark, count + " " + BarLabels.Bar(bar.Bar, type.ShapeReference), bar.Length));
            }
        }

        // s2:738: from the detail's top to 2 mm over the line after its last label, its turns at the scale.
        private static (double Height, double Top, double Bottom) SpiralSize(PileTypeSchedule type, DetailItem item, double ratio)
        {
            CageZone zone = ZoneOf(type, (SpiralZoneRow)item.Zone);
            List<BarPlacement> bars = Spirals(type, (SpiralZoneRow)item.Zone);
            double p = bars[0].Bar.B.Value / ratio;
            int rows = SpiralLines(type, bars).Count() + Turns(type, bars, ratio).Length;
            double top = BodyTopMm + Splice(zone, bars[0], ratio);
            double bottom = ADownMm + LabelsUnderAMm + LabelStepMm * rows - SpiralFootMm;
            return (top + item.HalfTurns * p / 2 + bottom, top, bottom);
        }

        // Measure and draw the same wrapped notes in the spiral's own column.
        private static string[] Turns(PileTypeSchedule type, IReadOnlyList<BarPlacement> bars, double ratio)
            => SpiralWinding.DetailLines(type, bars, SectionUnits.DetailsWidth(type, ratio));

        private static CageZone ZoneOf(PileTypeSchedule type, SpiralZoneRow zone) => type.Zones.First(z => z.Table == PileTables.Spiral && z.Row == zone.Row);

        // How far right of the detail's left a helix narrower than its A's words stands, mm of paper, so that they start there (#1978).
        private static double SpiralShift(BarPlacement bar, double ratio)
            => Math.Max(0, (DetailParts.Width(AWords(bar)) - bar.Bar.A.Value / ratio) / 2);

        private static string AWords(BarPlacement bar) => "A = " + Whole(bar.Bar.A.Value);

        // The row the splice's words take over the turns, mm: none for a zone made in one piece.
        private static double Splice(CageZone zone, BarPlacement bar, double ratio)
            => zone.SpiralLap.HasValue ? SpliceRowMm - SpliceWordsMm + SpliceWords(bar, ratio) : 0;

        // How far over the turns' top the splice's words stand, mm: more where a thick bar's second piece would run into them.
        private static double SpliceWords(BarPlacement bar, double ratio)
        {
            double half = Math.Asin(Math.Min(1, SpliceWordsHalfMm / (bar.Bar.A.Value / ratio / 2)));
            return Math.Max(SpliceWordsMm, (SpliceApart + 0.5) * bar.Bar.Bar / ratio - bar.Bar.B.Value / ratio / 2 * (0.5 - half / Math.PI) + SpliceClearMm);
        }

        private static double DrawSpiral(PileTypeSchedule type, DetailItem item, Paper paper, double top, EntityRef pile,
                                         List<Primitive> lines, List<Primitive> dims, List<Primitive> texts)
        {
            var zone = (SpiralZoneRow)item.Zone;
            List<BarPlacement> bars = Spirals(type, zone);
            CageZone scheduled = ZoneOf(type, zone);
            double a = bars[0].Bar.A.Value, b = bars[0].Bar.B.Value, d = bars[0].Bar.Bar;
            double w = a / paper.Ratio, p = b / paper.Ratio;                                // mm of paper
            // Use the spare room beside the helix for its half stroke, without widening the column.
            double left = Math.Max(SpiralShift(bars[0], paper.Ratio), Math.Max(d / paper.Ratio, FaintMm) / 2);
            double right = left + w, middle = left + w / 2;
            double bodyTop = top - BodyTopMm - Splice(scheduled, bars[0], paper.Ratio), foot = bodyTop - item.HalfTurns * p / 2;
            var entity = new EntityRef(PileEntities.Bar, bars[0].Mark);

            // s2:714: the title, the marks' numbers and the scale.
            texts.Add(new Label(pile, paper.P(0, top - TitleDownMm),
                                SpiralTitle(bars, paper.Ratio),
                                TitleMm, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, PileRoles.Annotation));

            // s2:715: the faint lines at the helix's two edges.
            var faint = new StrokeStyle(PileRoles.Annotation, LineKind.Dashed, FaintMm, SizeUnit.Paper);
            foreach (double x in new[] { left, right })
                dims.Add(new Polyline(pile, new[] { paper.P(x, bodyTop + FaintPastMm), paper.P(x, foot - FaintPastMm) }, false, faint));

            // s2:716, decision 1: the true helix, its front halves solid at the bar's width at the scale, its back halves dashed.
            (IReadOnlyList<Point2[]> front, IReadOnlyList<Point2[]> back) = Helix.Of(left, right, bodyTop, p, (item.HalfTurns + 1) / 2);
            double width = d / paper.Ratio;
            foreach (Point2[] half in front)
                lines.Add(new Polyline(entity, half.Select(q => paper.P(q.X, q.Y)).ToArray(), false,
                                       new StrokeStyle(PileRoles.Spiral, LineKind.Solid, width, SizeUnit.Paper)));
            foreach (Point2[] half in back.Take(item.HalfTurns / 2))
                lines.Add(new Polyline(entity, half.Select(q => paper.P(q.X, q.Y)).ToArray(), false,
                                       new StrokeStyle(PileRoles.Spiral, LineKind.Dashed, width * Helix.BackShare, SizeUnit.Paper)));

            if (scheduled.SpiralLap.HasValue)
            {
                // One splice, on the first front half (#1777): where the next piece runs beside this one, a bar over it, for the lap's
                // length along the turn; its words over its middle, as the laps of the main bars are written.
                double lap = scheduled.SpiralLap.Value / paper.Ratio, half = Math.Min(lap / w, Math.PI / 2 - 0.1);
                Point2 On(double angle) => new Point2(middle + w / 2 * Math.Sin(angle), bodyTop - p / 2 * (0.5 + angle / Math.PI));
                Point2[] beside = Enumerable.Range(0, 13).Select(i => On(-half + 2 * half * i / 12)).ToArray();
                double over = width * SpliceApart;
                lines.Add(new Polyline(entity, beside.Select(q => paper.P(q.X, q.Y + over)).ToArray(), false,
                                       new StrokeStyle(PileRoles.Spiral, LineKind.Solid, width, SizeUnit.Paper)));
                double words = bodyTop + SpliceWords(bars[0], paper.Ratio);
                dims.Add(new Polyline(pile, new[] { paper.P(middle, words - 0.6), paper.P(middle, On(0).Y + over) }, false, DetailParts.Leader));
                // Centred, or as far right as keeps their start at the detail's left on a narrow spiral (#1978).
                string lapWords = BarLabels.SpiralLap(scheduled.SpiralLap.Value, scheduled.SpiralLapInBars.Value);
                texts.Add(new Label(entity, paper.P(Math.Max(middle, DetailParts.Width(lapWords) / 2), words), lapWords, TextMm, SizeUnit.Paper,
                                    LabelAlignment.BottomCentre, 0, PileRoles.Annotation));
            }

            // s2:722-724, decision 5: A across the foot, its line 7 mm under it. A dimension's positive offset is to the left of
            // from -> to (DimensionLayout.Ends), up for a line drawn left to right, so the line under the foot is a negative one.
            // Where the words cross the extensions, put them below the line. Lift the line to leave the mark row clear.
            bool narrow = DetailParts.Width(AWords(bars[0])) > w;
            double down = narrow ? ADownMm - TextMm : ADownMm;
            dims.Add(new Dimension(entity, paper.P(left, foot), paper.P(right, foot), -down * paper.Mm, AWords(bars[0]), TextMm,
                                   SizeUnit.Paper, null, PileRoles.Annotation, narrow ? DimensionTextSide.Below : DimensionTextSide.Above));

            // s2:725-729, note 9: B over two successive turns on the right edge, its line 2.5 mm right of it: the left of a
            // line drawn downward is +x. Its text reads from below, so its "below" is +x, away from the helix.
            dims.Add(new Dimension(entity, paper.P(right, bodyTop - p / 2), paper.P(right, bodyTop - 3 * p / 2), BRightMm * paper.Mm,
                                   "B = " + b.ToString("g", CultureInfo.InvariantCulture), TextMm, SizeUnit.Paper, null,
                                   PileRoles.Annotation, DimensionTextSide.Below));

            // s2:730-732, decision 4: one label per mark in this zone.
            double y = foot - ADownMm - LabelsUnderAMm;
            foreach (var line in SpiralLines(type, bars))
            {
                texts.Add(new Label(new EntityRef(PileEntities.Bar, line.Mark), paper.P(0, y), line.Text, TextMm, SizeUnit.Paper,
                                    LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
                y -= LabelStepMm;
            }

            // s2:733-738: the extra turns at the spiral's ends, where this zone has one (#1374).
            foreach (string extra in Turns(type, bars, paper.Ratio))
            {
                texts.Add(new Label(pile, paper.P(0, y), extra, TextMm, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
                y -= LabelStepMm;
            }
            return SpiralSize(type, item, paper.Ratio).Height;
        }

        // ---- the ring (s2:741-776) -----------------------------------------------------------------------------------------

        // The rings of a detail: every ring mark of the zone's bar size, wherever in the cage, in the schedule's order (the
        // owner's «A تفصيلة واحدة», #1744).
        private static List<ScheduleBar> Rings(PileTypeSchedule type, DetailItem item)
        {
            var zone = (RingZoneRow)item.Zone;
            List<ScheduleBar> rings = type.Bars.Where(b => b.Role == BarRole.Ring && b.Bar == zone.Bar && b.A.HasValue && b.B.HasValue).ToList();
            if (rings.Count == 0)
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                    "The ring zone {0:g} to {1:g} mm has no {2:g} mm ring bar of its A and B at {3:g} mm in the schedule: its detail is not drawn.",
                    zone.From, zone.To, zone.Bar, item.At));
            return rings;
        }

        // The ring drawn: the first of the widest.
        private static ScheduleBar Widest(List<ScheduleBar> rings) => rings.OrderByDescending(b => b.A.Value).First();

        // Whether every ring of a detail has the same A, which its dimension then writes in place of the lines.
        private static bool Alike(List<ScheduleBar> rings) => rings.All(b => b.A.Value == rings[0].A.Value);

        // A mark's line under the ring.
        private static string RingLine(PileTypeSchedule type, ScheduleBar mark, bool alike)
            => BarLabels.Of(mark.Mark, mark.PerPile.ToString(CultureInfo.InvariantCulture) + " " + BarLabels.Bar(mark.Bar, type.ShapeReference)
                                       + (alike ? "" : " \u00B7 A = " + Whole(mark.A.Value)), mark.Length);

        // A ring detail's title.
        private static string RingTitle(List<ScheduleBar> rings, double ratio) => "RING " + BarLabels.Numbers(rings.Select(b => b.Mark)) + new Paper(ratio).Scale;

        // A ring's words' width, mm of paper: Segoe UI's own advances rounded up, in thousandths of an em. DetailParts.Width, one
        // width for every character, gives these digits, points and spaces a third more, and the box that much wider cost sheet 3
        // piles it had room for (#1976).
        private static double RingWidth(string text, double size)
            => size / Label.CapHeightPerEm / 1000 * text.Sum(c => c >= '0' && c <= '9' ? 540
                : c == ' ' ? 275 : c == '\u00B7' || c == ',' || c == ':' ? 218 : c == '(' || c == ')' ? 303 : c == '=' ? 685
                : c == '\u2013' ? 501 : c == 'I' ? 267 : c == 'L' ? 472 : c == 'A' ? 646 : c == 'm' ? 862 : c == 'W' ? 935
                : c == 'P' ? 561 : c == 'S' ? 532 : c == 'D' ? 702 : c == 'R' ? 599 : c == 'N' ? 749 : c == 'H' ? 710
                : c == 'O' ? 754 : c == 'T' ? 524 : c == 'E' ? 506 : c == 'C' ? 620 : 750);

        /// <summary>
        /// What the type's details take across, mm of paper: the widest helix or ring, a ring with what its lap's dimension moves
        /// it by; and the widest title or line of words. 0 for a type with neither.
        /// </summary>
        internal static (double Body, double Words) Widths(PileTypeSchedule type, double ratio)
        {
            double body = type.Bars.Where(b => b.Role != BarRole.Longitudinal && b.A.HasValue).Select(b => b.A.Value / ratio).DefaultIfEmpty(0).Max(), words = 0;
            foreach (List<ScheduleBar> rings in type.Bars.Where(b => b.Role == BarRole.Ring && b.A.HasValue && b.B.HasValue).GroupBy(b => b.Bar).Select(g => g.ToList()))
            {
                ScheduleBar ring = Widest(rings);
                body = Math.Max(body, RingShift(ring, ratio) + ring.A.Value / ratio);
                words = rings.Select(b => RingLine(type, b, Alike(rings))).Concat(new[] { LapNote(ring) ?? "" })
                             .Select(line => RingWidth(line, TextMm)).Concat(new[] { words, RingWidth(RingTitle(rings, ratio), TitleMm) }).Max();
            }
            foreach (List<BarPlacement> bars in type.SpiralZones.Select(z => PileSections.SpiralBars(type, z).ToList()).Where(bars => bars.Count > 0))
            {
                if (bars[0].Bar.A.HasValue) body = Math.Max(body, SpiralShift(bars[0], ratio) + bars[0].Bar.A.Value / ratio);
                words = SpiralLines(type, bars).Select(line => DetailParts.Width(line.Text))
                            .Concat(new[] { words, DetailParts.Width(SpiralTitle(bars, ratio)) * TitleMm / TextMm }).Max();
            }
            return (body, words);
        }

        // s2:776: from the detail's top to 1.5 mm under the last mark's line, the widest ring at the scale.
        private static (double Height, double Top, double Bottom) RingSize(PileTypeSchedule type, List<ScheduleBar> rings, double ratio)
        {
            ScheduleBar ring = Widest(rings);
            double top = RingTop(type, ring, ratio);
            double bottom = RingLabelUnder(type, ring, ratio) + RingLineMm * (rings.Count - (LapNote(ring) == null ? 1 : 0)) + RingFootMm;
            return (top + ring.A.Value / ratio + bottom, top, bottom);
        }

        // How far the lap's dimension reaches over the ring, and as far under it, mm of paper: its arc and the ends of its
        // extension lines, round the ring's centre, or its words, which stand upright beside a ring shorter than they are (#1978).
        // Zero for a lap short enough to stay beside the ring.
        private static double LapPast(PileTypeSchedule type, ScheduleBar ring, double ratio)
        {
            double r = ring.A.Value / 2 / ratio, half = LapShare(ring) * Math.PI;
            return Math.Max(0, Math.Max((r + LapOutMm + LapEndMm) * Math.Sin(Math.Min(half, Math.PI / 2)), RingWidth(LapWords(type, ring), TextMm) / 2) - r);
        }

        private static string LapWords(PileTypeSchedule type, ScheduleBar ring) => BarLabels.RingLap(ring.B.Value, type.RingLapInBars);

        // The ring's top under the detail's, and its label's foot under the ring: the page's, or as much more as keeps the
        // lap's dimension 1 mm clear of the title's foot and of the label's capitals (#1745).
        private static double RingTop(PileTypeSchedule type, ScheduleBar ring, double ratio) => Math.Max(BodyTopMm, TitleDownMm + LapPast(type, ring, ratio) + 1);

        private static double RingLabelUnder(PileTypeSchedule type, ScheduleBar ring, double ratio)
            => Math.Max(RingLabelUnderMm, LapPast(type, ring, ratio) + 1 + LabelTopMm);

        // The part of the ring's centre line its lap takes, as drawn: a lap of nearly a turn or more is drawn as MostLap of one, as an
        // arc's dimension stays under a full turn and the gap shows the bar's two ends (#1978).
        private const double MostLap = 0.97;

        private static double LapShare(ScheduleBar ring) => Math.Min(MostLap, TrueLapShare(ring));

        private static double TrueLapShare(ScheduleBar ring) => ring.B.Value / (Math.PI * (ring.A.Value - ring.Bar));

        // The line that says the lap is drawn shorter than it is, or null where it is drawn true.
        private static string LapNote(ScheduleBar ring)
            => TrueLapShare(ring) > MostLap ? "LAP " + BarLabels.Whole(ring.B.Value).ToString("0", CultureInfo.InvariantCulture) + " mm IS DRAWN SHORTER, NOT TO SCALE" : null;

        // How far right of the detail's left the ring stands, mm of paper: where its lap goes past the ring's top, the lap's
        // dimension comes back to the left, and the ring moves until that ends at the detail's left (#1978).
        private static double RingShift(ScheduleBar ring, double ratio)
        {
            double r = ring.A.Value / 2 / ratio, half = LapShare(ring) * Math.PI;
            return half <= Math.PI / 2 ? 0 : Math.Max(0, -(r + LapOutMm + LapEndMm) * Math.Cos(half) - r);
        }

        private static double DrawRing(PileTypeSchedule type, DetailItem item, Paper paper, double top, EntityRef pile,
                                       List<Primitive> lines, List<Primitive> dims, List<Primitive> texts)
        {
            List<ScheduleBar> rings = Rings(type, item);
            ScheduleBar ring = Widest(rings);
            bool alike = Alike(rings);
            double a = ring.A.Value, b = ring.B.Value;
            double r = a / 2 / paper.Ratio;                                                 // mm of paper
            double cy = top - RingTop(type, ring, paper.Ratio) - r;
            double left = RingShift(ring, paper.Ratio);
            Point2 centre = paper.P(left + r, cy);
            var entity = new EntityRef(PileEntities.Bar, ring.Mark);
            var stroke = new StrokeStyle(PileRoles.Ring, LineKind.Solid, RingWidthMm, SizeUnit.Paper);

            texts.Add(new Label(pile, paper.P(0, top - TitleDownMm), RingTitle(rings, paper.Ratio), TitleMm,
                                SizeUnit.Paper, LabelAlignment.BottomLeft, 0, PileRoles.Annotation));

            // s2:747: the ring, a full circle.
            lines.Add(new Arc(entity, centre, r * paper.Mm, 0, FullTurn, stroke));

            // s2:748-753: the lap, the arc it takes on the ring's centre line, drawn up to 1 mm inside the ring on its right side,
            // centred on its axis. s2's y runs down, so its angles turn sign here; they are symmetric about 0, so the arc is the same.
            double frac = LapShare(ring);
            double start = -Math.PI * frac, sweep = FullTurn * frac;
            lines.Add(new Arc(entity, centre, (r - Math.Min(LapInsideMm, r / 2)) * paper.Mm, start, sweep, stroke));

            // s2:755-766, decision 5: the lap's arc dimension 9 mm outside the ring, its text outside the arc (the owner's QB1
            // on #1338, «Outside (Recommended)», which replaces s2:768's text inside it). Its words are B, then the lap Settings
            // asks for, which B meets (BarLabels.RingLap; the owner's «LAP 770 mm (48Ø)» on #1556, 2026-12-23; written with d
            // since #1560).
            string lap = LapWords(type, ring);
            dims.Add(new ArcDimension(entity, centre, r * paper.Mm, start, sweep, LapOutMm * paper.Mm, lap, TextMm, SizeUnit.Paper,
                                      PileRoles.Annotation));

            // s2:769-770: A across the ring's diameter, on it: its value where every mark has it, or else each line gives its own.
            dims.Add(new Dimension(entity, paper.P(left, cy), paper.P(left + 2 * r, cy), 0, alike ? "A = " + Whole(a) : "A", TextMm, SizeUnit.Paper, null,
                                   PileRoles.Annotation, DimensionTextSide.Above));

            // s2:771-773, decision 4: a label a mark under the ring. The spacing stays on the elevation (#1976).
            double y = cy - r - RingLabelUnder(type, ring, paper.Ratio);
            foreach (ScheduleBar mark in rings)
            {
                texts.Add(new Label(new EntityRef(PileEntities.Bar, mark.Mark), paper.P(0, y), RingLine(type, mark, alike), TextMm, SizeUnit.Paper,
                                    LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
                y -= RingLineMm;
            }
            if (LapNote(ring) != null)
                texts.Add(new Label(entity, paper.P(0, y), LapNote(ring), TextMm, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
            return RingSize(type, rings, paper.Ratio).Height;
        }

        // ---- helpers ---------------------------------------------------------------------------------------------------------

        private static string Whole(double value) => value.ToString("0", CultureInfo.InvariantCulture);

        // The details' paper at their scale, 1:Ratio: a millimetre of paper is Mm of the scene's metres.
        private readonly struct Paper
        {
            private readonly double _left;

            internal Paper(double ratio, double left = 0)
            {
                Ratio = ratio;
                Mm = ratio / 1000;
                _left = left;
            }

            internal double Ratio { get; }

            internal double Mm { get; }

            // s2:714, s2:746: the title's scale, three spaces after its marks: the scale the details are drawn at.
            internal string Scale => "   " + SectionUnits.Scale(Ratio);

            // A point given in mm of paper from its column's left, in the scene's metres.
            internal Point2 P(double x, double y) => new Point2((_left + x) * Mm, y * Mm);
        }
    }
}
