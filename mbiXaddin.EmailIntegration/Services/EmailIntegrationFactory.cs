using System;
using System.Collections.Generic;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Providers;

namespace mbiXaddin.EmailIntegration.Services
{
    /// <summary>
    /// Builds the provider list from runtime settings.
    /// </summary>
    public static class EmailIntegrationFactory
    {
        public static IReadOnlyList<IEmailProvider> BuildProviders(EmailIntegrationSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            var providers = new List<IEmailProvider>();
            if (settings.EnableOutlookProvider) providers.Add(new OutlookEmailProvider());
            if (settings.EnableChromeProvider) providers.Add(new ChromeEmailProvider());
            if (settings.EnableEdgeProvider) providers.Add(new EdgeEmailProvider());
            if (settings.EnableRegistryProvider) providers.Add(new RegistryEmailProvider());
            if (settings.EnableOutlookCacheProvider) providers.Add(new OutlookCacheProvider());
            return providers;
        }
    }
}
