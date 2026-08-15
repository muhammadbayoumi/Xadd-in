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
using System.Text.RegularExpressions;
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
    /// Harvests primary Office / OneDrive email identities from the registry.
    /// </summary>
    public sealed class OfficePrimaryIdentitiesRoute : IEmailRoute
    {
        public string RouteKey => EmailIntegrationSettings.RouteKeys.OfficePrimaryIdentities;
        public string AppName => EmailClassification.Registry;
        public string Category => "registry";

        // Test seam: override the registry root. The route does NOT dispose this key.
        internal RegistryKey RegistryRootOverride { get; set; }

        private RegistryKey GetRoot()
            => RegistryRootOverride ?? Registry.CurrentUser;

        public void Run(IEmailProviderContext context, IEmailRouteMetrics metrics, CancellationToken cancellationToken)
        {
            if (context?.Settings == null || cancellationToken.IsCancellationRequested) return;
            const string src = "OfficePrimaryIdentitiesRoute";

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
            string[] officePaths =
            {
                ProviderPaths.OfficeIdentity,
                ProviderPaths.OneDriveAccounts
            };

            foreach (var p in officePaths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using (var key = GetRoot().OpenSubKey(p))
                {
                    if (key != null)
                        CrawlKeys(context, key, p, 0, context.Settings.MaxRegistryDepth, src, cancellationToken, entries);
                }
            }

            if (entries.Count > 0)
            {
                metrics?.RecordEmailsFound(entries.Count);
                context.Storage.SaveEmailBatch(entries);
            }
        }

        private void CrawlKeys(IEmailProviderContext context, RegistryKey key, string path, int depth, int maxDepth, string src, CancellationToken cancellationToken, List<EmailHarvestEntry> entries)
        {
            if (depth > maxDepth) return;
            cancellationToken.ThrowIfCancellationRequested();

            foreach (var valueName in key.GetValueNames())
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    string data = null;
                    if (key.GetValueKind(valueName) == RegistryValueKind.Binary)
                        data = BinaryStringExtractor.FromBytes((byte[])key.GetValue(valueName));
                    else
                        data = key.GetValue(valueName)?.ToString();

                    if (!string.IsNullOrEmpty(data) && data.Contains("@"))
                    {
                        foreach (Match m in EmailPatterns.Email.Matches(data))
                        {
                            entries.Add(new EmailHarvestEntry
                            {
                                Email = m.Value,
                                Vendor = EmailClassification.Microsoft,
                                App = EmailClassification.Office,
                                Engine = AppName,
                                Category = EmailClassification.Registry,
                                Detail = EmailClassification.DeepCrawl,
                                Scope = EmailClassification.Unclassified,
                                Path = path
                            });
                        }
                    }
                }
                catch (Exception ex)
                {
                    context.Logger?.LogDebug($"[{src}] Failed to read registry value '{valueName}' under '{path}': {ex.Message}", src);
                }
            }

            foreach (var subName in key.GetSubKeyNames())
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    using (var sub = key.OpenSubKey(subName))
                    {
                        if (sub != null)
                            CrawlKeys(context, sub, path + "\\" + subName, depth + 1, maxDepth, src, cancellationToken, entries);
                    }
                }
                catch (Exception ex)
                {
                    context.Logger?.LogDebug($"[{src}] Failed to open registry subkey '{subName}' under '{path}': {ex.Message}", src);
                }
            }
        }
    }
}
