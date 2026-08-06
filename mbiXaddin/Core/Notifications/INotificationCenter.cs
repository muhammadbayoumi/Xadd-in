/* ========================================================================================================
 * FILE: INotificationCenter.cs
 * NAMESPACE: mbiXaddin.Core.Notifications
 * --------------------------------------------------------------------------------------------------------
 * The single gateway for sending the user a message that is not worth a dialog.
 *
 * Post from anywhere, on any thread. The ribbon subscribes to Changed and renders the pending notices on
 * its notification button; nothing else should read Pending in order to display it, or there will be two
 * places deciding what the user sees.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;

namespace mbiXaddin.Core.Notifications
{
    public interface INotificationCenter
    {
        /// <summary>
        /// Adds a notice. Thread-safe and non-blocking — safe to call from a background sync, a engine,
        /// or the UI thread. A notice whose <see cref="Notice.Key"/> matches a pending one replaces it
        /// rather than adding a duplicate.
        /// </summary>
        void Post(Notice notice);

        /// <summary>Notices not yet dismissed, newest last.</summary>
        IReadOnlyList<Notice> Pending { get; }

        /// <summary>Dismisses everything. The user has seen them.</summary>
        void Clear();

        /// <summary>
        /// Raised after Post or Clear, on the posting thread. Subscribers that touch UI must marshal —
        /// the centre deliberately knows nothing about threading models or COM.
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
