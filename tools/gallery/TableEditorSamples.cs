using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbiXaddin.Core;

namespace mbi.gallery
{
    /// <summary>
    /// RebarX's six tables with sample rows, read through the platform's own read path (<see cref="InMemoryTableStore"/>),
    /// for the table editor's scenarios (W-S7, #147).
    /// <para>
    /// The values are the RebarX concept page's, v19 (docs/rebarx/pages/2026-12-16-piles-module-concept-v19): its five
    /// piles A-01 to B-02 and its three types P1 to P3 with their zones. Settings is <see cref="RebarXTables.StartingSettingsRow"/>
    /// with the page's laps, 60. The 200 piles of the scrolled state are made from the page's grid, 3.60 m apart, and are
    /// no project's.
    /// </para>
    /// </summary>
    public static class TableEditorSamples
    {
        /// <summary>Excel's separators on an English Windows: the point and the comma.</summary>
        public static readonly NumberFormatInfo ExcelNumbers = new NumberFormatInfo { NumberDecimalSeparator = ".", NumberGroupSeparator = "," };

        /// <summary>
        /// Every header's tooltip: ColumnSpec holds no description yet (#577), so the gallery shows the placeholder rather
        /// than borrow the concept page's sentences (#147 item 18).
        /// </summary>
        public const string TipPending = "[words pending #577]";

        public static IReadOnlyList<CellValue[]> SettingsRows()
        {
            IReadOnlyDictionary<string, CellValue> start = RebarXTables.StartingSettingsRow();
            var laps = new HashSet<string> { "Longitudinal lap", "Spiral lap", "Ring lap" };
            return new[] { RebarXTables.Settings.Columns.Select(c => laps.Contains(c.Header) ? N(60) : start[c.Header]).ToArray() };
        }

        /// <summary>
        /// Type, Diameter, Cover, Cage length, Pile count, Bottom cover: P3 types its cover, 100, made for this state so that it
        /// differs from Settings' 75; the rest leave it, and every bottom cover, to Settings (#1304). Then CSL tube count and
        /// Test pile (#1132): P1 leaves its count to the rule, 4 for 1200 mm, P2 types 0, none, and P3 types 6 and is a test
        /// pile. A build that leaves the two out drops them.
        /// </summary>
        public static IReadOnlyList<CellValue[]> PileTypesRows() => new[]
        {
            TypeRow(T("P1"), N(1200), CellValue.Empty, N(18000), CellValue.Empty, CellValue.Empty, CellValue.Empty, CellValue.Empty),
            TypeRow(T("P2"), N(900), CellValue.Empty, N(14000), CellValue.Empty, CellValue.Empty, N(0), CellValue.Empty),
            TypeRow(T("P3"), N(600), N(100), N(10000), CellValue.Empty, CellValue.Empty, N(6), T("Yes")),
        };

        // The two last columns are only in a build that shows the inputs no output reads yet (RebarXTables.ShowsUnreadInputs).
        private static CellValue[] TypeRow(params CellValue[] cells) => cells.Take(RebarXTables.PileTypes.Columns.Count).ToArray();

        /// <summary>Type, No., Length, Count, Bar, Bars per bundle (blank, single bars), Raise lap by (blank, as Settings).</summary>
        public static IReadOnlyList<CellValue[]> LongitudinalRows() => new[]
        {
            new[] { T("P1"), N(1), N(10000), N(20), N(25), CellValue.Empty, CellValue.Empty },
            new[] { T("P1"), N(2), N(8000), N(10), N(25), CellValue.Empty, CellValue.Empty },
            new[] { T("P2"), N(1), N(8000), N(14), N(20), CellValue.Empty, CellValue.Empty },
            new[] { T("P2"), N(2), N(6000), N(8), N(20), CellValue.Empty, CellValue.Empty },
            new[] { T("P3"), N(1), N(10000), N(8), N(16), CellValue.Empty, CellValue.Empty },
        };

        /// <summary>Pile, Type, Easting, Northing, Cut-off, Toe, On key plan: the concept page's five piles.</summary>
        public static IReadOnlyList<CellValue[]> PilesRows() => new[]
        {
            // Row A stands on a working platform at +0.50 m (#1132); row B on none.
            Pile("A-01", "P1", 512340.20, 2731118.45, -2.50, -20.50, 0.50),
            Pile("A-02", "P1", 512343.80, 2731118.45, -2.50, -20.50, 0.50),
            Pile("A-03", "P2", 512347.40, 2731118.45, -2.50, -14.50, 0.50),
            Pile("B-01", "P2", 512340.20, 2731122.05, -2.50, -15.50),
            Pile("B-02", "P3", 512343.80, 2731122.05, -3.00, -25.00),
        };

