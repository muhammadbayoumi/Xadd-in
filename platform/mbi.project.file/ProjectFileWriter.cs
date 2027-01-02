using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using NamedTable = mbi.platform.editing.WorkbookTable;

namespace mbi.project.file
{
    /// <summary>
    /// Writes a project's .xlsx file whole, with no Excel: the project's tables, each on its sheet as a new table is laid out in a workbook
    /// today, then its result sheets as today's writer lays them out (#1956, section 4.2 of its design). Nothing else a file held is kept.
    /// </summary>
    public static class ProjectFileWriter
    {
        // The narrowest a column with no width of its own is, which is Excel's own width for a new one, and the room beside a header for its button.
        private const double NarrowestColumn = 8.43, HeaderButton = 3;

        // Excel does not open a workbook that holds a longer text in a cell, or a longer name of a column (measured, 2026-12-26).
        private const int LongestText = 32767, LongestHeader = 255;

        /// <summary>
        /// Why this content cannot be saved, in words for the user, or null when it can. A file that held it would not open in Excel. The
        /// caller asks before it saves, and says it in place of saving.
        /// </summary>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static string Refusal(ProjectFormat format, ProjectFileContent content)
        {
            if (format == null) throw new ArgumentNullException(nameof(format));
            if (content == null) throw new ArgumentNullException(nameof(content));
            foreach (TableContent table in content.Tables)
            {
                TableSchema schema = format.Tables.FirstOrDefault(t => t.TableId == table.TableId);
                string name = schema == null ? table.ExcelName : schema.Layout.SheetName;
                string header = ColumnNames(table.Headers).FirstOrDefault(h => h.Length > LongestHeader);
                if (header != null) return TooLong(name + ", the column that starts with '" + header.Substring(0, 30) + "'", "name", header.Length, LongestHeader);
                for (int r = 0; r < table.Rows.Count; r++)
                {
                    for (int c = 0; c < table.Headers.Count; c++)
                    {
                        CellValue value = table.Rows[r][c];
                        if (value.Kind == CellKind.Text && value.Text.Length > LongestText)
                            return TooLong(name + ", " + table.Headers[c] + " in row " + (table.HeaderRow + 1 + r).ToString(CultureInfo.InvariantCulture), "text", value.Text.Length, LongestText);
                    }
                }
            }
            return null;
        }

        private static string TooLong(string where, string what, int length, int longest) =>
            where + ": the " + what + " has " + length.ToString("N0", CultureInfo.InvariantCulture) + " characters, and an .xlsx file holds at most " +
            longest.ToString("N0", CultureInfo.InvariantCulture) + ". Shorten it, then save again.";

        /// <summary>The file's bytes. The same content gives the same bytes. Putting them on a disk is the caller's.</summary>
        /// <param name="format">What the product says of its file.</param>
        /// <param name="content">What the file is to hold.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">
        /// The content is refused (<see cref="Refusal"/>). Or a table of the format is missing, there is one it does not know, or a result sheet
        /// cannot stand beside the tables.
        /// </exception>
        public static byte[] Write(ProjectFormat format, ProjectFileContent content)
        {
            string resultsReason;
            byte[] file = Write(format, content, out resultsReason);
            return resultsReason == null ? file : throw new ArgumentException(resultsReason, nameof(content));
        }

        // The same, where the project is written all the same without result sheets that cannot stand beside its tables, and why is told.
        internal static byte[] Write(ProjectFormat format, ProjectFileContent content, out string resultsReason)
        {
            if (format == null) throw new ArgumentNullException(nameof(format));
            if (content == null) throw new ArgumentNullException(nameof(content));
            string unknown = content.Tables.Select(t => t.TableId).FirstOrDefault(id => format.Tables.All(t => t.TableId != id));
            if (unknown != null) throw new ArgumentException("The table '" + unknown + "' is none of " + format.Product + "'s.", nameof(content));

            string refusal = Refusal(format, content);
            if (refusal != null) throw new ArgumentException(refusal, nameof(content));

            var sheets = new List<SheetToWrite>();
            foreach (TableSchema schema in format.Tables)
            {
                TableContent table = content.Tables.FirstOrDefault(t => t.TableId == schema.TableId);
                if (table == null) throw new ArgumentException("The table '" + schema.TableId + "' is missing.", nameof(content));
                sheets.Add(Sheet(schema, table, sheets.Count == 0 ? format.Product + " keeps only its own tables in this file." : null));
            }
            resultsReason = content.Results == null ? null : AddResults(sheets, content.Results);

            var marks = new List<KeyValuePair<string, object>> { new KeyValuePair<string, object>(ProjectFileMarks.Version(format), format.Version) };
            if (content.OpenQuestions != null) marks.Add(new KeyValuePair<string, object>(ProjectFileMarks.Questions(format), content.OpenQuestions));
            return WorkbookWriter.Write(sheets, marks, content.Date1904);
        }

        // The day after 9999-12-31, the last date Excel has.
        private const double AfterTheLastDate = 2958466;

