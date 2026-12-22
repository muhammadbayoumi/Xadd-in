using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>What a detail beside a section draws: a spiral zone's spiral, or a ring zone's ring.</summary>
    internal enum DetailKind
    {
        /// <summary>A spiral zone's spiral: its true helix, three turns of its pitch.</summary>
        Spiral,

        /// <summary>A ring zone's ring and its lap.</summary>
        Ring,
    }

    /// <summary>
    /// One detail beside a section of sheet 2 (#1373): its kind, its zone, and the level of the cut it is drawn for, which
    /// chooses the ring's mark where a ring zone holds more than one of its size (the owner's answer 3 on #1373).
    /// </summary>
    internal sealed class DetailItem
    {
        /// <summary>Creates a detail.</summary>
        /// <param name="kind">Spiral or ring.</param>
        /// <param name="zone">A <see cref="SpiralZoneRow"/> for a spiral, a <see cref="RingZoneRow"/> for a ring.</param>
        /// <param name="at">The cut's level, mm down from the top of the cage (<see cref="SectionCut.At"/>).</param>
        /// <exception cref="ArgumentNullException"><paramref name="zone"/> is null.</exception>
        /// <exception cref="ArgumentException">The zone is not of the kind's rows.</exception>
        internal DetailItem(DetailKind kind, PileZoneRow zone, double at)
        {
            if (zone == null) throw new ArgumentNullException(nameof(zone));
            if (kind == DetailKind.Spiral ? !(zone is SpiralZoneRow) : !(zone is RingZoneRow))
                throw new ArgumentException("A " + kind.ToString().ToLowerInvariant() + " detail takes a " + kind.ToString().ToLowerInvariant() + " zone.", nameof(zone));
            Kind = kind;
            Zone = zone;
            At = at;
        }

        /// <summary>Spiral or ring.</summary>
        internal DetailKind Kind { get; }

        /// <summary>The zone the detail draws.</summary>
        internal PileZoneRow Zone { get; }

        /// <summary>The cut's level, mm down from the top of the cage.</summary>
        internal double At { get; }

        /// <summary>The kind and the zone's stretch, such as "spiral 0-3000".</summary>
        public override string ToString()
            => string.Format(CultureInfo.InvariantCulture, "{0} {1:g}-{2:g}", Kind.ToString().ToLowerInvariant(), Zone.From, Zone.To);
    }

    /// <summary>
    /// Sheet 2's spiral and ring details, beside the sections at the sections' 1:10 (#1373, part b of #1314, #1106 T5b part
    /// 2), as the owner's reference page draws them: docs/rebarx/pages/2026-12-21-sheet-2-content/build.py, cited as "s2"
    /// (rev 7), spiral_detail() at s2:707-738 and ring_detail() at s2:741-776. The details stand one under the other, from
    /// y = 0 down, 6 mm of paper apart (s2:855-858).
    /// <para>
    /// The world is metres at 1:<see cref="RebarXSheet2.SectionRatio"/>, y up, no exaggeration: a millimetre of paper is
    /// SectionRatio / 1000 m. Every length the page gives on paper is placed so, and every stroke and text is sized on paper
    /// (<see cref="SizeUnit.Paper"/>). The marks, the sizes and the lengths come from the schedule: nothing is cut again.
    /// </para>
    /// </summary>
    internal static class DetailsScene
    {
        // A millimetre of paper, in the scene's metres at 1:10.
        private const double Mm = RebarXSheet2.SectionRatio / 1000;

        // s2:855-858: the details 6 mm apart, one under the other.
        private const double GapMm = 6;

        // s2:113, TT and TH: the titles and every other text, sheet 2's.
        private const double TitleMm = RebarXSheet2.TitleMm, TextMm = RebarXSheet2.TextMm;

        // s2:714 and s2:746: the title's line 4.5 mm under the detail's top, its body 9 mm under it.
        private const double TitleDownMm = 4.5, BodyTopMm = 9;

        // s2:711: three turns of the spiral.
        private const int Turns = 3;

        // s2:715: the faint lines at the helix's edges, 1 mm past its top and its foot, 0.18 mm.
        private const double FaintPastMm = 1, FaintMm = 0.18;

        // s2:722-732: A's line 7 mm under the foot, B's 2.5 mm right of the helix, the first label 9.5 mm under A's line
        // and each next 5.2 mm under it; the detail ends 2 mm over the line after the last label (s2:738).
        private const double ADownMm = 7, BRightMm = 2.5, LabelsUnderAMm = 9.5, LabelStepMm = 5.2, SpiralFootMm = 2;

        // s2:747-772: the ring 0.6 mm, the lap 1 mm inside it, the lap's dimension 9 mm outside, the label 6.5 mm under the
        // ring's foot, and the detail ending 1.5 mm under the label's line (s2:776).
        private const double RingWidthMm = 0.6, LapInsideMm = 1, LapOutMm = 9, RingLabelUnderMm = 6.5, RingFootMm = 1.5;

        private const double FullTurn = 2 * Math.PI;

        private static readonly Point2 Origin = new Point2(0, 0);

        /// <summary>
        /// Draws a section's details, one under the other from y = 0 down.
        /// </summary>
        /// <param name="type">The pile type's schedule: its spiral and ring bars.</param>
        /// <param name="items">The details, in their order down: one or more.</param>
        /// <param name="version">The fingerprint of the inputs, kept as the scene's version.</param>
        /// <returns>
        /// The scene: "details" with the helixes, the rings and the laps, "details.dims" with the dimensions and the faint
        /// lines, and "details.texts" with the titles and the labels.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> or <paramref name="items"/> is null, or an item is.</exception>
        /// <exception cref="ArgumentException"><paramref name="items"/> is empty, or the version is blank.</exception>
        /// <exception cref="InvalidOperationException">
        /// A spiral zone has no spiral bar of its stretch, or a ring zone no ring bar of its size at the cut's level: the
        /// message names the zone.
        /// </exception>
        internal static Scene Draw(PileTypeSchedule type, IReadOnlyList<DetailItem> items, string version)
        {
            Require(type, items);
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            var bars = new List<Primitive>();
            var dims = new List<Primitive>();
            var texts = new List<Primitive>();
            double top = 0;
            foreach (DetailItem item in items)
            {
                double height = item.Kind == DetailKind.Spiral
                    ? DrawSpiral(type, (SpiralZoneRow)item.Zone, top, pile, bars, dims, texts)
                    : DrawRing(type, (RingZoneRow)item.Zone, item.At, top, pile, bars, dims, texts);
                top -= height + GapMm;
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
        /// The details' height on paper, mm, from the formulas <see cref="Draw"/> places them by (s2:738, s2:776): each
        /// detail's, from its top to its foot, and the 6 mm between them.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> or <paramref name="items"/> is null, or an item is.</exception>
        /// <exception cref="ArgumentException"><paramref name="items"/> is empty.</exception>
        /// <exception cref="InvalidOperationException">A zone has no bar to draw, as <see cref="Draw"/> refuses it.</exception>
        internal static double Height(PileTypeSchedule type, IReadOnlyList<DetailItem> items)
        {
            Require(type, items);
            double height = 0;
            foreach (DetailItem item in items)
                height += item.Kind == DetailKind.Spiral
                    ? SpiralHeight(Spirals(type, (SpiralZoneRow)item.Zone))
                    : RingHeight(Ring(type, (RingZoneRow)item.Zone, item.At));
            return height + GapMm * (items.Count - 1);
        }

        private static void Require(PileTypeSchedule type, IReadOnlyList<DetailItem> items)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (items == null) throw new ArgumentNullException(nameof(items));
            if (items.Count == 0) throw new ArgumentException("A section's details are one or more.", nameof(items));
            if (items.Any(i => i == null)) throw new ArgumentNullException(nameof(items), "A detail is null.");
        }

        // ---- the spiral (s2:707-738) ---------------------------------------------------------------------------------------

        // The zone's spiral bars: the type's spiral bars of its stretch, in mark order (s2:710).
        private static List<ScheduleBar> Spirals(PileTypeSchedule type, SpiralZoneRow zone)
        {
            List<ScheduleBar> bars = type.Bars.Where(b => b.Role == BarRole.Spiral && b.From == zone.From && b.To == zone.To).ToList();
            if (bars.Count == 0 || !bars[0].A.HasValue || !bars[0].B.HasValue)
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                    "The spiral zone {0:g} to {1:g} mm has no spiral bar of its A and B in the schedule: its detail is not drawn.", zone.From, zone.To));
            return bars;
        }

        // s2:738: from the detail's top to 2 mm over the line after its last label.
        private static double SpiralHeight(List<ScheduleBar> bars)
        {
            double p = bars[0].B.Value / RebarXSheet2.SectionRatio;
            return BodyTopMm + Turns * p + ADownMm + LabelsUnderAMm + LabelStepMm * bars.Count - SpiralFootMm;
        }

        private static double DrawSpiral(PileTypeSchedule type, SpiralZoneRow zone, double top, EntityRef pile,
                                         List<Primitive> lines, List<Primitive> dims, List<Primitive> texts)
        {
            List<ScheduleBar> bars = Spirals(type, zone);
            double a = bars[0].A.Value, b = bars[0].B.Value, d = bars[0].Bar;
            double w = a / RebarXSheet2.SectionRatio, p = b / RebarXSheet2.SectionRatio;     // mm of paper
            double bodyTop = top - BodyTopMm, foot = bodyTop - Turns * p;
            var entity = new EntityRef(PileEntities.Bar, bars[0].Mark);

            // s2:714: the title, the marks' numbers and the scale.
            texts.Add(new Label(pile, P(0, top - TitleDownMm), "SPIRAL " + string.Join(", ", bars.Select(x => BarLabels.Number(x.Mark))) + Scale,
                                TitleMm, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, PileRoles.Annotation));

            // s2:715: the faint lines at the helix's two edges.
            var faint = new StrokeStyle(PileRoles.Annotation, LineKind.Dashed, FaintMm, SizeUnit.Paper);
            foreach (double x in new[] { 0, w })
                dims.Add(new Polyline(pile, new[] { P(x, bodyTop + FaintPastMm), P(x, foot - FaintPastMm) }, false, faint));

            // s2:716, decision 1: the true helix, its front halves solid at the bar's width at the scale, its back halves dashed.
            (IReadOnlyList<Point2[]> front, IReadOnlyList<Point2[]> back) = Helix.Of(0, w, bodyTop, p, Turns);
            double width = d / RebarXSheet2.SectionRatio;
            foreach (Point2[] half in front)
                lines.Add(new Polyline(entity, half.Select(q => P(q.X, q.Y)).ToArray(), false,
                                       new StrokeStyle(PileRoles.Spiral, LineKind.Solid, width, SizeUnit.Paper)));
            foreach (Point2[] half in back)
                lines.Add(new Polyline(entity, half.Select(q => P(q.X, q.Y)).ToArray(), false,
                                       new StrokeStyle(PileRoles.Spiral, LineKind.Dashed, width * Helix.BackShare, SizeUnit.Paper)));

            // s2:722-724, decision 5: A across the foot, its line 7 mm under it. A dimension's positive offset is to the left of
            // from -> to (DimensionLayout.Ends), up for a line drawn left to right, so the line under the foot is a negative one.
            dims.Add(new Dimension(entity, P(0, foot), P(w, foot), -ADownMm * Mm, "A = " + Thousands(a), TextMm, SizeUnit.Paper,
                                   null, PileRoles.Annotation, DimensionTextSide.Above));

            // s2:725-729, note 9: B over two successive turns on the right edge, its line 2.5 mm right of it: the left of a
            // line drawn downward is +x. Its text reads from below, so its "below" is +x, away from the helix.
            dims.Add(new Dimension(entity, P(w, bodyTop - p / 2), P(w, bodyTop - 3 * p / 2), BRightMm * Mm,
                                   "B = " + b.ToString("g", CultureInfo.InvariantCulture), TextMm, SizeUnit.Paper, null,
                                   PileRoles.Annotation, DimensionTextSide.Below));

            // s2:730-732, decision 4: one label a bar.
            double y = foot - ADownMm - LabelsUnderAMm;
            foreach (ScheduleBar bar in bars)
            {
                string words = BarLabels.Of(bar.Mark, bar.PerPile.ToString(CultureInfo.InvariantCulture) + " " + BarLabels.Bar(d, type.ShapeReference), bar.Length);
                texts.Add(new Label(new EntityRef(PileEntities.Bar, bar.Mark), P(0, y), words, TextMm, SizeUnit.Paper,
                                    LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
                y -= LabelStepMm;
            }

            // Left for later: s2:733-738 adds "+1.5 TURNS AT TOP AND TOE" under the labels where the spiral's end turns are one
            // and a half (PilePreferences.SpiralEndTurns). A PileTypeSchedule does not carry that preference, so the line is not
            // drawn here; it is its own follow-up after #1373.
            return SpiralHeight(bars);
        }

        // ---- the ring (s2:741-776) -----------------------------------------------------------------------------------------

        // The zone's ring at the cut: of its ring marks of the zone's size, the one whose stretch holds the cut's level (the
        // owner's answer 3 on #1373). At a boundary two hold it, and the one with the smaller A is drawn, the ring inside the
        // larger bar, as SectionScene.InnermostRing draws it at the cut (Profile.Pieces, «at the boundary of two the one of
        // the larger bar»). SectionScene's rule is private to it and outside #1373's files, so the rule is kept here once.
        private static ScheduleBar Ring(PileTypeSchedule type, RingZoneRow zone, double at)
        {
            ScheduleBar ring = type.Bars.Where(b => b.Role == BarRole.Ring && b.Bar == zone.Bar && b.From <= at && at <= b.To
                                                    && b.A.HasValue && b.B.HasValue)
                                        .OrderBy(b => b.A.Value).FirstOrDefault();
            if (ring == null)
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                    "The ring zone {0:g} to {1:g} mm has no {2:g} mm ring bar of its A and B at {3:g} mm in the schedule: its detail is not drawn.",
                    zone.From, zone.To, zone.Bar, at));
            return ring;
        }

        // s2:776: from the detail's top to 1.5 mm under the label's line.
        private static double RingHeight(ScheduleBar ring)
            => BodyTopMm + ring.A.Value / RebarXSheet2.SectionRatio + RingLabelUnderMm + RingFootMm;

        private static double DrawRing(PileTypeSchedule type, RingZoneRow zone, double at, double top, EntityRef pile,
                                       List<Primitive> lines, List<Primitive> dims, List<Primitive> texts)
        {
            ScheduleBar ring = Ring(type, zone, at);
            double a = ring.A.Value, b = ring.B.Value, bar = ring.Bar;
            double r = a / 2 / RebarXSheet2.SectionRatio;                                   // mm of paper
            Point2 centre = P(r, top - BodyTopMm - r);
            double cy = top - BodyTopMm - r;
            var entity = new EntityRef(PileEntities.Bar, ring.Mark);
            var stroke = new StrokeStyle(PileRoles.Ring, LineKind.Solid, RingWidthMm, SizeUnit.Paper);

            texts.Add(new Label(pile, P(0, top - TitleDownMm), "RING " + BarLabels.Number(ring.Mark) + Scale, TitleMm, SizeUnit.Paper,
                                LabelAlignment.BottomLeft, 0, PileRoles.Annotation));

            // s2:747: the ring, a full circle.
            lines.Add(new Arc(entity, centre, r * Mm, 0, FullTurn, stroke));

            // s2:748-753: the lap, the arc it takes on the ring's centre line, drawn 1 mm inside the ring on its right side,
            // centred on its axis. s2's y runs down, so its angles turn sign here; they are symmetric about 0, so the arc is the same.
            double frac = b / (Math.PI * (a - bar));
            double start = -Math.PI * frac, sweep = FullTurn * frac;
            lines.Add(new Arc(entity, centre, (r - LapInsideMm) * Mm, start, sweep, stroke));

            // s2:755-766, decision 5: the lap's arc dimension 9 mm outside the ring, its text outside the arc (the owner's QB1
            // on #1338, «Outside (Recommended)», which replaces s2:768's text inside it). Its words are B, the lap the ring is
            // bent with, then the lap Settings asks for, which B meets (the owner's «LAP 770 mm (48Ø)» on #1556, 2026-12-23):
            // rounded as the code says, B goes up to 5 mm, so B over the bar is no longer the lap asked for, 770 being 48.125
            // H16s. The main bars write their lap's own multiple (BarLabels.Lap), as their laps are not rounded.
            string lap = "LAP " + b.ToString("0", CultureInfo.InvariantCulture) + " mm ("
                         + type.RingLapInBars.ToString("g", CultureInfo.InvariantCulture) + "\u00D8)";
            dims.Add(new ArcDimension(entity, centre, r * Mm, start, sweep, LapOutMm * Mm, lap, TextMm, SizeUnit.Paper, PileRoles.Annotation));

            // s2:769-770: A across the ring's diameter, on it.
            dims.Add(new Dimension(entity, P(0, cy), P(2 * r, cy), 0, "A = " + Thousands(a), TextMm, SizeUnit.Paper, null,
                                   PileRoles.Annotation, DimensionTextSide.Above));

            // s2:771-773, decision 4: the label under the ring.
            string words = BarLabels.Of(ring.Mark, ring.PerPile.ToString(CultureInfo.InvariantCulture) + " " + BarLabels.Bar(bar, type.ShapeReference)
                                                   + " @" + zone.Spacing.ToString("g", CultureInfo.InvariantCulture), ring.Length);
            texts.Add(new Label(entity, P(0, cy - r - RingLabelUnderMm), words, TextMm, SizeUnit.Paper, LabelAlignment.BottomLeft, 0,
                                PileRoles.Annotation));
            return RingHeight(ring);
        }

        // ---- helpers ---------------------------------------------------------------------------------------------------------

        // s2:714, s2:746: the title's scale, three spaces after its marks.
        private static string Scale => "   1:" + RebarXSheet2.SectionRatio.ToString("g", CultureInfo.InvariantCulture);

        // A point given in mm of paper, in the scene's metres.
        private static Point2 P(double x, double y) => new Point2(x * Mm, y * Mm);

        private static string Thousands(double value) => value.ToString("#,0", CultureInfo.InvariantCulture);
    }
}
