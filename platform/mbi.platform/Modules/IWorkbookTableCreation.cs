using System.Collections.Generic;
using mbi.platform.editing;

namespace mbi.platform.modules
{
    /// <summary>
    /// The host's service that creates a module's tables in a workbook, with the rows each starts with (design 4.2.7; #1220).
    /// A module reaches it through <see cref="IModuleHost.TryGetService{T}"/>; a host without it answers false. The module
    /// hands over its schemas and starting rows and gets a <see cref="TableCreationResult"/> back. It takes no COM object
    /// and gives none back.
    /// </summary>
    public interface IWorkbookTableCreation
    {
        /// <summary>
        /// Creates the tables of <paramref name="schemas"/> that <paramref name="workbook"/>, the workbook of the press
        /// (<see cref="EntryContext.Workbook"/>), does not hold yet. It creates them in the schemas' order and leaves a table
        /// already present alone, so a second call creates only what is still missing.
        /// <para>
        /// Into each table it creates, it writes that table's starting rows, keyed by <see cref="TableSchema.TableId"/>, in the
        /// same run. A table already present gets none (<see cref="TableCreationResult.RowsNotWritten"/>).
        /// </para>
        /// <para>
        /// It checks first and writes nothing when a check stops it: Protected View, a shared workbook, a protected structure,
        /// a name in the way, and the workbook gone. Each gives <see cref="TableCreationStatus.Blocked"/> with its
        /// <see cref="TableCreationBlock"/>. A step that fails after writing began gives <see cref="TableCreationStatus.Failed"/>:
        /// the sheets this call created, with their rows, are deleted again, as far as Excel allows
        /// (<see cref="TableCreationResult.SheetsLeft"/>).
        /// </para>
        /// <para>
        /// Runs on Excel's thread: a call from any other thread throws <see cref="System.InvalidOperationException"/>. The
        /// faults of the schemas and of the starting rows throw <see cref="System.ArgumentException"/> before anything is
        /// written (<see cref="TableCreationPlanner.Plan"/>, <see cref="TableSheetDraft.For(TableSchema, IReadOnlyList{IReadOnlyDictionary{string, CellValue}})"/>).
        /// A failure before any sheet is touched, other than the workbook being gone, is not a <see cref="TableCreationResult"/>:
        /// the exception reaches the module as it is (a <c>COMException</c> while the workbook's names or state are read, for
        /// one), and the workbook is unchanged.
        /// </para>
        /// </summary>
        /// <param name="workbook">The workbook to create the tables in.</param>
        /// <param name="schemas">The module's tables, in the order they are created in.</param>
        /// <param name="startingRows">
        /// The rows to write into each table it creates, keyed by table id; each row maps a column's header to its value, and
        /// a column a row does not name is written blank. May be null or empty.
        /// </param>
        /// <exception cref="System.ArgumentNullException"><paramref name="workbook"/> or <paramref name="schemas"/> is null.</exception>
        TableCreationResult Create(WorkbookRef workbook, IReadOnlyList<TableSchema> schemas,
                                   IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> startingRows);
    }
}
