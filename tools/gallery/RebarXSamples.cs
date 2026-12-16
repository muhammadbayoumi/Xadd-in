using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;

namespace mbi.gallery
{
    /// <summary>
    /// RebarX's six tables with sample rows, read through the platform's own read path (<see cref="InMemoryTableStore"/>,
    /// which <see cref="TableReading.Read"/> backs), for the table editor's scenarios (W-S7, #147).
    /// <para>
    /// Every value is the RebarX concept page's, v19 (docs/rebarx/pages/2026-12-16-piles-module-concept-v19): its five
    /// piles A-01 to B-02 (build.py, TABLES["piles"]) and its three types P1 to P3 with their zones (v1.html's model).
    /// The laps are the page's 60; the rest of Preferences is <see cref="RebarXTables.StartingPreferencesRow"/>. The 200
    /// piles of the paging case are made from the page's grid, 3.60 m apart, and are no project's.
    /// </para>
    /// <para>
    /// The column descriptions are the concept page's (build.py, V12DESC and PDESC), the words v13 made Excel's input
    /// messages; ColumnSpec holds no description yet, so the gallery carries them. Where the page's header differs from
    /// the code's (Mark for Type, Cage for Cage length, Piles for Pile count, Bars for Count, Ø for Bar), the description
    /// is the one the page gives that column. A column the page describes not at all gets none.
    /// </para>
    /// </summary>
    public static class RebarXSamples
    {
        public static readonly NumberFormatInfo ExcelNumbers = new NumberFormatInfo { NumberDecimalSeparator = ".", NumberGroupSeparator = "," };

        // ---- the column descriptions, word for word ----

        private const string ZoneNo = "The zone's number, counted from the top of the cage.";
        private const string ZoneLength = "Typed. The zone's length. It is the only depth typed: From and To follow from the lengths above it.";
        private const string ZoneFromTo = "Derived. Where the zone starts and ends, measured down from the top of the cage.";

        public static readonly IReadOnlyDictionary<string, string> PreferencesTips = new Dictionary<string, string>
        {
            ["Stock length"] = "The length of a stock bar, in mm. A longer bar line is cut into stock pieces that lap.",
            ["Longitudinal lap"] = "The lap of the longitudinal bars, in bar diameters. Shorter than 300 mm with one of a type's bars, it is refused for that type (K-03).",
            ["Spiral lap"] = "The lap of the spiral bars, in bar diameters. Under 300 mm it is refused, as the longitudinal lap is.",
            ["Ring lap"] = "The lap that closes a ring, in bar diameters. A welded ring takes its weld length, so it has no minimum.",
            ["Minimum clear spacing"] = "The least clear gap between longitudinal bars, in mm; 100 by default, after MNL-66's drilled pier detail.",
            ["Cover"] = "The clear cover to the cage, in mm, for every type. A type overrides it on its Cage page.",
            ["Size change lap bar"] = "Where the longitudinal bar size changes between two zones, which bar sets the lap: the larger (default) or the smaller.",
            ["Size change lap position"] = "Where that lap sits: the bars above run one lap down past the change (default), or the bars below start one lap above it.",
            ["Added bars start"] = "Where bars added going down start: one lap above the top of the zone that needs them (default), or at that zone's top.",
            ["Lap clear spacing"] = "How the spacing check counts the bars at a lap: the pair as one bar (default), or each bar alone.",
            ["Ring distribution"] = "How a zone's rings are spread: from its top at its spacing with a ring at its bottom (default), evenly with a ring at each end, or from its top alone.",
            ["Spiral end turns"] = "Extra turns at the spiral's top and bottom: one and a half, as ACI 318-19 §25.7.3.4 asks (default), or none, as the workbook.",
        };

        public static readonly IReadOnlyDictionary<string, string> PileTypesTips = new Dictionary<string, string>
        {
            ["Type"] = "Typed. The type's mark; it starts every bar mark, such as P1-04.",
            ["Diameter"] = "Typed. The pile's diameter.",
            ["Cover"] = "Inherited from Preferences, unless the type overrides it: the clear cover from the pile's face to the cage.",
            ["Cage length"] = "Typed. The cage's length, from its top at cut-off down.",
            ["Pile count"] = "Counted from Piles when the type has rows there, else typed. The schedule multiplies by it.",
        };

        public static readonly IReadOnlyDictionary<string, string> LongitudinalTips = new Dictionary<string, string>
        {
            ["No."] = ZoneNo,
            ["Length"] = ZoneLength,
            ["Count"] = "Typed. How many longitudinal bars run in the zone.",
            ["Bar"] = "Typed. The bar diameter. A change between zones is lapped as Preferences says.",
        };

        public static readonly IReadOnlyDictionary<string, string> SpiralTips = new Dictionary<string, string>
        {
            ["No."] = ZoneNo,
            ["Length"] = ZoneLength,
            ["Bar"] = "Typed. The spiral bar's diameter.",
            ["Pitch"] = "Typed. The height of one turn.",
        };

