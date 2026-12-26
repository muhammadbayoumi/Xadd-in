using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.platform.editing
{
    /// <summary>One block of cells written in one <c>Value2</c> call.</summary>
    public sealed class SheetValues
    {
        internal SheetValues(SheetRange range, object[,] value2)
        {
            Range = range;
            Value2 = value2;
        }

        /// <summary>Where it goes. Its first column is always 1, so the host writes it with <c>WorksheetRenderer.WriteDataBlock(sheet, Range.FirstRow, Value2)</c>.</summary>
        public SheetRange Range { get; }

        /// <summary>The values, 0-based, <c>[rows, columns]</c>, exactly the range's size: each a <see cref="double"/>, a <see cref="string"/>, or <c>null</c> for an empty cell.</summary>
        public object[,] Value2 { get; }
    }

    /// <summary>A number format set on a block of cells.</summary>
    public sealed class SheetFormat
    {
        internal SheetFormat(SheetRange range, string numberFormat)
        {
            Range = range;
            NumberFormat = numberFormat;
        }

        /// <summary>The cells.</summary>
        public SheetRange Range { get; }

        /// <summary>The format, in Excel's English codes.</summary>
        public string NumberFormat { get; }
    }

    /// <summary>One table of a result sheet as step 7 of its plan leaves it.</summary>
    public sealed class ResultTableWrite
    {
        internal ResultTableWrite(string name, bool isKept, SheetRange range, int totalRow, object[,] totalValues)
        {
            Name = name;
            IsKept = isKept;
            Range = range;
            TotalRow = totalRow;
            TotalValues = totalValues;
        }

        /// <summary>The module's name for it.</summary>
        public string Name { get; }

        /// <summary>Whether the plan keeps it (<see cref="ResultSheetPlan.KeptTables"/>). A table not kept is created.</summary>
        public bool IsKept { get; }

        /// <summary>Its header row to its last body row, from column 1; the total row is not in it. A table created is created over this range; a kept one already has this size after the plan's resizes.</summary>
        public SheetRange Range { get; }

        /// <summary>The total row's sheet row; 0 without one.</summary>
        public int TotalRow { get; }

        /// <summary>The total row's values, <c>object[1, columns]</c>: a text as it is, a number as a formula such as <c>=21</c>; <c>null</c> without one. Written only once the table's total row is on, since Excel fills that row when it shows it.</summary>
        public object[,] TotalValues { get; }
    }

    /// <summary>
    /// What the host writes in step 7 of a <see cref="ResultSheetPlan"/>, laid out by its <see cref="ResultSheetPlan.Layout"/>:
    /// the text formats first (<see cref="TextRanges"/>), then the values in blocks, then the tables and their total rows,
    /// then the number formats, then the stamp last, at <see cref="StampRange"/>, with the layout's
    /// <see cref="ResultSheetLayout.LastRow"/> as its results row (#441). Everything starts at column 1. Nothing here reads
    /// or writes Excel.
    /// </summary>
    public sealed class ResultSheetWrite
    {
        /// <summary>The format of a number column that names none.</summary>
        public const string GeneralFormat = "General";

        private ResultSheetWrite(SheetRange stampRange, List<SheetRange> textRanges, List<SheetValues> values, List<ResultTableWrite> tables,
                                 List<SheetFormat> numberFormats, string printTitleRows)
        {
            StampRange = stampRange;
            TextRanges = textRanges.AsReadOnly();
            Values = values.AsReadOnly();
            Tables = tables.AsReadOnly();
            NumberFormats = numberFormats.AsReadOnly();
            PrintTitleRows = printTitleRows;
        }

        /// <summary>The stamp's cells: rows 1 to its last, columns A to C. The host writes <see cref="ResultStamp.Cells"/> there last, once it knows the output fingerprint.</summary>
        public SheetRange StampRange { get; }

        /// <summary>
        /// Every range formatted <see cref="ResultColumn.TextFormat"/> before any value is written, since a string written through
        /// <c>Value2</c> is parsed as if typed (#303's facts table, Q8): the stamp, then each block's title and lines, its table's
        /// header row, and each text column's body and total row.
        /// </summary>
        public IReadOnlyList<SheetRange> TextRanges { get; }

        /// <summary>The blocks of values, in the sheet's order, without the stamp and without total rows.</summary>
        public IReadOnlyList<SheetValues> Values { get; }

        /// <summary>Each table, in the sheet's order.</summary>
        public IReadOnlyList<ResultTableWrite> Tables { get; }

        /// <summary>Each number column's body and total row with its format, or <see cref="GeneralFormat"/>, so a kept table takes a newer layout's format.</summary>
        public IReadOnlyList<SheetFormat> NumberFormats { get; }

        /// <summary>The print title rows, such as "$16:$16": the header row of the table the page setup repeats; "" for none, which turns them off.</summary>
        public string PrintTitleRows { get; }

        /// <summary>What step 7 writes for <paramref name="sheet"/> under <paramref name="stamp"/>, as <paramref name="plan"/> lays it out.</summary>
        public static ResultSheetWrite Of(ResultStamp stamp, ResultSheet sheet, ResultSheetPlan plan)
        {
            if (stamp == null) throw new ArgumentNullException(nameof(stamp));
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            CheckPlan(plan);
            ResultSheetLayout layout = plan.Layout;
            if (!SameLayout(layout, ResultSheetLayout.Of(stamp, sheet)))
                throw new ArgumentException("The plan was made for another sheet or stamp.", nameof(plan));

            var stampRange = new SheetRange(1, stamp.RowCount, 1, ResultStampRead.Columns);
            var text = new List<SheetRange> { stampRange };
            var values = new List<SheetValues>();
            var tables = new List<ResultTableWrite>();
            var formats = new List<SheetFormat>();
            string printTitleRows = "";
            string repeated = sheet.PageSetup.RepeatHeaderOf;

            for (int i = 0; i < sheet.Blocks.Count; i++)
            {
                ResultBlock block = sheet.Blocks[i];
                ResultBlockLayout place = layout.Blocks[i];
                var titleRange = new SheetRange(place.TitleRow, place.TitleRow + place.LineCount, 1, 1);
                text.Add(titleRange);
                var title = new object[1 + place.LineCount, 1];
                title[0, 0] = block.Title;
                for (int l = 0; l < place.LineCount; l++) title[l + 1, 0] = block.Lines[l];
                values.Add(new SheetValues(titleRange, title));

                ResultTable table = block.Table;
                if (table == null) continue;
                int n = table.Columns.Count;
                int lastBody = place.HeaderRow + place.BodyRowCount;
                var headerRange = new SheetRange(place.HeaderRow, place.HeaderRow, 1, n);
                text.Add(headerRange);
                var header = new object[1, n];
                for (int c = 0; c < n; c++) header[0, c] = table.Columns[c].Header;
                values.Add(new SheetValues(headerRange, header));

                var body = new object[place.BodyRowCount, n];
                for (int r = 0; r < table.Rows.Count; r++)
                    for (int c = 0; c < n; c++) body[r, c] = Value2Of(table.Rows[r][c]);
                values.Add(new SheetValues(new SheetRange(place.HeaderRow + 1, lastBody, 1, n), body));

                int lastRow = place.TotalRow != 0 ? place.TotalRow : lastBody;
                for (int c = 0; c < n; c++)
                {
                    var column = new SheetRange(place.HeaderRow + 1, lastRow, c + 1, c + 1);
                    if (table.Columns[c].Kind == ResultColumnKind.Text) text.Add(column);
                    else formats.Add(new SheetFormat(column, table.Columns[c].NumberFormat ?? GeneralFormat));
                }

                object[,] total = null;
                if (table.TotalRow != null)
                {
                    total = new object[1, n];
                    for (int c = 0; c < n; c++) total[0, c] = TotalOf(table.TotalRow[c]);
                }
                bool kept = plan.KeptTables.Any(k => ExcelNames.Comparer.Equals(k.Name, table.Name));
                tables.Add(new ResultTableWrite(table.Name, kept, new SheetRange(place.HeaderRow, lastBody, 1, n), place.TotalRow, total));

                if (repeated != null && ExcelNames.Comparer.Equals(repeated, table.Name))
                    printTitleRows = string.Format(CultureInfo.InvariantCulture, "${0}:${0}", place.HeaderRow);
            }

            return new ResultSheetWrite(stampRange, text, values, tables, formats, printTitleRows);
        }

        /// <summary>
        /// Whether the plan's inserts leave the sheet's used rows on the sheet. Excel refuses an insert that would push filled
        /// or formatted cells off the sheet (#374 items 3 and 11), so the host checks before it writes anything.
        /// </summary>
        /// <param name="plan">A plan that is not refused.</param>
        /// <param name="lastUsedRow">The last row of the sheet's used range; 0 for an empty sheet.</param>
        public static bool RowsFit(ResultSheetPlan plan, int lastUsedRow)
        {
            CheckPlan(plan);
            if (lastUsedRow < 0 || lastUsedRow > RawTable.LastSheetRow) throw new ArgumentOutOfRangeException(nameof(lastUsedRow));
            long inserted = plan.RowChanges.Where(c => c.Kind == RowChangeKind.Insert).Sum(c => (long)c.Count);
            return lastUsedRow + inserted <= RawTable.LastSheetRow;
        }

        /// <summary>Whether <paramref name="text"/> is a fingerprint the stamp takes. The host checks the input fingerprint before it writes anything, since <see cref="ResultStamp.Cells"/> would refuse it only at the end.</summary>
        public static bool IsFingerprint(string text) => ResultStamp.IsSha256Hex(text);

        /// <summary>A copy of <see cref="ResultStamp.Cells"/>' result as an <c>object[,]</c> of the same shape, since Excel is never given a <c>string[,]</c>.</summary>
        public static object[,] StampValue2(string[,] cells)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            var copy = new object[cells.GetLength(0), cells.GetLength(1)];
            for (int r = 0; r < cells.GetLength(0); r++)
                for (int c = 0; c < cells.GetLength(1); c++) copy[r, c] = cells[r, c];
            return copy;
        }

        // The layout's inputs: every row of it follows from the stamp's rows and each block's lines, body rows and total row.
        private static bool SameLayout(ResultSheetLayout planned, ResultSheetLayout actual)
        {
            if (planned.StampLastRow != actual.StampLastRow || planned.ColumnCount != actual.ColumnCount
                || planned.Blocks.Count != actual.Blocks.Count)
                return false;
            for (int i = 0; i < planned.Blocks.Count; i++)
            {
                ResultBlockLayout a = planned.Blocks[i], b = actual.Blocks[i];
                if (a.LineCount != b.LineCount || a.BodyRowCount != b.BodyRowCount || (a.TotalRow == 0) != (b.TotalRow == 0))
                    return false;
            }
            return true;
        }

        private static void CheckPlan(ResultSheetPlan plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            if (plan.Refusal != null) throw new ArgumentException("A refused plan is not written.", nameof(plan));
        }

        // Excel keeps a number written into a table's total row as text, and a SUM over it is 0; a formula stays a number. Value2
        // reads a formula in Excel's English form, whatever the region.
        private static object TotalOf(CellValue value) =>
            value.Kind == CellKind.Number ? "=" + value.Number.ToString("R", CultureInfo.InvariantCulture) : Value2Of(value);

        // A result cell holds text, a number or nothing (ResultColumn.Fits).
        private static object Value2Of(CellValue value)
        {
            switch (value.Kind)
            {
                case CellKind.Number: return value.Number;
                case CellKind.Text: return value.Text;
                default: return null;
            }
        }
    }
}