        // A table's own sheet: its title and description, and under them the table, in the rows it stands in for the project.
        private static SheetToWrite Sheet(TableSchema schema, TableContent table, string notice)
        {
            TableSheetDraft draft = TableSheetDraft.For(schema);
            var sheet = new SheetToWrite(draft.SheetName);
            int header = Math.Max(draft.HeaderRow, table.HeaderRow), columns = table.Headers.Count, last = header + Math.Max(1, table.Rows.Count);
            Line(sheet, draft.TitleRow, draft.Title);
            Line(sheet, draft.DescriptionRow, string.Join(" ", new[] { draft.Description, notice }.Where(line => !string.IsNullOrEmpty(line))));

            string[] names = ColumnNames(table.Headers), formats = new string[columns];
            for (int c = 0; c < columns; c++)
            {
                CellToWrite head = sheet[header, c + 1];
                head.Value = CellValue.FromText(names[c]);
                head.Wraps = names[c].IndexOf('\n') >= 0;

                // A column the product does not know has no format of its own. The second of two with one name is not the product's either.
                ColumnSpec spec = schema.FindColumn(names[c]);
                ColumnDraft column = spec == null || Enumerable.Range(0, c).Any(i => schema.FindColumn(names[i]) == spec) ? null
                    : draft.Columns.First(d => d.Header == spec.Header);
                sheet.Widths.Add(c + 1, column?.Width ?? Math.Max(NarrowestColumn, names[c].Split('\n').Max(line => line.Length) + HeaderButton));
                if (column == null) continue;
                var body = new SheetRange(header + 1, last, c + 1, c + 1);
                formats[c] = column.NumberFormat;
                if (column.NumberFormat != null) sheet.Format(body, column.NumberFormat);
                // A date column also accepts text. Only a number that Excel can show as a date gets the format: it fills the cell of any other with ####.
                if (spec.HoldsDates)
                {
                    int before = sheet.Dates.Count;
                    for (int r = 0; r < table.Rows.Count; r++)
                        if (table.Rows[r][c].Kind == CellKind.Number && table.Rows[r][c].Number >= 0 && table.Rows[r][c].Number < AfterTheLastDate) sheet.Dates.Add(sheet[header + 1 + r, c + 1]);
                    if (sheet.Dates.Count > before && !column.Width.HasValue)
                        sheet.Widths[c + 1] = Math.Max(sheet.Widths[c + 1], WorkbookWriter.DateFormat.Length);
                }
                if (column.ChoiceList != null) sheet.Lists.Add((body, column.ChoiceList));
            }
            for (int r = 0; r < table.Rows.Count; r++)
                for (int c = 0; c < columns; c++)
                    if (table.Rows[r][c].Kind != CellKind.Empty) sheet[header + 1 + r, c + 1].Value = table.Rows[r][c];

            // A table the user moved down the sheet has rows above it that would fill the screen if they stayed.
            sheet.FrozenRows = header == draft.HeaderRow ? header : 0;
            sheet.Tables.Add(new TableToWrite { Name = draft.TableName, Range = new SheetRange(header, last, 1, columns), Columns = names, Formats = formats });
            return sheet;
        }

        private static void Line(SheetToWrite sheet, int row, string line)
        {
            if (!string.IsNullOrEmpty(line)) sheet[row, 1].Value = CellValue.FromText(line);
        }

        // Excel takes no blank name and no two alike in a table, whatever wrote the file they came from. It names them itself then, and so is it here.
        internal static string[] ColumnNames(IReadOnlyList<string> headers)
        {
            var names = new string[headers.Count];
            var taken = new HashSet<string>(headers, StringComparer.OrdinalIgnoreCase);
            var given = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = headers[i].Length == 0 ? "Column1" : headers[i];
                string stem = headers[i].Length == 0 ? "Column" : headers[i];
                if (headers[i].Length > 0 && given.Add(names[i])) continue;
                for (int n = headers[i].Length == 0 ? 1 : 2; taken.Contains(names[i]) || !given.Add(names[i]); n++) names[i] = stem + n.ToString(CultureInfo.InvariantCulture);
            }
            return names;
        }

