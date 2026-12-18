using mbi.platform.editing;

namespace mbi.platform.modules
{
    /// <summary>
    /// The host's service that writes a module's result sheet set into a workbook (#638; design 3.6.9, 4.6). A module reaches
    /// it through <see cref="IModuleHost.TryGetService{T}"/>; a host without it answers false. The module hands over the set
    /// and gets a <see cref="ResultSheetsWrite"/> back, and never sees a COM object.
    /// </summary>
    public interface IResultSheets
    {
        /// <summary>
        /// Writes <paramref name="set"/> into <paramref name="workbook"/>, the workbook of the press (<see cref="EntryContext.Workbook"/>).
        /// Every sheet is planned first, and nothing is written when one is refused or blocked. A sheet already written is
        /// rewritten in place, and each sheet's stamp is written last with <paramref name="inputFingerprint"/>, which is stamped as
        /// given: checking it against the tables is the module's. Like every write it clears Excel's undo list.
        /// Runs on Excel's thread: a call from any other thread throws <see cref="System.InvalidOperationException"/>.
        /// A failure while planning, before any sheet is touched (reading the workbook's sheets and tables, or two sheets of the
        /// set planned onto one name), is not a <see cref="ResultSheetsWrite"/>: the exception reaches the module as it is, and
        /// the workbook is unchanged. Every ending after the first sheet is touched is a <see cref="ResultSheetsWrite"/>.
        /// </summary>
        /// <param name="workbook">The workbook to write into.</param>
        /// <param name="set">The sheets, in the order they are written.</param>
        /// <param name="inputFingerprint">The input fingerprint the stamps carry: 64 lowercase hexadecimal digits (<see cref="ResultSheetWrite.IsFingerprint"/>), or the call throws <see cref="System.ArgumentException"/>.</param>
        /// <param name="agreed">What the user agreed to after an earlier refusal; <see cref="ResultSheetAgreements.None"/> on a first press.</param>
        ResultSheetsWrite Write(WorkbookRef workbook, ResultSheetSet set, string inputFingerprint, ResultSheetAgreements agreed);
    }
}