        public static readonly IReadOnlyDictionary<string, string> RingTips = new Dictionary<string, string>
        {
            ["No."] = ZoneNo,
            ["Length"] = ZoneLength,
            ["Bar"] = "Typed. The ring bar's diameter.",
            ["Spacing"] = "Typed. The distance between rings.",
        };

        public static readonly IReadOnlyDictionary<string, string> PilesTips = new Dictionary<string, string>
        {
            ["Pile"] = "Required. The pile's own mark, as on the setting-out plan. Each pile has one row, and no two rows share a mark.",
            ["Type"] = "Required. A mark from Pile types. It gives the pile its diameter, cage and bars; each row counts as one pile of that type.",
            ["Easting"] = "Optional. The pile centre's easting on the project grid, in metres. Used for the drawing's plan.",
            ["Northing"] = "Optional. The pile centre's northing on the project grid, in metres. Used for the drawing's plan.",
            ["Cut-off"] = "Optional. The level, in metres on the project datum, where the pile is cut; the cage starts here.",
            ["Toe"] = "Optional. The level of the pile's bottom, in metres on the project datum. With Cut-off it checks the cage length.",
        };

        public static IReadOnlyDictionary<string, string> TipsOf(TableSchema schema)
        {
            if (schema == RebarXTables.Preferences) return PreferencesTips;
            if (schema == RebarXTables.PileTypes) return PileTypesTips;
            if (schema == RebarXTables.LongitudinalZones) return LongitudinalTips;
            if (schema == RebarXTables.SpiralZones) return SpiralTips;
            if (schema == RebarXTables.RingZones) return RingTips;
            return PilesTips;
        }

        // ---- the rows ----

        public static IReadOnlyList<CellValue[]> PreferencesRows()
        {
            IReadOnlyDictionary<string, CellValue> start = RebarXTables.StartingPreferencesRow();
            var laps = new HashSet<string> { "Longitudinal lap", "Spiral lap", "Ring lap" };
            return new[]
            {
                RebarXTables.Preferences.Columns.Select(c => laps.Contains(c.Header) ? N(60) : start[c.Header]).ToArray()
            };
        }

        /// <summary>Type, Diameter, Cover, Cage length, Pile count: P3 types its cover, the rest leave it to Preferences.</summary>
        public static IReadOnlyList<CellValue[]> PileTypesRows() => new[]
        {
            new[] { T("P1"), N(1200), CellValue.Empty, N(18000), CellValue.Empty },
            new[] { T("P2"), N(900), CellValue.Empty, N(14000), CellValue.Empty },
            new[] { T("P3"), N(600), N(75), N(10000), CellValue.Empty },
        };

        /// <summary>Type, No., Length, Count, Bar.</summary>
        public static IReadOnlyList<CellValue[]> LongitudinalRows() => new[]
        {
            new[] { T("P1"), N(1), N(10000), N(20), N(25) },
            new[] { T("P1"), N(2), N(8000), N(10), N(25) },
            new[] { T("P2"), N(1), N(8000), N(14), N(20) },
            new[] { T("P2"), N(2), N(6000), N(8), N(20) },
            new[] { T("P3"), N(1), N(10000), N(8), N(16) },
        };

        /// <summary>Type, No., Length, Bar, Pitch.</summary>
        public static IReadOnlyList<CellValue[]> SpiralRows() => new[]
        {
            new[] { T("P1"), N(1), N(3000), N(12), N(100) },
            new[] { T("P1"), N(2), N(15000), N(12), N(150) },
            new[] { T("P2"), N(1), N(2500), N(10), N(100) },
            new[] { T("P2"), N(2), N(3500), N(10), N(150) },
            new[] { T("P2"), N(3), N(7500), N(10), N(150) },
            new[] { T("P3"), N(1), N(10000), N(8), N(150) },
        };

        /// <summary>Type, No., Length, Bar, Spacing.</summary>
        public static IReadOnlyList<CellValue[]> RingRows() => new[]
        {
            new[] { T("P1"), N(1), N(18000), N(20), N(2000) },
            new[] { T("P2"), N(1), N(14000), N(16), N(2000) },
            new[] { T("P3"), N(1), N(10000), N(12), N(2000) },
        };

        /// <summary>Pile, Type, Easting, Northing, Cut-off, Toe: the concept page's five piles.</summary>
        public static IReadOnlyList<CellValue[]> PilesRows() => new[]
        {
            new[] { T("A-01"), T("P1"), N(512340.20), N(2731118.45), N(-2.50), N(-20.50) },
            new[] { T("A-02"), T("P1"), N(512343.80), N(2731118.45), N(-2.50), N(-20.50) },
            new[] { T("A-03"), T("P2"), N(512347.40), N(2731118.45), N(-2.50), N(-14.50) },
            new[] { T("B-01"), T("P2"), N(512340.20), N(2731122.05), N(-2.50), N(-15.50) },
            new[] { T("B-02"), T("P3"), N(512343.80), N(2731122.05), N(-3.00), N(-25.00) },
        };

