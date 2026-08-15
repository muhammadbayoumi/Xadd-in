using System.Linq;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Services;
using Xunit;

namespace EmailIntegration.Tests
{
    public class EmailIntegrationFactoryTests
    {
        [Fact]
        public void BuildProviders_AllEnabled_ReturnsFourProviders()
        {
            var settings = new EmailIntegrationSettings
            {
                EnableOutlookProvider = true,
                EnableChromeProvider = true,
                EnableEdgeProvider = true,
                EnableRegistryProvider = true,
                EnableOutlookCacheProvider = true
            };

            var providers = EmailIntegrationFactory.BuildProviders(settings);

            Assert.Equal(5, providers.Count);
            Assert.Contains(providers, p => p.Name == "Outlook");
            Assert.Contains(providers, p => p.Name == "Chrome");
            Assert.Contains(providers, p => p.Name == "Edge");
            Assert.Contains(providers, p => p.Name == "Registry");
            Assert.Contains(providers, p => p.Name == "OutlookCache");
        }

        [Theory]
        [InlineData(true, false, false, false, false, 1, "Outlook")]
        [InlineData(false, true, false, false, false, 1, "Chrome")]
        [InlineData(false, false, true, false, false, 1, "Edge")]
        [InlineData(false, false, false, true, false, 1, "Registry")]
        [InlineData(false, false, false, false, true, 1, "OutlookCache")]
        [InlineData(false, false, false, false, false, 0, null)]
        public void BuildProviders_RespectsToggles(bool outlook, bool chrome, bool edge, bool registry, bool cache,
            int expectedCount, string expectedName)
        {
            var settings = new EmailIntegrationSettings
            {
                EnableOutlookProvider = outlook,
                EnableChromeProvider = chrome,
                EnableEdgeProvider = edge,
                EnableRegistryProvider = registry,
                EnableOutlookCacheProvider = cache
            };

            var providers = EmailIntegrationFactory.BuildProviders(settings);

            Assert.Equal(expectedCount, providers.Count);
            if (expectedName != null)
                Assert.Single(providers, p => p.Name == expectedName);
        }
    }
}
