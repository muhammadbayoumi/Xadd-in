/* ========================================================================================================
 * FILE: Notice.cs
 * NAMESPACE: mbiXaddin.Core.Notifications
 * --------------------------------------------------------------------------------------------------------
 * One message for the user, and the channel that carries it to the ribbon.
 *
 * WHY THIS EXISTS. Anything that needed to tell the user something had two options: a modal dialog, which
 * interrupts whatever they are doing, or a log line, which they will never read. Neither fits the common
 * case — something happened in the background that is worth knowing but not worth stopping for. The
 * notification button on the ribbon is that third option, and this is the only way to put something in it.
 *
 * The centre holds messages; it does not render them. The ribbon owns the button and decides how a notice
 * looks, so a background service can post from any thread without touching COM.
 * ======================================================================================================== */

using System;

namespace mbiXaddin.Core.Notifications
{
    /// <summary>How prominent a notice is. The ribbon maps this to the button's icon and wording.</summary>
    public enum NoticeLevel
    {
        /// <summary>Something finished, or changed, and the user may want to know.</summary>
        Info,
        /// <summary>Something needs attention but nothing is broken.</summary>
        Warning,
        /// <summary>Something failed in a way the user should see.</summary>
        Error
    }

    /// <summary>
    /// A single user-facing message. Immutable: once posted, a notice is a record of something that
    /// happened, not a mutable status.
    /// </summary>
    public sealed class Notice
    {
        /// <summary>One short line — this is what the user reads first.</summary>
        public string Title { get; }

        /// <summary>Optional detail: what happened and what, if anything, to do about it.</summary>
        public string Detail { get; }

        public NoticeLevel Level { get; }

        /// <summary>Local time the notice was posted, for ordering and for showing "when".</summary>
        public DateTime At { get; }

        /// <summary>
        /// Optional de-duplication key. Posting again with a key already present REPLACES the earlier
        /// notice instead of stacking a second copy — so a repeating condition stays one line.
        /// </summary>
        public string Key { get; }

        public Notice(string title, string detail = null, NoticeLevel level = NoticeLevel.Info,
                      string key = null, DateTime? at = null)
        {
            Title = string.IsNullOrWhiteSpace(title) ? "(no title)" : title.Trim();
            Detail = detail;
            Level = level;
            Key = key;
            At = at ?? DateTime.Now;
        }
    }
}