        /// <summary>«خ-١» (Arabic letter khah, a hyphen, Arabic-Indic one): a mark as an Arabic project writes it, made for this state.</summary>
        public const string ArabicMark = "\u062E-\u0661";

        /// <summary>An easting typed in Arabic-Indic digits, ٥١٢٣٤٧٫٤٠: text to Excel, so stage 1 refuses it in a number column.</summary>
        public const string ArabicEasting = "\u0665\u0661\u0662\u0663\u0664\u0667\u066B\u0664\u0660";

        /// <summary>The concept page's five piles and one more at B-03's place, marked <see cref="ArabicMark"/> (#566).</summary>
        public static IReadOnlyList<CellValue[]> PilesWithArabicMark()
        {
            List<CellValue[]> rows = PilesRows().ToList();
            rows.Add(Pile(ArabicMark, "P2", 512347.40, 2731122.05, -2.50, -15.50));
            return rows;
        }

        /// <summary>200 piles on the concept page's grid: rows A to T, ten piles each, 3.60 m apart.</summary>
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
                    rows.Add(Pile(mark, types[type], Math.Round(512340.20 + 3.60 * n, 2), Math.Round(2731118.45 + 3.60 * line, 2),
                                  type == 2 ? -3.00 : -2.50, toes[type]));
                }
            }
            return rows;
        }

        /// <summary>The sample rows of one of RebarX's tables; Piles for any table without its own.</summary>
        public static IReadOnlyList<CellValue[]> RowsOf(TableSchema schema)
        {
            if (schema == RebarXTables.Settings) return SettingsRows();
            if (schema == RebarXTables.PileTypes) return PileTypesRows();
            if (schema == RebarXTables.LongitudinalZones) return LongitudinalRows();
            return PilesRows();
        }

        /// <summary>The table read through the platform's read path, as the window would get it from Excel.</summary>
        public static TableSnapshot Read(TableSchema schema, IEnumerable<IReadOnlyList<CellValue>> rows)
        {
            var store = new InMemoryTableStore(Hasher.Instance);
            store.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(), rows);
            return store.Read(schema).Snapshot;
        }

        /// <summary>
        /// A zone table's From and To (#147, #986): the window's own italic columns (<see cref="RebarXDerived.ZoneSpans"/>),
        /// worked out by RebarX's reading from the rows as the window holds them.
        /// </summary>
        public static void AddFromTo(TableEditor editor)
        {
            foreach (DerivedColumn derived in RebarXDerived.ZoneSpans(editor.Schema, () => editor.NumberFormat)) editor.AddDerived(derived);
        }

        /// <summary>
        /// Pile types' italic values (#147, #986), the window's own (<see cref="RebarXDerived.TypeFallbacks"/>): a blank Cover
        /// shows the starting Settings row's cover, and a blank Pile count the type's piles in <see cref="PilesRows"/>.
        /// </summary>
        public static void AddTypeFallbacks(TableEditor editor)
        {
            IReadOnlyDictionary<string, CellValue> start = RebarXTables.StartingSettingsRow();
            TableSnapshot settings = Read(RebarXTables.Settings, new[] { RebarXTables.Settings.Columns.Select(c => start[c.Header]).ToArray() });
            TableSnapshot piles = Read(RebarXTables.Piles, PilesRows());
            foreach (BlankFallback fallback in RebarXDerived.TypeFallbacks(settings, piles)) editor.SetFallback(fallback);
        }

        /// <summary>A pile; its On key plan is blank, as a new row leaves it.</summary>
        private static CellValue[] Pile(string mark, string type, double easting, double northing, double cutOff, double toe,
                                        double? platform = null)
        {
            var row = new List<CellValue> { T(mark), T(type), N(easting), N(northing), N(cutOff), N(toe) };
            while (row.Count < RebarXTables.Piles.Columns.Count) row.Add(CellValue.Empty);
            int at = RebarXTables.CoreColumns(PileTables.Piles).ToList().IndexOf(PileTables.Platform);
            if (platform.HasValue && at >= 0) row[at] = N(platform.Value);
            return row.ToArray();
        }

        private static CellValue N(double value) => CellValue.FromNumber(value);

        private static CellValue T(string value) => CellValue.FromText(value);

        /// <summary>
        /// The add-in's own hashing, HashUtility, as the host gives it to the platform (ShellHostServices); the RebarX
        /// scenarios that take data hash with it too.
        /// </summary>
        internal sealed class Hasher : IContentHasher
        {
            public static readonly Hasher Instance = new Hasher();

            public string Sha256Hex(string text) => HashUtility.Sha256Hex(text);
        }
    }
}
