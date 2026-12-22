using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// Scratch, on the local branch scratch/1378-page-probe, never merged: the numbers of #1378's question page (stage 3),
    /// written to dump.json. RebarX's core is run as the window runs it (RebarXDrawingTab.ReadOf, RebarXDrawingTab.cs:178-186)
    /// on the gallery's sample rows, typed here from the lines cited at each table, since the gallery is an x64 WinExe that
    /// also compiles tests/Shared/HiddenDesktop.cs (mbi.gallery.csproj), so this project cannot reference it cleanly.
    /// The values the core keeps local come through PileScheduleProbe (probe.patch).
    /// </summary>
    public class DumpResults1378
    {
        private static readonly string Out = System.Environment.GetEnvironmentVariable("DUMP_1378") ?? "dump.json";

        private const string Main = "c46d264ac044775fe83136477d571bd6442a5cd9";

        [Fact]
        public void DumpResultsForPage1378()
        {
            Dictionary<string, CellValue[][]> rows = SampleRows();
            var changes = new List<Dictionary<string, object>>();
            Run run = RunCore(rows);

            // Q3 needs a finding on a type. With none, one input is changed by name: P3's longitudinal count, raised until S-01
            // warns; every other value stays the samples'.
            if (run.Schedule.Types.All(t => FindingsOf(run.Schedule, t.Mark).Count == 0))
            {
                CellValue[] p3 = rows[PileTables.Longitudinal].Single(r => r[0].Text == "P3" && r[1].Number == 1);
                double was = p3[3].Number;
                for (int count = (int)was + 1; count <= 60; count++)
                {
                    p3[3] = N(count);
                    run = RunCore(rows);
                    if (FindingsOf(run.Schedule, "P3").Any(i => i.RuleId == PileRules.ClearSpacing)) break;
                }
                Assert.Contains(FindingsOf(run.Schedule, "P3"), i => i.RuleId == PileRules.ClearSpacing);
                changes.Add(new Dictionary<string, object>
                {
                    ["table"] = "Longitudinal zones", ["type"] = "P3", ["no"] = 1.0, ["column"] = "Count",
                    ["from"] = was, ["to"] = p3[3].Number,
                });
            }

            PileSchedule schedule = run.Schedule;
            Assert.NotEmpty(schedule.Types);

            // The BBS sheet's masses, by the sheet's own code: the BBS of the same input, its by-type table.
            BbsSchedule bbs = BbsSchedule.Of(run.Input);
            BbsMasses masses = BbsMasses.Of(bbs);
            Assert.Equal(schedule.Types.Select(t => t.KgPerPile), bbs.Schedule.Types.Select(t => t.KgPerPile));

            var types = new List<object>();
            foreach (PileTypeSchedule type in schedule.Types)
            {
                IReadOnlyList<CellValue> sheet = masses.ByType.Rows.Single(r => r[0].Text == type.Mark);
                var t = new Dictionary<string, object>
                {
                    ["mark"] = type.Mark,
                    ["piles"] = (double)type.Piles,
                    ["kgPerPile"] = type.KgPerPile,
                    ["kgTotal"] = type.KgTotal,
                    ["blocked"] = type.Blocked.Select(b => (object)b.ToString()).ToList(),
                    ["spiralInsideDiameter"] = type.SpiralInsideDiameter,
                    ["sheet"] = new Dictionary<string, object>
                    {
                        ["member"] = sheet[0].Text,
                        ["members"] = Cell(sheet[1]),
                        ["massPerPile"] = Cell(sheet[2]),
                        ["mass"] = Cell(sheet[3]),
                        ["notCalculated"] = Cell(sheet[4]),
                    },
                    ["findings"] = FindingsOf(schedule, type.Mark).Select(Finding).ToList(),
                };

                var longitudinal = new List<object>();
                foreach (LongitudinalZoneRow zone in type.LongitudinalZones)
                {
                    Dictionary<string, object> z = Zone(rows, PileTables.Longitudinal, zone);
                    z["count"] = zone.Count;
                    z["clear"] = run.Probed("clear", zone);
                    longitudinal.Add(z);
                }

                var spiral = new List<object>();
                foreach (SpiralZoneRow zone in type.SpiralZones)
                {
                    Dictionary<string, object> z = Zone(rows, PileTables.Spiral, zone);
                    z["pitch"] = zone.Pitch;
                    z["turns"] = run.Probed("turns", zone);
                    z["spiralLength"] = run.Probed("spiralLength", zone);
                    // Each zone's spiral bars carry its exact From and To (PileScheduleBuilder.cs:1159-1166).
                    List<ScheduleBar> bars = type.Bars.Where(b => b.Role == BarRole.Spiral && b.From == zone.From && b.To == zone.To).ToList();
                    z["bars"] = bars.Count == 0 ? (object)null : (double)bars.Sum(b => b.PerPile);
                    z["lastBar"] = bars.Count == 0 ? (object)null : (double)bars[bars.Count - 1].Length;
                    z["barList"] = bars.Select(Bar).ToList();
                    spiral.Add(z);
                }

                var rings = new List<object>();
                foreach (RingZoneRow zone in type.RingZones)
                {
                    Dictionary<string, object> z = Zone(rows, PileTables.Rings, zone);
                    z["spacing"] = zone.Spacing;
                    // A zone's ring bars are cut inside it, a mark for each longitudinal bar size (PileScheduleBuilder.cs:1227-1253).
                    List<ScheduleBar> bars = type.Bars.Where(b => b.Role == BarRole.Ring && b.From >= zone.From - 1e-6 && b.To <= zone.To + 1e-6).ToList();
                    z["rings"] = bars.Count == 0 ? (object)null : (double)bars.Sum(b => b.PerPile);
                    z["cuts"] = bars.Select(Bar).ToList();
                    rings.Add(z);
                }

                t["longitudinal"] = longitudinal;
                t["spiral"] = spiral;
                t["rings"] = rings;
                types.Add(t);
            }

            // Every probe call is accounted for: each names a zone of a type in the schedule.
            int zonesProbed = run.Calls.Count;
            Assert.True(zonesProbed > 0, "the probe was never called");

            var dump = new Dictionary<string, object>
            {
                ["model"] = new Dictionary<string, object>
                {
                    ["main"] = Main,
                    ["patch"] = "probe.patch: PileScheduleProbe.Probe called at PileScheduleBuilder.cs:873 (clear) and 1156-1157 (turns, spiralLength)",
                    ["path"] = "RebarXCalculate.Usable, RebarXCalculate.SnapshotOf, PileInput.Read, PileSchedule.Build (RebarXDrawingTab.ReadOf); BbsSchedule.Of(input), BbsMasses.Of",
                    ["hasher"] = "TextHasher (Fixtures.cs): the gallery hashes with HashUtility; a fingerprint plays no part in the schedule",
                },
                ["inputs"] = Inputs(rows),
                ["changes"] = changes,
                ["minClearSpacing"] = run.Input.Project.Preferences.MinClearSpacing,
                ["types"] = types,
                ["issues"] = schedule.Issues.Select(Finding).ToList(),
                ["probeCalls"] = run.Calls.Select(c => (object)new Dictionary<string, object>
                {
                    ["name"] = c.Name, ["type"] = c.Zone.Type, ["row"] = (double)c.Zone.Row, ["from"] = c.Zone.From, ["to"] = c.Zone.To,
                    ["value"] = c.Value,
                }).ToList(),
                ["sheetByTypeTotal"] = masses.ByType.TotalRow == null ? null : masses.ByType.TotalRow.Select(Cell).ToList(),
            };
            Directory.CreateDirectory(Path.GetDirectoryName(Out));
            File.WriteAllText(Out, Json(dump), new UTF8Encoding(false));
        }

        // ---- the core, as the window runs it --------------------------------------------------------------------------

        private sealed class Run
        {
            internal PileInput Input;
            internal PileSchedule Schedule;
            internal readonly List<(string Name, PileZoneRow Zone, double Value)> Calls = new List<(string, PileZoneRow, double)>();

            /// <summary>The value the probe gave for the zone, null when the core computed none; two values for one zone fail.</summary>
            internal object Probed(string name, PileZoneRow zone)
            {
                List<double> found = Calls.Where(c => c.Name == name && c.Zone.Type == zone.Type && c.Zone.Row == zone.Row
                                                      && c.Zone.GetType() == zone.GetType())
                                          .Select(c => c.Value).Distinct().ToList();
                Assert.True(found.Count <= 1, name + " was probed with " + found.Count + " values for one zone");
                return found.Count == 0 ? (object)null : found[0];
            }
        }

        // RebarXDrawingTab.ReadOf (RebarXDrawingTab.cs:178-186): the reads usable, one snapshot, PileInput.Read, PileSchedule.Build.
        private static Run RunCore(Dictionary<string, CellValue[][]> rows)
        {
            var reads = new Dictionary<TableSchema, ReadResult>();
            foreach (TableSchema schema in RebarXTables.All)
            {
                CellValue[][] typed;
                reads[schema] = rows.TryGetValue(schema.TableId, out typed)
                    ? ReadResult.Of(Read(schema, typed))
                    : ReadResult.Fail(WriteOutcome.Missing, null);     // the gallery's Reader: a table not added is missing
            }
            Assert.True(RebarXCalculate.Usable(reads));
            WorkbookSnapshot snapshot = RebarXCalculate.SnapshotOf(reads, 0, TextHasher.Instance);
            var run = new Run { Input = PileInput.Read(snapshot) };
            PileScheduleProbe.Probe = (name, zone, value) => run.Calls.Add((name, zone, value));
            try
            {
                run.Schedule = PileSchedule.Build(run.Input.Project);
            }
            finally
            {
                PileScheduleProbe.Probe = null;
            }
            return run;
        }

        // TableEditorSamples.Read (tools/gallery/TableEditorSamples.cs:116-121): the platform's own read path.
        private static TableSnapshot Read(TableSchema schema, IEnumerable<IReadOnlyList<CellValue>> rows)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(), rows);
            return store.Read(schema).Snapshot;
        }

        // The findings of a type: an issue whose "type" names it, or whose Blocks stop it (BbsSchedule.RuleIds, BbsSchedule.cs:161-168).
        private static List<Issue> FindingsOf(PileSchedule schedule, string mark)
        {
            return schedule.Issues.Where(i =>
            {
                string named;
                bool byType = i.Data.TryGetValue("type", out named) && PileMarks.Comparer.Equals(PileMarks.Normalize(named), mark);
                bool stops = i.Blocks.Any(b => b.Subject == null || PileMarks.Comparer.Equals(b.Subject, mark));
                return byType || stops;
            }).ToList();
        }

        // ---- the gallery's samples, typed from the lines cited ---------------------------------------------------------

        private static Dictionary<string, CellValue[][]> SampleRows()
        {
            // TableEditorSamples.SettingsRows (TableEditorSamples.cs:35-40): the starting row with the three laps 60.
            IReadOnlyDictionary<string, CellValue> start = RebarXTables.StartingSettingsRow();
            var laps = new HashSet<string> { "Longitudinal lap", "Spiral lap", "Ring lap" };
            CellValue[] settings = RebarXTables.Settings.Columns.Select(c => laps.Contains(c.Header) ? N(60) : start[c.Header]).ToArray();

            return new Dictionary<string, CellValue[][]>
            {
                [PileTables.Settings] = new[] { settings },
                // TableEditorSamples.PileTypesRows (TableEditorSamples.cs:46-51): Type, Diameter, Cover, Cage length, Pile count.
                [PileTables.Types] = new[]
                {
                    new[] { T("P1"), N(1200), CellValue.Empty, N(18000), CellValue.Empty },
                    new[] { T("P2"), N(900), CellValue.Empty, N(14000), CellValue.Empty },
                    new[] { T("P3"), N(600), N(100), N(10000), CellValue.Empty },
                },
                // TableEditorSamples.LongitudinalRows (TableEditorSamples.cs:54-61): Type, No., Length, Count, Bar.
                [PileTables.Longitudinal] = new[]
                {
                    new[] { T("P1"), N(1), N(10000), N(20), N(25) },
                    new[] { T("P1"), N(2), N(8000), N(10), N(25) },
                    new[] { T("P2"), N(1), N(8000), N(14), N(20) },
                    new[] { T("P2"), N(2), N(6000), N(8), N(20) },
                    new[] { T("P3"), N(1), N(10000), N(8), N(16) },
                },
                // RebarXScenarios.SampleRows (tools/gallery/RebarXScenarios.cs:178-179): Type, No., Length, Bar, Pitch.
                [PileTables.Spiral] = new[] { Row("P1", 1, 3000, 12, 100), Row("P1", 2, 15000, 12, 150), Row("P2", 1, 14000, 10, 150), Row("P3", 1, 10000, 10, 200) },
                // RebarXScenarios.cs:180-181: Type, No., Length, Bar, Spacing.
                [PileTables.Rings] = new[] { Row("P1", 1, 18000, 20, 2000), Row("P2", 1, 14000, 16, 2000) },
                // TableEditorSamples.PilesRows (TableEditorSamples.cs:64-71), each made by Pile (:145-150).
                [PileTables.Piles] = new[]
                {
                    Pile("A-01", "P1", 512340.20, 2731118.45, -2.50, -20.50),
                    Pile("A-02", "P1", 512343.80, 2731118.45, -2.50, -20.50),
                    Pile("A-03", "P2", 512347.40, 2731118.45, -2.50, -14.50),
                    Pile("B-01", "P2", 512340.20, 2731122.05, -2.50, -15.50),
                    Pile("B-02", "P3", 512343.80, 2731122.05, -3.00, -25.00),
                },
                // RebarXScenarios.cs:183-184, added with Samples(all: true) (:167): Cap, Thickness.
                [PileTables.Caps] = new[] { Row("PC1", 1500), Row("PC2", 1200) },
            };
        }

        private static CellValue[] Pile(string mark, string type, double easting, double northing, double cutOff, double toe)
        {
            var row = new List<CellValue> { T(mark), T(type), N(easting), N(northing), N(cutOff), N(toe) };
            while (row.Count < RebarXTables.Piles.Columns.Count) row.Add(CellValue.Empty);
            return row.ToArray();
        }

        private static CellValue[] Row(params object[] cells) =>
            cells.Select(c => c is string text ? CellValue.FromText(text) : CellValue.FromNumber(Convert.ToDouble(c, CultureInfo.InvariantCulture))).ToArray();

        private static CellValue N(double value) => CellValue.FromNumber(value);

        private static CellValue T(string value) => CellValue.FromText(value);

        // ---- what is written ----------------------------------------------------------------------------------------------

        // A zone row: its typed No. and Length, the core's From and To, and the window's From and To (RebarXDerived.ZoneSpans,
        // through PileInput.ZoneSpans, over the rows as typed), which must agree.
        private static Dictionary<string, object> Zone(Dictionary<string, CellValue[][]> rows, string table, PileZoneRow zone)
        {
            TableSchema schema = RebarXTables.Find(table);
            CellValue[][] typed = rows[table];
            var index = schema.Columns.Select((c, i) => new { c.Header, i }).ToDictionary(x => x.Header, x => x.i);
            List<Func<string, CellValue>> cells = typed.Select(r => (Func<string, CellValue>)(column => r[index[RebarXTables.HeaderOf(table, column)]])).ToList();
            PileInput.ZoneSpan[] spans = PileInput.ZoneSpans(table, cells);
            Assert.Equal(spans[zone.Row].From, zone.From);
            Assert.Equal(spans[zone.Row].To, zone.To);
            CellValue[] row = typed[zone.Row];
            return new Dictionary<string, object>
            {
                ["row"] = (double)zone.Row,
                ["no"] = row[index[RebarXTables.HeaderOf(table, RebarXTables.Zone)]].Number,
                ["length"] = row[index[RebarXTables.HeaderOf(table, RebarXTables.Length)]].Number,
                ["from"] = zone.From,
                ["to"] = zone.To,
                ["windowFrom"] = spans[zone.Row].From,
                ["windowTo"] = spans[zone.Row].To,
                ["bar"] = zone.Bar,
            };
        }

        private static Dictionary<string, object> Inputs(Dictionary<string, CellValue[][]> rows)
        {
            var inputs = new Dictionary<string, object>();
            foreach (KeyValuePair<string, CellValue[][]> table in rows)
            {
                TableSchema schema = RebarXTables.Find(table.Key);
                inputs[table.Key] = new Dictionary<string, object>
                {
                    ["name"] = schema.DefaultName,
                    ["headers"] = schema.Columns.Select(c => (object)c.Header).ToList(),
                    ["rows"] = table.Value.Select(r => (object)r.Select(Cell).ToList()).ToList(),
                };
            }
            return inputs;
        }

        private static object Finding(Issue issue) => new Dictionary<string, object>
        {
            ["rule"] = issue.RuleId,
            ["severity"] = issue.Severity.ToString(),
            ["data"] = issue.Data.ToDictionary(p => p.Key, p => (object)p.Value),
            ["blocks"] = issue.Blocks.Select(b => (object)(b.Kind + ":" + (b.Subject ?? "*"))).ToList(),
        };

        private static object Bar(ScheduleBar bar) => new Dictionary<string, object>
        {
            ["mark"] = bar.Mark,
            ["role"] = bar.Role.ToString(),
            ["bar"] = bar.Bar,
            ["length"] = (double)bar.Length,
            ["perPile"] = (double)bar.PerPile,
            ["from"] = bar.From,
            ["to"] = bar.To,
            ["c"] = bar.C,
            ["kgTotal"] = bar.KgTotal,
        };

        private static object Cell(CellValue cell)
        {
            switch (cell.Kind)
            {
                case CellKind.Number: return cell.Number;
                case CellKind.Text: return cell.Text;
                case CellKind.Empty: return null;
                default: return cell.ToString();
            }
        }

        private static string Json(object value)
        {
            var sb = new StringBuilder();
            Write(sb, value, 0);
            return sb.ToString();
        }

        private static void Write(StringBuilder sb, object value, int depth)
        {
            string pad = new string(' ', depth * 1);
            switch (value)
            {
                case null:
                    sb.Append("null");
                    break;
                case string s:
                    sb.Append('"');
                    foreach (char ch in s)
                    {
                        if (ch == '"' || ch == '\\') sb.Append('\\').Append(ch);
                        else if (ch < 0x20 || ch > 0x7e) sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(ch);
                    }
                    sb.Append('"');
                    break;
                case bool b:
                    sb.Append(b ? "true" : "false");
                    break;
                case double d:
                    sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "null" : d.ToString("R", CultureInfo.InvariantCulture));
                    break;
                case int i:
                    sb.Append(i.ToString(CultureInfo.InvariantCulture));
                    break;
                case IDictionary<string, object> map:
                    sb.Append("{\n");
                    int n = 0;
                    foreach (KeyValuePair<string, object> pair in map)
                    {
                        sb.Append(pad).Append(' ');
                        Write(sb, pair.Key, depth + 1);
                        sb.Append(": ");
                        Write(sb, pair.Value, depth + 1);
                        sb.Append(++n < map.Count ? ",\n" : "\n");
                    }
                    sb.Append(pad).Append('}');
                    break;
                case System.Collections.IEnumerable list:
                    sb.Append('[');
                    bool first = true;
                    foreach (object item in list)
                    {
                        if (!first) sb.Append(", ");
                        first = false;
                        Write(sb, item, depth + 1);
                    }
                    sb.Append(']');
                    break;
                default:
                    if (value is double?) Write(sb, (double)value, depth);
                    else throw new InvalidOperationException("No JSON for " + value.GetType());
                    break;
            }
        }
    }
}
