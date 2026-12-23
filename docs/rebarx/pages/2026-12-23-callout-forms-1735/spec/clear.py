"""#1735, answer A, on a copy of main: every callout's dot in a clear place. RXCLEAR=1 turns it on; RXLOG names a file for the distances.
usage: python -P clear.py <export of main>. The product's repository is never touched."""
import pathlib, sys
p = pathlib.Path(sys.argv[1])/'modules/rebarx/mbi.rebarx.ui/Drawing/ElevationScene.cs'
s = p.read_text(encoding='utf-8-sig')
def r(a, b):
    global s
    assert s.count(a) == 1, (s.count(a), a[:90]); s = s.replace(a, b)
r('            return Placed(callouts, type.Row.Diameter / 2, cuts, type.Cap != null ? Soffit(type.Cap) : 0, type.Row.CageLength, across, down);',
'''            double above = type.Cap != null ? Soffit(type.Cap) : 0;
            Clearer(callouts, type, stretches, above, down);
            // Today's order first, by the depths they would stand at. Where a leader slopes in it, the order of their clear
            // places, if fewer slope in that one.
            List<Primitive> Set(Func<Callout, double> by) => Placed(callouts.OrderBy(by), type.Row.Diameter / 2, cuts, above, type.Row.CageLength, across, down);
            int Slopes(List<Primitive> set) => set.OfType<Polyline>().Count(leader => leader.Points.Count == 3);
            Lines.Clear();
            List<Primitive> first = Set(c => c.Preferred);
            string[] said = Lines.ToArray();
            if (Environment.GetEnvironmentVariable("RXCLEAR") == "1" && Slopes(first) > 0)
            {
                Lines.Clear();
                List<Primitive> second = Set(c => c.Places.Select(p => Math.Min(Math.Max(c.Preferred, p.First), p.Last))
                                                          .OrderBy(at => Math.Round(Math.Abs(at - c.Preferred), 6)).ThenByDescending(at => at).First());
                if (Slopes(second) < Slopes(first)) { first = second; said = Lines.ToArray(); }
            }
            string log = Environment.GetEnvironmentVariable("RXLOG");
            if (log != null) System.IO.File.AppendAllLines(log, said);
            return first;''')
r('callouts.OrderBy(c => c.Preferred)', 'callouts')
r("p == 0 ? (bar.From + bar.To) / 2 : bar.From + 0.3 * (bar.To - bar.From)));", "p == 0 ? (bar.From + bar.To) / 2 : bar.From + 0.3 * (bar.To - bar.From)) { Kind = 'M' });")
r("places.ToArray(), (stretch.From + stretch.To) / 2));", "places.ToArray(), (stretch.From + stretch.To) / 2) { Kind = 'S' });")
r("(ring.At, ring.At, ring.Diameter / 2)).ToArray(), (zone.From + zone.To) / 2));", "(ring.At, ring.At, ring.Diameter / 2)).ToArray(), (zone.From + zone.To) / 2) { Kind = 'R' });")
r("new[] { (lap.From, lap.To, inside / 2) }, (lap.From + lap.To) / 2));", "new[] { (lap.From, lap.To, inside / 2) }, (lap.From + lap.To) / 2) { Kind = 'L' });")
r('internal (double First, double Last, double X)[] Places { get; }', "internal (double First, double Last, double X)[] Places { get; set; }\n\n            internal char Kind { get; set; }")
r('''                primitives.Add(new Marker(callout.Entity, Place(dotX, dotAt), MarkerKind.Dot''', '''                Log(callout, dotAt, textAt, down);
                primitives.Add(new Marker(callout.Entity, Place(dotX, dotAt), MarkerKind.Dot''')
