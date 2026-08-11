/* ========================================================================================================
 * FILE: BoundedMonitor.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Database
 * --------------------------------------------------------------------------------------------------------
 * A `lock` that gives up instead of waiting forever.
 *
 * WHY THIS EXISTS. Three database read paths run on the Excel UI THREAD: ThisAddIn.CreateRibbonObjects
 * (inside Office's own ribbon query, before the Bootstrapper has even started), the ribbon Load handler,
 * and every dynamic menu open. All three funnel into one `lock (_readLock)` with no timeout. A statement
 * timeout does not help a thread that is parked in FRONT of the statement — so the lock needs its own
 * bound, or Excel freezes with no cursor, no message and no way out but the Task Manager.
 *
 * WHY A HELPER AND NOT `lock`. C#'s `lock` has no timeout — there is no syntax for it. Monitor.TryEnter
 * does, but writing it correctly means a ref-flag enter and a finally-guarded exit at every call site,
 * which is exactly the shape that was got wrong in SourceWriteSession. One correct implementation, used
 * everywhere, is the whole point.
 *
 * TIMEOUT MEANS REFUSED, NOT SILENT. Every caller learns the difference: `false` is a real answer the
 * caller must handle, not a fallback value it cannot tell apart from an empty table.
 * ======================================================================================================== */

using System;
using System.Threading;

namespace mbiXaddin.Infrastructure.Database
{
    internal static class BoundedMonitor
    {
        /// <summary>
        /// Runs <paramref name="body"/> under <paramref name="gate"/>, waiting at most
        /// <paramref name="timeoutMs"/> for it. Returns false if the lock could not be taken in time —
        /// in which case <paramref name="body"/> did NOT run.
        /// </summary>
        public static bool TryRun(object gate, int timeoutMs, Action body)
        {
            if (gate == null) throw new ArgumentNullException(nameof(gate));
            if (body == null) throw new ArgumentNullException(nameof(body));

            bool taken = false;
            try
            {
                // The ref-flag overload is atomic: the runtime sets `taken` only if the lock was really
                // acquired. The two-statement form it replaces can be interrupted in between, leaving a
                // monitor owned by a thread that believes it holds nothing.
                Monitor.TryEnter(gate, timeoutMs, ref taken);
                if (!taken) return false;

                body();
                return true;
            }
            finally
            {
                if (taken) Monitor.Exit(gate);
            }
        }

        /// <summary>
        /// Value-returning overload. <paramref name="result"/> is set only when the lock was taken, so a
        /// timeout can never be mistaken for a genuine value the body produced.
        /// </summary>
        public static bool TryRun<T>(object gate, int timeoutMs, Func<T> body, out T result)
        {
            if (gate == null) throw new ArgumentNullException(nameof(gate));
            if (body == null) throw new ArgumentNullException(nameof(body));

            result = default(T);
            bool taken = false;
            try
            {
                Monitor.TryEnter(gate, timeoutMs, ref taken);
                if (!taken) return false;

                result = body();
                return true;
            }
            finally
            {
                if (taken) Monitor.Exit(gate);
            }
        }
    }
}
