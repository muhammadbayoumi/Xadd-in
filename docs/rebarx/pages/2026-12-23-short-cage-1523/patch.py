"""Adds #1523's options to an exported copy of main. RXSHAFT: T (today, unset), A (broken shaft), B (whole, at the elevation's
scale), C (words only). RXTOES: the type's toes and their piles, "-13.5=S1-1 TO S1-12;...". RXMANY: D (a range), E (the deepest),
F (a table by toe). usage: python -P patch.py <export>. The product's repository is never touched."""
import pathlib,sys
R=pathlib.Path(sys.argv[1])/'modules/rebarx/mbi.rebarx.ui/Drawing'
def edit(f,pairs):
    p=R/f; s=p.read_text(encoding='utf-8')
    for a,b in pairs:
        assert s.count(a)==1,(f,s.count(a),a[:90]); s=s.replace(a,b)
    p.write_text(s,encoding='utf-8')
edit('RebarXSheet2.cs',[
 ('            return Room / (1 + above / type.Row.CageLength);','''            // B: the shaft shares the room at the elevation's own scale. A: a fixed band under the cage for the broken shaft.
            if (Shaft.Opt == "B") return Room / (1 + (above + Shaft.Deepest(type)) / type.Row.CageLength);
            return (Room - (Shaft.Opt == "A" ? Shaft.BandMm : 0)) / (1 + above / type.Row.CageLength);'''),
 ('=> RoomTop + Room - CageHeight(type);','=> RoomTop + Room - Shaft.UnderFootMm(type) - CageHeight(type);'),
])
edit('ElevationScene.cs',[
 ('Place(0, length + NameUnderFootMm * paperRatio.Value / exaggeration)','Place(0, length + (Shaft.UnderFootMm(type) + NameUnderFootMm + Shaft.NameLowerMm) * paperRatio.Value / exaggeration)'),
 ('            if (marks.Count > 0) layers.Add(new Layer("section-cut"','''            string log = Environment.GetEnvironmentVariable("RXLOG");
            if (paperRatio.HasValue && log != null)
                System.IO.File.WriteAllText(log, FormattableString.Invariant($"{type.Row.CageLength} {RebarXSheet2.CageHeight(type)} {Shaft.Deepest(type)}"));
            if (paperRatio.HasValue && Shaft.Opt != "T")
                Shaft.Draw(layers, texts, pile, type, paperRatio.Value, paperRatio.Value / exaggeration);
            if (marks.Count > 0) layers.Add(new Layer("section-cut"'''),
])
(R/'Shaft.cs').write_text('''using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>#1523's options, for its page only.</summary>
    internal static class Shaft
    {
        internal const double BandMm = 44;                       // mm of paper: A's broken shaft, the page's own
        private const double T = 3.5;                            // mm: the callouts' text
        internal static string Opt => Environment.GetEnvironmentVariable("RXSHAFT") ?? "T";
        private static string Many => Environment.GetEnvironmentVariable("RXMANY") ?? "D";
        private static List<(double Toe, string Piles)> Toes => (Environment.GetEnvironmentVariable("RXTOES") ?? "").Split(';')
            .Select(p => p.Split('=')).Select(p => (double.Parse(p[0], CultureInfo.InvariantCulture), p[1])).OrderByDescending(p => p.Item1).ToList();

        /// <summary>The shaft below the cage, mm, by the core's own PileLevels.</summary>
        private static double Gap(PileTypeSchedule type, double toe) => Math.Round(PileLevels.Of(type.CutOff.Value, toe, type.Row.CageLength, 0, null).GapBelowCage);
        internal static double Deepest(PileTypeSchedule type) => Toes.Max(t => Gap(type, t.Toe));
        internal static double UnderFootMm(PileTypeSchedule type) => Opt == "A" ? BandMm : Opt == "B" ? Deepest(type) * RebarXSheet2.CageHeight(type) / type.Row.CageLength : 0;
        internal static double NameLowerMm => Opt == "C" ? 0 : -3;

        private static string M(double level) => level.ToString("0.000", CultureInfo.InvariantCulture).Replace('-', (char)0x2212);
        private static string N(double mm) => mm.ToString("0", CultureInfo.InvariantCulture);

        internal static void Draw(List<Layer> layers, List<Primitive> texts, EntityRef pile, PileTypeSchedule type, double across, double down)
        {
            double r = type.Row.Diameter / 2, foot = type.Row.CageLength, under = UnderFootMm(type) * down, end = foot + under;
            Point2 At(double x, double y) => new Point2(x / 1000, -y / 1000);
            var thin = new StrokeStyle(PileRoles.Annotation, LineKind.Solid, 0.25, SizeUnit.Paper);
            void Say(double x, double y, string words, LabelAlignment a) => texts.Add(new Label(pile, At(x, y), words, T, SizeUnit.Paper, a, 0, PileRoles.Annotation));
            void Rule(double x1, double y1, double x2, double y2) => texts.Add(new Polyline(pile, new[] { At(x1, y1), At(x2, y2) }, false, thin));
            var toes = Toes;
            string many = toes.Count > 1 ? Many : "";
            double top = toes[0].Toe, low = toes[toes.Count - 1].Toe;
            string toe = "TOE " + (many == "D" ? M(top) + " TO " + M(low) : many == "F" ? "VARIES, SEE TABLE" : M(low));
            string bare = "UNREINFORCED " + (many == "D" ? N(Gap(type, top)) + " TO " + N(Gap(type, low)) : many == "F" ? "BELOW CAGE" : (many == "E" ? "MAX. " : "") + N(Gap(type, low)));
            if (Opt == "C")
            {
                Say(r + 4 * across, foot - 13 * down, "CAGE BOTTOM " + M(type.CutOff.Value - foot / 1000), LabelAlignment.MiddleLeft);
                Say(r + 4 * across, foot - 6.5 * down, bare + " BELOW", LabelAlignment.MiddleLeft);
                Say(r + 4 * across, foot, "PILE " + toe, LabelAlignment.MiddleLeft);
                return;
            }
            // The concrete below the cage: whole in B, in two pieces with a zigzag between them in A.
            var body = new List<Primitive>();
            void Piece(Point2[] corners) => body.Add(new Polygon(pile, corners, null, PileRoles.Concrete, null));
            void Edge(params Point2[] path) => body.Add(new Polyline(pile, path, false, PileStrokes.Concrete));
            if (Opt == "B")
            {
                Piece(new[] { At(-r, foot), At(r, foot), At(r, end), At(-r, end) });
                Edge(At(-r, foot), At(-r, end), At(r, end), At(r, foot));
            }
            else
            {
                double mid = foot + under / 2, half = 1.5 * down, z = 3 * across, zd = 3 * down;
                Point2[] Zig(double y) => new[] { At(-r, y), At(-z, y), At(-z / 2, y - zd), At(z / 2, y + zd), At(z, y), At(r, y) };
                Point2[] a = Zig(mid - half), b = Zig(mid + half);
                Piece(new[] { At(-r, foot), At(r, foot) }.Concat(a.Reverse()).ToArray());
                Piece(b.Concat(new[] { At(r, end), At(-r, end) }).ToArray());
                Edge(At(-r, foot), At(-r, mid - half)); Edge(At(r, foot), At(r, mid - half));
                Edge(At(-r, mid + half), At(-r, end), At(r, end), At(r, mid + half));
                Edge(a); Edge(b);
            }
            layers.Add(new Layer("shaft", PileRoles.Concrete, body, 0));

            // Levels on the left, each a mark on its line; the cage's foot keeps its depth beside it.
            foreach (var level in new[] { (Y: foot, Words: "CAGE BOTTOM " + M(type.CutOff.Value - foot / 1000), Lower: 5.0), (Y: end, Words: toe, Lower: -5.2) })
            {
                double x = -r - 14 * across;
                Rule(-r - 16.5 * across, level.Y, level.Y == end ? -r : -r - 11.5 * across, level.Y);
                texts.Add(new Polygon(pile, new[] { At(x, level.Y), At(x - 1.3 * across, level.Y - 2.2 * down), At(x + 1.3 * across, level.Y - 2.2 * down) }, null, PileRoles.Annotation, null));
                Say(-r - 8 * across, level.Y + level.Lower * down, level.Words, LabelAlignment.MiddleRight);
            }

            // The shaft's length on the right.
            double line = r + 6 * across;
            Rule(r + 1 * across, foot, line + 2 * across, foot); Rule(r + 1 * across, end, line + 2 * across, end); Rule(line, foot, line, end);
            foreach (double y in new[] { foot, end }) Rule(line - 1.2 * across, y + 1.2 * down, line + 1.2 * across, y - 1.2 * down);
            if (many != "F") { Say(line + 4 * across, foot + under / 2, bare, LabelAlignment.MiddleLeft); return; }
            double left = line + 4 * across, y0 = foot + under / 2 - (toes.Count + 1) * 3 * down;
            Say(left, y0, bare, LabelAlignment.MiddleLeft);
            for (int i = 0; i < toes.Count; i++)
                Say(left, y0 + (i + 1) * 6 * down, "TOE " + M(toes[i].Toe) + ": " + toes[i].Piles, LabelAlignment.MiddleLeft);
        }
    }
}
''',encoding='utf-8')
