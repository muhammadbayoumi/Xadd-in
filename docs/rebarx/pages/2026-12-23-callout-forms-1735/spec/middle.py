"""#1735, the owner's second answer, after clear.py: with RXCLEAR=1 the spiral's dot stands on a front turn at the pile's axis.
The log's «bar» is the paper distance across from that dot to the nearest main bar drawn at its level. usage: middle.py <export>"""
import pathlib,sys
p=pathlib.Path(sys.argv[1])/'modules/rebarx/mbi.rebarx.ui/Drawing/ElevationScene.cs'; s=p.read_text(encoding='utf-8-sig')
def r(a,b):
    global s
    assert s.count(a)==1,(s.count(a),a[:80]); s=s.replace(a,b)
r('''                    double at = stretch.From + (k + 1) * half;
                    places.Add((at, at, radius));''','''                    bool middle = Environment.GetEnvironmentVariable("RXCLEAR") == "1";
                    double at = stretch.From + (k + (middle ? 0.5 : 1)) * half;
                    places.Add((at, at, middle ? 0 : radius));''')
r('''            List<IReadOnlyList<CageBar>> patterns = Patterns(type.Lines);
            var named = new HashSet''','''            List<IReadOnlyList<CageBar>> patterns = Patterns(type.Lines);
            BarsAt = patterns.SelectMany((pattern, p) => { int[] t = Tracks(pattern); return pattern.Select((bar, j) => (bar.From, bar.To, BarX(inside, bar, p, patterns.Count, t[j]))); }).ToArray();
            PaperAcross = paperAcross;
            var named = new HashSet''')
r('private static (double From, double To)[] LogLaps;','private static (double From, double To)[] LogLaps; private static (double From, double To, double X)[] BarsAt; private static double PaperAcross;')
r('+ "|down " + N(down));','+ "|down " + N(down) + "|bar " + (c.Kind == \'S\' && c.Places[0].X == 0 ? N(BarsAt.Where(b => b.From <= at && b.To >= at).Select(b => b.X / PaperAcross).DefaultIfEmpty(999).Min()) : "-"));')
s=s.replace('PaperAcross = paperAcross;','PaperAcross = across;')
p.write_text(s,encoding='utf-8')
