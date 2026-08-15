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
    public class TeamsDeepCrawlRouteTests : ProviderTestBase
    {
        private const string TestKeyPath = @"Software\EmailIntegrationTests\TeamsDeep";

        [Fact]
        public void Run_DiscoversEmailInDeepCrawl()
        {
            DeleteTestKey();
            using (var root = Registry.CurrentUser.CreateSubKey(TestKeyPath))
            {
                using (var teamsKey = root.CreateSubKey(@"Software\Microsoft\Teams"))
                {
                    teamsKey.SetValue("UserEmail", "teams.user@fabrikam.com");
                }

                var route = new TeamsDeepCrawlRoute
                {
                    RegistryRootOverride = root
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);
            }

            Assert.Contains(Storage.SavedEmails, e => e.Email == "teams.user@fabrikam.com");
            DeleteTestKey();
        }

        [Fact]
        public void Run_NoKey_DoesNotThrow()
        {
            var route = new TeamsDeepCrawlRoute();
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
