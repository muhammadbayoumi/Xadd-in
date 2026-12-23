"""usage: python -P patch.py <export of main>. The ring options of #1744, #1746 and #1459, in a copy; never the product's repository.
RXDETAIL: A one detail with a line for each mark, B a detail for each mark. RXSPACE: C the drawn spacing, whole mm, and the last short
gap; D equally spaced, at most the typed; E the gaps counted. RXMERGE=1: identical rings and spirals take the first one's mark.
None set: today's sheet, but with no comma in a length (settled on #1560, F)."""
import pathlib, sys
R = pathlib.Path(sys.argv[1]) / 'modules/rebarx/mbi.rebarx.ui/Drawing'
def edit(f, pairs):
    p = R/f; s = p.read_text(encoding='utf-8-sig')
    for a, b in pairs:
        assert s.count(a) == 1, (f, s.count(a), a[:90]); s = s.replace(a, b)
    p.write_text(s, encoding='utf-8')
(R/'RingForms.cs').write_text('''using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    internal static class RingForms
    {
        internal static readonly string Detail = Environment.GetEnvironmentVariable("RXDETAIL"), Space = Environment.GetEnvironmentVariable("RXSPACE");
        private static readonly bool Merge = Environment.GetEnvironmentVariable("RXMERGE") == "1";
        internal const double StepMm = 5;

        internal static string Mark(PileTypeSchedule type, string mark)
        {
            if (!Merge) return mark;
            ScheduleBar me = type.Bars.First(b => b.Mark == mark);
            return type.Bars.First(b => b.Role == me.Role && b.Bar == me.Bar && b.A == me.A && b.B == me.B && b.Length == me.Length).Mark;
        }

        internal static IReadOnlyList<string> Marks(PileTypeSchedule type, IReadOnlyList<string> marks) => marks.Select(m => Mark(type, m)).Distinct().ToList();

        // The words after a zone's count and bar: its rings' spacing.
        internal static string Spacing(PileTypeSchedule type, RingZoneRow zone, IReadOnlyList<string> marks)
        {
            string N(double x, string f) => x.ToString(f, CultureInfo.InvariantCulture);
            string typed = " @" + N(zone.Spacing, "g");
            double[] at = type.Rings.Where(r => marks.Contains(r.Mark)).Select(r => r.At).OrderBy(x => x).ToArray();
            if (Space == null || at.Length < 2) return typed;
            double[] gaps = at.Skip(1).Zip(at, (b, a) => b - a).ToArray();
            double first = gaps[0], last = gaps[gaps.Length - 1];
            bool shorter = first - last > 0.5;
            bool even = !shorter && zone.Spacing - first > 0.5;
            if (Space == "D") return even ? " EQUALLY SPACED, MAX. " + N(zone.Spacing, "0") : shorter ? typed + " MAX." : typed;
            if (Space == "E") return " (" + (gaps.Length - (shorter ? 1 : 0)) + " SPACES @" + N(first, "0.#") + (shorter ? " + " + N(last, "0.#") : "") + ")";
            return " @" + N(first, "0") + (shorter ? ", LAST " + N(last, "0") : "");
        }

        internal static List<ScheduleBar> Group(PileTypeSchedule type, ScheduleBar ring)
            => Detail == "A" ? type.Bars.Where(b => b.Role == BarRole.Ring && b.Bar == ring.Bar).ToList() : new List<ScheduleBar> { ring };

        internal static int Lines(PileTypeSchedule type, ScheduleBar ring) => Marks(type, Group(type, ring).Select(b => b.Mark).ToList()).Count;

        internal static IReadOnlyList<IReadOnlyList<DetailItem>> Assigned(PileTypeSchedule type, IReadOnlyList<SectionCut> cuts)
        {
            List<List<DetailItem>> rows = RebarXSheet2.Assign(cuts).Select(r => r.ToList()).ToList();
            if (Detail == "A")
            {
                var sizes = new HashSet<double>();
                foreach (List<DetailItem> row in rows) row.RemoveAll(i => i.Kind == DetailKind.Ring && !sizes.Add(((RingZoneRow)i.Zone).Bar));
            }
            if (Detail == "B")
            {
                foreach (List<DetailItem> row in rows) row.RemoveAll(i => i.Kind == DetailKind.Ring);
                var done = new HashSet<string>();
                foreach (ScheduleBar ring in type.Bars.Where(b => b.Role == BarRole.Ring))
                {
                    if (!done.Add(Mark(type, ring.Mark))) continue;
                    CageRing[] mine = type.Rings.Where(r => r.Mark == ring.Mark).ToArray();
                    RingZoneRow zone = type.RingZones.First(z => type.Zones.First(c => c.Table == PileTables.Rings && c.Row == z.Row).Marks.Contains(ring.Mark));
                    int free = rows.FindIndex(r => r.Count == 0);
                    rows[free < 0 ? rows.Count - 1 : free].Add(new DetailItem(DetailKind.Ring, zone, mine[mine.Length / 2].At));
                }
            }
            return rows.Select(r => (IReadOnlyList<DetailItem>)r).ToList();
        }
    }
}
''', encoding='utf-8')
edit('BarLabels.cs', [('ToString("#,0", CultureInfo.InvariantCulture)', 'ToString("0", CultureInfo.InvariantCulture)')])
edit('RebarXSheet2.cs', [('details = Assign(cuts);', 'details = RingForms.Assigned(type, cuts);')])
edit('ElevationScene.cs', [
 ('new[] { BarLabels.Of(marks, count, zone.Bar, type.ShapeReference, zone.Spacing, null) }',
  'new[] { BarLabels.Of(RingForms.Marks(type, marks), count.ToString() + " " + BarLabels.Bar(zone.Bar, type.ShapeReference) + RingForms.Spacing(type, zone, marks), null) }'),
])
edit('DetailsScene.cs', [
 ('ToString("#,0", CultureInfo.InvariantCulture)', 'ToString("0", CultureInfo.InvariantCulture)'),
 (': RingHeight(Ring(type, (RingZoneRow)item.Zone, item.At), ratio);', ': RingHeight(Ring(type, (RingZoneRow)item.Zone, item.At), ratio) + (RingForms.Lines(type, Ring(type, (RingZoneRow)item.Zone, item.At)) - 1) * RingForms.StepMm;'),
 ('            ScheduleBar ring = Ring(type, zone, at);\n', '''            ScheduleBar ring = Ring(type, zone, at);
            List<ScheduleBar> group = RingForms.Group(type, ring);
            if (group.Count > 1) ring = group.OrderByDescending(g => g.A).First();
            List<IGrouping<string, ScheduleBar>> marks = group.GroupBy(g => RingForms.Mark(type, g.Mark)).ToList();
            bool sameA = group.All(g => g.A == ring.A);
'''),
 ('"RING " + BarLabels.Number(ring.Mark)', '"RING " + string.Join(", ", marks.Select(g => BarLabels.Number(g.Key)))'),
 ('"A = " + Thousands(a), TextMm, SizeUnit.Paper, null,\n                                   PileRoles.Annotation, DimensionTextSide.Above));\n\n            // s2:771', '(sameA ? "A = " + Thousands(a) : "A"), TextMm, SizeUnit.Paper, null,\n                                   PileRoles.Annotation, DimensionTextSide.Above));\n\n            // s2:771'),
 ('''            string words = BarLabels.Of(ring.Mark, ring.PerPile.ToString(CultureInfo.InvariantCulture) + " " + BarLabels.Bar(bar, type.ShapeReference)
                                                   + " @" + zone.Spacing.ToString("g", CultureInfo.InvariantCulture), ring.Length);
            texts.Add(new Label(entity, paper.P(0, cy - r - RingLabelUnderMm), words, TextMm, SizeUnit.Paper, LabelAlignment.BottomLeft, 0,
                                PileRoles.Annotation));
            return RingHeight(ring, paper.Ratio);''', '''            // The spacing is the elevation's to say where a detail draws a mark and not a zone.
            string spacing = RingForms.Detail != null ? "" : RingForms.Spacing(type, zone, type.Zones.First(z => z.Table == PileTables.Rings && z.Row == zone.Row).Marks);
            for (int i = 0; i < marks.Count; i++)
            {
                ScheduleBar one = marks[i].First();
                int count = RingForms.Detail == "B" ? type.Bars.Where(g => g.Role == BarRole.Ring && RingForms.Mark(type, g.Mark) == marks[i].Key).Sum(g => g.PerPile) : marks[i].Sum(g => g.PerPile);
                string words = BarLabels.Of(marks[i].Key, count + " " + BarLabels.Bar(bar, type.ShapeReference) + spacing + (sameA ? "" : " \\u00B7 A = " + Thousands(one.A.Value)), one.Length);
                texts.Add(new Label(entity, paper.P(0, cy - r - RingLabelUnderMm - i * RingForms.StepMm), words, TextMm, SizeUnit.Paper, LabelAlignment.BottomLeft, 0,
                                    PileRoles.Annotation));
            }
            return RingHeight(ring, paper.Ratio) + (marks.Count - 1) * RingForms.StepMm;'''),
])
