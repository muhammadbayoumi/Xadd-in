namespace mbi.platform.editing
{
    /// <summary>
    /// The workbook as the shell shows it to a module (design 3.5.2 and 3.6.1, STATIONX-DESIGN.md:1216, :1312): its
    /// display name, and never the session or a COM object, so the edit service and the result writer stay the only
    /// writers (CR-M1). The design's <c>WorkbookState State</c> (read-only and AutoSave flags) is added, additively, by the
    /// piece that first needs it.
    /// </summary>
    public interface IWorkbookInfo
    {
        /// <summary>The workbook's name as the user sees it.</summary>
        string DisplayName { get; }
    }
}
