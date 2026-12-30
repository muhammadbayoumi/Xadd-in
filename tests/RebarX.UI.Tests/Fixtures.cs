using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui;

namespace RebarX.UI.Tests
{
    /// <summary>A hasher that answers with the text it was given: the fingerprints play no part in these tests.</summary>
    internal sealed class TextHasher : IContentHasher
    {
        public static readonly TextHasher Instance = new TextHasher();

        public string Sha256Hex(string text) => text;
    }

    /// <summary>
    /// Tables shaped as Excel gives them (a 1-based object[,] of Value2), read through the platform's own reader. The
    /// header row is row 4, under the title, the description and a blank line, as the input tables' page draws each
    /// sheet (docs/rebarx/pages/2026-12-10-input-tables-drawn), so the first body row is row 5.
    /// </summary>
    internal static class Sheet
    {
        public const int HeaderRow = 4;

        /// <summary>The Int32 Excel gives for an error: 0x800A0000 plus its code, such as 2042 for #N/A.</summary>
        public static int Error(int code) => unchecked((int)0x800A0000) + code;

        /// <summary>Reads a table with the schema's headers in its order; a null cell is empty, and a row shorter than the headers ends in empty cells.</summary>
        public static TableSnapshot Read(TableSchema schema, params object[][] rows)
            => ReadUnder(schema, schema.Columns.Select(c => (object)c.Header).ToArray(), rows);

        /// <summary>
        /// Reads a table with the headers given, in the order given. Its own name, because an overload of Read taking the
        /// headers would win the call Read(schema, oneRow) and take that row for the headers.
        /// </summary>
        public static TableSnapshot ReadUnder(TableSchema schema, object[] headers, params object[][] rows)
            => ReadAs(schema, schema.DefaultName, headers, rows);

        /// <summary>Reads a table found under another Excel name than the one it is created with, as a renamed table is.</summary>
        public static TableSnapshot ReadNamed(TableSchema schema, string excelName, params object[][] rows)
            => ReadAs(schema, excelName, schema.Columns.Select(c => (object)c.Header).ToArray(), rows);

        private static TableSnapshot ReadAs(TableSchema schema, string excelName, object[] headers, object[][] rows)
        {
            object[][] full = rows.Select(r => r.Select(AsValue2).Concat(Enumerable.Repeat<object>(null, Math.Max(0, headers.Length - r.Length))).ToArray())
                                  .ToArray();
            var raw = new RawTable(excelName, HeaderRow, headers.Length, Block(new[] { headers }), full.Length,
                                   full.Length == 0 ? null : Block(full), full.Length == 0 ? null : (object)false);
            return TableReading.Read(schema, raw, TextHasher.Instance);
        }

        public static WorkbookSnapshot Workbook(params TableSnapshot[] tables) => new WorkbookSnapshot(tables, 1, TextHasher.Instance);

        public static object[] Row(params object[] cells) => cells;

        /// <summary>
        /// A cell as Value2 gives it: Excel gives every number as a double and an error as an Int32 (SP-E1 Q8, #128), so a
        /// whole number written here as an int is the double it stands for, and an error code stays as it is.
        /// </summary>
        private static object AsValue2(object cell)
        {
            const int ErrorMask = unchecked((int)0xFFFF0000);
            const int ErrorBase = unchecked((int)0x800A0000);
            return cell is int whole && (whole & ErrorMask) != ErrorBase ? (double)whole : cell;
        }

        private static object[,] Block(IReadOnlyList<object[]> rows)
        {
            var block = (object[,])Array.CreateInstance(typeof(object), new[] { rows.Count, rows[0].Length }, new[] { 1, 1 });
            for (int r = 0; r < rows.Count; r++)
            {
                for (int c = 0; c < rows[r].Length; c++)
                    block[r + 1, c + 1] = rows[r][c];
            }
            return block;
        }
    }

    /// <summary>
    /// The example pile type P1 of the RebarX model, case example-p1 (tools/rebarx/pile_model.py), typed into the seven
    /// tables, and the same project built in code. Its 24 piles stand on a grid of the test's own, all under the pile cap
    /// PC1, 1500 mm thick (#788), and the embedment is blank.
    /// </summary>
    internal static class Example
    {
        /// <summary>
        /// The model's total for example-p1, kg (tools/rebarx/pile_model.py, schedule(example-p1)["kgTotal"]): the bars that
        /// stop at 10 m end there, Bars past zone change's default (#1494, #1500), and the spiral laps where its zones meet (#1214).
        /// </summary>
        public const double ModelKgTotal = 39563.68861483795;

        public static object[] SettingsRow() => Sheet.Row(12000, 60, 60, 60, 100, 75, "Larger", "One lap above",
                                                          "Pair as one bar", "From top with bottom ring", "One and a half",
                                                          true, "BS 8666:2005", "Type", 0, null);

