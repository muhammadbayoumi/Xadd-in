using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
using mbiXaddin.EmailIntegration.Constants;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.EmailIntegration.Models;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Shared recursive registry crawl that extracts email addresses from values under a given
    /// key. Used by the vendor-specific deep-crawl routes (Adobe, Office, Teams), which supply
    /// only the root, path, and classification.
    /// </summary>
    internal static class RegistryEmailCrawler
    {
        public static List<EmailHarvestEntry> Crawl(
            RegistryKey root,
            string registryPath,
            int maxDepth,
            string vendor,
            string app,
            string engine,
            string src,
            IEmailIntegrationLogger logger,
            CancellationToken cancellationToken)
        {
            var entries = new List<EmailHarvestEntry>();

            using (var key = root.OpenSubKey(registryPath))
            {
                if (key != null)
                    CrawlKeys(key, registryPath, 0, maxDepth, vendor, app, engine, src, logger, cancellationToken, entries);
            }

            return entries;
        }

        private static void CrawlKeys(
            RegistryKey key,
            string path,
            int depth,
            int maxDepth,
            string vendor,
            string app,
            string engine,
            string src,
            IEmailIntegrationLogger logger,
            CancellationToken cancellationToken,
            List<EmailHarvestEntry> entries)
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
                                Vendor = vendor,
                                App = app,
                                Engine = engine,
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
                    logger?.LogDebug($"[{src}] Failed to read registry value '{valueName}' under '{path}': {ex.Message}", src);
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
                            CrawlKeys(sub, path + "\\" + subName, depth + 1, maxDepth, vendor, app, engine, src, logger, cancellationToken, entries);
                    }
                }
                catch (Exception ex)
                {
                    logger?.LogDebug($"[{src}] Failed to open registry subkey '{subName}' under '{path}': {ex.Message}", src);
                }
            }
        }
    }
}
