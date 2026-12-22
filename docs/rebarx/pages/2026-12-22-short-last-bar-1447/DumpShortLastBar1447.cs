using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// THROWAWAY, never merged: writes dump.json for the page that puts #1447's warning to the owner (2026-12-22). It runs
    /// RebarX's core on the owner's example, typed here by value (sizes, lengths, counts only), and on each change the page
    /// draws: one input changed per variant, and one variant ("coupler") on the core as probe.patch changes it in place, a
    /// coupler where the bar size changes. It needs probe.patch applied. Output: the DUMP_1447 environment variable's path.
    /// </summary>
    public class DumpShortLastBar1447
    {
        private const double Blank = double.NaN;

        private sealed class Variant
        {
            public string Key;
            public double Stock = 12000;
            public SizeChangeLapPosition LapPosition = SizeChangeLapPosition.UpperBarsRunDown;
            public double[] Zones = { 0, 10000, 20, 25, 10000, 22000, 20, 20, 22000, 30000, 10, 18 };
            public bool Coupler;
        }

        private static readonly double Cage = 30000;
        private static readonly double Diameter = 1200;
        private static readonly double Projection = 40;
        private static readonly double MinClear = 100;

        private static PileSchedule Build(Variant v)
        {
            var prefs = new PilePreferences(v.Stock, Blank, Blank, Blank, MinClear, SizeChangeLapBar.Larger, v.LapPosition,
                                            AddedBarsStart.OneLapAbove, LapClearSpacing.PairAsOneBar,
                                            RingDistribution.FromTopWithBottomRing, SpiralEndTurns.OneAndAHalf,
                                            CutLengthRounding.TwentyFiveMm, BarShapeReference.Bs8666Of2005, KeyPlanPiles.Type,
                                            cover: 75, projection: Projection, embedment: 75);
            var types = new List<PileTypeRow> { new PileTypeRow(0, "p", Diameter, null, Cage, null) };
            var longitudinal = new List<LongitudinalZoneRow>();
            for (int i = 0; i < v.Zones.Length / 4; i++)
                longitudinal.Add(new LongitudinalZoneRow(i, "p", v.Zones[4 * i], v.Zones[4 * i + 1], v.Zones[4 * i + 2], v.Zones[4 * i + 3]));
            var spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "p", 0, Cage, 16, 125) };
            var rings = new List<RingZoneRow> { new RingZoneRow(0, "p", 0, Cage, 25, 1600) };
            var piles = new List<PileRow> { new PileRow(0, "A1", "p", null, null, null, null) };
            PileScheduleOptionProbe.CouplerAtSizeChange = v.Coupler;
            try
            {
                return PileSchedule.Build(new PileProject(prefs, types, longitudinal, spiral, rings, piles, new List<PileCapRow>()));
            }
            finally
            {
                PileScheduleOptionProbe.CouplerAtSizeChange = false;
            }
        }

        private static string N(double x) => x.ToString("R", CultureInfo.InvariantCulture);

        private static string S(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                if (c == '"' || c == (char)92) sb.Append((char)92).Append(c);
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }

        private static string Obj(IEnumerable<string> pairs) => "{" + string.Join(", ", pairs) + "}";

        private static string Arr(IEnumerable<string> items) => "[" + string.Join(", ", items) + "]";

        private static string P(string key, string json) => S(key) + ": " + json;

        private static string Dump(Variant v, PileSchedule s)
        {
            PileTypeSchedule t = s.Types.Single(x => x.Mark == "p");
            var zones = new List<string>();
            for (int i = 0; i < v.Zones.Length / 4; i++)
                zones.Add(Obj(new[] { P("from", N(v.Zones[4 * i])), P("to", N(v.Zones[4 * i + 1])),
                                      P("count", N(v.Zones[4 * i + 2])), P("bar", N(v.Zones[4 * i + 3])) }));
            var bars = t.Bars.Select(b => Obj(new[]
            {
                P("mark", S(b.Mark)), P("role", S(b.Role.ToString())), P("bar", N(b.Bar)), P("length", N(b.Length)),
                P("perPile", N(b.PerPile)), P("from", N(b.From)), P("to", N(b.To)), P("kg", N(b.KgTotal)),
            }));
            var lines = t.Lines
                .GroupBy(l => string.Join("|", l.Bars.Select(c => c.Mark + ":" + N(c.From) + ":" + N(c.To))))
                .Select(g => Obj(new[]
                {
                    P("count", N(g.Count())),
                    P("bars", Arr(g.First().Bars.Select(c => Obj(new[]
                    {
                        P("mark", S(c.Mark)), P("bar", N(c.Bar)), P("from", N(c.From)), P("to", N(c.To)),
                    })))),
                }));
            var laps = t.Laps.Select(l => Obj(new[] { P("from", N(l.From)), P("to", N(l.To)) }));
            var issues = s.Issues.Select(i => Obj(new[]
            {
                P("rule", S(i.RuleId)), P("severity", S(i.Severity.ToString())),
                P("data", Obj(i.Data.OrderBy(d => d.Key, StringComparer.Ordinal).Select(d => P(d.Key, S(d.Value))))),
            }));
            return Obj(new[]
            {
                P("inputs", Obj(new[]
                {
                    P("stock", N(v.Stock)), P("lapPosition", S(v.LapPosition.ToString())),
                    P("coupler", v.Coupler ? "true" : "false"), P("zones", Arr(zones)),
                })),
                P("blocked", Arr(t.Blocked.Select(b => S(b.ToString())))),
                P("kgPerPile", N(t.KgPerPile)),
                P("bars", Arr(bars)),
                P("lines", Arr(lines)),
                P("laps", Arr(laps)),
                P("issues", Arr(issues)),
            });
        }

        [Fact]
        public void Dump1447()
        {
            string output = Environment.GetEnvironmentVariable("DUMP_1447");
            Assert.False(string.IsNullOrEmpty(output), "DUMP_1447 names the file to write");
            var variants = new List<Variant>
            {
                new Variant { Key = "base" },
                new Variant { Key = "zone1", Zones = new double[] { 0, 9500, 20, 25, 9500, 22000, 20, 20, 22000, 30000, 10, 18 } },
                new Variant { Key = "stock12500", Stock = 12500 },
                new Variant { Key = "zone2", Zones = new double[] { 0, 10000, 20, 25, 10000, 20800, 20, 20, 20800, 30000, 10, 18 } },
                new Variant { Key = "stock13200", Stock = 13200 },
                new Variant { Key = "zones", Zones = new double[] { 0, 9500, 20, 25, 9500, 20300, 20, 20, 20300, 30000, 10, 18 } },
                new Variant { Key = "lowerUp", LapPosition = SizeChangeLapPosition.LowerBarsRunUp },
                new Variant { Key = "coupler", Coupler = true },
            };
            var dumped = variants.Select(v => P(v.Key, Dump(v, Build(v))));
            string json = Obj(new[]
            {
                P("core", S("main 4977fb49 + probe.patch")),
                P("project", Obj(new[]
                {
                    P("diameter", N(Diameter)), P("cage", N(Cage)), P("projection", N(Projection)), P("minClear", N(MinClear)),
                    P("lapSmall", N(PilePreferences.DefaultLapLongitudinalSmall)),
                    P("lapLarge", N(PilePreferences.DefaultLapLongitudinalLarge)),
                    P("largeBarFrom", N(PilePreferences.LargeBarFrom)),
                })),
                P("variants", Obj(dumped)),
            });
            File.WriteAllText(output, json, new UTF8Encoding(false));

            // The page's subject, so a dump that lost it is not drawn: p-02 (T25 x20, 2000) and p-04 (T20 x20, 2400).
            var baseline = Build(variants[0]).Types.Single().Bars.Where(b => b.Role == BarRole.Longitudinal).ToList();
            Assert.Contains(baseline, b => b.Mark == "p-02" && b.Bar == 25 && b.Length == 2000 && b.PerPile == 20);
            Assert.Contains(baseline, b => b.Mark == "p-04" && b.Bar == 20 && b.Length == 2400 && b.PerPile == 20);
        }
    }
}