        // Preserve the three-section example used for sheet navigation and numbering.
        internal static object[] ExampleDrawingSettings(params object[] fields)
        {
            var row = WithBottomCover(SettingsRow().Concat(fields).ToArray());
            int index = RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.CageSections);
            Array.Resize(ref row, index + 1);
            row[index] = "Same steel once";
            return row;
        }

        /// <summary>Each table's rows as typed, by table id.</summary>
        public static Dictionary<string, object[][]> Rows()
        {
            return new Dictionary<string, object[][]>
            {
                [PileTables.Settings] = new[] { ExampleDrawingSettings() },
                [PileTables.Types] = new[] { Sheet.Row("P1", 1200, 75, 18000, 24) },
                [PileTables.Longitudinal] = new[] { Sheet.Row("P1", 1, 10000, 20, 25), Sheet.Row("P1", 2, 8000, 10, 25) },
                [PileTables.Spiral] = new[] { Sheet.Row("P1", 1, 3000, 12, 100), Sheet.Row("P1", 2, 15000, 12, 150) },
                [PileTables.Rings] = new[] { Sheet.Row("P1", 1, 18000, 20, 2000) },
                [PileTables.Piles] = PileCells().ToArray(),
                [PileTables.Caps] = new[] { Sheet.Row("PC1", 1500) },
                // The sheet's blocks' tables (#1264), empty as creation leaves them.
                [PileTables.Parties] = new object[0][],
                [PileTables.Revisions] = new object[0][],
                [PileTables.References] = new object[0][],
            };
        }

        public static TableSnapshot Settings(params object[][] rows)
            => Sheet.Read(RebarXTables.Settings, (rows.Length == 0 ? new[] { SettingsRow() } : rows).Select(WithBottomCover).ToArray());

