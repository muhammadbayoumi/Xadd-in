using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.platform.editing
{
    /// <summary>How a result column's values are written (design 4.6).</summary>
    public enum ResultColumnKind
    {
        /// <summary>Text, written as text whatever it looks like, so a shape code "00" never becomes the number 0.</summary>
        Text,

        /// <summary>A number, written as a double at full precision and shown through the column's number format.</summary>
        Number,
    }

    /// <summary>One column of a result table (design 4.6).</summary>
    public sealed class ResultColumn
    {
        /// <summary>The number format of a text column: Excel's "@", which keeps whatever is written as text.</summary>
        public const string TextFormat = "@";

        /// <summary>Creates a column.</summary>
        /// <param name="header">The header, trimmed; matched ignoring case, as Excel matches a table's headers.</param>
        /// <param name="kind">How the values are written.</param>
        /// <param name="numberFormat">
        /// A number column's format in Excel's English codes, such as "0.0"; <c>null</c> for General. A text column takes
        /// none: its format is always <see cref="TextFormat"/>.
        /// </param>
        public ResultColumn(string header, ResultColumnKind kind, string numberFormat = null)
        {
            if (string.IsNullOrWhiteSpace(header)) throw new ArgumentException("A header is required.", nameof(header));
            if (!Enum.IsDefined(typeof(ResultColumnKind), kind)) throw new ArgumentOutOfRangeException(nameof(kind));
            if (kind == ResultColumnKind.Text && numberFormat != null)
                throw new ArgumentException("A text column is always written as text, so it takes no number format.", nameof(numberFormat));
            if (numberFormat != null && (numberFormat.Trim().Length == 0 || numberFormat.Trim() == TextFormat))
                throw new ArgumentException("A number column's format is a number format, such as \"0.0\".", nameof(numberFormat));

            Header = CellText.Checked(TableHeaders.Normalize(header), nameof(header));
            Kind = kind;
            NumberFormat = kind == ResultColumnKind.Text ? TextFormat : numberFormat;
        }

        /// <summary>The header, trimmed.</summary>
        public string Header { get; }

        /// <summary>How the values are written.</summary>
        public ResultColumnKind Kind { get; }

        /// <summary><see cref="TextFormat"/> for a text column; a number column's format, or <c>null</c> for General.</summary>
        public string NumberFormat { get; }

        // Whether a value can be written in the column: nothing, or a value of the column's kind.
        internal bool Fits(CellValue value)
        {
            return value.Kind == CellKind.Empty || value.Kind == (Kind == ResultColumnKind.Text ? CellKind.Text : CellKind.Number);
        }
    }

    /// <summary>A table of results: an Excel table on the sheet, so a user can filter it and refer to it by name (design 4.6).</summary>
    public sealed class ResultTable
    {
        /// <summary>Creates a table. Every row, and the total row, holds one value per column: empty, or of the column's kind.</summary>
        /// <param name="name">The Excel table's name, unique in the workbook, such as "RebarX_BBS".</param>
        /// <param name="columns">The columns, at least one, no two with the same header.</param>
        /// <param name="rows">The body, in the order written. With none, the table keeps one empty row, as Excel does.</param>
        /// <param name="totalRow">The table's total row, or <c>null</c> for none.</param>
        /// <param name="formerNames">The names this table had in earlier table layouts of its module. A table found under one is renamed in place, so every formula into it keeps working (the owner's answer 5 on #303).</param>
        public ResultTable(string name, IReadOnlyList<ResultColumn> columns, IReadOnlyList<IReadOnlyList<CellValue>> rows,
                           IReadOnlyList<CellValue> totalRow = null, IReadOnlyList<string> formerNames = null)
        {
            ExcelNames.CheckTableName(name, nameof(name));
            string[] formers = (formerNames ?? Array.Empty<string>()).ToArray();
            var names = new HashSet<string>(ExcelNames.Comparer) { name };
            foreach (string formerName in formers)
            {
                ExcelNames.CheckTableName(formerName, nameof(formerNames));
                if (!names.Add(formerName))
                    throw new ArgumentException("A former name repeats a name of the table.", nameof(formerNames));
            }
            if (columns == null || columns.Count == 0) throw new ArgumentException("A table needs at least one column.", nameof(columns));
            if (columns.Any(c => c == null)) throw new ArgumentException("A column is missing.", nameof(columns));
            if (columns.Count > RawTable.SheetColumns) throw new ArgumentException("A sheet has 16,384 columns.", nameof(columns));
            if (rows == null) throw new ArgumentNullException(nameof(rows));

            var headers = new HashSet<string>(TableHeaders.Comparer);
            foreach (ResultColumn column in columns)
            {
                if (!headers.Add(column.Header))
                    throw new ArgumentException("Two columns are named '" + column.Header + "'.", nameof(columns));
            }

            Name = name;
            Columns = columns.ToList().AsReadOnly();
            Rows = rows.Select((row, i) => Checked(row, "Row " + (i + 1).ToString(CultureInfo.InvariantCulture), nameof(rows)))
                       .ToList().AsReadOnly();
            TotalRow = totalRow == null ? null : Checked(totalRow, "The total row", nameof(totalRow));
            FormerNames = Array.AsReadOnly(formers);
        }

        /// <summary>The Excel table's name.</summary>
        public string Name { get; }

        /// <summary>
        /// The names this table had in earlier table layouts of its module. A table found under one is renamed in place,
        /// so every formula into it keeps working (the owner's answer 5 on #303). Empty when it had none.
        /// </summary>
        public IReadOnlyList<string> FormerNames { get; }

        /// <summary>The columns, in order.</summary>
        public IReadOnlyList<ResultColumn> Columns { get; }

        /// <summary>The body's rows, in the order written.</summary>
        public IReadOnlyList<IReadOnlyList<CellValue>> Rows { get; }

        /// <summary>The total row, or <c>null</c> when the table has none.</summary>
        public IReadOnlyList<CellValue> TotalRow { get; }

        private IReadOnlyList<CellValue> Checked(IReadOnlyList<CellValue> row, string which, string paramName)
        {
            if (row == null || row.Count != Columns.Count)
                throw new ArgumentException(which + " needs one value for each of the " + Columns.Count.ToString(CultureInfo.InvariantCulture)
                                            + " columns.", paramName);
            CellValue[] copy = row.ToArray();
            for (int c = 0; c < copy.Length; c++)
            {
                if (!Columns[c].Fits(copy[c]))
                {
                    string takes = Columns[c].Kind == ResultColumnKind.Text ? "text" : "a number";
                    throw new ArgumentException(which + ", column '" + Columns[c].Header + "': the column takes " + takes + " or nothing.",
                                                paramName);
                }
                if (copy[c].Kind == CellKind.Text) CellText.Checked(copy[c].Text, paramName);
            }
            return Array.AsReadOnly(copy);
        }
    }

    /// <summary>One block of a result sheet: its title row, the lines under it, and its table when it has one (design 4.6).</summary>
    public sealed class ResultBlock
    {
        /// <summary>Creates a block.</summary>
        /// <param name="title">The title row's text.</param>
        /// <param name="lines">The lines under the title, one row each, such as a note on units or a summary.</param>
        /// <param name="table">The block's table, under its lines, or <c>null</c> for a block of lines only.</param>
        public ResultBlock(string title, IReadOnlyList<string> lines = null, ResultTable table = null)
        {
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("A block needs a title.", nameof(title));
            string[] copy = (lines ?? Array.Empty<string>()).ToArray();
            if (copy.Any(line => line == null)) throw new ArgumentException("A line is missing.", nameof(lines));
            foreach (string line in copy) CellText.Checked(line, nameof(lines));

            Title = CellText.Checked(title, nameof(title));
            Lines = Array.AsReadOnly(copy);
            Table = table;
        }

        /// <summary>The title row's text.</summary>
        public string Title { get; }

        /// <summary>The lines under the title, one row each.</summary>
        public IReadOnlyList<string> Lines { get; }

        /// <summary>The block's table, or <c>null</c>.</summary>
        public ResultTable Table { get; }
    }

    /// <summary>The paper's orientation when a result sheet prints.</summary>
    public enum ResultOrientation
    {
        /// <summary>Taller than wide.</summary>
        Portrait,

        /// <summary>Wider than tall.</summary>
        Landscape,
    }

    /// <summary>How a result sheet prints (design 4.6; facts-excel.md 6.4).</summary>
    public sealed class ResultPageSetup
    {
        /// <summary>Creates a page setup.</summary>
        /// <param name="orientation">The paper's orientation.</param>
        /// <param name="fitToPageWidth">Whether the sheet prints one page wide, as many pages tall as it takes.</param>
        /// <param name="repeatHeaderOf">The table whose header row prints at the top of every page, or <c>null</c>.</param>
        public ResultPageSetup(ResultOrientation orientation = ResultOrientation.Portrait, bool fitToPageWidth = true,
                               string repeatHeaderOf = null)
        {
            if (!Enum.IsDefined(typeof(ResultOrientation), orientation)) throw new ArgumentOutOfRangeException(nameof(orientation));
            Orientation = orientation;
            FitToPageWidth = fitToPageWidth;
            RepeatHeaderOf = repeatHeaderOf;
        }

        /// <summary>The paper's orientation.</summary>
        public ResultOrientation Orientation { get; }

        /// <summary>Whether the sheet prints one page wide.</summary>
        public bool FitToPageWidth { get; }

        /// <summary>The table whose header row prints at the top of every page, or <c>null</c>.</summary>
        public string RepeatHeaderOf { get; }
    }

    /// <summary>
    /// A module's result sheet (design 3.6.9 and 4.6): its set's stamp, then its blocks, laid out by
    /// <see cref="ResultSheetLayout"/>.
    /// The last block holds a table, so a rewrite always knows where the results end.
    /// </summary>
    public sealed class ResultSheet
    {
        /// <summary>
        /// Creates a sheet. Its name keeps Excel's rules, and no two of its tables, their former names and its dropped
        /// tables share a name, ignoring case.
        /// </summary>
        /// <param name="name">The sheet's name, such as "RebarX BBS".</param>
        /// <param name="blocks">Its blocks, in order, the last one with a table.</param>
        /// <param name="pageSetup">How it prints; portrait, one page wide, when <c>null</c>.</param>
        /// <param name="droppedTables">The names of tables an earlier table layout wrote on this sheet and this one no longer writes. A table found under one is deleted with the old results, and the user is told (answer 5).</param>
        /// <param name="clearBlockingArrays">Whether a rewrite may clear array formulas that a whole-row change would split.</param>
        public ResultSheet(string name, IReadOnlyList<ResultBlock> blocks, ResultPageSetup pageSetup = null,
                           IReadOnlyList<string> droppedTables = null, bool clearBlockingArrays = false)
        {
            ExcelNames.CheckSheetName(name, nameof(name));
            if (blocks == null || blocks.Count == 0) throw new ArgumentException("A result sheet needs at least one block.", nameof(blocks));
            if (blocks.Any(b => b == null)) throw new ArgumentException("A block is missing.", nameof(blocks));
            if (blocks[blocks.Count - 1].Table == null)
                throw new ArgumentException("The last block holds a table, so a rewrite knows where the results end.", nameof(blocks));

            var own = new HashSet<string>(ExcelNames.Comparer);
            foreach (ResultBlock block in blocks.Where(b => b.Table != null))
            {
                if (!own.Add(block.Table.Name))
                    throw new ArgumentException("Two tables are named '" + block.Table.Name + "'.", nameof(blocks));
            }

            var all = new HashSet<string>(own, ExcelNames.Comparer);
            foreach (ResultBlock block in blocks.Where(b => b.Table != null))
            {
                foreach (string formerName in block.Table.FormerNames)
                {
                    if (!all.Add(formerName))
                        throw new ArgumentException("The name '" + formerName + "' is used twice among the sheet's tables and their former names.",
                                                    nameof(blocks));
                }
            }

            string[] dropped = (droppedTables ?? Array.Empty<string>()).ToArray();
            foreach (string droppedName in dropped)
            {
                ExcelNames.CheckTableName(droppedName, nameof(droppedTables));
                if (!all.Add(droppedName))
                    throw new ArgumentException("The dropped table '" + droppedName + "' repeats a name of the sheet's tables.",
                                                nameof(droppedTables));
            }

            pageSetup = pageSetup ?? new ResultPageSetup();
            if (pageSetup.RepeatHeaderOf != null && !own.Contains(pageSetup.RepeatHeaderOf))
                throw new ArgumentException("The header to repeat belongs to none of the sheet's tables.", nameof(pageSetup));

            Name = name;
            Blocks = blocks.ToList().AsReadOnly();
            PageSetup = pageSetup;
            DroppedTables = Array.AsReadOnly(dropped);
            ClearBlockingArrays = clearBlockingArrays;
        }

        /// <summary>Whether a rewrite may clear whole array formulas split by a row change on this result sheet.</summary>
        public bool ClearBlockingArrays { get; }

        /// <summary>The sheet's name.</summary>
        public string Name { get; }

        /// <summary>Its blocks, in order.</summary>
        public IReadOnlyList<ResultBlock> Blocks { get; }

        /// <summary>
        /// The names of tables an earlier table layout wrote on this sheet and this one no longer writes. A table found
        /// under one is deleted with the old results, and the user is told (answer 5). Empty when there are none.
        /// </summary>
        public IReadOnlyList<string> DroppedTables { get; }

        /// <summary>How it prints.</summary>
        public ResultPageSetup PageSetup { get; }

        /// <summary>Its tables, in the order of their blocks.</summary>
        public IEnumerable<ResultTable> Tables => Blocks.Where(b => b.Table != null).Select(b => b.Table);
    }

    /// <summary>The result sheets a module writes in one run, and the one stamp they all open with (design 3.6.9 and 4.6).</summary>
    public sealed class ResultSheetSet
    {
        /// <summary>Creates a set. No two sheets share a name, a printed one and a result one alike ignoring case, and no name is claimed twice among the sheets' tables, their former names and the dropped tables, since a table's name is unique in the workbook.</summary>
        /// <param name="stamp">The run's stamp, which every sheet opens with; each sheet adds its own output fingerprint when written.</param>
        /// <param name="sheets">The sheets, in the order they are written. May be empty when there are printed forms.</param>
        /// <param name="printed">
        /// The printed sheets, in the order they are written. <c>null</c> says the caller says nothing about them, so a writer
        /// leaves the ones it finds alone; empty says there are none now.
        /// </param>
        public ResultSheetSet(ResultStamp stamp, IReadOnlyList<ResultSheet> sheets, IReadOnlyList<PrintedSheet> printed = null)
        {
            if (stamp == null) throw new ArgumentNullException(nameof(stamp));
            if (sheets == null || (sheets.Count == 0 && (printed == null || printed.Count == 0)))
                throw new ArgumentException("A set needs at least one sheet.", nameof(sheets));
            if (sheets.Any(s => s == null)) throw new ArgumentException("A sheet is missing.", nameof(sheets));
            if (printed != null && printed.Any(p => p == null)) throw new ArgumentException("A printed sheet is missing.", nameof(printed));

            var sheetNames = new HashSet<string>(ExcelNames.Comparer);
            var tableNames = new HashSet<string>(ExcelNames.Comparer);
            var claimed = new HashSet<string>(ExcelNames.Comparer);
            foreach (ResultSheet sheet in sheets)
            {
                if (!sheetNames.Add(sheet.Name)) throw new ArgumentException("Two sheets are named '" + sheet.Name + "'.", nameof(sheets));
                foreach (ResultTable table in sheet.Tables)
                {
                    if (!tableNames.Add(table.Name))
                        throw new ArgumentException("Two sheets hold a table named '" + table.Name + "'.", nameof(sheets));
                }
                foreach (string name in sheet.Tables.SelectMany(t => t.FormerNames.Concat(new[] { t.Name })).Concat(sheet.DroppedTables))
                {
                    if (!claimed.Add(name))
                        throw new ArgumentException("Two sheets claim the table name '" + name + "'.", nameof(sheets));
                }
            }

            // The printed sheets' names join the result sheets': no two sheets of the set are named alike.
            foreach (PrintedSheet sheet in printed ?? Enumerable.Empty<PrintedSheet>())
            {
                if (!sheetNames.Add(sheet.Name)) throw new ArgumentException("Two sheets are named '" + sheet.Name + "'.", nameof(printed));
            }

            Stamp = stamp;
            Sheets = sheets.ToList().AsReadOnly();
            Printed = printed?.ToList().AsReadOnly();
        }

        /// <summary>The run's stamp, which every sheet opens with.</summary>
        public ResultStamp Stamp { get; }

        /// <summary>The sheets, in the order they are written.</summary>
        public IReadOnlyList<ResultSheet> Sheets { get; }

        /// <summary>
        /// The printed sheets, in the order they are written; <c>null</c> when the caller says nothing about them, so a writer
        /// leaves the ones it finds alone, and empty when there are none now.
        /// </summary>
        public IReadOnlyList<PrintedSheet> Printed { get; }
    }

    // Excel's limit on the text a cell holds (facts-excel.md 3.9).
    internal static class CellText
    {
        internal const int MaxLength = 32767;

        // The text, when a cell can hold it.
        internal static string Checked(string text, string paramName)
        {
            if (text != null && text.Length > MaxLength) throw new ArgumentException("A cell holds at most 32,767 characters.", paramName);
            return text;
        }
    }
}
