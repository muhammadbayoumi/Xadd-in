using System;
using System.Collections.Generic;
using mbi.platform.editing;

namespace mbi.platform.modules
{
    /// <summary>
    /// The host's store of a workbook's tables, the write half of SH-4 (#139; #1277 part 1, #1278), which a module reaches
    /// through <see cref="IModuleHost.TryGetService{T}"/>. A module's <see cref="EditService"/> writes the window's edits
    /// through <see cref="StoreFor"/>, and learns of the user's own changes in the sheet through <see cref="WatchChanges"/>.
    /// It stands beside <see cref="IWorkbookTables"/>, which only reads. <see cref="StoreFor"/> holds nothing of Excel's and
    /// may be called on any thread; the store's reads and writes, and <see cref="WatchChanges"/>, run on Excel's thread, and a
    /// call to them from any other thread throws <see cref="InvalidOperationException"/>.
    /// </summary>
    public interface IWorkbookTableStore
    {
        /// <summary>
        /// The store of one workbook's tables, the workbook of a press (<see cref="EntryContext.Workbook"/>). It holds no COM
        /// object: each call finds the workbook again, and a workbook closed since reads and writes as
        /// <see cref="WriteOutcome.Missing"/>. Each write reads the cells again first and changes nothing unless the rows and
        /// cells are still what the batch expected (<see cref="ITableStore"/>).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="workbook"/> is null.</exception>
        ITableStore StoreFor(WorkbookRef workbook);

        /// <summary>
        /// Reports changes to the workbook's tables until the returned handle is disposed, which the window does when it
        /// closes. <paramref name="changed"/> is called on Excel's thread, once per burst of changes (about 150 ms, #139),
        /// with the <see cref="TableSchema.TableId"/> of each table a change touched, or with <c>null</c> once when the host
        /// cannot tell which ("read every table again"). The host never reads a table itself: the receiver posts, through the
        /// window's dispatcher (<c>IShellDispatcher.Post</c>), a call of <see cref="EditService.MarkChanged(ChangeOrigin, string)"/>
        /// and then <see cref="EditService.ReadChanged"/>, never calling them inside <paramref name="changed"/>: the service's
        /// events change the window's tables (<c>TableEdits.Attach</c>, design 3.3 rule 2). The read compares quietly, so the
        /// window's own writes may be reported and raise nothing. A workbook the host no longer
        /// holds is not watched, and its handle does nothing.
        /// </summary>
        /// <param name="workbook">The workbook the window holds.</param>
        /// <param name="schemas">The tables to watch, found by their <see cref="TableSchema.DefaultName"/>.</param>
        /// <param name="changed">Told the id of each changed table, or <c>null</c> for "unknown".</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        IDisposable WatchChanges(WorkbookRef workbook, IReadOnlyList<TableSchema> schemas, Action<string> changed);
    }
}
