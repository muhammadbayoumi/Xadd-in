using mbi.platform.editing;

namespace mbi.platform.modules
{
    /// <summary>
    /// The host's read of a workbook's tables, which a module reaches through <see cref="IModuleHost.TryGetService{T}"/>
    /// (SH-4's read slice, #139; the coordinator's ruling for RebarX R4, #310). A module's window shows its tables through
    /// it. It only reads: writing them is the rest of SH-4's <see cref="ITableStore"/>.
    /// </summary>
    public interface IWorkbookTables
    {
        /// <summary>
        /// The reader of one workbook's tables, the workbook of a press (<see cref="EntryContext.Workbook"/>). It holds no
        /// COM object: each read finds the workbook again, and a workbook closed since reads as
        /// <see cref="WriteOutcome.Missing"/>. Its reads run on Excel's thread; a read from any other thread throws
        /// <see cref="System.InvalidOperationException"/>.
        /// </summary>
        /// <exception cref="System.ArgumentNullException"><paramref name="workbook"/> is null.</exception>
        ITableReader ReaderFor(WorkbookRef workbook);
    }
}
