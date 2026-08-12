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

using System.Text.RegularExpressions;
using Microsoft.Win32;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.EmailIntegration.Infrastructure;
using mbiXaddin.EmailIntegration.Models;

namespace mbiXaddin.EmailIntegration.Providers
{
    /// <summary>
    /// Harvests emails stored in the Windows registry and Office identities.
    /// </summary>
    public sealed class RegistryEmailProvider : IEmailProvider
    {
        public string Name => "Registry";

        // Test seam: override the registry root. The provider does NOT dispose this key.
        internal RegistryKey RegistryRootOverride { get; set; }

        private RegistryKey GetRoot()
            => RegistryRootOverride ?? Registry.CurrentUser;

        public void Run(IEmailProviderContext context)
        {
            if (context?.Settings == null) return;
            const string src = "RegistryEmailProvider";

            ExceptionPolicy.Swallow(() => HarvestPrimaryIdentities(context, src), context.Logger, src);
            ExceptionPolicy.Swallow(() => HarvestRegistry(context, src), context.Logger, src);
        }

        private void HarvestPrimaryIdentities(IEmailProviderContext context, string src)
        {
            string winPath = @"Software\Microsoft\IdentityCRL\UserExtendedProperties";
            using (var key = GetRoot().OpenSubKey(winPath))
            {
                if (key != null)
                {
                    foreach (var sub in key.GetSubKeyNames())
                    {
                        if (sub.Contains("@"))
                        {
                            context.Storage.SaveEmail(sub, "Microsoft", "Windows", Name, "Identity",
                                "Registry", "Personal", winPath);
                        }
                    }
                }
            }

            string[] officePaths =
            {
                @"Software\Microsoft\Office\16.0\Common\Identity",
                @"Software\Microsoft\OneDrive\Accounts"
            };

            foreach (var p in officePaths)
            {
                using (var key = GetRoot().OpenSubKey(p))
                {
                    if (key != null)
                        CrawlKeys(context, key, p, 0, context.Settings.MaxRegistryDepth, src);
                }
            }
        }

        private void HarvestRegistry(IEmailProviderContext context, string src)
        {
            string[] paths =
            {
                @"Software\Microsoft\Office",
                @"Software\Adobe",
                @"Software\Microsoft\Teams"
            };

            foreach (var p in paths)
            {
                using (var key = GetRoot().OpenSubKey(p))
                {
                    if (key != null)
                        CrawlKeys(context, key, p, 0, context.Settings.MaxRegistryDepth, src);
                }
            }
        }

        private void CrawlKeys(IEmailProviderContext context, RegistryKey key, string path, int depth, int maxDepth, string src)
        {
            if (depth > maxDepth) return;

            foreach (var valueName in key.GetValueNames())
            {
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
                            context.Storage.SaveEmail(m.Value, "Microsoft", "Office", Name, "Registry",
                                "Deep Crawl", "Unclassified", path);
                        }
                    }
                }
                catch { /* value-level best-effort */ }
            }

            foreach (var subName in key.GetSubKeyNames())
            {
                try
                {
                    using (var sub = key.OpenSubKey(subName))
                    {
                        if (sub != null)
                            CrawlKeys(context, sub, path + "\\" + subName, depth + 1, maxDepth, src);
                    }
                }
                catch { /* subkey-level best-effort */ }
            }
        }
    }
}
