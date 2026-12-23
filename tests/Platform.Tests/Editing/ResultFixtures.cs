using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace Platform.Tests.Editing
{
    /// <summary>Result sheets shaped as RebarX's BBS page draws them (docs/rebarx/pages/2026-12-12-bbs-drawn).</summary>
    internal static class Bbs
    {
        public const string Title = "RebarX results";
        public const string Note = "Written by RebarX and rewritten whole at each press. Edits here are lost.";
        public static readonly string Input = "0123456789abcdef".PadRight(64, 'a');
        public static readonly string Output = "fedcba9876543210".PadRight(64, 'b');
        public static readonly DateTimeOffset Calculated = new DateTimeOffset(2026, 12, 13, 9, 30, 15, TimeSpan.FromHours(2));

        public static CellValue N(double value) => CellValue.FromNumber(value);

        public static CellValue T(string value) => CellValue.FromText(value);

        public static readonly CellValue E = CellValue.Empty;

        public static IReadOnlyList<CellValue> Row(params CellValue[] cells) => cells;

        /// <summary>The further version the BBS page's stamp carries after the module and calculation versions.</summary>
        public static readonly IReadOnlyList<string> Layout = new[] { "table layout 1" };

        public static ResultStamp Stamp(params KeyValuePair<string, string>[] moduleRows) =>
            new ResultStamp(Title, Calculated, "0.1.0", 1, "Piles.xlsx", Note, Layout, moduleRows);

        /// <summary>The headers of the tables <see cref="Table"/> builds.</summary>
        public static readonly string[] Headers = { "Member", "Mass" };

        /// <summary>The headers of a table of the user's in the tests: two columns, like the module's.</summary>
        public static readonly string[] NoteHeaders = { "Note", "Text" };

        /// <summary>
        /// A table of a text Member column and a number Mass column, with a total row when asked. In earlier table layouts
        /// it was called <paramref name="formerNames"/>.
        /// </summary>
        public static ResultTable Table(string name, int rows, bool total = false, IReadOnlyList<string> formerNames = null)
        {
            var columns = new[] { new ResultColumn("Member", ResultColumnKind.Text), new ResultColumn("Mass", ResultColumnKind.Number, "0.0") };
            List<IReadOnlyList<CellValue>> body = Enumerable.Range(1, rows).Select(i => Row(T("P" + i), N(i * 10.5))).ToList();
            return new ResultTable(name, columns, body, total ? Row(T("Total"), N(body.Count * 10.5)) : null, formerNames);
        }

        /// <summary>
        /// The BBS sheet: a summary, the schedule, then the masses by bar size and by pile type, each with a total row. An
        /// earlier table layout also wrote <paramref name="droppedTables"/> on it, which this one no longer does.
        /// </summary>
        public static ResultSheet BbsSheet(int summaryLines = 2, int scheduleRows = 10, int bySize = 2, int byType = 3, string name = "RebarX BBS",
                                           IReadOnlyList<string> droppedTables = null)
        {
            return new ResultSheet(name, new[]
            {
                new ResultBlock("Summary", Enumerable.Range(1, summaryLines).Select(i => "Line " + i).ToList()),
                new ResultBlock("Bar bending schedule", new[] { "Lengths and dimensions in mm; masses in kg." }, Table("RebarX_BBS", scheduleRows)),
                new ResultBlock("Mass by bar size", null, Table("RebarX_MassBySize", bySize, total: true)),
                new ResultBlock("Mass by pile type", null, Table("RebarX_MassByType", byType, total: true)),
            }, droppedTables: droppedTables);
        }

        /// <summary>
        /// The Value2 of A1:C7 of a sheet that carries the stamp, as Excel gives it back: a 1-based object[,]. The stamp says
        /// its results end on <paramref name="resultsLastRow"/>, or, at 0, right under its own rows.
        /// </summary>
        public static object[,] StampValue2(ResultStamp stamp, string input = null, string output = null, int resultsLastRow = 0)
        {
            string[,] cells = stamp.Cells(input ?? Input, output ?? Output, resultsLastRow > 0 ? resultsLastRow : stamp.RowCount + 1);
            return Sheet.Block(Enumerable.Range(0, ResultStampRead.Rows).Select(r => new object[] { cells[r, 0], cells[r, 1], cells[r, 2] }).ToArray());
        }

        /// <summary>The same Value2 with one cell changed, counted from A1 as row 1, column 1.</summary>
        public static object[,] With(object[,] value2, int row, int column, object value)
        {
            var copy = (object[,])value2.Clone();
            copy[row, column] = value;
            return copy;
        }

        /// <summary>A sheet as the host finds it after a write of <paramref name="sheet"/> under <paramref name="stamp"/>: its stamp, and its tables, with their headers, where the layout put them.</summary>
        public static ExistingSheet Written(ResultStamp stamp, ResultSheet sheet, string name = null, int below = 0, params ExistingTable[] userTables)
        {
            ResultSheetLayout layout = ResultSheetLayout.Of(stamp, sheet);
            List<ExistingTable> tables = sheet.Blocks
                .Select((block, i) => (block.Table, Place: layout.Blocks[i]))
                .Where(x => x.Table != null)
                .Select(x => new ExistingTable(x.Table.Name, x.Place.HeaderRow, 1, x.Table.Columns.Select(c => c.Header).ToList(), x.Place.LastRow, x.Place.TotalRow != 0))
                .Concat(userTables)
                .ToList();
            return new ExistingSheet(name ?? sheet.Name, StampValue2(stamp, resultsLastRow: layout.LastRow), tables, layout.LastRow + below);
        }

        /// <summary>The same, under a stamp with no module rows.</summary>
        public static ExistingSheet Written(ResultSheet sheet, string name = null, int below = 0, params ExistingTable[] userTables)
            => Written(Stamp(), sheet, name, below, userTables);

        /// <summary>
        /// The same sheet as a later table layout writes it: its table named <paramref name="name"/> was called
        /// <paramref name="formerNames"/> in earlier ones.
        /// </summary>
        public static ResultSheet Formerly(ResultSheet sheet, string name, params string[] formerNames) =>
            new ResultSheet(sheet.Name, sheet.Blocks.Select(b => b.Table == null || b.Table.Name != name ? b
                : new ResultBlock(b.Title, b.Lines, new ResultTable(b.Table.Name, b.Table.Columns, b.Table.Rows, b.Table.TotalRow, formerNames))).ToList(),
                sheet.PageSetup, sheet.DroppedTables);

        /// <summary>
        /// The same sheet without the block of the table named <paramref name="name"/>: an earlier table layout wrote it,
        /// and this one drops it.
        /// </summary>
        public static ResultSheet Without(ResultSheet sheet, string name) =>
            new ResultSheet(sheet.Name, sheet.Blocks.Where(b => b.Table == null || b.Table.Name != name).ToList(), sheet.PageSetup,
                            sheet.DroppedTables.Concat(new[] { name }).ToList());

        /// <summary>The same sheet with one of its tables under another name, as the user or an earlier table layout left it.</summary>
        public static ExistingSheet Renamed(ExistingSheet sheet, string from, string to) =>
            new ExistingSheet(sheet.Name, sheet.StampValue2,
                              sheet.Tables.Select(t => t.Name != from ? t
                                  : new ExistingTable(to, t.HeaderRow, t.FirstColumn, t.Headers, t.LastRow, t.ShowsTotalRow)).ToList(),
                              sheet.LastUsedRow);

        /// <summary>The same sheet with one of its tables' headers replaced, as the module finds a sheet an older version wrote.</summary>
        public static ExistingSheet WithHeaders(ExistingSheet sheet, string table, params string[] headers) =>
            new ExistingSheet(sheet.Name, sheet.StampValue2,
                              sheet.Tables.Select(t => t.Name != table ? t
                                  : new ExistingTable(t.Name, t.HeaderRow, t.FirstColumn, headers, t.LastRow, t.ShowsTotalRow)).ToList(),
                              sheet.LastUsedRow);

        /// <summary>A sheet that is not the module's: something else in A1.</summary>
        public static ExistingSheet Users(string name, int lastUsedRow = 20, params ExistingTable[] tables) =>
            new ExistingSheet(name, Sheet.Block(new object[] { "My notes", null, null }, new object[3], new object[3], new object[3], new object[3],
                                           new object[3], new object[3]), tables, lastUsedRow);

        /// <summary>The workbook's names for a set of sheets: their names, every table on them, and no defined names.</summary>
        public static WorkbookNames Workbook(params ExistingSheet[] sheets) =>
            new WorkbookNames(sheets.Select(s => s.Name).ToList(),
                              sheets.SelectMany(s => s.Tables.Select(t => new WorkbookTable(t.Name, s.Name))).ToList(),
                              Array.Empty<string>());

        /// <summary>Where an old row lands after the row changes, or 0 when a change deleted it.</summary>
        public static int Follow(int row, IEnumerable<RowChange> changes)
        {
            foreach (RowChange change in changes)
            {
                if (change.Kind == RowChangeKind.Insert)
                {
                    if (row >= change.Row) row += change.Count;
                }
                else if (row >= change.Row + change.Count)
                {
                    row -= change.Count;
                }
                else if (row >= change.Row)
                {
                    return 0;
                }
            }
            return row;
        }

    }
}