        /// <summary>
        /// A Settings row that stops before Bottom cover, given 0 there: example-p1's cage reaches its toe, so the model types
        /// no bottom cover for it (#1304), where a blank one is 75 mm. A row that reaches the column keeps its own.
        /// </summary>
        private static object[] WithBottomCover(object[] row)
        {
            int at = RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.BottomCover);
            return row.Length > at ? row : row.Concat(Enumerable.Repeat<object>(null, at - row.Length)).Concat(new object[] { 0 }).ToArray();
        }

        /// <summary>
        /// The example's Settings with another stock length. From 18,000 mm a stock bar holds the example's longest run, so
        /// not even its cutting notice is left (#1447).
        /// </summary>
        public static TableSnapshot SettingsWithStock(double stock)
        {
            object[] row = SettingsRow();
            row[0] = stock;
            return Settings(row);
        }

        public static TableSnapshot Table(string table) => Sheet.Read(RebarXTables.Find(table), Rows()[table]);

        /// <summary>The ten tables; a table given replaces the example's of its id.</summary>
        public static WorkbookSnapshot Workbook(params TableSnapshot[] instead)
        {
            return Sheet.Workbook(RebarXTables.All.Select(t => instead.FirstOrDefault(i => i.TableId == t.TableId) ?? Table(t.TableId)).ToArray());
        }

        /// <summary>
        /// A crane that lifts every test's cage whole, mm: for a test of another rule on a cage longer than a stock bar, which
        /// a blank limit makes in more than one (#1222).
        /// </summary>
        internal const double AnyCage = 200000;

        /// <summary>
        /// The same project, built in code with the rows' places in the read, on BS 8666:2005 as its Settings row names it
        /// (#1555: a project built in code otherwise takes 2020, a new project's).
        /// </summary>
        public static PileProject InCode()
        {
            return new PileProject(
                new PilePreferences(12000, 60, 60, 60, 100, cover: 75, barShapeReference: BarShapeReference.Bs8666Of2005),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 18000, 24) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 18000, 20, 2000) },
                Enumerable.Range(0, 24).Select(i => new PileRow(i, Mark(i), "P1", X(i), Y(i), -2.5, -20.575, cap: "PC1")),
                new[] { new PileCapRow(0, "PC1", 1500) });
        }

        private static IEnumerable<object[]> PileCells() => Enumerable.Range(0, 24).Select(i => Sheet.Row(Mark(i), "P1", X(i), Y(i), -2.5, -20.575, null, null, "PC1"));

        private static string Mark(int i) => "P" + (i + 1).ToString(CultureInfo.InvariantCulture);

        private static double X(int i) => 1000 + 3.6 * (i % 6);

        private static double Y(int i) => 2000 + 3.6 * (i / 6);
    }

    /// <summary>The options of the Settings table: the core's name of each column, and the enum it is read as.</summary>
    internal static class Options
    {
        public static readonly IReadOnlyDictionary<string, Type> All = new Dictionary<string, Type>
        {
            [PileTables.BarPastSizeChange] = typeof(BarPastSizeChange),
            [PileTables.AddedBarsStart] = typeof(AddedBarsStart),
            [PileTables.LapClearSpacing] = typeof(LapClearSpacing),
            [PileTables.RingDistribution] = typeof(RingDistribution),
            [PileTables.SpiralEndTurns] = typeof(SpiralEndTurns),
            [PileTables.BarShapeReference] = typeof(BarShapeReference),
            [PileTables.KeyPlanPiles] = typeof(KeyPlanPiles),
            [PileTables.BarsPastZoneChange] = typeof(BarsPastZoneChange),
            [PileTables.TestPileTitle] = typeof(TestPileTitle),
            [PileTables.SettingOutPiles] = typeof(SettingOutPiles),
            [PileTables.CoordinateGrid] = typeof(CoordinateGrid),
            [PileTables.SpiralAtCageJoint] = typeof(SpiralAtCageJoint),
            [PileTables.FullStockBars] = typeof(FullStockBars),
            [PileTables.DetailingReference] = typeof(DetailingReference),
            [PileTables.ZoneLengths] = typeof(ZoneLengths),
            [PileTables.VaryingLevels] = typeof(VaryingLevels),
        };

        /// <summary>The value an option holds in the preferences read, as its number.</summary>
        public static int Of(PilePreferences settings, string column)
        {
            object value = typeof(PilePreferences).GetProperty(column).GetValue(settings);
            return Convert.ToInt32(value, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>A schedule as text, every number in G17, so two schedules compare in full and a difference shows where.</summary>
    internal static class Show
    {
        public static string Schedule(PileSchedule schedule)
        {
            var lines = new List<string> { "kg " + G(schedule.KgTotal) };
            foreach (PileTypeSchedule type in schedule.Types)
            {
                lines.Add("type " + type.Mark + " piles " + type.Piles + " kg/pile " + G(type.KgPerPile) + " kg " + G(type.KgTotal)
                          + (type.Cap == null ? " no cap" : " cap " + G(type.Cap.Thickness) + " embedment " + G(type.Cap.Embedment)));
                lines.AddRange(type.Placements.Select(b => "  " + b.Mark + " " + b.Bar.ShapeCode + " " + BarShapes.SteelLetter(b.Bar.ShapeReference) + G(b.Bar.Bar) + " L" + b.Bar.Length + " x" + b.PerPile
                                                     + " from " + G(b.From) + " to " + G(b.To) + " kg " + G(b.Bar.KgTotal)));
            }
            lines.AddRange(schedule.Piles.Select(p => "pile " + p.Row.Row + " " + p.Row.Mark + " of " + p.TypeMark + " under " + p.Row.Cap));
            lines.AddRange(schedule.Issues.Select(Issue));
            return string.Join("\n", lines);
        }

        public static string Issue(Issue issue)
            => "issue " + issue.RuleId + " " + issue.Severity + " " + string.Join(", ", issue.Cells.Select(c => c.Table + "[" + c.Row + "]." + c.Column));

        private static string G(double value) => value.ToString("G17", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// #1447's cutting notices, K-04 to K-06: Info on how a longitudinal run is cut, which stops nothing. A test that wants
    /// a schedule without issues takes it without these, as the example's own run of 18,000 mm over 12,000 mm stock bars
    /// gives one.
    /// </summary>
    internal static class Cutting
    {
        private static readonly string[] Rules = { PileRules.LastBarHalfLap, PileRules.LapOnLap, PileRules.RunOverStock, PileRules.CageSplitByStock };

        public static bool Notice(Issue issue) => Rules.Contains(issue.RuleId);

        public static IEnumerable<Issue> ButNotices(IEnumerable<Issue> issues) => issues.Where(i => !Notice(i));
    }

    /// <summary>What stands beside the user's own columns, and the words each says.</summary>
    internal static class ColumnWords
    {
        internal static IEnumerable<(string Table, string Header, string Words)> Columns()
        {
            var results = new RebarXResults(new RebarXReads(null, null, () => null));
            foreach (var column in RebarXDerived.TypeFallbacks(null, null))
                yield return (PileTables.Types, column.Header, column.Description);
            foreach (var column in results.TypeColumns(RebarXTables.PileTypes))
                yield return (PileTables.Types, column.Header, column.Description);
            foreach (TableSchema zones in new[] { RebarXTables.LongitudinalZones, RebarXTables.SpiralZones, RebarXTables.RingZones })
                foreach (var column in RebarXDerived.ZoneSpans(zones, () => System.Globalization.CultureInfo.InvariantCulture.NumberFormat).Concat(results.ZoneColumns(zones)))
                    yield return (zones.TableId, column.Header, column.Description);
            foreach (var column in RebarXDerived.SettingsFallbacks())
                yield return (PileTables.Settings, column.Header, column.Description);
        }
    }

    /// <summary>A host's services with nothing behind them: work runs where it is asked, no wait ends by itself, and nothing is logged.</summary>
    internal sealed class NoHost : IModuleLog, IValidationScheduler
    {
        public IDisposable After(TimeSpan delay, Action action) => null;
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        public void Info(string message) { }
        public void Warning(string message) { }
        public void Error(string message, Exception exception) { }
    }
}
