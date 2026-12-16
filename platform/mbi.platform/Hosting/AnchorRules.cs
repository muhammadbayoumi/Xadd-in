using System;
using mbi.platform.modules;

namespace mbi.platform.hosting
{
    /// <summary>What the host read from Excel to resolve a workbook to its owner window.</summary>
    public readonly struct AnchorFacts
    {
        /// <summary>The facts as read.</summary>
        public AnchorFacts(WorkbookRef workbook, bool protectedViewActive, bool shared, IntPtr activeWindowOfWorkbook,
            IntPtr firstVisibleWindow)
        {
            Workbook = workbook;
            ProtectedViewActive = protectedViewActive;
            Shared = shared;
            ActiveWindowOfWorkbook = activeWindowOfWorkbook;
            FirstVisibleWindow = firstVisibleWindow;
        }

        /// <summary>The workbook; null when none was passed or its key is no longer held.</summary>
        public WorkbookRef Workbook { get; }

        /// <summary>Whether a Protected View window is the active one.</summary>
        public bool ProtectedViewActive { get; }

        /// <summary>Whether the workbook is a legacy shared workbook (<c>MultiUserEditing</c>).</summary>
        public bool Shared { get; }

        /// <summary>Excel's active window when it shows this workbook; zero when it shows another.</summary>
        public IntPtr ActiveWindowOfWorkbook { get; }

        /// <summary>The workbook's first visible window; zero when it has none.</summary>
        public IntPtr FirstVisibleWindow { get; }
    }

    /// <summary>The anchor decision of design 3.2.2 step 2 (STATIONX-DESIGN.md:940-942), apart from Excel.</summary>
    public static class AnchorRules
    {
        /// <summary>Excel's "object required" (0x800A01A8): the member's object no longer exists.</summary>
        public const int ObjectRequired = unchecked((int)0x800A01A8);

        /// <summary>RPC_E_DISCONNECTED (0x80010108): the object has disconnected from its clients.</summary>
        public const int Disconnected = unchecked((int)0x80010108);

        /// <summary>
        /// Whether a COM failure read on a held workbook means it has closed. Only these two do; any other failure, such as
        /// Excel being busy (0x800AC472) or a rejected call, is passing, and the workbook stays held for the next check.
        /// </summary>
        public static bool MeansClosed(int hresult) => hresult == ObjectRequired || hresult == Disconnected;

        /// <summary>
        /// Refuses no workbook (or Protected View, which is outside <c>Workbooks</c>, so it arrives as no workbook) and a
        /// shared workbook; otherwise the owner is the active window when it shows the workbook, else its first visible one.
        /// </summary>
        public static AnchorResult Decide(AnchorFacts facts)
        {
            if (facts.Workbook == null)
                return AnchorResult.Refused(facts.ProtectedViewActive ? AnchorRefusal.ProtectedView : AnchorRefusal.NoWorkbook);
            if (facts.Shared) return AnchorResult.Refused(AnchorRefusal.SharedWorkbook);

            IntPtr owner = facts.ActiveWindowOfWorkbook != IntPtr.Zero ? facts.ActiveWindowOfWorkbook : facts.FirstVisibleWindow;
            return owner == IntPtr.Zero
                ? AnchorResult.Refused(AnchorRefusal.NoWorkbook)
                : AnchorResult.Found(owner, facts.Workbook);
        }
    }
}
