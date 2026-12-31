using System.Collections.Generic;
using mbi.platform.editing;

namespace mbi.platform.projects
{
    /// <summary>How reading a file ended.</summary>
    public enum FileOutcome
    {
        /// <summary>It was read.</summary>
        Read,

        /// <summary>It is no .xlsx workbook, or one that has a password.</summary>
        NotAWorkbook,

        /// <summary>It is a workbook that breaks the rules of its own format.</summary>
        Damaged,

        /// <summary>A part or a table of it is larger than a project's can be.</summary>
        TooLarge,

        /// <summary>It is a sound workbook that holds none of the product's tables.</summary>
        NoTables,
    }

    /// <summary>Why a cell's value could not be read.</summary>
    public enum UnreadReason
    {
        /// <summary>It holds a formula, and the file does not hold the formula's value: the program that wrote it did not calculate.</summary>
        NoSavedValue,

        /// <summary>What it holds is no value of its own kind, such as a number that is no number.</summary>
        NotAValue,
    }

    /// <summary>
    /// A cell whose value could not be read. The table holds <c>#N/A</c> there and never a blank, so what checks the project finds it,
    /// and this says why.
    /// </summary>
    public sealed class UnreadCell
    {
        internal UnreadCell(string tableId, string header, int sheetRow, UnreadReason reason)
        {
            TableId = tableId;
            Header = header;
            SheetRow = sheetRow;
            Reason = reason;
        }

        /// <summary>The id of its table.</summary>
        public string TableId { get; }

        /// <summary>The header of its column.</summary>
        public string Header { get; }

        /// <summary>Its row in the sheet.</summary>
        public int SheetRow { get; }

        /// <summary>Why it was not read.</summary>
        public UnreadReason Reason { get; }
    }

    /// <summary>A cell that holds a formula in a file.</summary>
    public struct FormulaCell
    {
        internal FormulaCell(string tableId, int sheetRow, int column)
        {
            TableId = tableId;
            SheetRow = sheetRow;
            Column = column;
        }

        /// <summary>The id of its table.</summary>
        public string TableId { get; }

        /// <summary>Its row in the sheet.</summary>
        public int SheetRow { get; }

        /// <summary>Its column in the table, counted from 0.</summary>
        public int Column { get; }
    }

    /// <summary>A project file as it was read, or why it was not (#1956, section 4.2 of its design).</summary>
    public sealed class ProjectFileRead
    {
        private static readonly IReadOnlyList<TableContent> NoContent = new TableContent[0];

        private ProjectFileRead(FileOutcome outcome, string reason, IReadOnlyList<TableContent> tables, IReadOnlyList<string> missing, IReadOnlyList<UnreadCell> unread,
                                string readOnlyReason, string openQuestions, bool date1904, IReadOnlyList<FormulaCell> formulas = null, string projectData = null)
        {
            Formulas = formulas ?? new FormulaCell[0];
            Outcome = outcome;
            Reason = reason;
            Tables = tables;
            Missing = missing;
            Unread = unread;
            ReadOnlyReason = readOnlyReason;
            OpenQuestions = openQuestions;
            ProjectData = projectData;
            Date1904 = date1904;
        }

        internal static ProjectFileRead Refused(FileOutcome outcome, string reason)
            => new ProjectFileRead(outcome, reason, NoContent, new string[0], new UnreadCell[0], null, null, false);

        internal static ProjectFileRead Of(IReadOnlyList<TableContent> tables, IReadOnlyList<string> missing, IReadOnlyList<UnreadCell> unread,
                                           string readOnlyReason, string openQuestions, bool date1904, IReadOnlyList<FormulaCell> formulas = null, string projectData = null)
            => new ProjectFileRead(FileOutcome.Read, null, tables, missing, unread, readOnlyReason, openQuestions, date1904, formulas, projectData);

        /// <summary>How it ended.</summary>
        public FileOutcome Outcome { get; }

        /// <summary>Why the file was not read, in words for the user; null when it was.</summary>
        public string Reason { get; }

        /// <summary>Every table of the format, in its order; none when the file was not read. One the file lacks is as it starts.</summary>
        public IReadOnlyList<TableContent> Tables { get; }

        /// <summary>The ids of the tables the file lacks.</summary>
        public IReadOnlyList<string> Missing { get; }

        /// <summary>The cells whose value could not be read.</summary>
        public IReadOnlyList<UnreadCell> Unread { get; }

        /// <summary>The cells that hold a formula in the file. Their values are those that were saved with it. What this program wrote or kept itself has none.</summary>
        public IReadOnlyList<FormulaCell> Formulas { get; }

        /// <summary>
        /// Why the file must never be saved over, in words for the user, or null when it may be. A newer version of the product wrote
        /// it, or its format mark is none this version knows.
        /// </summary>
        public string ReadOnlyReason { get; }

        /// <summary>The questions still open about a renamed type, as the file holds them, or null for none.</summary>
        public string OpenQuestions { get; }

        /// <summary>Optional product data carried with the tables.</summary>
        public string ProjectData { get; }

        /// <summary>Whether the file counts its dates from 1904, which a date in it means nothing without.</summary>
        public bool Date1904 { get; }
    }
}
