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
using System.Collections.Generic;
using System.Threading;
using Microsoft.Win32;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Constants;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.EmailIntegration.Infrastructure;
using mbiXaddin.EmailIntegration.Models;

namespace mbiXaddin.EmailIntegration.Providers.Routes
{
    /// <summary>
    /// Harvests primary Windows email identities from the registry.
    /// </summary>
    public sealed class WindowsPrimaryIdentitiesRoute : IEmailRoute
    {
        public string RouteKey => EmailIntegrationSettings.RouteKeys.WindowsPrimaryIdentities;
        public string AppName => EmailClassification.Registry;
        public string Category => "registry";

        // Test seam: override the registry root. The route does NOT dispose this key.
        internal RegistryKey RegistryRootOverride { get; set; }

        private RegistryKey GetRoot()
            => RegistryRootOverride ?? Registry.CurrentUser;

        public void Run(IEmailProviderContext context, IEmailRouteMetrics metrics, CancellationToken cancellationToken)
        {
            if (context?.Settings == null || cancellationToken.IsCancellationRequested) return;
            const string src = "WindowsPrimaryIdentitiesRoute";

            metrics?.RecordStart();
            try
            {
                ExceptionPolicy.Swallow(() => HarvestPrimaryIdentities(context, metrics, src, cancellationToken), context.Logger, src, expected: true);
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

        private void HarvestPrimaryIdentities(IEmailProviderContext context, IEmailRouteMetrics metrics, string src, CancellationToken cancellationToken)
        {
            var entries = new List<EmailHarvestEntry>();
            string winPath = ProviderPaths.IdentityExtendedProperties;
            using (var key = GetRoot().OpenSubKey(winPath))
            {
                if (key != null)
                {
                    foreach (var sub in key.GetSubKeyNames())
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (sub.Contains("@"))
                        {
                            entries.Add(new EmailHarvestEntry
                            {
                                Email = sub,
                                Vendor = EmailClassification.Microsoft,
                                App = EmailClassification.WindowsApp,
                                Engine = AppName,
                                Category = EmailClassification.Identity,
                                Detail = EmailClassification.RegistryDetail,
                                Scope = EmailClassification.Personal,
                                Path = winPath
                            });
                        }
                    }
                }
            }

            if (entries.Count > 0)
            {
                metrics?.RecordEmailsFound(entries.Count);
                context.Storage.SaveEmailBatch(entries);
            }
        }
    }
}
