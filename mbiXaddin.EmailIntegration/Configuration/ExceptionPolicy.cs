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
        public static void Swallow(Action action, IEmailIntegrationLogger logger, string source)
        {
            if (action == null) return;
            try { action(); }
            catch (Exception ex)
            {
                logger?.LogError($"[{source}] suppressed: {ex.Message}", ex, source);
            }
        }

        public static T Swallow<T>(Func<T> action, IEmailIntegrationLogger logger, string source, T fallback)
        {
            if (action == null) return fallback;
            try { return action(); }
            catch (Exception ex)
            {
                logger?.LogError($"[{source}] suppressed: {ex.Message}", ex, source);
                return fallback;
            }
        }
    }
}
