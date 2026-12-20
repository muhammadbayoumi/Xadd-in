using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.Automation;
using mbi.platform.validation;

namespace mbi.platform.window
{
    /// <summary>
    /// The access part of the editor, W-S7's fourth (#147 item 4, «findings, refusals and waiting reach only the mouse»):
    /// what the grid says to a screen reader without moving focus. A refusal, a refused paste, clear or delete, the
    /// read-only reason, Excel's answers and the first wait are each said once, as UI Automation notifications that
    /// Narrator reads (SHEET.md, "UI Automation read": kind Other, ImportantMostRecent).
    /// </summary>
    public partial class TableEditor
    {
        /// <summary>The last words the editor said to UI Automation, or <c>null</c>: what a test reads back.</summary>
        internal string LastAnnouncement { get; private set; }

        /// <summary>How many announcements the editor made: what a test counts to see a word said once.</summary>
        internal int Announcements { get; private set; }

        /// <summary>Whether Windows took the last announcement: false while the grid has no handle.</summary>
        internal bool LastAnnouncementRaised { get; private set; }

        /// <summary>
        /// A batch Excel took only in part (#555's PartlyWritten): the parts it wrote are already ended with
        /// <see cref="EndPending"/> and <see cref="EndRowPending"/>, and the part it refused is shown with
        /// <see cref="ShowConflict"/> or <see cref="ShowRefusedDelete"/>. This says so once, in words, "Error:" first.
        /// </summary>
        public void ShowPartlyWritten() => Announce(Prefixed(Severity.Error, _words.PartlyWritten));

        /// <summary>Whether a cell or a row waits for Excel now: a wait is said only when the grid goes from none to one.</summary>
        private bool AnyWaiting => _pending.Count > 0 || _rows.Any(r => r.Pending != RowPending.None);

        /// <summary>
        /// Says <paramref name="text"/> to UI Automation as a notification, which Narrator reads without moving focus
        /// (<see cref="AccessibleObject.RaiseAutomationNotification"/>, .NET Framework 4.8 on Windows 10 1709 and later).
        /// Before the grid has a handle nothing is raised; the words are still kept as the last announcement.
        /// </summary>
        private void Announce(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            LastAnnouncement = text;
            Announcements++;
            LastAnnouncementRaised = IsHandleCreated && AccessibilityObject.RaiseAutomationNotification(
                AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, text);
        }
    }
}
