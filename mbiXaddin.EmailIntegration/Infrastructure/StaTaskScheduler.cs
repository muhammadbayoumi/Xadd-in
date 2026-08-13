using System;
using System.Diagnostics;
using System.Threading;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Schedules an action on an STA-thread. Useful for Outlook COM operations that require
    /// an STA apartment. Supports a timeout and cancellation so a stuck COM call does not
    /// freeze the caller (especially the Excel UI thread).
    /// </summary>
    public static class StaTaskScheduler
    {
        /// <summary>
        /// Default timeout for STA operations. Outlook folder enumeration on a large mailbox
        /// can take tens of seconds, but we never want to block the host UI indefinitely.
        /// </summary>
        public const int DefaultTimeoutMs = 30000;

        public static void RunSta(Action action, CancellationToken cancellationToken = default, int timeoutMs = DefaultTimeoutMs)
        {
            if (action == null) return;
            Exception captured = null;
            var thread = new Thread(() =>
            {
                try { action(); }
                catch (OperationCanceledException) { /* expected when cancellation is signaled */ }
                catch (Exception ex) { captured = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();

            using (cancellationToken.Register(() => TryInterrupt(thread)))
            {
                if (!thread.Join(timeoutMs))
                {
                    // The thread is still blocked on a COM call. We cannot safely abort it, so
                    // leave it as a background thread and let it finish or be cleaned up on exit.
                    return;
                }
            }

            if (captured != null) throw captured;
        }

        public static T RunSta<T>(Func<T> func, CancellationToken cancellationToken = default, int timeoutMs = DefaultTimeoutMs, T fallback = default)
        {
            if (func == null) return fallback;
            T result = fallback;
            Exception captured = null;
            var thread = new Thread(() =>
            {
                try { result = func(); }
                catch (OperationCanceledException) { /* expected when cancellation is signaled */ }
                catch (Exception ex) { captured = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();

            using (cancellationToken.Register(() => TryInterrupt(thread)))
            {
                if (!thread.Join(timeoutMs))
                {
                    return fallback;
                }
            }

            if (captured != null) throw captured;
            return result;
        }

        private static void TryInterrupt(Thread thread)
        {
            try { thread?.Interrupt(); }
            catch (Exception ex)
            {
                Trace.WriteLine($"[StaTaskScheduler] Failed to interrupt STA thread: {ex}");
            }
        }
    }
}
