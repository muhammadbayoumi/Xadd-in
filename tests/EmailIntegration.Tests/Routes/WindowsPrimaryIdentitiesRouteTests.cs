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
    public class WindowsPrimaryIdentitiesRouteTests : ProviderTestBase
    {
        private const string TestKeyPath = @"Software\EmailIntegrationTests\WindowsPrimary";

        [Fact]
        public void Run_DiscoversEmailInRegistry()
        {
            DeleteTestKey();
            RegistryKey root;
            using (root = Registry.CurrentUser.CreateSubKey(TestKeyPath))
            {
                using (var identityKey = root.CreateSubKey(@"Software\Microsoft\IdentityCRL\UserExtendedProperties"))
                {
                    identityKey.CreateSubKey("registry.user@fabrikam.com");
                }

                var route = new WindowsPrimaryIdentitiesRoute
                {
                    RegistryRootOverride = root
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);
            }

            Assert.Contains(Storage.SavedEmails, e => e.Email == "registry.user@fabrikam.com");
            Assert.Single(Storage.SavedEmails);

            DeleteTestKey();
        }

        [Fact]
        public void Run_NoKey_DoesNotThrow()
        {
            var route = new WindowsPrimaryIdentitiesRoute();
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
