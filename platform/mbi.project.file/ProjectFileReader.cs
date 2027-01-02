using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using mbi.platform.editing;
using mbi.platform.projects;

namespace mbi.project.file
{
    /// <summary>Reads a project's .xlsx file with no Excel, whichever program wrote it (#1956, section 4.2 of its design).</summary>
    public static class ProjectFileReader
    {
        // One table's cells, blank ones between its rows included: this design's own limit. 500 piles of 35 columns are 17,500 cells.
        internal const int MostCells = 2000000;

        // The file itself, packed: this design's own limit too. It leaves room for pictures a user added; a case is 21 KB.
        internal const int MostBytes = 128 * 1024 * 1024;

        private static readonly byte[] OleSignature = { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 };

        /// <summary>
        /// Reads a product's tables out of a file. A file that cannot be read is an answer with its reason, never an exception; what
        /// goes wrong in the stream itself, such as a network drive that is gone, is the caller's to say.
        /// </summary>
        /// <param name="file">The whole file, read from its beginning, able to seek. It is left open.</param>
        /// <param name="format">What the product says of its file.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="file"/> cannot read or seek.</exception>
        /// <exception cref="IOException">The stream failed.</exception>
        public static ProjectFileRead Read(Stream file, ProjectFormat format)
        {
            if (file == null) throw new ArgumentNullException(nameof(file));
            if (format == null) throw new ArgumentNullException(nameof(format));
            if (!file.CanRead || !file.CanSeek) throw new ArgumentException("The file cannot be read from any place in it.", nameof(file));

            // All of it before any of it is understood. So an error of the drive reaches the caller, and any error after this is the file's
            // own; and another program waits for the file no longer than one read.
            return ReadBytes(Bytes(file), format);
        }

        // The same of a file's bytes; null stands for more of them than a project has.
        internal static ProjectFileRead ReadBytes(byte[] bytes, ProjectFormat format)
        {
            if (bytes == null) return ProjectFileRead.Refused(FileOutcome.TooLarge, "The file is too large to be a project. Keep the project in a workbook of its own, without large pictures.");

            // Excel keeps a workbook with a password in the older format's container, so the two look the same here.
            if (bytes.Take(OleSignature.Length).SequenceEqual(OleSignature))
                return ProjectFileRead.Refused(FileOutcome.NotAWorkbook, "This file has a password, or is in the older .xls format. In Excel, save it as .xlsx with no password, then open that file.");

            WorkbookPackage package;
            try
            {
                package = new WorkbookPackage(bytes);
            }
            catch (FileRefusedException refused)
            {
                return ProjectFileRead.Refused(refused.Outcome, refused.Message);
            }
            catch (Exception broken) when (IsOfTheFile(broken))
            {
                return ProjectFileRead.Refused(FileOutcome.NotAWorkbook, "This file is not an .xlsx workbook, or only a part of it is here.");
            }
            using (package)
            {
                try
                {
                    return Project(WorkbookReader.Read(package, name => format.Tables.Any(t => IsNamed(t, name))), format);
                }
                catch (FileRefusedException refused)
                {
                    return ProjectFileRead.Refused(refused.Outcome, refused.Message);
                }
                catch (Exception broken) when (IsOfTheFile(broken))
                {
                    return ProjectFileRead.Refused(FileOutcome.Damaged, FileRefusedException.Damaged("its part '" + package.Current + "' cannot be read").Message);
                }
            }
        }

        // What the zip and XML readers throw at a file that breaks their formats. The bytes are in memory, so an IOException is theirs too.
        private static bool IsOfTheFile(Exception broken) =>
            broken is InvalidDataException || broken is XmlException || broken is IOException || broken is ArgumentException || broken is OverflowException || broken is NotSupportedException;

        private static byte[] Bytes(Stream file)
        {
            if (file.Length > MostBytes) return null;
            file.Position = 0;
            var bytes = new byte[file.Length];
            int read = 0, more;
            while (read < bytes.Length && (more = file.Read(bytes, read, bytes.Length - read)) > 0) read += more;
            // A file that another program cuts short meanwhile is what is left of it.
            Array.Resize(ref bytes, read);
            return bytes;
        }

        private static ProjectFileRead Project(WorkbookContent workbook, ProjectFormat format)
        {
            if (workbook.Tables.Count == 0) return ProjectFileRead.Refused(FileOutcome.NoTables, "This workbook holds no " + format.Product + " project.");

            var tables = new List<TableContent>();
            var missing = new List<string>();
            var unread = new List<UnreadCell>();
            var formulas = new List<FormulaCell>();
            foreach (TableSchema schema in format.Tables)
            {
                WorkbookTable table;
                if (!workbook.Tables.TryGetValue(schema.DefaultName, out table))
                {
                    missing.Add(schema.TableId);
                    tables.Add(format.Starting(schema));
                    continue;
                }
                tables.Add(Content(schema, table));
                unread.AddRange(table.Unread.OrderBy(u => u.SheetRow).ThenBy(u => u.Column)
                                            .Select(u => new UnreadCell(schema.TableId, table.Headers[u.Column], u.SheetRow, u.Reason)));
                formulas.AddRange(table.Formulas.Select(f => new FormulaCell(schema.TableId, f.SheetRow, f.Column)));
            }
            string questions;
            workbook.Properties.TryGetValue(ProjectFileMarks.Questions(format), out questions);
            return ProjectFileRead.Of(tables, missing, unread, ReadOnlyReason(workbook, format), questions, workbook.Date1904, formulas, workbook.ProjectData);
        }

        // The rows from the first to the last that holds something. Blank ones between them keep their place, and those after them are no
        // data: Excel leaves one such row in an empty table, and a user can drag a table as far down as they like.
        private static TableContent Content(TableSchema schema, WorkbookTable table)
        {
            int rows = table.Filled.Count == 0 ? 0 : table.Filled.Keys.Max() - table.FirstRow + 1;
            if ((long)rows * table.Headers.Length > MostCells)
                throw new FileRefusedException(FileOutcome.TooLarge, "The file is too large to be a project: its table " + table.Name + " goes down to row " +
                    (table.FirstRow + rows - 1).ToString(CultureInfo.InvariantCulture) + ". In Excel, clear what is far below its other rows, and save it.");
            if (table.HeaderRow + rows > RawTable.LastSheetRow || table.HeaderRow >= RawTable.LastSheetRow)
                throw FileRefusedException.Damaged("its table " + table.Name + " has no readable range");

            var blank = new CellValue[table.Headers.Length];
            return new TableContent(schema.TableId, table.Name, table.HeaderRow, table.Headers, Enumerable.Range(table.FirstRow, rows).Select(row =>
            {
                CellValue[] values;
                return table.Filled.TryGetValue(row, out values) ? values : blank;
            }));
        }

        // A file with no mark is one of the days before the mark, and is version 1.
        private static string ReadOnlyReason(WorkbookContent workbook, ProjectFormat format)
        {
            string mark;
            if (!workbook.Properties.TryGetValue(ProjectFileMarks.Version(format), out mark)) return null;
            int version;
            if (!int.TryParse(mark, NumberStyles.None, CultureInfo.InvariantCulture, out version) || version < 1)
                return "This file's format mark is '" + mark + "', which this version of " + format.Product + " does not know. The file opens to read only.";
            return version <= format.Version ? null
                : "A newer version of " + format.Product + " saved this file, so it is read-only here. Update " + format.Product + " to change it.";
        }

        private static bool IsNamed(TableSchema schema, string name) => string.Equals(schema.DefaultName, name, StringComparison.OrdinalIgnoreCase);
    }
}
