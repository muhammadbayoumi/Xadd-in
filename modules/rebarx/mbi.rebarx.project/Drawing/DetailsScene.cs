using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>What a detail beside a section draws: a spiral zone's spiral, or a ring at that level.</summary>
    internal enum DetailKind
    {
        /// <summary>A scheduled spiral piece and, where spliced, the beginning of the following bar.</summary>
        Spiral,

        /// <summary>The ring cut at this level and its lap.</summary>
        Ring,
    }

    /// <summary>One section detail from the cut's zone at its actual level.</summary>
    internal sealed class DetailItem
    {
        /// <summary>Creates a detail.</summary>
        /// <param name="kind">Spiral or ring.</param>
        /// <param name="zone">A <see cref="SpiralZoneRow"/> for a spiral, a <see cref="RingZoneRow"/> for a ring.</param>
        /// <param name="at">The cut's level, mm down from the top of the cage (<see cref="SectionCut.At"/>).</param>
        /// <param name="beside">Whether it stands right of the details under one another (<see cref="Beside"/>).</param>
        /// <param name="zoneTotal">A sole section of a spiral zone identifies all its cages' marks.</param>
        /// <exception cref="ArgumentNullException"><paramref name="zone"/> is null.</exception>
        /// <exception cref="ArgumentException">The zone is not of the kind's rows.</exception>
        internal DetailItem(DetailKind kind, PileZoneRow zone, double at, bool beside = false, bool zoneTotal = false)
        {
            if (zone == null) throw new ArgumentNullException(nameof(zone));
            if (kind == DetailKind.Spiral ? !(zone is SpiralZoneRow) : !(zone is RingZoneRow))
                throw new ArgumentException("A " + kind.ToString().ToLowerInvariant() + " detail takes a " + kind.ToString().ToLowerInvariant() + " zone.", nameof(zone));
            Kind = kind;
            Zone = zone;
            At = at;
            Beside = beside;
            ZoneTotal = zoneTotal;
        }

        /// <summary>Whether this detail stands to the right of the other in the same row.</summary>
        internal bool Beside { get; }

        /// <summary>Whether one cut must report the whole zone's schedule.</summary>
        internal bool ZoneTotal { get; }

        /// <summary>The same detail in the column on the right.</summary>
        internal DetailItem ToTheRight() => new DetailItem(Kind, Zone, At, true, ZoneTotal);

        /// <summary>Spiral or ring.</summary>
        internal DetailKind Kind { get; }

        /// <summary>The cut's own spiral or ring zone.</summary>
        internal PileZoneRow Zone { get; }

        /// <summary>The cut's level, mm down from the top of the cage.</summary>
        internal double At { get; }

        /// <summary>The kind and the zone's stretch, such as "spiral 0-3000".</summary>
        public override string ToString()
            => string.Format(CultureInfo.InvariantCulture, "{0} {1:g}-{2:g}", Kind.ToString().ToLowerInvariant(), Zone.From, Zone.To);
    }

    /// <summary>
    /// The section's spiral and ring, at the same scale as the section. The scene is in metres,
    /// y up. Dimensions, text heights and room around the steel are in mm of paper.
    /// </summary>
    internal static class DetailsScene
    {
        // s2:855-858: the details 6 mm apart, one under the other.
        private const double GapMm = 6;

        // s2:113, TT and TH: the titles and every other text, sheet 2's.
        private const double TitleMm = RebarXSheet2.TitleMm, TextMm = RebarXSheet2.TextMm;

        // A single line above the caption needs the same leading as a note row.
        // Give a block of notes or the drawing itself a more distinct break.
        private const double CaptionAfterText = TitleMm + LabelStepMm - TextMm - Label.DescentPerEm * TextMm / Label.CapHeightPerEm;
        private const double BodyTopMm = 9;

        private const double BRightMm = 2.5, LabelStepMm = 5.2;
        // s2:747-772: 0.6 mm ring, lap 1 mm inside, dimension 9 mm outside, labels at least 6.5 mm below.
        private const double RingWidthMm = 0.6, LapInsideMm = 1, LapOutMm = 9, RingLabelUnderMm = 6.5, RingLineMm = 5;

        // The lap's extension lines and ticks end 6 DIP past its arc (DimensionLayout.OvershootDip), 1.6 mm; a label's capitals
        // stand 4.8 mm over its foot: 3.5 mm, and Segoe UI's 0.251 em under the baseline.
        private const double LapEndMm = 1.6, LabelTopMm = 4.8;

        private const double FullTurn = 2 * Math.PI;

        private static readonly Point2 Origin = new Point2(0, 0);

        /// <summary>
        /// Draws a section's details, each column one under the other from y = 0 down (<see cref="Columns"/>), at the scale of the section they stand beside.
        /// </summary>
        /// <param name="type">The pile type's schedule: its spiral and ring bars.</param>
        /// <param name="items">The details, in their order down: one or more.</param>
        /// <param name="ratio">The scale, as 1:this: the section's (<see cref="RebarXSheet2.SectionRatio"/>, or 1:20 where the sections step down to it).</param>
        /// <param name="version">The fingerprint of the inputs, kept as the scene's version.</param>
        /// <returns>
        /// The scene has separate layers for steel, dimensions and annotations.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> or <paramref name="items"/> is null, or an item is.</exception>
        /// <exception cref="ArgumentException"><paramref name="items"/> is empty, or the version is blank.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="ratio"/> is not a scale: more than 0 and finite.</exception>
        /// <exception cref="InvalidOperationException">
        /// A spiral zone has no spiral bar of its stretch, or the type no ring bar of a ring zone's size: the message names
        /// the zone.
        /// </exception>
        internal static Scene Draw(PileTypeSchedule type, IReadOnlyList<DetailItem> items, double ratio, string version)
        {
            var layout = Layout(type, items, ratio);
            var paper = new Paper(ratio);
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            var bars = new List<Primitive>();
            var dims = new List<Primitive>();
            var texts = new List<Primitive>();
            foreach (var column in layout.Columns)
            {
                double top = column.Axis - layout.Axis;
                for (int i = 0; i < column.Items.Length; i++)
                {
                    var drawing = column.Items[i];
                    // The bottom captions in adjacent columns share the row's baseline. A
                    // stacked detail above them keeps its own caption before the next view.
                    double bottom = i == column.Items.Length - 1 ? -layout.Height : top - drawing.Height;
                    double middle = drawing.Spiral?.Width / 2 ?? drawing.Ring.TitleX;
                    texts.AddRange(SectionUnits.Caption(pile, paper.P(middle, bottom + SectionUnits.CaptionFoot),
                                                       drawing.Spiral?.Title ?? drawing.Ring.Title, ratio));
                    if (drawing.Item.Kind == DetailKind.Spiral)
                        DrawSpiral(type, drawing.Spiral, paper, top, pile, bars, dims, texts);
                    else
                        DrawRing(type, drawing.Ring, paper, top, bars, dims, texts);
                    top -= drawing.Height + GapMm;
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

        /// <summary>Distance from the top of the details to the common centre of the steel, mm on paper.</summary>
        internal static double CentreFromTop(PileTypeSchedule type, IReadOnlyList<DetailItem> items, double ratio)
            => Layout(type, items, ratio).Axis;

        /// <summary>Distance from the top of the details to the bottom anchor of the scale, mm on paper.</summary>
        internal static double Height(PileTypeSchedule type, IReadOnlyList<DetailItem> items, double ratio)
            => Layout(type, items, ratio).Height;

        internal static (double Axis, double Height) Measure(PileTypeSchedule type, IReadOnlyList<DetailItem> items, double ratio)
        {
            var layout = Layout(type, items, ratio);
            return (layout.Axis, layout.Height);
        }

        private static double WithCaption(PileTypeSchedule type, double ratio, double axis, double foot, int notes)
            => Math.Max(axis + SectionUnits.TitleDepth(type, ratio), foot + (notes == 1 ? CaptionAfterText : TitleMm + 2.5))
                + SectionUnits.CaptionFoot;

        private sealed class Drawing
        {
            internal DetailItem Item;
            internal SpiralDrawing Spiral;
            internal RingDrawing Ring;
            internal double Height => Spiral?.Height ?? Ring.Height;
            internal double Axis => Spiral?.Axis ?? Ring.Axis;
        }

        private static (double Axis, double Height, List<(double Axis, Drawing[] Items)> Columns) Layout(
            PileTypeSchedule type, IReadOnlyList<DetailItem> items, double ratio)
        {
            Require(type, items, ratio);
            var columns = new List<(double Axis, Drawing[] Items)>();
            double above = 0, below = 0;
            foreach (DetailItem[] column in Columns(items))
            {
                Drawing[] views = column.Select(i => i.Kind == DetailKind.Spiral
                    ? new Drawing { Item = i, Spiral = new SpiralDrawing(type, i, ratio) }
                    : new Drawing { Item = i, Ring = new RingDrawing(type, i, ratio) }).ToArray();
                double height = views.Sum(view => view.Height) + GapMm * (views.Length - 1);
                double axis = views.Length == 1 ? views[0].Axis : height / 2;
                above = Math.Max(above, axis);
                below = Math.Max(below, height - axis);
                columns.Add((axis, views));
            }
            return (above, above + below, columns);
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

        private static void Require(PileTypeSchedule type, IReadOnlyList<DetailItem> items, double ratio)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (items == null) throw new ArgumentNullException(nameof(items));
            if (items.Count == 0) throw new ArgumentException("A section's details are one or more.", nameof(items));
            if (items.Any(i => i == null)) throw new ArgumentNullException(nameof(items), "A detail is null.");
            if (!(ratio > 0) || double.IsPositiveInfinity(ratio))
                throw new ArgumentOutOfRangeException(nameof(ratio), ratio, "The scale is 1:a number more than 0 and finite.");
        }

        // A cut belongs to the upper cage down to its joint (the upper cage's foot).
        private static int Cage(PileTypeSchedule type, double at)
        {
            for (int i = 0; i < type.Cages.Count - 1; i++)
                if (at <= type.Cages[i].To) return i + 1;
            return Math.Max(1, type.Cages.Count);
        }

        private static string DetailTitle(DetailKind kind, int cage)
            => (kind == DetailKind.Spiral ? "SPIRAL" : "RING") + " · CAGE " + cage.ToString("00", CultureInfo.InvariantCulture);

        // The schedule puts full pieces before the final cut of each stretch. A single zone
        // may cross a cage joint, or have a separate set of loose ties above cut-off.
        private static List<BarPlacement> Spirals(PileTypeSchedule type, DetailItem item)
        {
            var zone = (SpiralZoneRow)item.Zone;
            var bars = PileSections.SpiralBars(type, zone).Where(bar => !bar.InCap).ToArray();
            if (bars.Length == 0 || !bars[0].Bar.A.HasValue || !bars[0].Bar.B.HasValue)
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                    "The spiral zone {0:g} to {1:g} mm has no spiral bar of its A and B in the schedule: its detail is not drawn.", zone.From, zone.To));
            // A cut can lie just outside the wound part, above the first turn or below the last.
            var at = bars.FirstOrDefault(bar => item.At <= bar.To) ?? bars.Last();
            return bars.Where(bar => bar.From == at.From && bar.To == at.To).ToList();
        }

        private static IEnumerable<(string Mark, string Text)> SpiralLines(PileTypeSchedule type, IEnumerable<BarPlacement> bars)
        {
            foreach (var group in bars.GroupBy(p => p.Bar))
            {
                ScheduleBar bar = group.Key;
                string count = group.Sum(p => p.PerPile).ToString(CultureInfo.InvariantCulture);
                yield return (bar.Mark, BarLabels.Of(bar.Mark, count + " " + BarLabels.Bar(bar.Bar, type.ShapeReference), bar.Length));
            }
        }

        private static string StockWords(ScheduleBar bar)
            => bar.C.Value.ToString("0.0000", CultureInfo.InvariantCulture) + " TURNS PER " + Whole(bar.Length) + " mm BAR";

        private static string CentrelineWords(ScheduleBar bar)
            => "CENTRELINE DIAMETER = " + DetailParts.Length(bar.A.Value - bar.Bar) + " mm";

        private static string LapGeometry(StockHelix helix)
            => string.Format(CultureInfo.InvariantCulture, "ANGLE {0:0.00}° · RISE {1:0.00} mm", helix.LapAngle, helix.LapRise);

        private static string PitchWords(ScheduleBar bar) => "B = " + DetailParts.Length(bar.B.Value);
        private static string AWords(ScheduleBar bar) => "A = " + DetailParts.Length(bar.A.Value);

        private sealed class SpiralDrawing
        {
            internal readonly ScheduleBar Bar;
            internal readonly StockHelix Helix;
            internal readonly string Title, Lap, Rise;
            internal readonly List<string> Above = new List<string>();
            internal readonly List<(string Mark, string Text)> Labels = new List<(string, string)>();
            internal readonly double Width, BodyTop, BodyHeight, Axis, Height, PitchStart;

            internal SpiralDrawing(PileTypeSchedule type, DetailItem item, double ratio)
            {
                var options = type.Sections;
                var bars = Spirals(type, item);
                Bar = bars[0].Bar;
                // A zone may have splices in another cage and only a short single cut here.
                var zone = type.Zones.First(z => z.Table == PileTables.Spiral && z.Row == bars[0].Row);
                bool total = item.ZoneTotal && zone.SpiralStretches.Count(part => part.From >= 0) > 1;
                var shown = total ? zone.Placements.Where(b => !b.InCap).ToList() : bars;
                var cap = zone.Placements.Where(b => b.InCap && b.From < 0 && Cage(type, item.At) == 1).ToList();
                Title = DetailTitle(item.Kind, Cage(type, item.At));
                double lap = bars.Sum(b => b.PerPile) > 1 ? zone.SpiralLap.GetValueOrDefault() : 0;
                Helix = new StockHelix(Bar, lap);
                if (options.Lap && lap > 0) Lap = BarLabels.SpiralLap(lap, zone.SpiralLapInBars.Value);

                Width = SectionUnits.DetailsWidth(type, ratio);
                // The windings and diameter describe one scheduled bar. Keep these with
                // the steel and its dimensions, separate from the splice leader below.
                if (options.Stock)
                {
                    Above.Add(StockWords(Bar));
                    Above.Add(CentrelineWords(Bar));
                }
                if (options.Pitch)
                {
                    double drop = Helix.Rise / ratio;
                    string rise = Helix.Rise.ToString("0.00", CultureInfo.InvariantCulture) + " RISE";
                    if (drop > DetailParts.Width(rise) + 2) Rise = rise;
                    else Above.Add(rise);
                    // Keep the pitch text clear of the top dimension on very short pieces.
                    if (Helix.PitchStart.HasValue && drop > DetailParts.Width(PitchWords(Bar)) + 3)
                        PitchStart = Helix.PitchStart.Value / ratio;
                    else
                    {
                        PitchStart = double.NaN;
                        Above.Add(PitchWords(Bar));
                    }
                }
                if (options.Stock && (!options.Cuts || total))
                    Labels.Add((Bar.Mark, BarLabels.Bar(Bar.Bar, type.ShapeReference) + " · L = " + Whole(Bar.Length)));
                if (options.Cuts)
                {
                    if (total) Labels.Add((null, "ZONE TOTAL"));
                    Labels.AddRange(SpiralLines(type, shown));
                    if (cap.Count != 0)
                    {
                        Labels.Add((null, "CAP"));
                        Labels.AddRange(SpiralLines(type, cap));
                    }
                }
                if (options.EndTurns)
                    foreach (string note in SpiralWinding.DetailLines(type, shown.Concat(cap).ToArray(), Width))
                        Labels.Add((null, note));

                // Allow for the A dimension, including its ticks on narrow spirals.
                BodyTop = Above.Count * LabelStepMm + (options.SpiralDiameter ? 12 : 3) + Bar.Bar / (2 * ratio);
                BodyHeight = (Helix.Rise + (Lap == null ? 0 : Helix.Offset)) / ratio;
                Axis = BodyTop + BodyHeight / 2;
                double foot = BodyTop + BodyHeight + Bar.Bar / (2 * ratio) + (Lap == null ? 0 : 8 + LabelStepMm);
                if (Labels.Count > 0) foot += 7 + (Labels.Count - 1) * LabelStepMm;
                Height = WithCaption(type, ratio, Axis, foot, Labels.Count);
            }
        }

        private static void DrawSpiral(PileTypeSchedule type, SpiralDrawing view, Paper paper, double top, EntityRef pile,
                                       List<Primitive> lines, List<Primitive> dims, List<Primitive> texts)
        {
            ScheduleBar bar = view.Bar;
            double ratio = paper.Ratio, width = bar.Bar / ratio, w = bar.A.Value / ratio;
            double middle = view.Width / 2, left = middle - w / 2, right = middle + w / 2;
            double bodyTop = top - view.BodyTop, foot = bodyTop - view.BodyHeight - width / 2;
            var entity = new EntityRef(PileEntities.Bar, bar.Mark);
            void Centred(string text, double y)
                => texts.Add(new Label(entity, paper.P(middle, y), text, TextMm, SizeUnit.Paper,
                                       LabelAlignment.BottomCentre, 0, PileRoles.Annotation));
            for (int i = 0; i < view.Above.Count; i++)
                Centred(view.Above[i], top - (i + 1) * LabelStepMm);

            void Piece(bool splice)
            {
                // The bars touch in space. Use a lighter pen for the second piece to leave
                // a hairline in monochrome plots without moving either centreline.
                double weight = splice ? 0.55 * width : width;
                foreach (var segment in view.Helix.Segments(splice, ratio))
                {
                    var stroke = new StrokeStyle(PileRoles.Spiral, segment.Front ? LineKind.Solid : LineKind.Dashed,
                                                 segment.Front ? weight : weight * Helix.BackShare, SizeUnit.Paper);
                    lines.Add(new Polyline(entity, segment.Points.Select(q => paper.P(middle + q.X / ratio, bodyTop - q.Y / ratio)).ToArray(), false, stroke));
                }
            }
            Piece(false);
            if (view.Lap != null)
            {
                Piece(true);
                dims.Add(new Polyline(pile, new[] { paper.P(middle, bodyTop - view.Helix.LapMiddle / ratio), paper.P(middle, foot - 2.5) },
                                      false, DetailParts.Leader));
                foot -= 8;
                Centred(view.Lap, foot);
                foot -= LabelStepMm;
                Centred(LapGeometry(view.Helix), foot);
            }

            if (type.Sections.SpiralDiameter)
            {
                bool narrow = DetailParts.Width(AWords(bar)) > w;
                double y = bodyTop + width / 2;
                dims.Add(new Dimension(entity, paper.P(left, y), paper.P(right, y), (narrow ? 9.5 : 4) * paper.Mm,
                                       AWords(bar), TextMm, SizeUnit.Paper, null, PileRoles.Annotation,
                                       narrow ? DimensionTextSide.Below : DimensionTextSide.Above));
            }
            if (type.Sections.Pitch)
            {
                if (!double.IsNaN(view.PitchStart))
                {
                    double y = bodyTop - view.PitchStart;
                    dims.Add(new Dimension(entity, paper.P(right, y), paper.P(right, y - bar.B.Value / ratio), BRightMm * paper.Mm,
                                           PitchWords(bar), TextMm, SizeUnit.Paper, null, PileRoles.Annotation, DimensionTextSide.Below));
                }
                if (view.Rise != null)
                    dims.Add(new Dimension(entity, paper.P(left, bodyTop), paper.P(left, bodyTop - view.Helix.Rise / ratio),
                                           -BRightMm * paper.Mm, view.Rise, TextMm, SizeUnit.Paper, null,
                                           PileRoles.Annotation, DimensionTextSide.Above));
            }

            double line = foot - 7;
            foreach (var label in view.Labels)
            {
                var source = label.Mark == null ? pile : new EntityRef(PileEntities.Bar, label.Mark);
                texts.Add(new Label(source, paper.P(0, line), label.Text, TextMm, SizeUnit.Paper,
                                    LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
                line -= LabelStepMm;
            }
        }

        // The same mark shown in the section. If there is no ring at the exact cut depth
        // use the nearest placement of this zone only, never a wider mark from another zone.
        private static ScheduleBar RingAt(PileTypeSchedule type, DetailItem item)
        {
            var zone = (RingZoneRow)item.Zone;
            var placed = SectionScene.InnermostRing(type, item.At);
            if (placed == null || placed.InCap || placed.Row != zone.Row || placed.Bar.Bar != zone.Bar)
                placed = type.Placements.Where(b => b.Role == BarRole.Ring && !b.InCap && b.Row == zone.Row && b.Bar.Bar == zone.Bar)
                    .OrderBy(b => Math.Max(b.From - item.At, item.At - b.To)).FirstOrDefault();
            if (placed == null || !placed.Bar.A.HasValue || !placed.Bar.B.HasValue)
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                    "The ring zone {0:g} to {1:g} mm has no {2:g} mm ring bar of its A and B at {3:g} mm in the schedule: its detail is not drawn.",
                    zone.From, zone.To, zone.Bar, item.At));
            return placed.Bar;
        }

        private static string RingLine(PileTypeSchedule type, ScheduleBar bar)
            => BarLabels.Of(bar.Mark, bar.PerPile.ToString(CultureInfo.InvariantCulture) + " " + BarLabels.Bar(bar.Bar, type.ShapeReference), bar.Length);

        private sealed class RingDrawing
        {
            internal readonly ScheduleBar Bar;
            internal readonly List<(ScheduleBar Bar, string Text)> Labels = new List<(ScheduleBar, string)>();
            internal readonly string Title;
            internal readonly double Axis, Height, LabelUnder, TitleX;

            internal RingDrawing(PileTypeSchedule type, DetailItem item, double ratio)
            {
                Bar = RingAt(type, item);
                int at = Cage(type, item.At);
                Title = DetailTitle(item.Kind, at);
                var options = type.Sections;
                if (options.RingText)
                {
                    Labels.Add((Bar, RingLine(type, Bar)));
                    if (type.Cages.Count > 1)
                    {
                        int count = type.Rings.Count(r => r.Mark == Bar.Mark && !r.Placement.InCap && Cage(type, r.At) == at);
                        Labels.Add((Bar, Whole(count) + " OF " + Whole(Bar.PerPile)));
                    }
                    if (at == 1)
                        foreach (var cap in type.Placements.Where(b => b.InCap && b.Role == BarRole.Ring && b.Row == item.Zone.Row))
                        {
                            Labels.Add((cap.Bar, "CAP"));
                            Labels.Add((cap.Bar, RingLine(type, cap.Bar)));
                        }
                }
                if (LapNote(Bar) != null) Labels.Add((Bar, LapNote(Bar)));

                double radius = Bar.A.Value / (2 * ratio);
                TitleX = Math.Max(RingShift(Bar, ratio) + radius, TextWidth(Title, TitleMm) / 2);
                Axis = (options.RingDimensions ? RingTop(type, Bar, ratio) : BodyTopMm) + radius;
                LabelUnder = options.RingDimensions ? RingLabelUnder(type, Bar, ratio) : RingLabelUnderMm;
                double below = Labels.Count > 0 ? LabelUnder + RingLineMm * (Labels.Count - 1)
                    : options.RingDimensions ? LapPast(type, Bar, ratio) : 0;
                Height = WithCaption(type, ratio, Axis, Axis + radius + below, Labels.Count);
            }
        }

        // The printed width, mm of paper: Segoe UI's own advances rounded up, in thousandths of an em. DetailParts.Width, one
        // width for every character, gives these digits, points and spaces a third more, and the box that much wider cost sheet 3
        // piles it had room for (#1976).
        private static double TextWidth(string text, double size)
            => size / Label.CapHeightPerEm / 1000 * text.Sum(c => c >= '0' && c <= '9' ? 540
                : c == ' ' ? 275 : c == '\u00B7' || c == ',' || c == ':' ? 218 : c == '(' || c == ')' ? 303 : c == '=' ? 685
                : c == '\u2013' ? 501 : c == 'I' ? 267 : c == 'L' ? 472 : c == 'A' ? 646 : c == 'm' ? 862 : c == 'W' ? 935
                : c == 'P' ? 561 : c == 'S' ? 532 : c == 'D' ? 702 : c == 'R' ? 599 : c == 'N' ? 749 : c == 'H' ? 710
                : c == 'O' ? 754 : c == 'T' ? 524 : c == 'E' ? 506 : c == 'C' ? 620 : c == 'G' ? 700
                : c == 'B' ? 574 : c == 'M' ? 898 : c == '°' ? 401 : c == '.' ? 218 : 750);

        /// <summary>
        /// What the type's details take across, mm of paper: the widest helix or ring, a ring with what its lap's dimension moves
        /// it by; and the widest title or line of words. 0 for a type with neither.
        /// </summary>
        internal static (double Body, double Words) Widths(PileTypeSchedule type, double ratio)
        {
            var options = type.Sections;
            int lastCage = Math.Max(1, type.Cages.Count);
            double body = 0, words = 0;
            if (options.RingDetail)
                foreach (var ring in type.Bars.Where(b => b.Role == BarRole.Ring && b.A.HasValue && b.B.HasValue))
                {
                    body = Math.Max(body, RingShift(ring, ratio) + ring.A.Value / ratio);
                    words = Math.Max(words, TextWidth(DetailTitle(DetailKind.Ring, lastCage), TitleMm));
                    words = Math.Max(words, TextWidth(LapNote(ring) ?? "", TextMm));
                    if (!options.RingText) continue;
                    words = Math.Max(words, TextWidth(RingLine(type, ring), TextMm));
                }

            if (options.SpiralDetail)
                foreach (var zone in type.SpiralZones)
                {
                    var placements = PileSections.SpiralBars(type, zone).ToList();
                    if (placements.Count == 0) continue;
                    words = Math.Max(words, TextWidth(DetailTitle(DetailKind.Spiral, lastCage), TitleMm));
                    if (options.Cuts)
                        foreach (var label in SpiralLines(type, placements)) words = Math.Max(words, DetailParts.Width(label.Text));
                    foreach (var group in placements.GroupBy(b => (b.From, b.To)))
                    {
                        var bar = group.First().Bar;
                        body = Math.Max(body, bar.A.Value / ratio);
                        if (options.Stock)
                        {
                            words = Math.Max(words, TextWidth(StockWords(bar), TextMm));
                            words = Math.Max(words, TextWidth(CentrelineWords(bar), TextMm));
                        }
                        if (options.Cuts)
                            foreach (var label in SpiralLines(type, group)) words = Math.Max(words, DetailParts.Width(label.Text));
                        if (options.Lap) words = Math.Max(words, TextWidth("ANGLE 360.00° · RISE 000.00 mm", TextMm));
                        if (options.EndTurns || options.Pitch) words = Math.Max(words, 49);
                    }
                }
            return (body, words);
        }

        // How far the lap's dimension reaches over the ring, and as far under it, mm of paper: its arc and the ends of its
        // extension lines, round the ring's centre, or its words, which stand upright beside a ring shorter than they are (#1978).
        // Zero for a lap short enough to stay beside the ring.
        private static double LapPast(PileTypeSchedule type, ScheduleBar ring, double ratio)
        {
            double r = ring.A.Value / 2 / ratio, half = LapShare(ring) * Math.PI;
            return Math.Max(0, Math.Max((r + LapOutMm + LapEndMm) * Math.Sin(Math.Min(half, Math.PI / 2)), TextWidth(LapWords(type, ring), TextMm) / 2) - r);
        }

        private static string LapWords(PileTypeSchedule type, ScheduleBar ring) => BarLabels.RingLap(ring.B.Value, type.RingLapInBars);

        // Keep the full lap dimension within the drawing and clear of the label's capitals (#1745).
        private static double RingTop(PileTypeSchedule type, ScheduleBar ring, double ratio) => Math.Max(BodyTopMm, 5.5 + LapPast(type, ring, ratio));

        private static double RingLabelUnder(PileTypeSchedule type, ScheduleBar ring, double ratio)
            => Math.Max(RingLabelUnderMm, LapPast(type, ring, ratio) + 1 + LabelTopMm);

        // The part of the ring's centre line its lap takes, as drawn: a lap of nearly a turn or more is drawn as MostLap of one, as an
        // arc's dimension stays under a full turn and the gap shows the bar's two ends (#1978).
        private const double MostLap = 0.97;

        private static double LapShare(ScheduleBar ring) => Math.Min(MostLap, TrueLapShare(ring));

        private static double TrueLapShare(ScheduleBar ring) => ring.B.Value / (Math.PI * (ring.A.Value - ring.Bar));

        // The line that says the lap is drawn shorter than it is, or null where it is drawn true.
        private static string LapNote(ScheduleBar ring)
            => TrueLapShare(ring) > MostLap ? "LAP " + Math.Round(ring.B.Value).ToString("0", CultureInfo.InvariantCulture) + " mm IS DRAWN SHORTER, NOT TO SCALE" : null;

        // How far right of the detail's left the ring stands, mm of paper: where its lap goes past the ring's top, the lap's
        // dimension comes back to the left, and the ring moves until that ends at the detail's left (#1978).
        private static double RingShift(ScheduleBar ring, double ratio)
        {
            double r = ring.A.Value / 2 / ratio, half = LapShare(ring) * Math.PI;
            return half <= Math.PI / 2 ? 0 : Math.Max(0, -(r + LapOutMm + LapEndMm) * Math.Cos(half) - r);
        }

        private static void DrawRing(PileTypeSchedule type, RingDrawing view, Paper paper, double top,
                                     List<Primitive> lines, List<Primitive> dims, List<Primitive> texts)
        {
            ScheduleBar ring = view.Bar;
            double a = ring.A.Value, r = a / 2 / paper.Ratio;
            double cy = top - view.Axis;
            double left = RingShift(ring, paper.Ratio);
            Point2 centre = paper.P(left + r, cy);
            var entity = new EntityRef(PileEntities.Bar, ring.Mark);
            var stroke = new StrokeStyle(PileRoles.Ring, LineKind.Solid, RingWidthMm, SizeUnit.Paper);

            // s2:747: the ring, a full circle.
            lines.Add(new Arc(entity, centre, r * paper.Mm, 0, FullTurn, stroke));

            // s2:748-753: the lap, the arc it takes on the ring's centre line, drawn up to 1 mm inside the ring on its right side,
            // centred on its axis. s2's y runs down, so its angles turn sign here; they are symmetric about 0, so the arc is the same.
            double frac = LapShare(ring);
            double start = -Math.PI * frac, sweep = FullTurn * frac;
            lines.Add(new Arc(entity, centre, (r - Math.Min(LapInsideMm, r / 2)) * paper.Mm, start, sweep, stroke));

            if (type.Sections.RingDimensions)
            {
                dims.Add(new ArcDimension(entity, centre, r * paper.Mm, start, sweep, LapOutMm * paper.Mm, LapWords(type, ring),
                                          TextMm, SizeUnit.Paper, PileRoles.Annotation));
                dims.Add(new Dimension(entity, paper.P(left, cy), paper.P(left + 2 * r, cy), 0, "A = " + Whole(a), TextMm, SizeUnit.Paper, null,
                                       PileRoles.Annotation, DimensionTextSide.Above));
            }

            double y = cy - r - view.LabelUnder;
            foreach (var label in view.Labels)
            {
                texts.Add(new Label(new EntityRef(PileEntities.Bar, label.Bar.Mark), paper.P(0, y), label.Text, TextMm,
                                    SizeUnit.Paper, LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
                y -= RingLineMm;
            }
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

            // A point given in mm of paper from its column's left, in the scene's metres.
            internal Point2 P(double x, double y) => new Point2((_left + x) * Mm, y * Mm);
        }
    }
}