        /// <summary>200 piles on the concept page's grid: rows A to T, ten piles each, 3.60 m apart, its types and levels.</summary>
        public static IReadOnlyList<CellValue[]> ManyPilesRows()
        {
            var rows = new List<CellValue[]>();
            string[] types = { "P1", "P2", "P3" };
            double[] toes = { -20.50, -15.50, -25.00 };
            for (int line = 0; line < 20; line++)
            {
                for (int n = 0; n < 10; n++)
                {
                    int type = (line * 10 + n) % 3;
                    string mark = ((char)('A' + line)).ToString() + "-" + (n + 1).ToString("00", CultureInfo.InvariantCulture);
                    rows.Add(new[]
                    {
                        T(mark), T(types[type]), N(Math.Round(512340.20 + 3.60 * n, 2)), N(Math.Round(2731118.45 + 3.60 * line, 2)),
                        N(type == 2 ? -3.00 : -2.50), N(toes[type])
                    });
                }
            }
            return rows;
        }

        public static IReadOnlyList<CellValue[]> RowsOf(TableSchema schema)
        {
            if (schema == RebarXTables.Preferences) return PreferencesRows();
            if (schema == RebarXTables.PileTypes) return PileTypesRows();
            if (schema == RebarXTables.LongitudinalZones) return LongitudinalRows();
            if (schema == RebarXTables.SpiralZones) return SpiralRows();
            if (schema == RebarXTables.RingZones) return RingRows();
            return PilesRows();
        }

        // ---- the read ----

        /// <summary>The table read through the platform's read path, as the window would get it from Excel.</summary>
        public static TableSnapshot Read(TableSchema schema, IEnumerable<CellValue[]> rows) => Store(schema, rows).Read(schema).Snapshot;

        public static InMemoryTableStore Store(TableSchema schema, IEnumerable<CellValue[]> rows)
        {
            var store = new InMemoryTableStore(Hasher.Instance);
            store.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(), rows);
            return store;
        }

        // ---- what the window derives ----

        /// <summary>
        /// A zone table's From and To (#147): RebarX's own reading, <see cref="PileInput.Read"/>, run on the rows as the window
        /// holds them, so each zone starts where its type's zone above ended, by No., and ends its Length lower.
        /// </summary>
        public static void AddFromTo(TableEditor editor)
        {
            TableSchema schema = editor.Schema;
            Func<IReadOnlyList<TableEditorRow>, IReadOnlyList<PileZoneRow>> zones = rows =>
            {
                TableSnapshot snapshot = Read(schema, rows.Select(r => schema.Columns.Select(c => r[c.Header]).ToArray()));
                PileProject project = PileInput.Read(new WorkbookSnapshot(new[] { snapshot }, 1, Hasher.Instance)).Project;
                if (schema == RebarXTables.LongitudinalZones) return project.Longitudinal;
                if (schema == RebarXTables.SpiralZones) return project.Spiral;
                return project.Rings;
            };
            Func<IReadOnlyList<TableEditorRow>, Func<PileZoneRow, double>, IReadOnlyList<CellValue>> each = (rows, pick) =>
            {
                IReadOnlyList<PileZoneRow> found = zones(rows);
                return rows.Select((r, i) =>
                {
                    PileZoneRow zone = found.FirstOrDefault(z => z.Row == i);
                    return zone == null || double.IsNaN(pick(zone)) ? CellValue.Empty : CellValue.FromNumber(pick(zone));
                }).ToList();
            };

            // The headers are the core's names of the two values, PileTables.From and PileTables.To; RebarXTables names no
            // header for them, since no table holds them.
            editor.AddDerived(new DerivedColumn(PileTables.From, "Length", rows => each(rows, z => z.From), tip: new ColumnTip(PileTables.From, ZoneFromTo)));
            editor.AddDerived(new DerivedColumn(PileTables.To, "Length", rows => each(rows, z => z.To), tip: new ColumnTip(PileTables.To, ZoneFromTo)));
        }

        /// <summary>
        /// PileTypes' italic values (#147): a blank Cover shows Preferences' cover, and a blank Pile count the type's rows in
        /// Piles.
        /// </summary>
        public static void AddTypeFallbacks(TableEditor editor, IReadOnlyList<CellValue[]> piles)
        {
            CellValue cover = RebarXTables.StartingPreferencesRow()["Cover"];
            int typeColumn = RebarXTables.Piles.Columns.ToList().FindIndex(c => c.Header == "Type");
            editor.SetFallback(new BlankFallback("Cover", row => cover));
            editor.SetFallback(new BlankFallback("Pile count", row =>
            {
                string type = row["Type"].ToString().Trim();
                if (type.Length == 0) return CellValue.Empty;
                int count = piles.Count(p => TableReading.KeyComparer.Equals(p[typeColumn].ToString().Trim(), type));
                return CellValue.FromNumber(count);
            }));
        }

        private static CellValue N(double value) => CellValue.FromNumber(value);

        private static CellValue T(string value) => CellValue.FromText(value);

        /// <summary>SHA-256, as the add-in's HashUtility gives it to the platform.</summary>
        private sealed class Hasher : IContentHasher
        {
            public static readonly Hasher Instance = new Hasher();

            public string Sha256Hex(string text)
            {
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                    var hex = new StringBuilder(64);
                    foreach (byte b in hash) hex.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                    return hex.ToString();
                }
            }
        }
    }
}
