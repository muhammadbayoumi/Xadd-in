using System;
using System.Threading;
using EmailIntegration.Tests.Fakes;
using Microsoft.Win32;
using mbiXaddin.EmailIntegration.Providers;
using mbiXaddin.EmailIntegration.Services;
using Xunit;

namespace EmailIntegration.Tests
{
    public class RegistryEmailProviderTests : ProviderTestBase
    {
        private const string TestKeyPath = @"Software\EmailIntegrationTests\RegistryProvider";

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
                using (var officeKey = root.CreateSubKey(@"Software\Microsoft\Office\16.0\Common\Identity"))
                {
                    officeKey.SetValue("UserEmail", "office.user@tailspin.com");
                }

                var provider = new RegistryEmailProvider
                {
                    RegistryRootOverride = root
                };
                provider.Run(CreateContext(), CancellationToken.None);
            }

            Assert.Contains(Storage.SavedEmails, e => e.Email == "registry.user@fabrikam.com");
            Assert.Contains(Storage.SavedEmails, e => e.Email == "office.user@tailspin.com");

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

                var provider = new RegistryEmailProvider
                {
                    RegistryRootOverride = root
                };
                var ctx = new EmailProviderContext(Logger, DeviceInfo, Storage,
                    new mbiXaddin.EmailIntegration.Configuration.EmailIntegrationSettings { MaxRegistryDepth = 3 });

                provider.Run(ctx, CancellationToken.None);
            }

            Assert.DoesNotContain(Storage.SavedEmails, e => e.Email == "deep.user@tailspin.com");
            DeleteTestKey();
        }

        [Fact]
        public void Run_NoKey_DoesNotThrow()
        {
            var provider = new RegistryEmailProvider();
            var exception = Record.Exception(() => provider.Run(CreateContext(), CancellationToken.None));
            Assert.Null(exception);
        }

        private static void DeleteTestKey()
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(TestKeyPath, throwOnMissingSubKey: false); }
            catch { /* cleanup best-effort */ }
        }
    }
}
