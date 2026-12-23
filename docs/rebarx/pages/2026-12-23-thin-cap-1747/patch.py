"""usage: python -P patch.py <export of main>. RXLEG=<mm> draws each main bar that enters the cap with a 90 degree leg of that
length, turned out at its top: #1747's option E, a shape RebarX does not have. A copy only, never the product's repository."""
import pathlib, sys
p = pathlib.Path(sys.argv[1]) / 'modules/rebarx/mbi.rebarx.ui/Drawing/ElevationScene.cs'; s = p.read_text(encoding='utf-8')
a = '''                                            new StrokeStyle(role, LineKind.Solid, BarWidth, SizeUnit.Device)));
'''
assert s.count(a) == 1
s = s.replace(a, a + '''                        string leg = System.Environment.GetEnvironmentVariable("RXLEG");
                        if (leg != null && bar.From < 0)
                            bars[role].Add(Line(new EntityRef(PileEntities.Bar, bar.Mark), x, bar.From, x + side * double.Parse(leg), bar.From,
                                                new StrokeStyle(role, LineKind.Solid, BarWidth, SizeUnit.Device)));
''')
p.write_text(s, encoding='utf-8')
