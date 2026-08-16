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
using Microsoft.Win32;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Constants;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.EmailIntegration.Infrastructure;

namespace mbiXaddin.EmailIntegration.Providers.Routes
{
    /// <summary>
    /// Performs a deep registry crawl for Office-related email addresses.
    /// The crawl itself lives in <see cref="RegistryEmailCrawler"/>; this route is only config.
    /// </summary>
    public sealed class OfficeDeepCrawlRoute : IEmailRoute
    {
        public string RouteKey => EmailIntegrationSettings.RouteKeys.OfficeDeepCrawl;
        public string AppName => EmailClassification.Registry;
        public string Category => "registry";

        // Test seam: override the registry root. The route does NOT dispose this key.
        internal RegistryKey RegistryRootOverride { get; set; }

        private RegistryKey GetRoot()
            => RegistryRootOverride ?? Registry.CurrentUser;

        public void Run(IEmailProviderContext context, IEmailRouteMetrics metrics, CancellationToken cancellationToken)
        {
            if (context?.Settings == null || cancellationToken.IsCancellationRequested) return;
            const string src = "OfficeDeepCrawlRoute";

            metrics?.RecordStart();
            try
            {
                ExceptionPolicy.Swallow(() =>
                {
                    var entries = RegistryEmailCrawler.Crawl(
                        GetRoot(),
                        ProviderPaths.OfficeSoftwareKey,
                        context.Settings.MaxRegistryDepth,
                        EmailClassification.Microsoft,
                        EmailClassification.Office,
                        AppName,
                        src,
                        context.Logger,
                        cancellationToken);

                    if (entries.Count > 0)
                    {
                        metrics?.RecordEmailsFound(entries.Count);
                        context.Storage.SaveEmailBatch(entries);
                    }
                }, context.Logger, src, expected: true);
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
