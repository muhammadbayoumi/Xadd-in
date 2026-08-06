/* ========================================================================================================
 * FILE: Notifications.cs
 * NAMESPACE: mbiXaddin.Core.Notifications
 * --------------------------------------------------------------------------------------------------------
 * The contract for telling the user something that is not worth interrupting them for.
 *
 * WHY THIS EXISTS. Anything with news for the user had two options: a modal dialog, which stops whatever
 * they are doing, or a log line, which they will never read. Neither fits the common case — something
 * happened in the background that is worth knowing but not worth stopping for. The notification control on
 * the ribbon is that third option, and this is the only way into it.
 *
 * WHAT LIVES HERE. The value type (Notice), the channel (INotificationCenter) and the convenience
 * overloads — everything a caller needs, and nothing about rendering or storage. Kept in one file because
 * they are one contract: a change to any of them is a change to all three.
 *
 * WHO DOES WHAT.
 *   This file              the contract. Anything may depend on it.
 *   NotificationCenter     holds the pending notices and announces changes. Knows nothing about the UI.
 *   NotificationPresenter  the ONLY thing that renders them.
 *   Everyone else          posts a Notice and stops there.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;

namespace mbiXaddin.Core.Notifications
{
    /// <summary>How prominent a notice is. The presenter maps this to the row mark and the dialog style.</summary>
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

    /// <summary>
    /// The single gateway for user-facing messages. Post from anywhere, on any thread; the presenter
    /// subscribes to <see cref="Changed"/> and renders. Nothing else should read Pending in order to
    /// display it, or there will be two places deciding what the user sees.
    /// </summary>
    public interface INotificationCenter
    {
        /// <summary>
        /// Adds a notice. Thread-safe and non-blocking — safe from a background sync, an engine, or the
        /// UI thread. A notice whose <see cref="Notice.Key"/> matches a pending one replaces it rather
        /// than adding a duplicate.
        /// </summary>
        void Post(Notice notice);

        /// <summary>Notices not yet dismissed, newest last.</summary>
        IReadOnlyList<Notice> Pending { get; }

        /// <summary>
        /// Dismisses one notice — the user opened and read that row. Matched by reference against the
        /// instances handed out by <see cref="Pending"/>; an unknown or already-dismissed notice is
        /// ignored rather than treated as an error.
        /// </summary>
        void Dismiss(Notice notice);

        /// <summary>Dismisses everything. The user has seen them.</summary>
        void Clear();

        /// <summary>
        /// Raised after Post, Dismiss or Clear, on the calling thread. Subscribers that touch UI must
        /// marshal — the centre deliberately knows nothing about threading models or COM.
        /// </summary>
        event Action Changed;
    }

    /// <summary>
    /// Convenience overloads. Extension methods rather than interface members so implementations — and
    /// the test doubles — only ever have to provide the one real Post.
    /// </summary>
    public static class NotificationCenterExtensions
    {
        public static void Info(this INotificationCenter centre, string title, string detail = null, string key = null)
            => centre?.Post(new Notice(title, detail, NoticeLevel.Info, key));

        public static void Warn(this INotificationCenter centre, string title, string detail = null, string key = null)
            => centre?.Post(new Notice(title, detail, NoticeLevel.Warning, key));

        public static void Error(this INotificationCenter centre, string title, string detail = null, string key = null)
            => centre?.Post(new Notice(title, detail, NoticeLevel.Error, key));
    }
}
