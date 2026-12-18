using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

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
        /// Runs before a close. Excel's exit drops every waiting batch without trying it; a fault asks first; every other
        /// path tries each once, and asks when one still waits. Committing an open editor is the view's, before this call.
        /// </summary>
        public CloseCheck BeforeClose(ClosePath path)
        {
            if (path == ClosePath.ExcelExit) return Drop();
            ChoicesOf(path);
            // A faulted shell offers the retry first, and tries nothing unasked (design 3.2.4; #805 gate, architecture SHOULD-3).
            if (path != ClosePath.Fault && _queue.Count > 0) RetryPending();
            return Check(path);
        }

        /// <summary>Applies the answer to <see cref="BeforeClose"/>'s question; the next check.</summary>
        public CloseCheck Answer(ClosePath path, CloseChoice choice)
        {
            if (!ChoicesOf(path).Contains(choice))
                throw new ArgumentException("The path '" + path + "' does not offer '" + choice + "'.", nameof(choice));
            switch (choice)
            {
                case CloseChoice.RetryNow:
                    RetryPending();
                    return Check(path);
                case CloseChoice.Discard:
                    return Drop();
                default:
                    return CloseCheck.Staying(_queue.Count);
            }
        }

        private CloseCheck Check(ClosePath path) =>
            _queue.Count == 0 ? CloseCheck.Closing(0) : CloseCheck.Ask(_queue.Count, ChoicesOf(path));

        private CloseCheck Drop()
        {
            int waiting = _queue.Count;
            DiscardPending();
            return CloseCheck.Closing(waiting);
        }

        // What each path offers while an edit still waits (design 3.2.4); Excel's exit asks nothing.
        private static readonly IReadOnlyList<CloseChoice> Offered =
            Array.AsReadOnly(new[] { CloseChoice.RetryNow, CloseChoice.Discard, CloseChoice.KeepOpen });
        private static readonly IReadOnlyList<CloseChoice> OfferedByWorkbook = Array.AsReadOnly(new[] { CloseChoice.KeepOpen, CloseChoice.Discard });
        private static readonly IReadOnlyList<CloseChoice> OfferedOnFault = Array.AsReadOnly(new[] { CloseChoice.RetryNow, CloseChoice.Discard });
        private static readonly IReadOnlyList<CloseChoice> OfferedOnExit = Array.AsReadOnly(new CloseChoice[0]);

        private static IReadOnlyList<CloseChoice> ChoicesOf(ClosePath path)
        {
            switch (path)
            {
                case ClosePath.Window:
                case ClosePath.Module: return Offered;
                case ClosePath.Workbook: return OfferedByWorkbook;
                case ClosePath.Fault: return OfferedOnFault;
                case ClosePath.ExcelExit: return OfferedOnExit;
                default: throw new ArgumentOutOfRangeException(nameof(path));
            }
        }
    }
}
