using System;
using System.Threading;
using EmailIntegration.Tests.Fakes;
using Microsoft.Win32;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Providers.Routes;
using mbiXaddin.EmailIntegration.Services;
using Xunit;

namespace EmailIntegration.Tests.Routes
{
    public class AdobeDeepCrawlRouteTests : ProviderTestBase
    {
        private const string TestKeyPath = @"Software\EmailIntegrationTests\AdobeDeep";

        [Fact]
        public void Run_DiscoversEmailInDeepCrawl()
        {
            DeleteTestKey();
            using (var root = Registry.CurrentUser.CreateSubKey(TestKeyPath))
            {
                using (var adobeKey = root.CreateSubKey(@"Software\Adobe"))
                {
                    adobeKey.SetValue("CustomerEmail", "adobe.user@fabrikam.com");
                }

                var route = new AdobeDeepCrawlRoute
                {
                    RegistryRootOverride = root
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);
            }

            Assert.Contains(Storage.SavedEmails, e => e.Email == "adobe.user@fabrikam.com");
            DeleteTestKey();
        }

        [Fact]
        public void Run_NoKey_DoesNotThrow()
        {
            var route = new AdobeDeepCrawlRoute();
            var exception = Record.Exception(() => route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None));
            Assert.Null(exception);
        }

        private static void DeleteTestKey()
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(TestKeyPath, throwOnMissingSubKey: false); }
            catch { /* cleanup best-effort */ }
        }
    }
}
