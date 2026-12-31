using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>What a detail beside a section draws: a spiral zone's spiral, or the rings of one bar size.</summary>
    internal enum DetailKind
    {
        /// <summary>The scheduled helix of a spiral zone.</summary>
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
        /// <param name="beside">Whether it stands right of the details under one another (<see cref="Beside"/>).</param>
        /// <param name="compact">Use the tighter clearances for a pair of columns.</param>
        /// <param name="sideNotes">Print the spiral notes in a column next to the steel.</param>
        /// <param name="ring">A single ring mark when a cage has more than one diameter.</param>
        /// <param name="shared">The cage details represented by one drawing.</param>
        /// <exception cref="ArgumentNullException"><paramref name="zone"/> is null.</exception>
        /// <exception cref="ArgumentException">The zone is not of the kind's rows.</exception>
        internal DetailItem(DetailKind kind, PileZoneRow zone, double at, bool beside = false, IReadOnlyList<DetailItem> shared = null, ScheduleBar ring = null, bool sideNotes = false, bool compact = false)
        {
            if (zone == null) throw new ArgumentNullException(nameof(zone));
            if (kind == DetailKind.Spiral ? !(zone is SpiralZoneRow) : !(zone is RingZoneRow))
                throw new ArgumentException("A " + kind.ToString().ToLowerInvariant() + " detail takes a " + kind.ToString().ToLowerInvariant() + " zone.", nameof(zone));
            Kind = kind;
            Zone = zone;
            At = at;
            Beside = beside;
            Shared = shared;
            Ring = ring;
            SideNotes = sideNotes;
            Compact = compact;
        }

        internal bool Compact { get; }
        internal DetailItem CompactPair() => new DetailItem(Kind, Zone, At, Kind == DetailKind.Ring, Shared, Ring, compact: true);
        internal bool SideNotes { get; }
        internal DetailItem NotesBeside() => Kind == DetailKind.Ring ? this : new DetailItem(Kind, Zone, At, Beside, Shared, Ring, true);
        internal ScheduleBar Ring { get; }
        internal IReadOnlyList<DetailItem> Shared { get; }
        internal IEnumerable<DetailItem> Parts => Shared ?? new[] { this };

        internal int Cage(PileTypeSchedule type) => CageAt(type, At);

        // The upper cage owns its foot, including a ring exactly on the joint.
        internal static int CageAt(PileTypeSchedule type, double at)
        {
            for (int i = 0; i < type.Cages.Count - 1; i++)
                if (at <= type.Cages[i].To) return i + 1;
            return Math.Max(1, type.Cages.Count);
        }

        /// <summary>
        /// Whether it stands in a column of its own, right of the section's other details, where they are too tall for the sheet
        /// under one another (#2081). A detail with none to stand beside stands as the others do.
        /// </summary>
        internal bool Beside { get; }

        /// <summary>The same detail in the column on the right.</summary>
        internal DetailItem ToTheRight() => new DetailItem(Kind, Zone, At, true, Shared, Ring, SideNotes, Compact);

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
    /// sections' scale. The steel is in metres, the captions and dimensions in millimetres of paper.
    /// Each column uses the same measured heights to place its drawings and the 6 mm gaps between them.
    /// The marks, the sizes and the lengths come from the schedule: nothing is cut again.
    /// </summary>
    internal static class DetailsScene
    {
        // s2:855-858: the details 6 mm apart, one under the other.
        private const double GapMm = 6;
        private static double Gap(DetailItem[] column) => column.Any(i => i.Compact) ? 3 : GapMm;

        // s2:113, TT and TH: the titles and every other text, sheet 2's.
        private const double TitleMm = RebarXSheet2.TitleMm, TextMm = RebarXSheet2.TextMm;

        private const double CaptionAfterText = TitleMm + LabelStepMm - TextMm - Label.DescentPerEm * TextMm / Label.CapHeightPerEm;


        private const double BRightMm = 2.5, LabelStepMm = 5.2;
        private const double RingWidthMm = 0.6, LapOutMm = 6, RingLabelUnderMm = 6.5, RingLineMm = 5;

        // The lap's extension lines and ticks end 6 DIP past its arc (DimensionLayout.OvershootDip), 1.6 mm; a label's capitals
        // stand 4.8 mm over its foot: 3.5 mm, and Segoe UI's 0.251 em under the baseline.
        private const double LapEndMm = 1.6, LabelTopMm = 4.8;

        // Paper gap only. StockHelix keeps the true contact offset and all scheduled measurements.
        private const double LapGapMm = 0.4;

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
        /// The scene: "details" with the helixes, the rings and the laps, "details.dims" with the dimensions and leaders, and "details.texts" with the titles and the labels.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> or <paramref name="items"/> is null, or an item is.</exception>
        /// <exception cref="ArgumentException"><paramref name="items"/> is empty, or the version is blank.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="ratio"/> is not a scale: more than 0 and finite.</exception>
        /// <exception cref="InvalidOperationException">
        /// A spiral zone has no spiral bar of its stretch, or the type no ring bar of a ring zone's size: the message names
        /// the zone.
        /// </exception>
        /// <param name="standalone">Allow notes to use the full width of a separately placed drawing.</param>
        internal static Scene Draw(PileTypeSchedule type, IReadOnlyList<DetailItem> items, double ratio, string version, bool row = false, bool standalone = false)
        {
            Require(type, items, ratio);
            var paper = new Paper(ratio);
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            var bars = new List<Primitive>();
            var dims = new List<Primitive>();
            var texts = new List<Primitive>();
            var columns = Columns(items);
            double bottom = row ? -Below(type, items, ratio) : -Height(type, items, ratio);
            foreach (DetailItem[] column in columns)
            {
                double top = row ? Extents(type, column, ratio).Above : 0;
                for (int i = 0; i < column.Length; i++)
                {
                    DetailItem item = column[i];
                    double height, middle;
                    string title;
                    if (item.Kind == DetailKind.Spiral)
                    {
                        var view = new SpiralDrawing(type, item, ratio);
                        DrawSpiral(view, paper, top, pile, bars, dims, texts, standalone);
                        height = view.Height;
                        middle = view.Middle;
                        title = view.Title;
                    }
                    else
                    {
                        var rings = new RingDrawing(type, item, ratio);
                        height = DrawRing(type, rings, paper, top, bars, dims, texts, standalone);
                        title = rings.Title;
                        middle = RingCentre(rings.Bar, ratio, title);
                    }
                    double foot = i == column.Length - 1 ? bottom : top - height;
                    if (standalone)
                    {
                        double last = texts.OfType<Label>().Min(l => l.Anchor.Y) / paper.Mm;
                        // BottomLeft anchors include descent. Leave 3 mm of paper
                        // from the last list baseline to the title's capitals.
                        foot = last + Label.DescentPerEm * TextMm / Label.CapHeightPerEm
                            - 3 - TitleMm - SectionUnits.CaptionFoot;
                    }
                    texts.AddRange(SectionUnits.Caption(pile, paper.P(middle, foot + SectionUnits.CaptionFoot), title, ratio));
                    top -= height + Gap(column);
                }
                paper = new Paper(ratio, SectionUnits.DetailsWidth(type, ratio, column) + SectionUnits.DetailsGapMm);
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
            return Columns(items).Max(column => Gap(column) * (column.Length - 1) + column.Sum(item => Size(type, item, ratio).Height));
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

        private static double CaptionSpace(int notes)
            => (notes == 1 ? CaptionAfterText : TitleMm + 2.5) + SectionUnits.CaptionFoot;

        private static double Below(PileTypeSchedule type, IReadOnlyList<DetailItem> items, double ratio)
            => Math.Max(SectionUnits.TitleDepth(type, ratio) + SectionUnits.CaptionFoot,
                        Columns(items).Max(column => Extents(type, column, ratio).Below));

        // Distances from the section axis to the column edges. Centre the steel, allowing the
        // dimensions above and the notes below to take different amounts of space.
        internal static (double Above, double Below) Extents(PileTypeSchedule type, DetailItem[] column, double ratio)
        {
            var sizes = column.Select(item => Size(type, item, ratio)).ToArray();
            double height = sizes.Sum(size => size.Height) + Gap(column) * (sizes.Length - 1);
            double above = (height + sizes.First().Top - sizes.Last().Bottom) / 2;
            return (above, height - above);
        }

        // Candidate layouts repeatedly measure the same immutable zone at the same cut.
        // A shared drawing has its own set of rows and is measured separately.
        private sealed class SizeCache : ConcurrentDictionary<(PileZoneRow, double, ScheduleBar, bool, bool, double),
                                                                (double Height, double Top, double Bottom)> { }
        private static readonly ConditionalWeakTable<PileTypeSchedule, SizeCache> Sizes = new ConditionalWeakTable<PileTypeSchedule, SizeCache>();

        // Top and bottom are the margins outside the steel, in millimetres on paper.
        private static (double Height, double Top, double Bottom) Size(PileTypeSchedule type, DetailItem item, double ratio)
            => item.Shared != null ? Measure(type, item, ratio) : Sizes.GetOrCreateValue(type).GetOrAdd(
                (item.Zone, item.At, item.Ring, item.SideNotes, item.Compact, ratio), _ => Measure(type, item, ratio));

        private static (double Height, double Top, double Bottom) Measure(PileTypeSchedule type, DetailItem item, double ratio)
        {
            if (item.Kind == DetailKind.Ring) return RingSize(type, new RingDrawing(type, item, ratio), ratio);
            var view = new SpiralDrawing(type, item, ratio);
            return (view.Height, view.BodyTop, view.Height - view.BodyTop - view.BodyHeight);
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

        private static string Number(int cage) => cage.ToString("00", CultureInfo.InvariantCulture);

        private static string DetailTitle(PileTypeSchedule type, DetailItem item)
        {
            var cages = item.Parts.Select(i => i.Cage(type)).Distinct().OrderBy(c => c).ToArray();
            string name = item.Kind == DetailKind.Spiral ? "SPIRAL" : "RING";
            if (cages.Length == 1) return name + " · CAGE " + Number(cages[0]);
            string range = cages.Last() - cages.First() == cages.Length - 1
                ? Number(cages.First()) + "–" + Number(cages.Last()) : string.Join(", ", cages.Select(Number));
            return name + " · CAGES " + range;
        }

        private sealed class DetailRows
        {
            private readonly List<(string Mark, string Cage, string Text, double X, double Down)> rows
                = new List<(string, string, string, double, double)>();
            private readonly double step, column;
            private int? previous;
            internal int Count => rows.Count;
            internal double Depth => Count == 0 ? 0 : rows.Last().Down;
            internal DetailRows(double step, int cages)
            {
                this.step = step;
                column = Column(cages);
            }

            internal static double Column(int cage) => TextWidth("CAGE " + Number(cage), TextMm) + 3;

            internal void Add(string mark, string text, int? cage = null)
            {
                bool first = cage.HasValue && previous != cage;
                double down = Count == 0 ? 0 : Depth + step;
                if (first && previous.HasValue) down += 1;
                rows.Add((mark, first ? "CAGE " + Number(cage.Value) : null, text,
                          cage.HasValue ? column : 0, down));
                previous = cage;
            }

            internal void Draw(Paper paper, EntityRef pile, double x, double y, List<Primitive> texts)
            {
                foreach (var row in rows)
                {
                    if (row.Cage != null)
                        texts.Add(new Label(pile, paper.P(x, y - row.Down), row.Cage, TextMm, SizeUnit.Paper,
                                            LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
                    var source = row.Mark == null ? pile : new EntityRef(PileEntities.Bar, row.Mark);
                    texts.Add(new Label(source, paper.P(x + row.X, y - row.Down), row.Text, TextMm, SizeUnit.Paper,
                                        LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
                }
            }
        }

        private static List<BarPlacement> Stretch(PileTypeSchedule type, DetailItem item)
        {
            var bars = Spirals(type, (SpiralZoneRow)item.Zone).Where(p => !p.InCap).ToList();
            var at = bars.FirstOrDefault(p => item.At <= p.To) ?? bars.Last();
            return bars.Where(p => p.From == at.From && p.To == at.To).ToList();
        }

        private static double Lap(PileTypeSchedule type, DetailItem item, List<BarPlacement> bars)
            => bars.Sum(p => p.PerPile) > 1
                ? type.Zones.First(z => z.Table == PileTables.Spiral && z.Row == item.Zone.Row).SpiralLap.GetValueOrDefault() : 0;

        private static IEnumerable<(string Mark, string Text)> SpiralLines(PileTypeSchedule type, IEnumerable<BarPlacement> bars)
        {
            foreach (var group in bars.GroupBy(p => p.Bar))
            {
                ScheduleBar bar = group.Key;
                string count = group.Sum(p => p.PerPile).ToString(CultureInfo.InvariantCulture);
                yield return (bar.Mark, BarLabels.Of(bar.Mark, count + " " + BarLabels.Bar(bar.Bar, type.ShapeReference), bar.Length));
            }
        }

        // A short first cage can precede the stock cuts. All cuts still appear in the mark list.
        internal static ScheduleBar StockBar(List<BarPlacement> bars)
            => bars.OrderByDescending(p => p.Bar.Length).First().Bar;

        internal static IEnumerable<DetailItem> ByDiameter(PileTypeSchedule type, DetailItem item)
        {
            if (item.Kind == DetailKind.Spiral) return new[] { item };
            var rings = Rings(type, item);
            if (rings.Count == 1) return new[] { item };
            return rings.Select(mark => new DetailItem(item.Kind, item.Zone, item.At, ring: mark));
        }

        internal static (double Bar, double A, double B, double Lap, double Length) Geometry(PileTypeSchedule type, DetailItem item)
        {
            if (item.Kind == DetailKind.Ring)
            {
                var rings = Rings(type, item);
                var ring = Widest(rings);
                return (ring.Bar, ring.A.Value, ring.B.Value, ring.B.Value, ring.Length);
            }
            var bars = Stretch(type, item);
            var bar = StockBar(bars);
            return (bar.Bar, bar.A.Value, bar.B.Value, Lap(type, item, bars), bar.Length);
        }

        internal static string RiseWords(StockHelix helix) => helix.Rise.ToString("0.00", CultureInfo.InvariantCulture) + " RISE";

        internal static string StockWords(ScheduleBar bar)
            => bar.C.Value.ToString("0.0000", CultureInfo.InvariantCulture) + " TURNS PER " + Whole(bar.Length) + " mm BAR";

        internal static string CentrelineWords(ScheduleBar bar)
            => "CENTRELINE DIAMETER = " + DetailParts.Length(bar.A.Value - bar.Bar) + " mm";

        internal static string LapGeometry(StockHelix helix)
            => string.Format(CultureInfo.InvariantCulture, "ANGLE {0:0.00}° · RISE {1:0.00} mm", helix.LapAngle, helix.LapRise);

        internal static string PitchWords(ScheduleBar bar) => "B = " + DetailParts.Length(bar.B.Value);
        internal static string AWords(ScheduleBar bar) => "A = " + DetailParts.Length(bar.A.Value);

        private const double FigureRoom = TextMm * (Label.AscentPerEm + Label.DescentPerEm) / Label.CapHeightPerEm + 0.6;
        private const double NoteMm = RebarXSheet2.UnderDimensionMm;
        private const double NoteStep = NoteMm * 1.5;
        private static readonly double AngleWidth = TextWidth("ANGLE 360.00° · RISE 000.00 mm", TextMm);
        private static double NoteWidth(string words) => SheetFont.PrintedMm(words) * NoteMm / TextMm;

        private static string[] Notes(string words, string separator, double span)
        {
            if (NoteWidth(words) + 1 <= span) return new[] { words };
            int split = words.IndexOf(separator, StringComparison.Ordinal);
            return new[] { words.Substring(0, split), words.Substring(split + 1) };
        }

        private static (string[] Lines, double Offset, bool Short) TurnNotes(ScheduleBar bar, double drop)
        {
            var lines = Notes(StockWords(bar), " PER ", drop);
            bool shortRise = lines.Any(s => NoteWidth(s) + 1 > drop);
            return (lines, 6 + (lines.Length - 1) * NoteStep + (shortRise ? 2 : 0), shortRise);
        }

        private static string[] DiameterNotes(ScheduleBar bar, double ratio)
            => Notes(CentrelineWords(bar), " = ", bar.A.Value / ratio);

        private static double DiameterRoom(string[] notes) => 5.5 + (notes.Length - 1) * NoteStep;

        private static void Diameter(ScheduleBar bar, Paper paper, EntityRef entity, double middle, double y,
                                     double leftStart, double rightStart, List<Primitive> dims, List<Primitive> texts, bool besideTurns = false, bool standalone = false)
        {
            double span = bar.A.Value / paper.Ratio;
            var notes = standalone ? new[] { CentrelineWords(bar) } : DiameterNotes(bar, paper.Ratio);
            double left = middle - span / 2, right = middle + span / 2;
            // Very small diameters need a break in both witnesses beside the words.
            bool narrow = notes.Any(s => NoteWidth(s) + 1 > span);
            double start = narrow ? y - 0.5 : rightStart;
            dims.Add(new Dimension(entity, paper.P(left, start), paper.P(right, start), (y - start) * paper.Mm,
                                   AWords(bar), TextMm, SizeUnit.Paper, null, PileRoles.Annotation));
            if (!narrow && leftStart < start)
                dims.Add(new Polyline(entity, new[] { paper.P(left, leftStart), paper.P(left, start + 0.54) }, false, DetailParts.Leader));
            // A short rise carries upright notes past the top winding. Keep the diameter words
            // between the left witness and the free space on the right in that case.
            double indent = besideTurns && narrow ? Math.Max(0, (notes.Max(NoteWidth) - span) / 2) : 0;
            for (int i = 0; i < notes.Length; i++)
                texts.Add(new Label(entity, paper.P(middle + indent, y - 4.9 - i * NoteStep), notes[i], NoteMm, SizeUnit.Paper,
                                    LabelAlignment.BottomCentre, 0, PileRoles.Annotation));
        }

        // Coordinates in the plane of the lap, in paper mm. The second bar is displaced
        // for legibility, so take both chord endpoints on the scheduled bar.
        private sealed class LapDimension
        {
            private readonly double u, v, span, half, shift, lift, depth;
            private readonly string note;
            private const double Over = 5.65, Under = 4.15;
            internal readonly double Extra, Left, Right;

            internal LapDimension(SpiralDrawing view, double ratio)
            {
                var h = view.Helix;
                var chord = h.Segments(view.Bar.Length - h.Lap, view.Bar.Length, 0, ratio).ToArray();
                var a = chord.First().Points.First();
                var b = chord.Last().Points.Last();
                double dx = (b.X - a.X) / ratio, dy = (a.Y - b.Y) / ratio;
                span = Math.Sqrt(dx * dx + dy * dy);
                double sign = dx < 0 ? -1 : 1;
                u = sign * dx / span;
                v = sign * dy / span;
                depth = (a.Y + b.Y) / (2 * ratio);
                note = LapGeometry(h);
                half = Math.Max(SheetFont.PrintedMm(view.Lap), NoteWidth(note)) / 2 + 0.65;
                bool outside = span < 2 * half + 3;
                shift = outside ? (v > 0 ? -1 : 1) * (span / 2 + half + 1.8) : 0;
                double radius = view.Bar.Bar / (2 * ratio);
                double pitch = view.Bar.B.Value / ratio;
                // Find the available strip between successive visible turns. Account
                // for curvature at either side of the words, including the end caps.
                double low = double.NegativeInfinity, high = double.PositiveInfinity;
                foreach (var segment in h.Segments(Math.Max(0,view.Bar.Length - h.Lap - 1.5 * h.PerTurn), view.Bar.Length, 0, ratio).Where(s => s.Front))
                foreach (var p in segment.Points)
                {
                    double x = p.X / ratio, y = depth - p.Y / ratio;
                    double across = x * u + y * v, up = y * u - x * v;
                    if (Math.Abs(across - shift) > half + radius + 1) continue;
                    if (up < pitch * u / 2) low = Math.Max(low, up);
                    else high = Math.Min(high, up);
                }
                double min = Math.Max(0, low) + radius + Under + 0.45;
                double max = Math.Min(pitch * u, high) - radius - Over - 0.45;
                if (min <= max && h.LapAngle <= 180 && !outside)
                {
                    lift = (min + max) / 2;
                    return;
                }

                // Below the cut, put the highest corner below the whole cut symbol.
                double highest = Math.Max(Math.Abs(v) * span / 2 + 1.7, v * shift + Math.Abs(v) * half + u * Over);
                double lowest = Math.Min(-Math.Abs(v) * span / 2 - 1.7, v * shift - Math.Abs(v) * half - u * Under);
                lift = u > 0.65 ? -(view.BodyHeight - depth + radius + 2.6 + highest) / u
                    : -(view.Bar.A.Value / (2 * ratio) + 9 + Math.Abs(u) * (span / 2 + 2 * half + 2)) / Math.Abs(v);
                Left = Math.Max(span/2,half-shift)*u + lift*v + 6;
                Right = Math.Max(span/2,half+shift)*u - lift*v + 6;
                Extra = highest - lowest + 2.6;
            }

            internal void Draw(SpiralDrawing view, Paper paper, double top, EntityRef entity,
                               List<Primitive> steel, List<Primitive> dims, List<Primitive> texts)
            {
                Point2 At(double x, double y) => paper.P(view.Middle + x * u - y * v, top - depth + x * v + y * u);
                var corners = new[] { At(shift - half, lift - Under), At(shift + half, lift - Under),
                                      At(shift + half, lift + Over), At(shift - half, lift + Over) };
                dims.Add(new Polygon(entity, corners, null, DrawingRoles.Paper, null, FillPattern.Opaque));
                double direction = Math.Sign(lift);
                double limit = Math.Abs(lift) + 6 * 25.4 / 96;
                // Project the stroked chords onto each witness. Split the witness at
                // steel, including hidden returns, independently of the dash phase.
                var origin = At(0,0);
                double X(Point2 p) => ((p.X - origin.X) * u + (p.Y - origin.Y) * v) / paper.Mm;
                double Y(Point2 p) => ((p.Y - origin.Y) * u - (p.X - origin.X) * v) * direction / paper.Mm;
                void Clear(double x)
                {
                    var blocked = new List<(double Start, double End)>();
                    foreach (var line in steel.OfType<Polyline>().Where(l => l.Entity.Equals(entity)))
                    {
                        double r = line.Stroke.Width / 2 + 0.45;
                        for (int i = 1; i < line.Points.Count; i++)
                        {
                            Point2 a = line.Points[i-1], b = line.Points[i];
                            double left = X(a), right = X(b);
                            if (Math.Max(left,right) < x-r || Math.Min(left,right) > x+r) continue;
                            double ya = Y(a), yb = Y(b);
                            if (Math.Abs(right-left) > 1e-9)
                            {
                                double AtX(double t) => Y(a) + (Y(b)-Y(a)) * Math.Max(0, Math.Min(1,(t-left)/(right-left)));
                                ya = AtX(x-r);
                                yb = AtX(x+r);
                            }
                            blocked.Add((Math.Min(ya,yb)-r, Math.Max(ya,yb)+r));
                        }
                    }
                    double start = 0;
                    foreach (var band in blocked.OrderBy(b => b.Start))
                    {
                        if (band.Start >= limit || band.End <= start) continue;
                        if (band.Start - start > 0.8)
                            dims.Add(new Polyline(entity, new[] { At(x,start*direction), At(x,band.Start*direction) }, false, DetailParts.Leader));
                        start = Math.Max(start, band.End);
                    }
                    if (limit - start > 0.2)
                        dims.Add(new Polyline(entity, new[] { At(x,start*direction), At(x,limit*direction) }, false, DetailParts.Leader));
                }
                Clear(-span/2);
                Clear(span/2);
                dims.Add(new Dimension(entity, At(-span/2,0), At(span/2,0),
                    lift*paper.Mm, view.Lap, TextMm, SizeUnit.Paper, null, PileRoles.Annotation,
                    halo:false, textShift:shift*paper.Mm, witnesses:false));
                texts.Add(new Label(entity, At(shift,lift-3.65), note, NoteMm, SizeUnit.Paper,
                                    LabelAlignment.BottomCentre, Math.Atan2(v,u), PileRoles.Annotation));
            }
        }

        private sealed class SpiralDrawing
        {
            internal readonly ScheduleBar Bar;
            internal readonly StockHelix Helix;
            internal readonly LapDimension Dimension;
            internal readonly string Title, Lap, Rise;
            internal readonly bool Side, Compact;
            internal readonly DetailRows Labels;
            internal readonly double Width, Middle, BodyTop, BodyHeight, Height, PitchStart;

            internal SpiralDrawing(PileTypeSchedule type, DetailItem item, double ratio)
            {
                Labels = new DetailRows(LabelStepMm, type.Cages.Count);
                var zone = (SpiralZoneRow)item.Zone;
                var bars = Stretch(type, item);
                Bar = StockBar(bars);
                var scheduled = type.Zones.First(z => z.Table == PileTables.Spiral && z.Row == zone.Row);
                Title = DetailTitle(type, item);
                double lap = DetailsScene.Lap(type, item, bars);
                Helix = new StockHelix(Bar, lap);
                if (lap > 0) Lap = BarLabels.SpiralLap(lap, scheduled.SpiralLapInBars.Value);

                Width = SectionUnits.DetailsWidth(type, ratio);
                // The windings and diameter describe one scheduled bar. Keep these with
                // the steel and its dimensions, separate from the splice dimension.
                double drop = Helix.Rise / ratio;
                Rise = RiseWords(Helix);
                (Turns, RiseOffset, Short) = TurnNotes(Bar, drop);
                // Align all spiral axes in the column, including the shorter pitches.
                double shift = Math.Min(5.5, Math.Max(0, (Width - AngleWidth) / 2));
                Middle = Math.Min(Width / 2 + shift, Width - Bar.A.Value / (2 * ratio) - BRightMm - FigureRoom);
                PitchStart = Helix.Rise < Bar.B.Value ? double.NaN :
                    (Helix.PitchStart ?? (Helix.Rise - Bar.B.Value) / 2) / ratio;

                if (lap > 0)
                {
                    var next = bars.OrderByDescending(p => p.Bar.Length).SelectMany(p => Enumerable.Repeat(p.Bar, p.PerPile)).Skip(1).First();
                    double limit = Math.Max(lap, Helix.PerTurn * 400 / 360);
                    Cut = next.Length > limit;
                    Next = Math.Min(next.Length, limit);
                }

                List<(string Mark, string Text)> Lines(DetailItem part)
                {
                    // One note set covers repeated pitches in the same cage, even
                    // where a different pitch separates two matching zones.
                    var cuts = type.SpiralZones.Where(z => z.Bar == part.Zone.Bar && z.Pitch == ((SpiralZoneRow)part.Zone).Pitch)
                        .SelectMany(z => PileSections.SpiralBars(type, z))
                        .Where(p => !p.InCap && DetailItem.CageAt(type, p.To) == part.Cage(type)).ToList();
                    var lines = SpiralLines(type, cuts).ToList();
                    if (part.Cage(type) == 1)
                    {
                        var cap = Spirals(type, (SpiralZoneRow)part.Zone).Where(p => p.InCap).ToList();
                        foreach (var line in SpiralLines(type, cap))
                            lines.Add((line.Mark, "CAP " + line.Text));
                        cuts.AddRange(cap);
                    }
                    double room = Width - (item.Shared == null ? 0 : DetailRows.Column(type.Cages.Count));
                    foreach (string note in SpiralWinding.DetailLines(type, cuts, room))
                        lines.Add((null, note));
                    return lines;
                }

                foreach (var part in item.Parts)
                    foreach (var line in Lines(part))
                        Labels.Add(line.Mark, line.Text, item.Shared == null ? (int?)null : part.Cage(type));

                Side = item.SideNotes;
                Compact = item.Compact;
                double half = Bar.Bar / (2 * ratio);
                double over = Short ? Math.Max(SheetFont.PrintedMm(Rise), Turns.Max(NoteWidth)) / 2 - drop / 2 + 1 : 0;
                BodyTop = Math.Max(over, 5.6 + DiameterRoom(DiameterNotes(Bar, ratio)) + half);
                BodyHeight = drop + (Lap == null ? 0 : (Helix.Offset + (Next - lap) * Bar.B.Value / Helix.PerTurn) / ratio + LapGapMm);
                double foot = BodyTop + Math.Max(BodyHeight + half, drop + over);
                if (Lap != null)
                {
                    Dimension = new LapDimension(this, ratio);
                    Middle = Math.Max(Dimension.Left, Math.Min(Width - Dimension.Right, Middle));
                    foot += Dimension.Extra + (Cut ? 1.6 : 0);
                }
                if (double.IsNaN(PitchStart)) foot += LabelStepMm;
                if (Side) foot = Math.Max(foot, LabelStepMm + Labels.Depth);
                else foot += LabelSpace + Labels.Depth;
                Height = foot + CaptionSpace(Labels.Count) - (Compact ? 1 : 0);
            }

            internal double LabelSpace => Compact ? LabelStepMm : 6;
            internal readonly bool Short, Cut;
            internal readonly double Next, RiseOffset;
            internal readonly string[] Turns;
        }

        private static void DrawSpiral(SpiralDrawing view, Paper paper, double top, EntityRef pile,
                                       List<Primitive> lines, List<Primitive> dims, List<Primitive> texts, bool standalone)
        {
            ScheduleBar bar = view.Bar;
            double ratio = paper.Ratio, width = bar.Bar / ratio, w = bar.A.Value / ratio;
            double middle = view.Middle;
            double left = middle - w / 2, right = middle + w / 2;
            double bodyTop = top - view.BodyTop;
            double foot = top - view.Height + CaptionSpace(view.Labels.Count) - (view.Compact ? 1 : 0);
            if (!view.Side) foot += view.LabelSpace + view.Labels.Depth;
            var entity = new EntityRef(PileEntities.Bar, bar.Mark);
            void Centred(string text, double y)
                => texts.Add(new Label(entity, paper.P(middle, y), text, TextMm, SizeUnit.Paper,
                                       LabelAlignment.BottomCentre, 0, PileRoles.Annotation));

            double rise = view.Helix.Rise / ratio, lineX = left - view.RiseOffset;
            bool extend = standalone && view.Turns.Length > 1;
            var turns = extend ? new[] { StockWords(bar) } : view.Turns;
            if (extend) lineX = left - Math.Max(view.RiseOffset, 9 + (NoteWidth(CentrelineWords(bar)) - w) / 2);
            for (int i = 0; i < turns.Length; i++)
                texts.Add(new Label(entity, paper.P(lineX + (view.Short ? 5.6 : 4.9) + i * NoteStep, bodyTop - rise / 2), turns[i],
                                    NoteMm, SizeUnit.Paper, LabelAlignment.BottomCentre, Math.PI / 2, PileRoles.Annotation));
            double above = bodyTop + width / 2;
            Diameter(bar, paper, entity, middle, above + DiameterRoom(DiameterNotes(bar, ratio)), above, above, dims, texts, standalone && view.Short, standalone);
            if (!double.IsNaN(view.PitchStart))
            {
                double y = bodyTop - view.PitchStart;
                dims.Add(new Dimension(entity, paper.P(right, y), paper.P(right, y - bar.B.Value / ratio), BRightMm * paper.Mm,
                                       PitchWords(bar), TextMm, SizeUnit.Paper, null, PileRoles.Annotation, DimensionTextSide.Below));
            }
            else
            {
                Centred(PitchWords(bar), foot);
                foot += LabelStepMm;
            }
            double witness = view.Short || extend ? lineX + 2 : left;
            dims.Add(new Dimension(entity, paper.P(witness, bodyTop), paper.P(witness, bodyTop - rise),
                                   (lineX - witness) * paper.Mm, view.Rise, TextMm, SizeUnit.Paper, null, PileRoles.Annotation,
                                   textGap: rise < SheetFont.PrintedMm(view.Rise) + 3 ? 2.1 : 0));
            if (view.Short || extend)
                foreach (double y in new[] { bodyTop, bodyTop - rise })
                    dims.Add(new Polyline(entity, new[] { paper.P(left - 1.8, y), paper.P(left - 0.5, y) }, false, DetailParts.Leader));

            Point2 Piece(double from, double to, double shift)
            {
                Point2 end = default;
                foreach (var segment in view.Helix.Segments(from, to, shift, ratio))
                {
                    var stroke = new StrokeStyle(PileRoles.Spiral, segment.Front ? LineKind.Solid : LineKind.Dashed,
                                                 segment.Front ? width : width * Helix.BackShare, SizeUnit.Paper);
                    var points = segment.Points.Select(q => paper.P(middle + q.X / ratio, bodyTop - q.Y / ratio)).ToArray();
                    end = points.Last();
                    lines.Add(new Polyline(entity, points, false, stroke));
                }
                return end;
            }

            Piece(0, bar.Length, 0);
            if (view.Lap != null)
            {
                double start = bar.Length - view.Helix.Lap;
                var end = Piece(start, start + view.Next, view.Helix.Offset + LapGapMm * ratio);
                if (view.Cut)
                {
                    Point2 Mark(double dx, double dy) => new Point2(end.X + dx * paper.Mm, end.Y + dy * paper.Mm);
                    double reach = width / 2 + 1.6;
                    dims.Add(new Polyline(entity, new[] { Mark(0.2, reach), Mark(0, 0.75), Mark(-0.85, 0.4),
                        Mark(width / 2 + 0.65, -0.3), Mark(0, -0.75), Mark(-0.2, -reach) }, false, DetailParts.Leader));
                }
                view.Dimension.Draw(view, paper, bodyTop, entity, lines, dims, texts);
            }
            double baseline = view.Side ? top - LabelStepMm : top - view.Height + CaptionSpace(view.Labels.Count)
                - (view.Compact ? 1 : 0) + view.Labels.Depth;
            view.Labels.Draw(paper, pile, view.Side ? view.Width + GapMm : 0, baseline, texts);
        }

        // ---- the ring (s2:741-776) -----------------------------------------------------------------------------------------

        private static List<ScheduleBar> Rings(PileTypeSchedule type, DetailItem item)
        {
            if (item.Ring != null) return new List<ScheduleBar> { item.Ring };
            var zone = (RingZoneRow)item.Zone;
            var rings = type.Rings.Where(r => !r.Placement.InCap && r.Placement.Bar.Bar == zone.Bar
                && DetailItem.CageAt(type, r.At) == item.Cage(type)).Select(r => r.Placement.Bar).Distinct().ToList();
            // A short cage can have no ring centre of its own. Show zero of the
            // mark that runs through the cut, without borrowing another cage's count.
            if (rings.Count == 0)
                rings = type.Placements.Where(p => p.Role == BarRole.Ring && !p.InCap && p.Bar.Bar == zone.Bar
                    && p.From <= item.At && item.At <= p.To).Select(p => p.Bar).Distinct().ToList();
            if (rings.Count == 0)
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                    "The ring zone {0:g} to {1:g} mm has no {2:g} mm ring bar of its A and B at {3:g} mm in the schedule: its detail is not drawn.",
                    zone.From, zone.To, zone.Bar, item.At));
            return rings;
        }

        private sealed class RingDrawing
        {
            internal readonly ScheduleBar Bar;
            internal readonly string Title;
            internal readonly bool SameDiameter;
            internal readonly double Top;
            internal readonly DetailRows Labels;

            internal RingDrawing(PileTypeSchedule type, DetailItem item, double ratio)
            {
                Title = DetailTitle(type, item);
                Labels = new DetailRows(RingLineMm, type.Cages.Count);
                var rings = Rings(type, item.Parts.First());
                Bar = Widest(rings);
                SameDiameter = Alike(rings);
                Top = 5.6 + DiameterRoom(DiameterNotes(Bar, ratio)) + (Bar.B > 0 ? LapPast(type, Bar, ratio) : 0);
                foreach (var part in item.Parts)
                {
                    int cage = part.Cage(type);
                    int? column = item.Shared == null ? (int?)null : cage;
                    foreach (var mark in Rings(type, part))
                    {
                        int count = type.Rings.Count(r => !r.Placement.InCap && r.Mark == mark.Mark && DetailItem.CageAt(type, r.At) == cage);
                        if (count == 0) continue;
                        if (count < mark.PerPile && type.Cages.Count > 1)
                            Labels.Add(mark.Mark, Whole(count) + " OF " + Whole(mark.PerPile) + " IN PILE", column);
                        foreach (string line in RingLines(type, mark, SameDiameter, count, cage, ratio))
                            Labels.Add(mark.Mark, line, column);
                    }
                    if (cage == 1 && (part.Ring == null || part.Ring == Rings(type, new DetailItem(part.Kind, part.Zone, part.At)).First()))
                        foreach (var cap in type.Placements.Where(p => p.Role == BarRole.Ring && p.InCap && p.Row == part.Zone.Row))
                            Labels.Add(cap.Bar.Mark, "CAP " + RingLine(type, cap.Bar, SameDiameter), column);
                }
            }
        }

        // The ring drawn: the first of the widest.
        private static ScheduleBar Widest(List<ScheduleBar> rings) => rings.OrderByDescending(b => b.A.Value).First();

        // Whether every ring of a detail has the same A, which its dimension then writes in place of the lines.
        private static bool Alike(List<ScheduleBar> rings) => rings.All(b => b.A.Value == rings[0].A.Value);

        // A mark's line under the ring.
        private static string RingLine(PileTypeSchedule type, ScheduleBar mark, bool alike, int? count = null, int? cage = null)
            => BarLabels.Of(mark.Mark, (count ?? mark.PerPile).ToString(CultureInfo.InvariantCulture) + " " + BarLabels.Bar(mark.Bar, type.ShapeReference)
                                       + (cage.HasValue ? BarLabels.RingSpacing(type, mark.Mark, cage.Value) : "")
                                       + (alike ? "" : " \u00B7 A = " + Whole(mark.A.Value)), mark.Length);

        // Keep the mark, cage count and first spacing together. Break only
        // between complete spacings, before extending the view for longer text.
        private static IEnumerable<string> RingLines(PileTypeSchedule type, ScheduleBar mark, bool alike, int? count, int cage, double ratio)
        {
            string words = RingLine(type, mark, alike, count, cage);
            double room = mark.A.Value / ratio + 20;
            while (TextWidth(words, TextMm) > room)
            {
                int split = words.IndexOf(", @", StringComparison.Ordinal);
                if (split < 0) break;
                int next;
                while ((next = words.IndexOf(", @", split + 1, StringComparison.Ordinal)) >= 0 &&
                       TextWidth(words.Substring(0, next + 1), TextMm) <= room)
                    split = next;
                yield return words.Substring(0, split + 1);
                words = words.Substring(split + 2);
            }
            yield return words;
        }

        // The details' text width, mm of paper: Segoe UI's own advances rounded up, in thousandths of an em. DetailParts.Width, one
        // width for every character, gives these digits, points and spaces a third more, and the box that much wider cost sheet 3
        // piles it had room for (#1976).
        private static double TextWidth(string text, double size)
            => size / Label.CapHeightPerEm / 1000 * text.Sum(c => c >= '0' && c <= '9' ? 540
                : c == ' ' ? 275 : c == '\u00B7' || c == ',' || c == ':' ? 218 : c == '(' || c == ')' ? 303 : c == '=' ? 685
                : c == '\u2013' ? 501 : c == 'I' ? 267 : c == 'L' ? 472 : c == 'A' ? 646 : c == 'm' ? 862 : c == 'W' ? 935
                : c == '@' ? 950 : c == 'P' ? 561 : c == 'S' ? 532 : c == 'D' ? 702 : c == 'R' ? 599 : c == 'N' ? 749 : c == 'H' ? 710
                : c == 'O' ? 754 : c == 'T' ? 524 : c == 'E' ? 506 : c == 'C' ? 620 : c == 'G' ? 700
                : c == 'B' ? 574 : c == 'M' ? 898 : c == '°' ? 401 : c == '.' ? 218 : 750);

        /// <summary>
        /// What the type's details take compact, mm of paper: the widest helix or ring, a ring with what its lap's dimension moves
        /// it by; and the widest title or line of words. 0 for a type with neither.
        /// </summary>
        internal static (double Body, double Words, double Ring) Widths(PileTypeSchedule type, double ratio)
            => Measurements.GetOrCreateValue(type).GetOrAdd(ratio, r => MeasureWidths(type, r));

        // Every candidate at a given scale uses the same immutable schedule and text widths.
        private sealed class WidthCache : ConcurrentDictionary<double, (double Body, double Words, double Ring)> { }
        private static readonly ConditionalWeakTable<PileTypeSchedule, WidthCache> Measurements = new ConditionalWeakTable<PileTypeSchedule, WidthCache>();

        private static (double Body, double Words, double Ring) MeasureWidths(PileTypeSchedule type, double ratio)
        {
            double body = type.Bars.Where(b => b.Role != BarRole.Longitudinal && b.A.HasValue).Select(b => b.A.Value / ratio).DefaultIfEmpty(0).Max(), words = 0;
            double ringWidth = 0;
            foreach (List<ScheduleBar> rings in type.Bars.Where(b => b.Role == BarRole.Ring && b.A.HasValue && b.B.HasValue).GroupBy(b => b.Bar).Select(g => g.ToList()))
            {
                ScheduleBar ring = Widest(rings);
                double centre = RingCentre(ring, ratio, "RING · CAGE 01");
                ringWidth = Math.Max(ringWidth, centre + ring.A.Value / (2 * ratio) + LapOutMm + 7.3);
                body = Math.Max(body, RingShift(ring, ratio) + ring.A.Value / ratio);
                words = rings.SelectMany(b => Enumerable.Range(1, Math.Max(1, type.Cages.Count)).SelectMany(c => RingLines(type, b, Alike(rings), null, c, ratio))).Concat(new[] { LapNote(ring) ?? "" })
                             .Select(line => TextWidth(line, TextMm)).Concat(new[] { words, TextWidth("RING · CAGE 01", TitleMm) }).Max();
            }
            ringWidth = Math.Max(ringWidth, words);
            foreach (List<BarPlacement> bars in type.SpiralZones.Select(z => PileSections.SpiralBars(type, z).ToList()).Where(bars => bars.Count > 0))
            {
                var bar = StockBar(bars);
                if (!bar.A.HasValue || !bar.B.HasValue) continue;
                double drop = new StockHelix(bar, 0).Rise / ratio;
                var turns = TurnNotes(bar, drop);
                // A short figure extends beyond the ticks and needs another 1.6 mm beside them.
                double offset = turns.Offset + (turns.Short ? 1.6 : 0);
                words = Math.Max(words, bar.A.Value / ratio + offset + BRightMm + 2 * FigureRoom);
                words = Math.Max(words, TextWidth(CentrelineWords(bar), TextMm));
                words = Math.Max(words, AngleWidth);
                if (bars.Sum(p => p.PerPile) > 1)
                {
                    var lap = type.Zones.First(z => z.Table == PileTables.Spiral && z.Row == bars[0].Row).SpiralLap ?? 0;
                    var helix = new StockHelix(bar, lap);
                    double span = Math.Sqrt(Math.Pow((bar.A.Value-bar.Bar)*Math.Sin(Math.PI*lap/helix.PerTurn),2)
                                            + helix.LapRise*helix.LapRise) / ratio;
                    double text = NoteWidth(LapGeometry(helix)) + 1.3;
                    if (lap > 0 && span < text + 3)
                        words = Math.Max(words, text + span / 2 + bar.A.Value / (2*ratio) + offset + 15);
                }
                words = SpiralLines(type, bars).Select(line => DetailParts.Width(line.Text))
                            .Concat(new[] { words, TextWidth("SPIRAL · CAGE 01", TitleMm) }).Max();
            }
            if (type.Cages.Count > 1)
            {
                words = Math.Max(words, TextWidth("SPIRAL · CAGES 01–02", TitleMm));
                foreach (var bar in type.Bars.Where(b => b.Role != BarRole.Longitudinal))
                    words = Math.Max(words, DetailRows.Column(type.Cages.Count) + TextWidth(RingLine(type, bar, true), TextMm));
            }
            return (body, words, ringWidth);
        }

        // Include each mark, any lap warning and the two caption lines.
        private static (double Height, double Top, double Bottom) RingSize(PileTypeSchedule type, RingDrawing rings, double ratio)
        {
            ScheduleBar ring = rings.Bar;
            double top = rings.Top;
            double bottom = RingLabelUnder(type, ring, ratio) + rings.Labels.Depth + (LapNote(ring) == null ? 0 : RingLineMm) + CaptionSpace(rings.Labels.Count);
            return (top + ring.A.Value / ratio + bottom, top, bottom);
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

        private static double RingCentre(ScheduleBar ring, double ratio, string title)
            => Math.Max(RingShift(ring, ratio) + ring.A.Value / (2 * ratio), TextWidth(title, TitleMm) / 2);

        private static double DrawRing(PileTypeSchedule type, RingDrawing rings, Paper paper, double top,
                                       List<Primitive> lines, List<Primitive> dims, List<Primitive> texts, bool standalone)
        {
            ScheduleBar ring = rings.Bar;
            double a = ring.A.Value;
            double r = a / 2 / paper.Ratio;                                                 // mm of paper
            double cy = top - rings.Top - r;
            double left = RingCentre(ring, paper.Ratio, rings.Title) - r;
            Point2 centre = paper.P(left + r, cy);
            var entity = new EntityRef(PileEntities.Bar, ring.Mark);
            double width = Math.Max(RingWidthMm, ring.Bar / paper.Ratio);
            var stroke = new StrokeStyle(PileRoles.Ring, LineKind.Solid, width, SizeUnit.Paper, flatEnds: true);
            double half = Math.PI * LapShare(ring);
            double outer = r - width / 2;
            if (half > 0)
            {
                // Clockwise from the upper end. Ease between concentric layers only
                // in the free part of the upper left quadrant, with tangent joins.
                double ease = Math.Min(Math.PI / 2, Math.PI - half);
                var points = new List<Point2>();
                void Run(double start, double stop, double from, double to)
                {
                    int count = (int)Math.Ceiling((start - stop) / 0.02);
                    for (int i = points.Count == 0 ? 0 : 1; i <= count; i++)
                    {
                        double t = (double)i / count, angle = start + t * (stop - start);
                        double radius = from + (to - from) * t * t * (3 - 2 * t);
                        points.Add(paper.P(left + r + radius * Math.Cos(angle), cy + radius * Math.Sin(angle)));
                    }
                }
                double inner = outer - Math.Min(width + LapGapMm, outer * 0.8);
                Run(half, -Math.PI, outer, outer);
                Run(-Math.PI, -Math.PI - ease, outer, inner);
                Run(-Math.PI - ease, -FullTurn - half, inner, inner);
                lines.Add(new Polyline(entity, points, false, stroke));
                dims.Add(new ArcDimension(entity, centre, r * paper.Mm, -half, 2 * half, LapOutMm * paper.Mm,
                                          LapWords(type, ring), TextMm, SizeUnit.Paper, PileRoles.Annotation));
            }
            else lines.Add(new Arc(entity, centre, outer * paper.Mm, 0, FullTurn, stroke));

            double clear = cy + r + (half > 0 ? LapPast(type, ring, paper.Ratio) : 0);
            Diameter(ring, paper, entity, left + r, clear + DiameterRoom(DiameterNotes(ring, paper.Ratio)),
                     half > Math.PI / 2 ? clear : cy + r * 0.24, clear, dims, texts, standalone: standalone);

            // s2:771-773, decision 4: a label a mark under the ring. The spacing stays on the elevation (#1976).
            double y = cy - r - RingLabelUnder(type, ring, paper.Ratio);
            rings.Labels.Draw(paper, new EntityRef(PileEntities.Type, type.Mark), 0, y, texts);
            if (LapNote(ring) != null)
                texts.Add(new Label(entity, paper.P(0, y - rings.Labels.Depth - RingLineMm), LapNote(ring), TextMm, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, PileRoles.Annotation));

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

            // A point given in mm of paper from its column's left, in the scene's metres.
            internal Point2 P(double x, double y) => new Point2((_left + x) * Mm, y * Mm);
        }
    }
}
