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
    /// Scratch, never merged or pushed: the numbers of #1449's owner page, written to the file the DUMP_1449 environment
    /// variable names (an absolute path). It is copied into tests/RebarX.UI.Tests for one run and deleted after it.
    ///
    /// RebarX's core is run as the window runs it (RebarXDrawingTab.ReadOf, RebarXDrawingTab.cs:178-186) on the gallery's
    /// sample rows, typed here from the lines cited at each table, as #1378's page typed them
    /// (docs/rebarx/pages/2026-12-22-results-on-input-pages/DumpResults.cs): the gallery is an x64 WinExe, so this project
    /// cannot reference it cleanly. The masses are the BBS sheet's own: BbsSchedule.Of(input), then BbsMasses.Of, the by-type
    /// row of BbsMasses.cs:106-111. Every rounding is BbsSchedule.Kg (BbsSchedule.cs:159), and #1449's option 1, Mass ÷ piles,
    /// is BbsSchedule.Kg of the core's Mass over the core's count, here and nowhere else.
    ///
    /// Only the pile counts change between runs. The sample counts each type from its rows in Piles (2, 2 and 1). Every other
    /// run types each type's Pile count and leaves the type no rows in Piles, since a type with rows there is counted from them
    /// and a count typed beside them feeds only P-06 (PileScheduleBuilder.cs:213-230). Each run asserts that the count took,
    /// and that each type's bars in one pile are the sample's.
    /// </summary>
    public class DumpMasses1449
    {
        private const string Main = "8c1770f604a586c316dca7596ba1d80698190216";

        /// <summary>The sweep runs every count from 1 to this, through the core.</summary>
        private const int Swept = 40;

        private static readonly string[] Marks = { "P1", "P2", "P3" };

        /// <summary>Concept v26's Pile count of each type, as typed (docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html:276-278).</summary>
        private static readonly double[] Concept = { 24, 16, 30 };

        private static readonly string[] Options = { "today", "option1", "option3" };

        [Fact]
        public void DumpMasses1449ForThePage()
        {
            string path = Environment.GetEnvironmentVariable("DUMP_1449");
            Assert.False(string.IsNullOrWhiteSpace(path), "DUMP_1449 names no file");
            Assert.True(Path.IsPathRooted(path), "DUMP_1449 is not an absolute path: " + path);

            Dictionary<string, CellValue[][]> sample = SampleRows();

            // The sample as the gallery types it: Pile count blank, each type counted from its rows in Piles.
            Measured baseline = Measure(sample);
            Assert.Equal(new[] { 2, 2, 1 }, Marks.Select(m => baseline.Sheet(m).Piles).ToArray());
            Assert.All(Marks, m => Assert.Empty(baseline.Sheet(m).Blocked));

            var runs = new Dictionary<string, object>
            {
                ["sample"] = RunOf("the gallery's rows in Piles (TableEditorSamples.cs:64-71)", baseline, baseline, true),
            };

            // Concept v26's counts, typed, each type with no rows in Piles.
            var conceptCounts = new Dictionary<string, double?>();
            for (int i = 0; i < Marks.Length; i++) conceptCounts[Marks[i]] = Concept[i];
            Measured concept = Measure(WithCounts(sample, conceptCounts));
            for (int i = 0; i < Marks.Length; i++) Assert.Equal((int)Concept[i], concept.Sheet(Marks[i]).Piles);
            runs["concept"] = RunOf("concept v26's Pile count, typed (v26.html:276-278); no rows in Piles", concept, baseline, true);
            string noRows = Signature(concept.Bbs.Schedule.Issues);

            // The sweep: every type typed n, 1 to 40, no rows in Piles. Only the count changes, so every run gives the
            // concept run's findings.
            var sweep = new List<object>();
            var sorted = new Dictionary<string, Dictionary<string, List<object>>>();
            foreach (string m in Marks)
                foreach (string option in Options)
                    sorted[m + "." + option] = new Dictionary<string, List<object>>
                    {
                        ["ok"] = new List<object>(), ["off"] = new List<object>(), ["blank"] = new List<object>(),
                    };
            for (int n = 1; n <= Swept; n++)
            {
                Measured run = Measure(WithCounts(sample, Marks.ToDictionary(m => m, m => (double?)n)));
                Assert.Equal(noRows, Signature(run.Bbs.Schedule.Issues));
                Dictionary<string, object> json = RunOf("typed " + n + " for every type; no rows in Piles", run, baseline, false);
                json["n"] = (double)n;
                foreach (Dictionary<string, object> t in ((List<object>)json["types"]).Cast<Dictionary<string, object>>())
                {
                    Assert.Equal((double)n, t["piles"]);
                    foreach (string option in Options)
                    {
                        var check = t[option] as Dictionary<string, object>;
                        string verdict = check == null ? "blank" : (bool)check["ok"] ? "ok" : "off";
                        sorted[(string)t["mark"] + "." + option][verdict].Add((double)n);
                    }
                }
                sweep.Add(json);
            }

            // No pile: a typed 0 is accepted (P-03, an Info), and the type is written; a blank count with no rows is refused
            // (V-01), and the type is left out.
            Measured typed0 = Measure(WithCounts(sample, Marks.ToDictionary(m => m, m => (double?)0)));
            Assert.All(Marks, m => Assert.Equal(0, typed0.Sheet(m).Piles));
            runs["typed0"] = RunOf("typed 0 for every type; no rows in Piles", typed0, baseline, false);
            Measured blank = Measure(WithCounts(sample, Marks.ToDictionary(m => m, m => (double?)null)));
            Assert.All(Marks, m => Assert.Equal(0, blank.Sheet(m).Piles));
            runs["blank"] = RunOf("Pile count blank for every type; no rows in Piles", blank, baseline, false);

            var summary = new Dictionary<string, object>();
            foreach (string m in Marks)
            {
                var byOption = new Dictionary<string, object>();
                foreach (string option in Options)
                {
                    Dictionary<string, List<object>> v = sorted[m + "." + option];
                    Assert.Equal(Swept, v["ok"].Count + v["off"].Count + v["blank"].Count);
                    byOption[option] = new Dictionary<string, object>
                    {
                        ["ok"] = v["ok"], ["off"] = v["off"], ["blank"] = v["blank"],
                        ["okCount"] = (double)v["ok"].Count, ["offCount"] = (double)v["off"].Count, ["blankCount"] = (double)v["blank"].Count,
                    };
                }
                summary[m] = byOption;
            }

            var dump = new Dictionary<string, object>
            {
                ["model"] = new Dictionary<string, object>
                {
                    ["main"] = Main,
                    ["path"] = "RebarXCalculate.Usable, RebarXCalculate.SnapshotOf, PileInput.Read, PileSchedule.Build (RebarXDrawingTab.ReadOf, RebarXDrawingTab.cs:178-186); BbsSchedule.Of(input), BbsMasses.Of (as RebarXBbs.Of, RebarXCalculate.cs:135-136)",
                    ["kg"] = "BbsSchedule.Kg (BbsSchedule.cs:159): 0.1 kg, half away from zero, through decimal",
                    ["hasher"] = "TextHasher (Fixtures.cs): the gallery hashes with HashUtility; a fingerprint plays no part in the schedule",
                    ["swept"] = (double)Swept,
                },
                ["byTypeColumns"] = BbsMasses.ByTypeColumns.Select(c => (object)c.Header).ToList(),
                ["bbsColumns"] = BbsSchedule.Columns.Select(c => (object)c.Header).ToList(),
                // Each column's number format, as the sheet writes it (ResultColumn.NumberFormat; BbsMasses.cs:53-60,
                // BbsSchedule.cs:78-92): the page draws each number to these digits, with no thousands separator unless
                // a format groups them.
                ["byTypeFormats"] = BbsMasses.ByTypeColumns.Select(c => (object)c.NumberFormat).ToList(),
                ["bbsFormats"] = BbsSchedule.Columns.Select(c => (object)c.NumberFormat).ToList(),
                ["sheet"] = SheetOf(baseline.Bbs),
                ["inputs"] = Inputs(sample),
                ["runs"] = runs,
                ["sweep"] = sweep,
                ["sweepSummary"] = summary,
            };
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, Json(dump), new UTF8Encoding(false));
        }

        // The BBS sheet the sample's press writes, as RebarXBbs.Of builds it (RebarXBbs.cs:63-78): its name, and each block's
        // title with the lines under it (ResultSheet.cs:140-166). The time and the workbook's name only fill the stamp.
        private static object SheetOf(BbsSchedule bbs)
        {
            ResultSheet sheet = Assert.Single(RebarXBbs.Of(bbs, new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero), "Piles.xlsx").Sheets);
            return new Dictionary<string, object>
            {
                ["name"] = sheet.Name,
                ["blocks"] = sheet.Blocks.Select(b => (object)new Dictionary<string, object>
                {
                    ["title"] = b.Title,
                    ["lines"] = b.Lines.Select(l => (object)l).ToList(),
                    ["table"] = b.Table == null ? null : b.Table.Name,
                }).ToList(),
            };
        }

        // ---- the core, as the window runs it, and the sheet's masses ---------------------------------------------------

        private sealed class Measured
        {
            internal Dictionary<string, CellValue[][]> Rows;
            internal PileInput Input;
            internal PileSchedule Window;
            internal BbsSchedule Bbs;
            internal BbsMasses Masses;

            /// <summary>The type in the schedule the sheet's masses were built from.</summary>
            internal PileTypeSchedule Sheet(string mark) => Bbs.Schedule.Types.Single(t => t.Mark == mark);
        }

        // RebarXDrawingTab.ReadOf (RebarXDrawingTab.cs:178-186): the reads usable, one snapshot, PileInput.Read,
        // PileSchedule.Build. Then the sheet's own path for the same input: BbsSchedule.Of(input) and BbsMasses.Of
        // (RebarXCalculate.cs:135, RebarXBbs.cs:66).
        private static Measured Measure(Dictionary<string, CellValue[][]> rows)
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
            PileInput input = PileInput.Read(snapshot);
            PileSchedule window = PileSchedule.Build(input.Project);
            BbsSchedule bbs = BbsSchedule.Of(input);
            Assert.Equal(Signature(window.Issues), Signature(bbs.Schedule.Issues));
            return new Measured { Rows = rows, Input = input, Window = window, Bbs = bbs, Masses = BbsMasses.Of(bbs) };
        }

        // TableEditorSamples.Read (tools/gallery/TableEditorSamples.cs): the platform's own read path.
        private static TableSnapshot Read(TableSchema schema, IEnumerable<IReadOnlyList<CellValue>> rows)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(), rows);
            return store.Read(schema).Snapshot;
        }

        // A copy of the sample with each named type's Pile count typed (null leaves it blank) and the type's rows in Piles
        // removed; every other cell is the sample's.
        private static Dictionary<string, CellValue[][]> WithCounts(Dictionary<string, CellValue[][]> sample, IDictionary<string, double?> counts)
        {
            Dictionary<string, CellValue[][]> rows = sample.ToDictionary(p => p.Key, p => p.Value.Select(r => r.ToArray()).ToArray());
            int type = Index(RebarXTables.PileTypes, RebarXTables.HeaderOf(PileTables.Types, PileTables.Type));
            int count = Index(RebarXTables.PileTypes, RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount));
            int pileType = Index(RebarXTables.Piles, RebarXTables.HeaderOf(PileTables.Piles, PileTables.Type));
            foreach (CellValue[] row in rows[PileTables.Types])
            {
                double? n;
                if (counts.TryGetValue(row[type].Text, out n)) row[count] = n.HasValue ? N(n.Value) : CellValue.Empty;
            }
            rows[PileTables.Piles] = rows[PileTables.Piles].Where(r => !counts.ContainsKey(r[pileType].Text)).ToArray();
            return rows;
        }

        private static int Index(TableSchema schema, string header)
        {
            int i = schema.Columns.Select(c => c.Header).ToList().IndexOf(header);
            Assert.True(i >= 0, header + " is not a column of " + schema.DefaultName);
            return i;
        }

        private static int BbsColumn(string header)
        {
            int i = BbsSchedule.Columns.Select(c => c.Header).ToList().IndexOf(header);
            Assert.True(i >= 0, header + " is not a column of the BBS");
            return i;
        }

        // ---- what is written --------------------------------------------------------------------------------------------

        private static Dictionary<string, object> RunOf(string source, Measured run, Measured baseline, bool full)
        {
            int type = Index(RebarXTables.PileTypes, RebarXTables.HeaderOf(PileTables.Types, PileTables.Type));
            int count = Index(RebarXTables.PileTypes, RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount));
            int pileType = Index(RebarXTables.Piles, RebarXTables.HeaderOf(PileTables.Piles, PileTables.Type));
            var typed = new Dictionary<string, object>();
            var pileRows = new Dictionary<string, object>();
            foreach (string m in Marks)
            {
                typed[m] = Cell(run.Rows[PileTables.Types].Single(r => r[type].Text == m)[count]);
                pileRows[m] = (double)run.Rows[PileTables.Piles].Count(r => r[pileType].Text == m);
            }
            return new Dictionary<string, object>
            {
                ["source"] = source,
                ["typedCount"] = typed,
                ["pileRows"] = pileRows,
                ["types"] = Marks.Select(m => (object)TypeOf(run, baseline, m, full)).ToList(),
                ["byTypeTotal"] = run.Masses.ByType.TotalRow == null ? null : run.Masses.ByType.TotalRow.Select(Cell).ToList(),
                ["hasError"] = run.Bbs.HasError,
                ["issues"] = run.Bbs.Schedule.Issues.Select(Finding).ToList(),
                // The sheet's Summary block, as RebarXBbs.Of writes it (RebarXBbs.cs:65, 72): what a user reads there.
                ["summary"] = BbsSummary.Lines(run.Bbs).Select(l => (object)l).ToList(),
            };
        }

        private static Dictionary<string, object> TypeOf(Measured run, Measured baseline, string mark, bool full)
        {
            PileTypeSchedule type = run.Sheet(mark);
            PileTypeSchedule seen = run.Window.Types.Single(t => t.Mark == mark);
            Assert.Equal(seen.Piles, type.Piles);
            Assert.Equal(seen.KgPerPile, type.KgPerPile);
            IReadOnlyList<CellValue> row = run.Masses.ByType.Rows.Single(r => r[0].Text == mark);
            var t = new Dictionary<string, object>
            {
                ["mark"] = mark,
                ["piles"] = (double)type.Piles,
                ["blocked"] = type.Blocked.Select(b => (object)b.ToString()).ToList(),
                ["kgPerPile"] = type.KgPerPile,
                ["kgTotal"] = type.KgTotal,
                ["row"] = row.Select(Cell).ToList(),
            };
            if (type.Blocked.Count > 0)
            {
                // Left out (BbsMasses.cs:97-104): no masses, under any option.
                Assert.Equal(CellKind.Empty, row[2].Kind);
                Assert.Equal(CellKind.Empty, row[3].Kind);
                t["today"] = null;
                t["option1"] = null;
                t["option3"] = null;
                return t;
            }

            // Only the count changed: the type's bars in one pile are the sample's.
            PileTypeSchedule sampled = baseline.Sheet(mark);
            Assert.Equal(BarsOf(sampled), BarsOf(type));
            Assert.Equal(sampled.KgPerPile, type.KgPerPile);

            int n = type.Piles;
            Assert.Equal((double)n, row[1].Number);
            double perPile = row[2].Number;
            double mass = row[3].Number;
            // BbsMasses.cs:106-111, worked again: Mass sums the bars as printed, Mass per pile rounds KgPerPile once.
            Assert.Equal(BbsSchedule.Kg(type.KgPerPile), perPile);
            Assert.Equal(BbsSchedule.Kg(type.Bars.Sum(b => BbsSchedule.Kg(b.KgTotal))), mass);
            // As a checker reads it off the schedule: the type's rows' Mass column (BbsSchedule.cs:185), added as printed.
            int member = BbsColumn("Member"), barMark = BbsColumn("Bar mark"), massColumn = BbsColumn("Mass");
            List<IReadOnlyList<CellValue>> printed = run.Bbs.Table.Rows.Where(r => r[member].Text == mark).ToList();
            Assert.Equal(type.Bars.Count, printed.Count);
            Assert.Equal(mass, BbsSchedule.Kg(printed.Sum(r => r[massColumn].Number)));
            t["mass"] = mass;
            t["perPile"] = perPile;
            t["printed"] = printed.Select(r => (object)r[massColumn].Number).ToList();
            t["today"] = Check(perPile, n, mass);
            t["option1"] = OptionOne(mass, n);
            t["option3"] = n > 1 ? Check(perPile, n, mass) : null;
            if (full)
            {
                int size = BbsColumn("Type and size"), members = BbsColumn("No. of members"), inEach = BbsColumn("No. in each");
                int total = BbsColumn("Total no."), length = BbsColumn("Length");
                var bars = new List<object>();
                for (int i = 0; i < type.Bars.Count; i++)
                {
                    ScheduleBar b = type.Bars[i];
                    IReadOnlyList<CellValue> r = printed[i];
                    Assert.Equal(b.Mark, r[barMark].Text);
                    bars.Add(new Dictionary<string, object>
                    {
                        ["mark"] = b.Mark,
                        ["role"] = b.Role.ToString(),
                        ["size"] = r[size].Text,
                        ["members"] = r[members].Number,
                        ["inEach"] = r[inEach].Number,
                        ["totalNo"] = r[total].Number,
                        ["length"] = r[length].Number,
                        ["kgEach"] = b.KgEach,
                        ["kgOnePile"] = b.KgEach * b.PerPile,
                        ["kgTotal"] = b.KgTotal,
                        ["mass"] = r[massColumn].Number,
                    });
                }
                t["bars"] = bars;
            }
            return t;
        }

        // #1449's option 1: Mass ÷ piles, from the printed Mass, rounded as the sheet rounds. At no pile, Mass is 0.0 and
        // 0.0 ÷ 0 has no value; Kg goes through decimal, which has none either.
        private static object OptionOne(double mass, int piles)
        {
            try
            {
                return Check(BbsSchedule.Kg(mass / piles), piles, mass);
            }
            catch (OverflowException e)
            {
                Assert.Equal(0, piles);
                return new Dictionary<string, object>
                {
                    ["throws"] = e.GetType().FullName, ["dividend"] = mass, ["divisor"] = (double)piles,
                };
            }
        }

        // The check a reader makes on the row: Mass per pile × Pile count against Mass, each as the sheet prints it, and the
        // difference, printed the same way. It multiplies out when Kg(Mass per pile × Pile count) == Mass.
        private static Dictionary<string, object> Check(double perPile, int piles, double mass)
        {
            double product = BbsSchedule.Kg(perPile * piles);
            return new Dictionary<string, object>
            {
                ["perPile"] = perPile,
                ["product"] = product,
                ["diff"] = BbsSchedule.Kg(product - mass),
                ["ok"] = product == mass,
            };
        }

        private static string BarsOf(PileTypeSchedule type) =>
            string.Join(";", type.Bars.Select(b => b.Mark + " " + b.Bar.ToString("R", CultureInfo.InvariantCulture) + " " + b.Length + " " + b.PerPile));

        private static string Signature(IEnumerable<Issue> issues) =>
            string.Join("\n", issues.Select(i => i.RuleId + " " + i.Severity + " "
                                                 + string.Join(",", i.Data.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value))
                                                 + " " + string.Join(",", i.Blocks.Select(b => b.Kind + ":" + (b.Subject ?? "*")))));

        // ---- the gallery's samples, typed from the lines cited (as #1378's DumpResults.cs) --------------------------------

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
                // RebarXScenarios.SampleRows (tools/gallery/RebarXScenarios.cs:189-190): Type, No., Length, Bar, Pitch.
                [PileTables.Spiral] = new[] { Row("P1", 1, 3000, 12, 100), Row("P1", 2, 15000, 12, 150), Row("P2", 1, 14000, 10, 150), Row("P3", 1, 10000, 10, 200) },
                // RebarXScenarios.cs:191-192: Type, No., Length, Bar, Spacing.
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
                // RebarXScenarios.cs:194-195, added with Samples(all: true) (:177): Cap, Thickness.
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

        // An issue as the core gives it, and as a user reads it: BbsSummary.Item words it for the sheet's Summary and for the
        // window's Issues tab alike (BbsSummary.cs:81-92, RebarXFindings.cs:61), a blank value (NaN) as "empty".
        private static object Finding(Issue issue) => new Dictionary<string, object>
        {
            ["rule"] = issue.RuleId,
            ["severity"] = issue.Severity.ToString(),
            ["data"] = issue.Data.ToDictionary(p => p.Key, p => (object)p.Value),
            ["blocks"] = issue.Blocks.Select(b => (object)(b.Kind + ":" + (b.Subject ?? "*"))).ToList(),
            ["item"] = BbsSummary.Item(issue),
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

        // ---- JSON, by hand: the test project has no serializer -----------------------------------------------------------

        private static readonly char Backslash = (char)92;

        private static string Json(object value)
        {
            var sb = new StringBuilder();
            Write(sb, value, 0);
            return sb.ToString();
        }

        private static void Write(StringBuilder sb, object value, int depth)
        {
            string pad = new string(' ', depth);
            switch (value)
            {
                case null:
                    sb.Append("null");
                    break;
                case string s:
                    sb.Append('"');
                    foreach (char ch in s)
                    {
                        if (ch == '"' || ch == Backslash) sb.Append(Backslash).Append(ch);
                        else if (ch < 0x20 || ch > 0x7e) sb.Append(Backslash).Append('u').Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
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
                    int k = 0;
                    foreach (KeyValuePair<string, object> pair in map)
                    {
                        sb.Append(pad).Append(' ');
                        Write(sb, pair.Key, depth + 1);
                        sb.Append(": ");
                        Write(sb, pair.Value, depth + 1);
                        sb.Append(++k < map.Count ? ",\n" : "\n");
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
                    throw new InvalidOperationException("No JSON for " + value.GetType());
            }
        }
    }
}
