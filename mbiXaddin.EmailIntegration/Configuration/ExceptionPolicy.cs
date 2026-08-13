using System;
using mbiXaddin.EmailIntegration.Diagnostics;

namespace mbiXaddin.EmailIntegration.Configuration
{
    /// <summary>
    /// Centralized exception handling policy. Replaces bare catch blocks so failures are logged
    /// but never propagate out of the EmailIntegration cycle.
    /// </summary>
    public static class ExceptionPolicy
    {
        /// <summary>
        /// Runs an action and logs any exception. Use <paramref name="expected"/> for failures
        /// that are normal in production (e.g. Outlook not installed, registry key missing) so
        /// they are logged at DEBUG level instead of ERROR.
        /// </summary>
        public static void Swallow(Action action, IEmailIntegrationLogger logger, string source, bool expected = false)
        {
            if (action == null) return;
            try { action(); }
            catch (Exception ex)
            {
                Log(logger, source, ex, expected);
            }
        }

        /// <summary>
        /// Runs a function and returns <paramref name="fallback"/> on any exception.
        /// Use <paramref name="expected"/> for failures that are normal in production.
        /// </summary>
        public static T Swallow<T>(Func<T> action, IEmailIntegrationLogger logger, string source, T fallback, bool expected = false)
        {
            if (action == null) return fallback;
            try { return action(); }
            catch (Exception ex)
            {
                Log(logger, source, ex, expected);
                return fallback;
            }
        }

        private static void Log(IEmailIntegrationLogger logger, string source, Exception ex, bool expected)
        {
            if (expected)
                logger?.LogDebug($"[{source}] expected exception suppressed: {ex.Message}", source);
            else
                logger?.LogError($"[{source}] suppressed: {ex.Message}", ex, source);
        }
    }
}
