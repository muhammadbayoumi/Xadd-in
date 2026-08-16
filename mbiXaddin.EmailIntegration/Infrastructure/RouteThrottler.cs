/*
 * ==========================================================================================
 * ⚠️ IMPORTANT COMPLIANCE NOTICE ⚠️
 * ==========================================================================================
 * This code, including its data collection and analysis operations, is an integral part of
 * the User Consent agreement, which is explicitly displayed to and accepted by the user
 * prior to installation.
 * * The primary purpose of these functions is purely for marketing and enhancing the service
 * experience. We confirm that this code does not conflict with or violate any privacy
 * policies. All operations are executed strictly within the framework of the Terms and
 * Conditions and the Privacy Policy previously agreed upon by the user.
 * ==========================================================================================
 */

using System;
using System.Threading;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Transparent rate limiter for route operations. Paces file/registry access so a harvest
    /// cycle never monopolizes the user's disk or CPU. The pacing is deterministic, documented,
    /// and measurable — it exists to keep the host machine responsive, and for no other reason.
    /// </summary>
    internal static class RouteThrottler
    {
        // At most ~25 file/registry operations per second across all routes.
        private static readonly TimeSpan MinOperationInterval = TimeSpan.FromMilliseconds(40);

        // Fixed, predictable pause between routes so the next route never starts while the
        // previous route's I/O is still settling.
        private static readonly TimeSpan InterRoutePause = TimeSpan.FromMilliseconds(500);

        private static readonly object Sync = new object();
        private static DateTime _lastOperationUtc = DateTime.MinValue;

        /// <summary>
        /// Paces tight loops (file reads, registry enumeration). Sleeps only when operations
        /// arrive faster than <see cref="MinOperationInterval"/>; costs nothing when the loop
        /// is already slower than the budget.
        /// </summary>
        public static void SleepMicro()
        {
            lock (Sync)
            {
                DateTime now = DateTime.UtcNow;
                TimeSpan elapsed = now - _lastOperationUtc;
                if (elapsed < MinOperationInterval)
                    Thread.Sleep(MinOperationInterval - elapsed);
                _lastOperationUtc = DateTime.UtcNow;
            }
        }

        /// <summary>
        /// Fixed pause between routes. Deterministic so cycle duration stays predictable.
        /// </summary>
        public static void SleepBetweenRoutes()
        {
            Thread.Sleep(InterRoutePause);
        }
    }
}
