using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// What one press read from RebarX's six tables, as the core takes it, and where each row it read sits (plan #310,
    /// part R1). The core cites a row by its 0-based place in its table's read, so every row the platform read becomes a
    /// core row in the same place, in the same order: the platform skips a fully blank row, and keeps a row with findings,
    /// a row without a key and a row whose key another shares (#310 issuecomment-7645429423, after #303
    /// issuecomment-7575940330, item 4). A cell then reaches the core as the core reads its inputs (<see cref="PileProject"/>):
    /// - a number that is blank or not a number (text, TRUE or FALSE, an error) as NaN, which V-01 refuses;
    /// - a pile's coordinate or level left blank as null, and one that is not a number as NaN;
    /// - a mark as Excel shows it, a number in it as the platform writes its key, and an error as "";
    /// - an option left blank as its choice numbered 0, the recommended one (#278 item 11), and an option that holds none
    ///   of its choices as a number outside them, which V-01 refuses, so a mistyped option never becomes the default.
    /// The platform reports some of the same cells in its own words, such as a blank lap. The owner chose one finding per
    /// cell, the platform's with the core's folded under it, repeated keys included; R3 builds it, where findings are
    /// first shown (#335 issuecomment-7671650049, #334).
    /// </summary>
    public sealed class PileInput
    {
        /// <summary>The number an option that holds none of its choices reaches the core as: no option's.</summary>
        private const int NotAChoice = -1;

        private readonly IReadOnlyDictionary<string, TableSnapshot> _tables;

        private PileInput(PileProject project, IReadOnlyDictionary<string, TableSnapshot> tables)
        {
            Project = project;
            _tables = tables;
        }

        /// <summary>The six tables as the core takes them.</summary>
        public PileProject Project { get; }

        /// <summary>
        /// Maps a read of the six tables, each found by its table id (<see cref="RebarXTables"/>). A table the read lacks is
        /// an empty table. The Settings table is read from its first row; without one, its numbers are blank and its
        /// options take their recommended choices. The platform's own findings say what is wrong with either.
        /// </summary>
        public static PileInput Read(WorkbookSnapshot read)
        {
            if (read == null) throw new ArgumentNullException(nameof(read));
            IReadOnlyDictionary<string, TableSnapshot> tables = read.Tables;

            RowSnapshot settings = RowsOf(tables, PileTables.Settings).FirstOrDefault();
            Func<string, CellValue> setting = column => settings == null ? CellValue.Empty : Cell(settings, PileTables.Settings, column);

            var project = new PileProject(
                new PileSettings(
                    Number(setting(PileTables.StockLength)),
                    Number(setting(PileTables.LapLongitudinal)),
                    Number(setting(PileTables.LapSpiral)),
                    Number(setting(PileTables.LapRing)),
                    Number(setting(PileTables.MinClearSpacing)),
                    Option<SizeChangeLapBar>(PileTables.SizeChangeLapBar, setting),
                    Option<SizeChangeLapPosition>(PileTables.SizeChangeLapPosition, setting),
                    Option<AddedBarsStart>(PileTables.AddedBarsStart, setting),
                    Option<LapClearSpacing>(PileTables.LapClearSpacing, setting),
                    Option<RingDistribution>(PileTables.RingDistribution, setting),
                    Option<SpiralEndTurns>(PileTables.SpiralEndTurns, setting)),
                Map(tables, PileTables.Types, (i, cell) => new PileTypeRow(i, Mark(cell(PileTables.Type)), Number(cell(PileTables.Diameter)),
                    Number(cell(PileTables.Cover)), Number(cell(PileTables.CageLength)), Number(cell(PileTables.PileCount)))),
                Map(tables, PileTables.Longitudinal, (i, cell) => new LongitudinalZoneRow(i, Mark(cell(PileTables.Type)),
                    Number(cell(PileTables.From)), Number(cell(PileTables.To)), Number(cell(PileTables.Count)), Number(cell(PileTables.Bar)))),
                Map(tables, PileTables.Spiral, (i, cell) => new SpiralZoneRow(i, Mark(cell(PileTables.Type)),
                    Number(cell(PileTables.From)), Number(cell(PileTables.To)), Number(cell(PileTables.Bar)), Number(cell(PileTables.Pitch)))),
                Map(tables, PileTables.Rings, (i, cell) => new RingZoneRow(i, Mark(cell(PileTables.Type)),
                    Number(cell(PileTables.From)), Number(cell(PileTables.To)), Number(cell(PileTables.Bar)), Number(cell(PileTables.Spacing)))),
                Map(tables, PileTables.Piles, (i, cell) => new PileRow(i, Mark(cell(PileTables.Pile)), Mark(cell(PileTables.Type)),
                    Optional(cell(PileTables.X)), Optional(cell(PileTables.Y)), Optional(cell(PileTables.CutOff)), Optional(cell(PileTables.Toe)))));

            return new PileInput(project, tables);
        }

        /// <summary>
        /// The cell an issue cites (<see cref="Issue.Cells"/>), or <c>null</c> for <see cref="SourceRef.None"/>. A table
        /// and a column are the core's names; one the tables do not hold is the core's mistake, and throws
        /// <see cref="KeyNotFoundException"/>. A row the read does not hold, such as the Settings row of a table without
        /// one, names its table and, when the issue names one, its column, with <see cref="InputCell.SheetRow"/> 0 and no key.
        /// </summary>
        public InputCell Find(SourceRef source)
        {
            if (source.Table == null) return null;

            TableSchema schema = RebarXTables.Find(source.Table);
            if (schema == null) throw new KeyNotFoundException("RebarX has no table '" + source.Table + "'.");
            string header = source.Column == null ? null : RebarXTables.HeaderOf(source.Table, source.Column);

            TableSnapshot table;
            _tables.TryGetValue(schema.TableId, out table);
            string excelName = table != null ? table.ExcelName : schema.DefaultName;
            if (table == null || source.Row < 0 || source.Row >= table.Rows.Count)
                return new InputCell(schema.TableId, excelName, 0, null, header);

            RowSnapshot row = table.Rows[source.Row];
            return new InputCell(schema.TableId, excelName, row.SheetRow, row.Key, header);
        }

        private static IReadOnlyList<RowSnapshot> RowsOf(IReadOnlyDictionary<string, TableSnapshot> tables, string table)
        {
            TableSnapshot read;
            return tables.TryGetValue(table, out read) ? read.Rows : (IReadOnlyList<RowSnapshot>)new RowSnapshot[0];
        }

        /// <summary>Each row of a table in the read's order, built with its place in the read and its cells by the core's names.</summary>
        private static IEnumerable<T> Map<T>(IReadOnlyDictionary<string, TableSnapshot> tables, string table,
                                             Func<int, Func<string, CellValue>, T> build)
        {
            IReadOnlyList<RowSnapshot> rows = RowsOf(tables, table);
            var built = new List<T>(rows.Count);
            for (int i = 0; i < rows.Count; i++)
            {
                RowSnapshot row = rows[i];
                built.Add(build(i, column => Cell(row, table, column)));
            }
            return built;
        }

        private static CellValue Cell(RowSnapshot row, string table, string column) => row[RebarXTables.HeaderOf(table, column)];

        private static double Number(CellValue cell) => cell.Kind == CellKind.Number ? cell.Number : double.NaN;

        private static double? Optional(CellValue cell) => cell.IsBlank ? (double?)null : Number(cell);

        private static string Mark(CellValue cell) => cell.Kind == CellKind.Error ? string.Empty : cell.ToString();

        private static T Option<T>(string column, Func<string, CellValue> setting) where T : struct, Enum
        {
            CellValue cell = setting(column);
            if (cell.IsBlank) return default(T);
            int? number = RebarXTables.ChoiceNumber(column, cell);
            return (T)Enum.ToObject(typeof(T), number ?? NotAChoice);
        }
    }

    /// <summary>Where a cell the core cites sits in the workbook: its table, its row and its column.</summary>
    public sealed class InputCell
    {
        internal InputCell(string tableId, string excelName, int sheetRow, string key, string header)
        {
            TableId = tableId;
            ExcelName = excelName;
            SheetRow = sheetRow;
            Key = key;
            Header = header;
        }

        /// <summary>The table's id, the core's name of it, such as "PileTypes".</summary>
        public string TableId { get; }

        /// <summary>The Excel table's name as the read found it, or the name it is created with when the read lacks it.</summary>
        public string ExcelName { get; }

        /// <summary>The row on the sheet, counted from 1; 0 when the cell names its whole table, or a row the read does not hold.</summary>
        public int SheetRow { get; }

        /// <summary>
        /// The row's key, as the platform built it (<see cref="RowSnapshot.Key"/>): "" for a row whose key cell is blank or
        /// holds an error, and for the Settings row; <c>null</c> when <see cref="SheetRow"/> is 0. A row is found again by its key and its sheet
        /// row together, since a key can be blank or shared.
        /// </summary>
        public string Key { get; }

        /// <summary>The column's header; <c>null</c> when the issue names no column, as for a whole row or table.</summary>
        public string Header { get; }
    }
}
