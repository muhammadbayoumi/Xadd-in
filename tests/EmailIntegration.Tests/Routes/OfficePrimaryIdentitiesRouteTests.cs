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
    public class OfficePrimaryIdentitiesRouteTests : ProviderTestBase
    {
        private const string TestKeyPath = @"Software\EmailIntegrationTests\OfficePrimary";

        [Fact]
        public void Run_DiscoversEmailInRegistry()
        {
            DeleteTestKey();
            RegistryKey root;
            using (root = Registry.CurrentUser.CreateSubKey(TestKeyPath))
            {
                using (var officeKey = root.CreateSubKey(@"Software\Microsoft\Office\16.0\Common\Identity"))
                {
                    officeKey.SetValue("UserEmail", "office.user@tailspin.com");
                }
                using (var oneDriveKey = root.CreateSubKey(@"Software\Microsoft\OneDrive\Accounts\Personal"))
                {
                    oneDriveKey.SetValue("UserEmail", "onedrive.user@tailspin.com");
                }

                var route = new OfficePrimaryIdentitiesRoute
                {
                    RegistryRootOverride = root
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);
            }

            Assert.Contains(Storage.SavedEmails, e => e.Email == "office.user@tailspin.com");
            Assert.Contains(Storage.SavedEmails, e => e.Email == "onedrive.user@tailspin.com");

            DeleteTestKey();
        }

        [Fact]
        public void Run_RespectsMaxDepth()
        {
            DeleteTestKey();
            using (var root = Registry.CurrentUser.CreateSubKey(TestKeyPath))
            {
                string deepPath = @"Software\Microsoft\Office\A\B\C\D\E\F\G";
                using (var deepKey = root.CreateSubKey(deepPath))
                {
                    deepKey.SetValue("Email", "deep.user@tailspin.com");
                }

                var route = new OfficePrimaryIdentitiesRoute
                {
                    RegistryRootOverride = root
                };
                var ctx = new EmailProviderContext(Logger, DeviceInfo, Storage,
                    new EmailIntegrationSettings { MaxRegistryDepth = 3 });

                route.Run(ctx, new RouteMetricsCollector(), CancellationToken.None);
            }

            Assert.DoesNotContain(Storage.SavedEmails, e => e.Email == "deep.user@tailspin.com");
            DeleteTestKey();
        }

        [Fact]
        public void Run_NoKey_DoesNotThrow()
        {
            var route = new OfficePrimaryIdentitiesRoute();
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
