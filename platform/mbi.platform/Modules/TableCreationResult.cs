using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.modules
{
    /// <summary>How a creation through <see cref="IWorkbookTableCreation"/> ended (design 4.2.7; #1220).</summary>
    public enum TableCreationStatus
    {
        /// <summary>Every table to create was created, or none was missing.</summary>
        Created,

        /// <summary>A check stopped the creation before anything was written.</summary>
        Blocked,

        /// <summary>A step failed after writing began; the sheets this run created were deleted, as far as Excel allowed.</summary>
        Failed,
    }

    /// <summary>
    /// What creating a module's tables through <see cref="IWorkbookTableCreation"/> did (design 4.2.7; #1220). Built only
    /// through <see cref="Created"/>, <see cref="Blocked"/> and <see cref="Failed"/>. Every list holds table or sheet names.
    /// </summary>
    public sealed class TableCreationResult
    {
        private static readonly IReadOnlyList<string> None = new List<string>().AsReadOnly();

        private TableCreationResult(TableCreationStatus status, TableCreationBlock block, IReadOnlyList<string> createdTables,
                                    IReadOnlyList<string> rowsWritten, IReadOnlyList<string> presentTables,
                                    IReadOnlyList<string> rowsNotWritten, IReadOnlyList<string> sheetsTaken,
                                    IReadOnlyList<string> namesTaken, IReadOnlyList<string> choiceListsLeftOut, Exception error,
                                    IReadOnlyList<string> sheetsLeft)
        {
            Status = status;
            Block = block;
            CreatedTables = createdTables;
            RowsWritten = rowsWritten;
            PresentTables = presentTables;
            RowsNotWritten = rowsNotWritten;
            SheetsTaken = sheetsTaken;
            NamesTaken = namesTaken;
            ChoiceListsLeftOut = choiceListsLeftOut;
            Error = error;
            SheetsLeft = sheetsLeft;
        }

        /// <summary>How the creation ended.</summary>
        public TableCreationStatus Status { get; }

        /// <summary>For <see cref="TableCreationStatus.Blocked"/>, why; otherwise <see cref="TableCreationBlock.None"/>.</summary>
        public TableCreationBlock Block { get; }

        /// <summary>
        /// For <see cref="TableCreationStatus.Created"/>, the names (<see cref="TableSchema.DefaultName"/>) of the tables
        /// created, in the order created; empty when nothing was missing, and empty for every other status.
        /// </summary>
        public IReadOnlyList<string> CreatedTables { get; }

        /// <summary>For <see cref="TableCreationStatus.Created"/>, the created tables that were given starting rows, in the order created; otherwise empty.</summary>
        public IReadOnlyList<string> RowsWritten { get; }

        /// <summary>
        /// The tables already in the workbook and left alone, in the schemas' order. Set for every ending that had a plan
        /// (<see cref="TableCreationStatus.Created"/>, <see cref="TableCreationStatus.Failed"/>, and
        /// <see cref="TableCreationStatus.Blocked"/> other than <see cref="TableCreationBlock.WorkbookClosed"/>); empty for
        /// <see cref="TableCreationBlock.WorkbookClosed"/>.
        /// </summary>
        public IReadOnlyList<string> PresentTables { get; }

        /// <summary>
        /// The present tables that were given starting rows, which were not written because a present table is never touched
        /// (<see cref="TableCreationPlan.RowsNotWritten"/>). Set wherever <see cref="PresentTables"/> is.
        /// </summary>
        public IReadOnlyList<string> RowsNotWritten { get; }

        /// <summary>For <see cref="TableCreationBlock.NamesTaken"/>, the workbook's sheets in the way (<see cref="TableCreationPlan.SheetsTaken"/>); otherwise empty.</summary>
        public IReadOnlyList<string> SheetsTaken { get; }

        /// <summary>For <see cref="TableCreationBlock.NamesTaken"/>, the workbook's defined names in the way (<see cref="TableCreationPlan.NamesTaken"/>); otherwise empty.</summary>
        public IReadOnlyList<string> NamesTaken { get; }

        /// <summary>
        /// For <see cref="TableCreationStatus.Created"/>, each created column that has choices but got no in-cell list
        /// (<see cref="ColumnDraft.ChoiceListLeftOut"/>), as <c>Table[Header]</c>, in the order created; otherwise empty.
        /// </summary>
        public IReadOnlyList<string> ChoiceListsLeftOut { get; }

        /// <summary>For <see cref="TableCreationStatus.Failed"/>, the exception, for the log: its type only, since its message may hold a path; otherwise <c>null</c>.</summary>
        public Exception Error { get; }

        /// <summary>For <see cref="TableCreationStatus.Failed"/>, the sheets this call created that Excel would not delete again; otherwise empty.</summary>
        public IReadOnlyList<string> SheetsLeft { get; }

        /// <summary>
        /// The tables were created: <paramref name="created"/> in the order created (empty when nothing was missing), those of
        /// them given starting rows, the tables already present, those of them given rows that were not written, and the
        /// in-cell lists left out. A null list is taken as empty.
        /// </summary>
        /// <exception cref="ArgumentException">
        /// A list holds a null, empty or white-space name; a name in <paramref name="rowsWritten"/> is not in
        /// <paramref name="created"/>; or a name in <paramref name="rowsNotWritten"/> is not in <paramref name="present"/>.
        /// </exception>
        public static TableCreationResult Created(IEnumerable<string> created, IEnumerable<string> rowsWritten,
                                                  IEnumerable<string> present, IEnumerable<string> rowsNotWritten,
                                                  IEnumerable<string> choiceListsLeftOut)
        {
            IReadOnlyList<string> createdList = Names(created, nameof(created));
            IReadOnlyList<string> written = Names(rowsWritten, nameof(rowsWritten));
            Subset(written, createdList, nameof(rowsWritten), "created");
            IReadOnlyList<string> presentList = Names(present, nameof(present));
            IReadOnlyList<string> notWritten = Names(rowsNotWritten, nameof(rowsNotWritten));
            Subset(notWritten, presentList, nameof(rowsNotWritten), "present");
            IReadOnlyList<string> listsLeftOut = Names(choiceListsLeftOut, nameof(choiceListsLeftOut));
            return new TableCreationResult(TableCreationStatus.Created, TableCreationBlock.None, createdList, written, presentList,
                                           notWritten, None, None, listsLeftOut, null, None);
        }

        /// <summary>
        /// The creation was stopped by <paramref name="block"/> before anything was written. Only
        /// <see cref="TableCreationBlock.NamesTaken"/> names the sheets and defined names in the way, and it names at least
        /// one; <see cref="TableCreationBlock.WorkbookClosed"/> names no present table. A null list is taken as empty.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="block"/> is <see cref="TableCreationBlock.None"/> or not a block.</exception>
        /// <exception cref="ArgumentException">
        /// A list holds a null, empty or white-space name; the taken lists do not fit the block; the workbook is closed and a
        /// present table is named; or a name in <paramref name="rowsNotWritten"/> is not in <paramref name="present"/>.
        /// </exception>
        public static TableCreationResult Blocked(TableCreationBlock block, IEnumerable<string> present = null,
                                                  IEnumerable<string> rowsNotWritten = null, IEnumerable<string> sheetsTaken = null,
                                                  IEnumerable<string> namesTaken = null)
        {
            if (block == TableCreationBlock.None || !Enum.IsDefined(typeof(TableCreationBlock), block))
                throw new ArgumentOutOfRangeException(nameof(block), block, "Not a block.");
            IReadOnlyList<string> presentList = Names(present, nameof(present));
            IReadOnlyList<string> notWritten = Names(rowsNotWritten, nameof(rowsNotWritten));
            IReadOnlyList<string> sheets = Names(sheetsTaken, nameof(sheetsTaken));
            IReadOnlyList<string> names = Names(namesTaken, nameof(namesTaken));
            bool anyTaken = sheets.Count > 0 || names.Count > 0;
            if (block == TableCreationBlock.NamesTaken && !anyTaken)
                throw new ArgumentException("A block by names names a sheet or a defined name in the way.", nameof(sheetsTaken));
            if (block != TableCreationBlock.NamesTaken && anyTaken)
                throw new ArgumentException("Only a block by names names a sheet or a defined name in the way.", nameof(sheetsTaken));
            if (block == TableCreationBlock.WorkbookClosed && (presentList.Count > 0 || notWritten.Count > 0))
                throw new ArgumentException("A closed workbook had no plan, so it names no present table.", nameof(present));
            Subset(notWritten, presentList, nameof(rowsNotWritten), "present");
            return new TableCreationResult(TableCreationStatus.Blocked, block, None, None, presentList, notWritten, sheets, names,
                                           None, null, None);
        }

        /// <summary>
        /// A step failed with <paramref name="error"/> after writing began. <paramref name="sheetsLeft"/> are the sheets this
        /// call created that Excel would not delete again. A null list is taken as empty.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="error"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// A list holds a null, empty or white-space name, or a name in <paramref name="rowsNotWritten"/> is not in <paramref name="present"/>.
        /// </exception>
        public static TableCreationResult Failed(Exception error, IEnumerable<string> sheetsLeft, IEnumerable<string> present,
                                                 IEnumerable<string> rowsNotWritten)
        {
            if (error == null) throw new ArgumentNullException(nameof(error));
            IReadOnlyList<string> left = Names(sheetsLeft, nameof(sheetsLeft));
            IReadOnlyList<string> presentList = Names(present, nameof(present));
            IReadOnlyList<string> notWritten = Names(rowsNotWritten, nameof(rowsNotWritten));
            Subset(notWritten, presentList, nameof(rowsNotWritten), "present");
            return new TableCreationResult(TableCreationStatus.Failed, TableCreationBlock.None, None, None, presentList, notWritten,
                                           None, None, None, error, left);
        }

        // A copy of the names, null taken as empty; a null, empty or white-space name throws under the list's parameter name.
        private static IReadOnlyList<string> Names(IEnumerable<string> names, string parameter)
        {
            List<string> list = (names ?? Enumerable.Empty<string>()).ToList();
            if (list.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("A name is missing.", parameter);
            return list.AsReadOnly();
        }

        private static void Subset(IReadOnlyList<string> part, IReadOnlyList<string> whole, string parameter, string wholeName)
        {
            string stray = part.FirstOrDefault(n => !whole.Contains(n, StringComparer.Ordinal));
            if (stray != null)
                throw new ArgumentException("'" + stray + "' is not one of the tables " + wholeName + ".", parameter);
        }
    }
}
