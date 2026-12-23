"""Adds #1735's options to an exported copy of main, behind the environment variable RXOPT: T (today, unset), A, B, C, D (an arrow on main bars, dots on the rest).
usage: python -P patch.py <export>. The product's repository is never touched."""
import pathlib,sys
R=pathlib.Path(sys.argv[1])/'modules/rebarx/mbi.rebarx.ui/Drawing'
def edit(f,pairs):
    p=R/f; s=p.read_text(encoding='utf-8')
    for a,b in pairs:
        assert s.count(a)==1,(f,s.count(a),a[:90]); s=s.replace(a,b)
    p.write_text(s,encoding='utf-8')
# #1734's brackets, in every option and in today's form.
edit('BarLabels.cs',[('var parts = new List<string> { string.Join(", ", numbers) };','var parts = new List<string> { "(" + string.Join(", ", numbers) + ")" };')])
edit('ElevationScene.cs',[
 ('            return Placed(callouts, type.Row.Diameter / 2, cuts,','''            string opt = Opt;
            // For the log: the rings' levels, and those at which a drawn turn reaches the right edge.
            RingsAt = type.Rings.Select(r => r.At).ToArray();
            TurnsAt = stretches.SelectMany(s => Enumerable.Range(0, Halves(s)).Where(k => k % 2 == 0).Select(k => s.From + (k + 1) * s.B.Value / 2)).ToArray();
            if (opt != "T")
            {
                // The rings' levels, and the levels at which the drawn turns reach the right edge and the left one.
                double[] ringsAt = type.Rings.Select(r => r.At).ToArray();
                var rights = new List<double>(); var lefts = new List<double>();
                foreach (ScheduleBar s in stretches)
                    for (int k = 0; k < Halves(s); k++) (k % 2 == 0 ? rights : lefts).Add(s.From + (k + 1) * s.B.Value / 2);
                double Off(double at, IEnumerable<double> from) => from.Select(f => Math.Abs(f - at)).DefaultIfEmpty(double.MaxValue).Min();
                (double, double, double)[] Keep((double First, double Last, double X)[] all, Func<double, bool> good)
                {
                    var kept = all.Where(p => good(p.First)).ToArray();
                    return kept.Length > 0 ? kept : all;
                }
                foreach (Callout c in callouts)
                {
                    if (c.Kind == 'M' || c.Kind == 'L')
                        c.Places = c.Places.SelectMany(p => { var at = lefts.Where(l => l >= p.First && l <= p.Last).Select(l => (l, l, p.X)).ToArray();
                                                              return at.Length > 0 ? Keep(at, l => Off(l, ringsAt) >= 5 * down) : new[] { p }; }).ToArray();
                    if (c.Kind == 'S') c.Places = Keep(c.Places, a => Off(a, ringsAt) >= 4 * down);
                    if (c.Kind == 'R') c.Places = Keep(c.Places, a => Off(a, rights) >= 0.25 * 100);
                }
                if (opt == "C") callouts.RemoveAll(c => c.Kind == 'M' || c.Kind == 'L');
            }
            return Placed(callouts, type.Row.Diameter / 2, cuts,'''),
 ("p == 0 ? (bar.From + bar.To) / 2 : bar.From + 0.3 * (bar.To - bar.From)));","p == 0 ? (bar.From + bar.To) / 2 : bar.From + 0.3 * (bar.To - bar.From)) { Kind = 'M' });"),
 ("places.ToArray(), (stretch.From + stretch.To) / 2));","places.ToArray(), (stretch.From + stretch.To) / 2) { Kind = 'S', From = stretch.From, To = stretch.To });"),
 ("(ring.At, ring.At, ring.Diameter / 2)).ToArray(), (zone.From + zone.To) / 2));","(ring.At, ring.At, ring.Diameter / 2)).ToArray(), (zone.From + zone.To) / 2) { Kind = 'R', From = zone.From, To = zone.To });"),
 ("new[] { (lap.From, lap.To, inside / 2) }, (lap.From + lap.To) / 2));","new[] { (lap.From, lap.To, inside / 2) }, (lap.From + lap.To) / 2) { Kind = 'L' });"),
 ('text = face + (CutBandMm + CalloutTextInMm) * across;','text = face + (CutBandMm + CalloutTextInMm) * across;'),
 ('''                primitives.Add(new Marker(callout.Entity, Place(dotX, dotAt), MarkerKind.Dot, DotMm, SizeUnit.Paper, PileRoles.Annotation));
                primitives.Add(new Polyline(callout.Entity, dotAt == textAt
''','''                Ends(primitives, callout, dotX, dotAt, face, across, down, leader);
                primitives.Add(new Polyline(callout.Entity, dotAt == textAt
'''),
 ('''        /// <summary>
        /// A callout before it is placed''','''        private static double[] RingsAt, TurnsAt;
        internal static string Opt => Environment.GetEnvironmentVariable("RXOPT") ?? "T";

        // An arrowhead on paper, its tip at (x, at), pointing along (ux, uy): uy is down. A fill prints at 35 %, so it is laid on itself.
        internal static void Arrow(List<Primitive> to, EntityRef e, Func<double, double, Point2> place, double x, double at, double ux, double uy,
                                   double across, double down, double length)
        {
            double w = length * 0.2;
            var points = new[] { place(x, at), place(x - (ux * length - uy * w) * across, at - (uy * length + ux * w) * down),
                                 place(x - (ux * length + uy * w) * across, at - (uy * length - ux * w) * down) };
            for (int i = 0; i < 8; i++) to.Add(new Polygon(e, points, null, PileRoles.Annotation, null));
        }

        private static void Ends(List<Primitive> to, Callout c, double x, double at, double face, double across, double down, StrokeStyle thin)
        {
            string opt = Opt, log = Environment.GetEnvironmentVariable("RXLOG");
            if (log != null)
            {
                string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
                double Near(IEnumerable<double> all) => all.Select(l => Math.Abs(l - at) / down).DefaultIfEmpty(999).Min();
                System.IO.File.AppendAllText(log, c.Kind + "|" + c.Lines[0] + "|" + N(at) + "|" + N(Near(RingsAt)) + "|" + N(Near(TurnsAt)) + Environment.NewLine);
            }
            Marker Dot(double mm) => new Marker(c.Entity, Place(x, at), MarkerKind.Dot, mm, SizeUnit.Paper, PileRoles.Annotation);
            Polyline Stroke(double x1, double a1, double x2, double a2) => new Polyline(c.Entity, new[] { Place(x1, a1), Place(x2, a2) }, false, thin);
            if ((opt == "B" || opt == "D") && c.Kind == 'M') { Arrow(to, c.Entity, Place, x, at, -1, 0, across, down, 3.5); return; }
            if (opt == "B" && c.Kind == 'R') { to.Add(Stroke(x - 1.5 * across, at + 1.5 * down, x + 1.5 * across, at - 1.5 * down)); return; }
            to.Add(Dot(DotMm));
        }

        /// <summary>
        /// A callout before it is placed'''),
 ('internal (double First, double Last, double X)[] Places { get; }','internal (double First, double Last, double X)[] Places { get; set; }\n            internal char Kind { get; set; }\n            internal double From { get; set; }\n            internal double To { get; set; }'),
])
# The sections have no callouts on main yet (#1328 b3b), so the ones drawn here are this page's, in each option's form.
edit('SectionUnits.cs',[('CallOutRoom = 26.04;','CallOutRoom = 40;')])
edit('SectionScene.cs',[('            return new Scene(Axis, layers, 1, version);','''            if (ElevationScene.Opt != "T") layers.Add(new Layer("callouts", PileRoles.Annotation, Callouts(type, cut, held, spiral, placed), 3));
            return new Scene(Axis, layers, 1, version);'''),
('        /// <summary>The first of a role\'s bars, in mark order,','''        // Paper millimetres at 1:10, in metres.
        private const double Mm = 0.01;

        private static List<Primitive> Callouts(PileTypeSchedule type, SectionCut cut, List<List<CageBar>> held, ScheduleBar spiral, CageRing ring)
        {
            string opt = ElevationScene.Opt;
            var to = new List<Primitive>();
            var thin = new StrokeStyle(PileRoles.Annotation, LineKind.Solid, 0.25, SizeUnit.Paper);
            double text = Metres(type.Row.Diameter) / 2 + 6 * Mm, step = FullTurn / held.Count;
            Func<double, double, Point2> place = (x, y) => new Point2(x, y);
            void Add(EntityRef e, char kind, double radius, double angle, string words, double size = 0)
            {
                double x = radius * Math.Cos(angle), y = radius * Math.Sin(angle);
                if ((opt == "B" || opt == "D") && kind == 'M') { x += size; ElevationScene.Arrow(to, e, place, x, y, -1, 0, Mm, Mm, 3.5); }
                else if (opt == "B" && kind == 'R') to.Add(new Polyline(e, new[] { place(x - 1.5 * Mm, y - 1.5 * Mm), place(x + 1.5 * Mm, y + 1.5 * Mm) }, false, thin));
                else if (kind != 'M') to.Add(new Marker(e, place(x, y), MarkerKind.Dot, 1.2, SizeUnit.Paper, PileRoles.Annotation));
                to.Add(new Polyline(e, new[] { place(x, y), place(text - 0.8 * Mm, y) }, false, thin));
                to.Add(new Label(e, place(text, y), words, 3.5, SizeUnit.Paper, LabelAlignment.MiddleLeft, 0, PileRoles.Annotation));
            }
            // Each mark at the cut on one of its own bars: the first near 60 degrees up, the next lower, no two on one level.
            int turn = 0; var used = new List<double>();
            foreach (string mark in held.SelectMany(line => line).Select(b => b.Mark).Distinct())
            {
                double wish = Math.PI / 3 - 0.45 * turn++;
                var all = Enumerable.Range(0, held.Count).Where(k => held[k].Any(b => b.Mark == mark))
                                    .Select(k => (k, a: Math.PI / 2 - step * k)).Where(p => Math.Cos(p.a) > 0.2 && !used.Contains(p.a)).OrderBy(p => Math.Abs(p.a - wish)).ToList();
                if (all.Count == 0) continue;
                used.Add(all[0].a);
                CageBar bar = held[all[0].k].First(b => b.Mark == mark);
                double r = Metres((type.SpiralInsideDiameter.Value - bar.Bar) / 2), size = Metres(bar.Bar) / 2;
                Add(new EntityRef(PileEntities.Bar, mark), 'M', r, all[0].a,
                    BarLabels.Of(new[] { mark }, held.Count(line => line.Any(b => b.Mark == mark)), bar.Bar, type.ShapeReference, null, null), size);
            }
            double Between(double wish) => Enumerable.Range(0, held.Count).Select(k => Math.PI / 2 - step * (k + 0.5)).OrderBy(a => Math.Abs(a - wish)).First();
            if (spiral != null)
                Add(new EntityRef(PileEntities.Bar, spiral.Mark), 'S', Metres(PileScenes.SpiralRadius(type, spiral)), Between(-0.2),
                    BarLabels.Of(type.Zones.First(z => z.Marks != null && z.Marks.Contains(spiral.Mark)).Marks, null, spiral.Bar, type.ShapeReference, spiral.B.Value, null));
            if (ring != null)
            {
                var zone = type.RingZones.First(z => type.Zones.First(y => y.Table == PileTables.Rings && y.Row == z.Row).Marks.Contains(ring.Mark));
                Add(new EntityRef(PileEntities.Bar, ring.Mark), 'R', Metres(ring.Diameter) / 2, Between(-0.65),
                    BarLabels.Of(new[] { ring.Mark }, type.Rings.Count(r => r.Mark == ring.Mark), zone.Bar, type.ShapeReference, zone.Spacing, null));
            }
            return to;
        }

        /// <summary>The first of a role's bars, in mark order,''')])
