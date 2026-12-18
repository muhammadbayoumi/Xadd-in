using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbi.platform.editing
{
    /// <summary>How the window is closing (design 3.2.4).</summary>
    public enum ClosePath
    {
        /// <summary>The user closes the window.</summary>
        Window,

        /// <summary>The module is switched off (<c>CloseAll</c>).</summary>
        Module,

        /// <summary>The workbook closes (<c>WorkbookBeforeClose</c>).</summary>
        Workbook,

        /// <summary>The shell faulted, and the window offers Close.</summary>
        Fault,

        /// <summary>Excel exits without closing its workbooks (<c>IShellHost.Shutdown()</c>).</summary>
        ExcelExit,
    }

    /// <summary>An answer to the question a <see cref="CloseCheck"/> asks.</summary>
    public enum CloseChoice
    {
        /// <summary>Try every waiting edit once more.</summary>
        RetryNow,

        /// <summary>Drop every waiting edit and close.</summary>
        Discard,

        /// <summary>Close nothing: the window, or the workbook (<c>Cancel = true</c>), stays open.</summary>
        KeepOpen,
    }

    /// <summary>Whether a close may go on, and the question to ask when edits still wait. The words are the window's.</summary>
    public sealed class CloseCheck
    {
        private CloseCheck(bool canClose, int waiting, IReadOnlyList<CloseChoice> choices, int discarded)
        {
            CanClose = canClose;
            Waiting = waiting;
            Choices = choices;
            Discarded = discarded;
        }

        /// <summary>Whether the close goes on now.</summary>
        public bool CanClose { get; }

        /// <summary>How many batches still wait for Excel.</summary>
        public int Waiting { get; }

        /// <summary>The answers to offer, in this order; empty when nothing is asked.</summary>
        public IReadOnlyList<CloseChoice> Choices { get; }

        /// <summary>How many waiting batches this close dropped, for the log.</summary>
        public int Discarded { get; }

        internal static CloseCheck Closing(int discarded) => new CloseCheck(true, 0, None, discarded);

        internal static CloseCheck Ask(int waiting, IReadOnlyList<CloseChoice> choices) => new CloseCheck(false, waiting, choices, 0);

        internal static CloseCheck Staying(int waiting) => new CloseCheck(false, waiting, None, 0);

        private static readonly IReadOnlyList<CloseChoice> None = new ReadOnlyCollection<CloseChoice>(new CloseChoice[0]);
    }

    // SH-2 t6 (#800): what happens to waiting edits on each close path (design 3.2.4).
    public sealed partial class EditService
    {
        /// <summary>
        /// Runs before a close. Excel's exit drops every waiting batch without trying it; every other path tries each once,
        /// and asks when one still waits. Committing an open editor is the view's, before this call.
        /// </summary>
        public CloseCheck BeforeClose(ClosePath path)
        {
            throw new NotImplementedException();
        }

        /// <summary>Applies the answer to <see cref="BeforeClose"/>'s question; the next check.</summary>
        public CloseCheck Answer(ClosePath path, CloseChoice choice)
        {
            throw new NotImplementedException();
        }
    }
}
