/* ========================================================================================================
 * FILE: NotificationCenter.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Notifications
 * --------------------------------------------------------------------------------------------------------
 * The one INotificationCenter implementation. Holds the pending notices and tells subscribers when the
 * set changes; it never renders anything.
 *
 * Bounded on purpose: a runaway caller in a loop must not grow this without limit, and a user is never
 * going to read fifty notices anyway — the oldest are dropped so the newest always survive.
 * ======================================================================================================== */

using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Notifications;
using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Infrastructure.Notifications
{
    public sealed class NotificationCenter : INotificationCenter
    {
        private const string SourceName = "Notify";

        /// <summary>Oldest are dropped past this. Well above what anyone will read; low enough to bound.</summary>
        private const int MaxPending = 20;

        private readonly List<Notice> _pending = new List<Notice>();
        private readonly object _lock = new object();
        private readonly ILoggerService _log;

        public NotificationCenter(ILoggerService log = null) => _log = log;

        public event Action Changed;

        public IReadOnlyList<Notice> Pending
        {
            get { lock (_lock) return _pending.ToArray(); }
        }

        public void Post(Notice notice)
        {
            if (notice == null) return;

            lock (_lock)
            {
                // A keyed notice replaces its predecessor: a condition that recurs (a table that keeps
                // being re-synced, a link that keeps failing) stays one line instead of stacking.
                if (!string.IsNullOrEmpty(notice.Key))
                    _pending.RemoveAll(n => string.Equals(n.Key, notice.Key, StringComparison.OrdinalIgnoreCase));

                _pending.Add(notice);

                int overflow = _pending.Count - MaxPending;
                if (overflow > 0) _pending.RemoveRange(0, overflow);
            }

            // Mirrored to the log so a notice the user dismissed is still recoverable afterwards.
            _log?.LogInfo($"Notice [{notice.Level}] {notice.Title}", SourceName);

            Raise();
        }

        public void Dismiss(Notice notice)
        {
            if (notice == null) return;

            lock (_lock)
            {
                // Reference match: Pending hands out the very instances held here, so the row the user
                // clicked identifies its notice without needing an id. Already gone → nothing to do.
                if (!_pending.Remove(notice)) return;
            }
            Raise();
        }

        public void Clear()
        {
            lock (_lock)
            {
                if (_pending.Count == 0) return;
                _pending.Clear();
            }
            Raise();
        }

        /// <summary>
        /// A throwing subscriber must not take down the poster — which is usually a background sync that
        /// has nothing to do with the UI that failed.
        /// </summary>
        private void Raise()
        {
            var handler = Changed;
            if (handler == null) return;

            foreach (var sub in handler.GetInvocationList())
            {
                try { ((Action)sub)(); }
                catch (Exception ex)
                {
                    _log?.LogWarning($"Notification subscriber '{sub.Method?.Name}' threw: {ex.Message}", SourceName);
                }
            }
        }
    }
}
