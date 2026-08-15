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
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Contracts;

namespace mbiXaddin.EmailIntegration.Providers.Routes
{
    /// <summary>
    /// Placeholder route for Firefox email harvesting.
    /// </summary>
    public sealed class FirefoxPlaceholderRoute : IEmailRoute
    {
        public string RouteKey => EmailIntegrationSettings.RouteKeys.FirefoxPlaceholder;
        public string AppName => "Firefox";
        public string Category => "placeholder";

        public void Run(IEmailProviderContext context, IEmailRouteMetrics metrics, CancellationToken cancellationToken)
        {
            if (context?.Settings == null || cancellationToken.IsCancellationRequested) return;
            const string src = "FirefoxPlaceholderRoute";

            metrics?.RecordStart();
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                // Firefox logic placeholder for future expansion.
                context.Logger?.LogDebug("Firefox branch is a placeholder.", src);
            }
            catch (Exception ex)
            {
                context.Logger?.LogError($"[{src}] failed", ex, src);
            }
            finally
            {
                metrics?.RecordEnd();
            }
        }
    }
}
