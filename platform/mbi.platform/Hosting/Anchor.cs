using System;
using mbi.platform.modules;

namespace mbi.platform.hosting
{
    /// <summary>Why a press cannot open the window (design 3.2.2 step 2, STATIONX-DESIGN.md:938-941).</summary>
    public enum AnchorRefusal
    {
        /// <summary>Not refused: the window has its owner.</summary>
        None,

        /// <summary>No workbook is open.</summary>
        NoWorkbook,

        /// <summary>The workbook is in Protected View, outside <c>Workbooks</c>.</summary>
        ProtectedView,

        /// <summary>The workbook is a legacy shared workbook, which cannot hold tables.</summary>
        SharedWorkbook,
    }

    /// <summary>The window that owns the shell for a workbook, or why there is none.</summary>
    public sealed class AnchorResult
    {
        private AnchorResult(IntPtr owner, WorkbookRef workbook, AnchorRefusal refusal)
        {
            Owner = owner;
            Workbook = workbook;
            Refusal = refusal;
        }

        /// <summary>Whether an owner was found.</summary>
        public bool IsFound => Refusal == AnchorRefusal.None;

        /// <summary>The owner window's handle; <see cref="IntPtr.Zero"/> when refused.</summary>
        public IntPtr Owner { get; }

        /// <summary>The workbook; null when refused.</summary>
        public WorkbookRef Workbook { get; }

        /// <summary>Why the press was refused; <see cref="AnchorRefusal.None"/> when found.</summary>
        public AnchorRefusal Refusal { get; }

        /// <summary>The workbook's window owns the shell.</summary>
        /// <exception cref="ArgumentException"><paramref name="owner"/> is <see cref="IntPtr.Zero"/>.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="workbook"/> is null.</exception>
        public static AnchorResult Found(IntPtr owner, WorkbookRef workbook)
        {
            if (owner == IntPtr.Zero) throw new ArgumentException("An owner window has a handle.", nameof(owner));
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            return new AnchorResult(owner, workbook, AnchorRefusal.None);
        }

        /// <summary>The press is refused, for <paramref name="reason"/>.</summary>
        /// <exception cref="ArgumentException"><paramref name="reason"/> is <see cref="AnchorRefusal.None"/>.</exception>
        public static AnchorResult Refused(AnchorRefusal reason)
        {
            if (reason == AnchorRefusal.None) throw new ArgumentException("A refusal names its reason.", nameof(reason));
            return new AnchorResult(IntPtr.Zero, null, reason);
        }
    }

    /// <summary>
    /// The host's anchor source (design 3.2.1). The owner is a window of <c>workbook</c> itself: Excel's
    /// <c>ActiveWindow.Hwnd</c> when the active window shows that workbook, otherwise the workbook's first window; never
    /// <c>Application.Hwnd</c>, which moves with the active workbook (SP-S spike, #303 issuecomment-7751789702). It is
    /// read once, when the window is created, and kept: a later move of Excel's focus never re-owns the window.
    /// <para>
    /// The shell's owner comes from here alone. <c>EntryContext.OwnerWindow</c> stays the owner of what a windowless
    /// entry shows (its dialogs), and the shell never reads it, because a module may call <c>OpenOrActivate</c> after an
    /// await, when the press's window may show another workbook.
    /// </para>
    /// </summary>
    public interface IAnchorSource
    {
        /// <summary>
        /// The window that owns the shell for <paramref name="workbook"/>, or why there is none. A null
        /// <paramref name="workbook"/>, or one whose key the host no longer holds, is refused with
        /// <see cref="AnchorRefusal.ProtectedView"/> when a Protected View window is in front (its workbook is outside
        /// <c>Workbooks</c>, so the press has no reference for it), otherwise with <see cref="AnchorRefusal.NoWorkbook"/>.
        /// UI thread only.
        /// </summary>
        AnchorResult Resolve(WorkbookRef workbook);

        /// <summary>
        /// Lets go of every workbook the host holds. The last step of <see cref="IShellHost.Shutdown"/> (the one
        /// held-workbook table, #557). Never throws.
        /// </summary>
        void ReleaseAll();
    }

    /// <summary>
    /// A press the anchor source refused (design 3.2.2 step 2): no workbook, Protected View, or a shared workbook. The
    /// caller shows the reason and the way out.
    /// </summary>
    public sealed class AnchorRefusedException : InvalidOperationException
    {
        /// <summary>A refusal for <paramref name="refusal"/>.</summary>
        /// <exception cref="ArgumentException"><paramref name="refusal"/> is <see cref="AnchorRefusal.None"/>.</exception>
        public AnchorRefusedException(AnchorRefusal refusal)
            : base("The shell cannot open for this workbook: " + refusal + ".")
        {
            if (refusal == AnchorRefusal.None) throw new ArgumentException("A refusal names its reason.", nameof(refusal));
            Refusal = refusal;
        }

        /// <summary>Why the press was refused.</summary>
        public AnchorRefusal Refusal { get; }
    }
}
