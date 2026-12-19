// ExcelTableRead.cs: what ExcelTables.ReadTable gives, moved out of ExcelTables.cs so the pure map from it to a
// ReadResult (TableReadMap) compiles in the tests without Excel's interop (SH-4's read slice, #139).

using mbi.platform.editing;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// How reading one table of a workbook ended (design 3.6.3).
    /// </summary>
    internal enum ExcelTableReadStatus
    {
        /// <summary>The table was found and read.</summary>
        Read,

        /// <summary>No table in the workbook has that name.</summary>
        Missing,

        /// <summary>
        /// The table was found, but its header row is switched off (<c>ListObject.ShowHeaders</c> is false), so its
        /// columns cannot be matched.
        /// </summary>
        HeaderRowHidden
    }

    /// <summary>
    /// What reading one table of a workbook gave: how it ended, the table as Excel gave it, and the sheet that holds
    /// it. It holds no COM object.
    /// </summary>
    internal sealed class ExcelTableRead
    {
        /// <summary>Creates what one read gave.</summary>
        /// <param name="status">How the read ended.</param>
        /// <param name="raw">The table when it was read; otherwise <c>null</c>.</param>
        /// <param name="sheetName">The sheet that holds the table when it was found; otherwise <c>null</c>.</param>
        public ExcelTableRead(ExcelTableReadStatus status, RawTable raw, string sheetName)
        {
            Status = status;
            Raw = raw;
            SheetName = sheetName;
        }

        /// <summary>How the read ended.</summary>
        public ExcelTableReadStatus Status { get; }

        /// <summary>
        /// The <see cref="RawTable"/> when <see cref="Status"/> is <see cref="ExcelTableReadStatus.Read"/>; otherwise
        /// <c>null</c>.
        /// </summary>
        public RawTable Raw { get; }

        /// <summary>
        /// The name of the sheet that holds the table, when <see cref="Status"/> is
        /// <see cref="ExcelTableReadStatus.Read"/> or <see cref="ExcelTableReadStatus.HeaderRowHidden"/>; otherwise
        /// <c>null</c>.
        /// </summary>
        public string SheetName { get; }
    }
}