        // The result sheets, by the plan Excel's side carries out in an open workbook, so that the two are one sheet: its rows, its formats, and a
        // stamp whose fingerprint says that nobody changed the sheet since.
        // Null, or why they cannot stand there, and then none of them is added.
        internal static string AddResults(List<SheetToWrite> sheets, ProjectFileResults results)
        {
            int inputs = sheets.Count;
            ResultStamp stamp = results.Sheets.Stamp;
            foreach (ResultSheet result in results.Sheets.Sheets)
            {
                var names = new WorkbookNames(sheets.Select(s => s.Name).ToList(), sheets.SelectMany(s => s.Tables.Select(t => new NamedTable(t.Name, s.Name))).ToList(), new string[0]);
                ResultSheetPlan plan = ResultSheetPlanner.Plan(stamp, result, names, name => Standing(sheets.Single(s => s.Name == name)));
                if (plan.Refusal != null)
                {
                    sheets.RemoveRange(inputs, sheets.Count - inputs);
                    return "The results were not saved: their sheet '" + result.Name + "' cannot stand beside the project's tables.";
                }

                ResultSheetWrite write = ResultSheetWrite.Of(stamp, result, plan);
                var sheet = new SheetToWrite(plan.SheetName) { Page = result.PageSetup };
                foreach (SheetRange text in write.TextRanges) sheet.Format(text, ResultColumn.TextFormat);
                foreach (SheetFormat number in write.NumberFormats)
                    if (number.NumberFormat != ResultSheetWrite.GeneralFormat) sheet.Format(number.Range, number.NumberFormat);
                foreach (SheetValues block in write.Values) Put(sheet, block.Range, block.Value2);

                var fingerprinted = new List<ResultTableCells>();
                foreach (ResultTableWrite table in write.Tables)
                {
                    IReadOnlyList<CellValue> total = result.Tables.Single(t => t.Name == table.Name).TotalRow;
                    for (int c = 0; total != null && c < total.Count; c++)
                    {
                        bool number = total[c].Kind == CellKind.Number;
                        sheet[table.TotalRow, c + 1].Value = number ? CellValue.FromNumber(WorkbookWriter.InFormula(total[c].Number)) : total[c];
                        sheet[table.TotalRow, c + 1].IsTotal = number;
                    }
                    var whole = new SheetRange(table.Range.FirstRow, total == null ? table.Range.LastRow : table.TotalRow, 1, table.Range.LastColumn);
                    sheet.Tables.Add(new TableToWrite
                    {
                        Name = table.Name, Range = table.Range, HasTotals = total != null,
                        Columns = Enumerable.Range(1, table.Range.LastColumn).Select(c => sheet[table.Range.FirstRow, c].Value.Text).ToArray(),
                        Formats = Enumerable.Range(1, table.Range.LastColumn).Select(c => sheet[table.Range.FirstRow + 1, c].Format).ToArray(),
                    });
                    fingerprinted.Add(new ResultTableCells(table.Name, whole.LastRow - whole.FirstRow + 1, whole.LastColumn, Value2(sheet, whole)));
                    if (write.PrintTitleRows == "$" + table.Range.FirstRow + ":$" + table.Range.FirstRow) sheet.RepeatedRow = table.Range.FirstRow;
                }

                string output = ResultFingerprints.Of(fingerprinted, results.Hasher);
                Put(sheet, write.StampRange, ResultSheetWrite.StampValue2(stamp.Cells(results.InputFingerprint, output, plan.Layout.LastRow)));
                foreach (int column in sheet.Tables.SelectMany(t => Enumerable.Range(1, t.Columns.Length)).Distinct())
                    sheet.Widths.Add(column, Math.Max(NarrowestColumn, sheet.Tables.Where(t => t.Columns.Length >= column).Max(t => t.Columns[column - 1].Length) + HeaderButton));
                sheets.Add(sheet);
            }
            if (results.Sheets.Printed != null)
            {
                var printed = PrintedSheetPlanner.Plan(stamp.Title, results.Sheets.Printed, Array.Empty<FoundPrintedSheet>(),
                    sheets.Select(s => s.Name).ToArray(), results.Hasher);
                foreach (PrintedSheetPlan plan in printed.Plans) sheets.Add(new SheetToWrite(plan));
            }
            return null;
        }

        // A sheet already in this file, as the plan asks after one whose name a result sheet would take. A table's own sheet holds no stamp, so the
        // result goes beside it.
        private static ExistingSheet Standing(SheetToWrite sheet)
        {
            List<ExistingTable> tables = sheet.Tables.Select(t => new ExistingTable(t.Name, t.Range.FirstRow, t.Range.FirstColumn, t.Columns, t.Range.LastRow + (t.HasTotals ? 1 : 0), t.HasTotals)).ToList();
            return new ExistingSheet(sheet.Name, Value2(sheet, new SheetRange(1, ResultStampRead.Rows, 1, ResultStampRead.Columns)), tables, sheet.Rows.Keys.Last());
        }

        private static void Put(SheetToWrite sheet, SheetRange range, object[,] value2)
        {
            for (int r = 0; r < value2.GetLength(0); r++)
            {
                for (int c = 0; c < value2.GetLength(1); c++)
                {
                    CellValue value;
                    if (value2[r, c] != null && ExcelValues.TryRead(value2[r, c], out value)) sheet[range.FirstRow + r, range.FirstColumn + c].Value = value;
                }
            }
        }

        // Cells as a read of the open workbook gives them, which is what a table's fingerprint is made of there.
        private static object[,] Value2(SheetToWrite sheet, SheetRange range)
        {
            var value2 = new object[range.LastRow - range.FirstRow + 1, range.LastColumn - range.FirstColumn + 1];
            for (int r = 0; r < value2.GetLength(0); r++)
            {
                SortedDictionary<int, CellToWrite> row;
                if (!sheet.Rows.TryGetValue(range.FirstRow + r, out row)) continue;
                CellToWrite cell;
                for (int c = 0; c < value2.GetLength(1); c++)
                    if (row.TryGetValue(range.FirstColumn + c, out cell)) value2[r, c] = ExcelValues.ToValue2(cell.Value);
            }
            return value2;
        }
    }
}