r('''        /// <summary>
        /// A callout before it is placed''', '''        private static readonly List<string> Lines = new List<string>(); private static double[] LogRings, LogTurns; private static (double From, double To)[] LogLaps;

        private static void Log(Callout c, double at, double text, double down)
        {
            string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
            double Near(IEnumerable<double> all) => all.Select(l => Math.Abs(l - at) / down).DefaultIfEmpty(999).Min();
            bool band = LogLaps.Any(l => at > l.From && at < l.To);
            Lines.Add(c.Kind + "|" + c.Lines[0] + "|" + N(at) + "|ring " + N(Near(LogRings)) + "|turn " + N(Near(LogTurns)) + "|" + (band ? "in a lap" : "")
                                              + "|" + (at == text ? "level" : "SLOPES") + "|down " + N(down));
        }

        // Leaves each callout the places where its dot is clear: 4 mm of paper from a ring that is not its own, as far from the
        // spiral's turns as a place can be, and, a main bar's, outside the laps. A rule no place meets leaves the farthest ones.
        private static void Clearer(List<Callout> callouts, PileTypeSchedule type, IReadOnlyList<ScheduleBar> stretches, double above, double down)
        {
            double[] rings = type.Rings.Select(ring => ring.At).ToArray();
            var rights = new List<double>(); var lefts = new List<double>();
            foreach (ScheduleBar s in stretches)
            {
                lefts.Add(s.From);
                for (int k = 0; k < Halves(s); k++) (k % 2 == 0 ? rights : lefts).Add(s.From + (k + 1) * s.B.Value / 2);
            }
            var laps = MainBarsScene.Laps(type).Select(lap => (lap.From, lap.To)).Distinct().ToArray();
            LogRings = rings; LogTurns = rights.ToArray(); LogLaps = laps;
            if (Environment.GetEnvironmentVariable("RXCLEAR") != "1") return;
            double Off(double at, IEnumerable<double> from) => from.Select(f => Math.Abs(f - at)).DefaultIfEmpty(double.MaxValue).Min();
            (double, double, double)[] Keep((double First, double Last, double X)[] all, Func<double, double> off, double least)
            {
                double want = Math.Min(least, all.Max(p => off(p.First)));
                return all.Where(p => off(p.First) >= want - Slack).Select(p => (p.First, p.Last, p.X)).ToArray();
            }
            foreach (Callout c in callouts)
            {
                if (c.Kind == 'M' || c.Kind == 'L')
                {
                    // The levels at which a turn reaches the left edge, half a pitch from the turns' right ends: there a level
                    // leader crosses no turn. Where none is clear of the rings too, the level farthest from both.
                    double Both(double l) => Math.Min(Off(l, rings), Off(l, rights));
                    // Only depths the column has: a bar's head can stand in the cap.
                    double top = above + ClearMm * down;
                    if (c.Places.Any(p => p.Last > top)) c.Places = c.Places.Where(p => p.Last > top).Select(p => (Math.Max(p.First, top), p.Last, p.X)).ToArray();
                    c.Places = c.Places.SelectMany(p =>
                    {
                        double[] at = lefts.Where(l => l >= p.First && l <= p.Last && Off(l, rights) >= 0.5 * down && Off(l, rings) >= ClearMm * down).Distinct().ToArray();
                        return at.Length > 0 ? at.Select(l => (l, l, p.X)) : Enumerable.Range(0, 1 + (int)((p.Last - p.First) / (0.1 * down))).Select(i => (p.First + i * 0.1 * down, p.First + i * 0.1 * down, p.X));
                    }).ToArray();
                    c.Places = Keep(c.Places, Both, lefts.Any(l => c.Places.Any(q => q.First == l) && Off(l, rings) >= ClearMm * down) ? 0 : ClearMm * down);
                    if (c.Kind == 'M') c.Places = Keep(c.Places, at => laps.Any(l => at > l.From - ClearMm * down / 4 && at < l.To + ClearMm * down / 4) ? 0 : 1, 1);
                }
                if (c.Kind == 'S') c.Places = Keep(c.Places, at => Off(at, rings), ClearMm * down);
                if (c.Kind == 'R') c.Places = Keep(c.Places, at => Off(at, rights), down);
            }
        }

        /// <summary>
        /// A callout before it is placed''')
p.write_text(s, encoding='utf-8')
