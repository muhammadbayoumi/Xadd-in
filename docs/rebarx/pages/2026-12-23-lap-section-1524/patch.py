"""Adds #1524's options to an export of main already patched by #1735's patch.py (its section callouts and bracketed marks, with
RXOPT=A). RXCUT: C (today, unset), A (the cut moves clear of the lap), B (stays, and is titled AT LAP). Every form gets the
section's title. usage: python -P patch.py <export>. The product's repository is never touched."""
import pathlib,sys
R=pathlib.Path(sys.argv[1])/'modules/rebarx/mbi.rebarx.ui/Drawing'
def edit(f,pairs):
    p=R/f; s=p.read_text(encoding='utf-8')
    for a,b in pairs:
        assert s.count(a)==1,(f,s.count(a),a[:90]); s=s.replace(a,b)
    p.write_text(s,encoding='utf-8')
edit('PileSections.cs',[
 ('            return Cuts(type.Row.CageLength, type.LongitudinalZones, type.SpiralZones, type.RingZones);','''            IReadOnlyList<SectionCut> cuts = Cuts(type.Row.CageLength, type.LongitudinalZones, type.SpiralZones, type.RingZones);
            string opt = Environment.GetEnvironmentVariable("RXCUT") ?? "C";
            var ends = new List<double>(Levels(type.Row.CageLength, type.LongitudinalZones, type.SpiralZones, type.RingZones)) { type.Row.CageLength };
            var done = new List<SectionCut>();
            foreach (SectionCut cut in cuts)
            {
                double at = cut.At;
                bool Lapped(double level) { foreach (var lap in type.Laps) if (lap.From <= level && level <= lap.To) return true; return false; }
                if (opt == "A" && Lapped(at))
                {
                    double start = 0, end = 0, best = double.NaN;
                    for (int i = 0; i + 1 < ends.Count; i++) if (ends[i] <= at && at <= ends[i + 1]) { start = ends[i]; end = ends[i + 1]; break; }
                    foreach (var lap in type.Laps)
                        foreach (double level in new[] { lap.From - ClearOfLap, lap.To + ClearOfLap })
                            if (level > start && level < end && !Lapped(level) && (double.IsNaN(best) || Math.Abs(level - cut.At) < Math.Abs(best - cut.At))) best = level;
                    if (!double.IsNaN(best)) at = best;
                }
                done.Add(new SectionCut(cut.Letter, at, cut.Longitudinal, cut.Spiral, cut.Ring) { Lapped = Lapped(at) });
            }
            string log = Environment.GetEnvironmentVariable("RXCUTLOG");
            if (log != null) System.IO.File.WriteAllLines(log + "-" + type.Mark, done.ConvertAll(c => FormattableString.Invariant($"{c.Letter} {c.At} {c.Lapped} {Held(type, c.At)} {type.Lines.Count}")));
            return done;'''),
 ('        /// <summary>Cuts a pile type\'s cross-sections along its cage','''        // mm from the lap's end: the page's own.
        private const double ClearOfLap = 200;

        private static int Held(PileTypeSchedule type, double at)
        {
            int held = 0;
            foreach (var line in type.Lines) foreach (var bar in line.Bars) if (bar.From <= at && at <= bar.To) held++;
            return held;
        }

        /// <summary>Cuts a pile type\'s cross-sections along its cage'''),
 ('        /// <summary>The section\'s letter,','        internal bool Lapped { get; set; }\n\n        /// <summary>The section\'s letter,'),
])
edit('SectionScene.cs',[
 ('            return to;\n        }\n\n        /// <summary>The first of a role','''            bool named = (Environment.GetEnvironmentVariable("RXCUT") ?? "C") != "C" && cut.Lapped;
            to.Add(new Label(new EntityRef(PileEntities.Type, type.Mark), place(0, -Metres(type.Row.Diameter) / 2 - 7 * Mm), "SECTION " + cut.Letter + (named ? " \\u00B7 AT LAP" : ""), 5, SizeUnit.Paper, LabelAlignment.Centre, 0, PileRoles.Annotation));
            return to;
        }

        /// <summary>The first of a role'''),
 ("'M', r, all[0].a,","'M', r, Placed(type, held[all[0].k], bar, all[0].a),"),
 ('        // Paper millimetres at 1:10, in metres.','''        // Where a bar stands when two or three lap at its place, as AddBars turns them.
        private static double Placed(PileTypeSchedule type, List<CageBar> here, CageBar bar, double place)
        {
            double radius = (type.SpiralInsideDiameter.Value - here.Max(b => b.Bar)) / 2.0;
            double Turn(int i) => 2 * Math.Asin((here[i].Bar + here[i + 1].Bar) / (4 * radius));
            double angle = place + Enumerable.Range(0, here.Count - 1).Sum(Turn) / 2;
            for (int i = 0; here[i] != bar; i++) angle -= Turn(i);
            return angle;
        }

        // Paper millimetres at 1:10, in metres.'''),
])
