using System;
using System.IO;
using System.Threading;
using EmailIntegration.Tests.Fakes;
using Microsoft.Win32;
using mbiXaddin.EmailIntegration.Providers.Routes;
using Xunit;

namespace EmailIntegration.Tests.Routes
{
    public class AutodeskRouteTests : ProviderTestBase
    {
        private const string TestKeyPath = @"Software\EmailIntegrationTests\Autodesk";

        [Fact]
        public void Run_RegistryValue_HarvestsEmail()
        {
            DeleteTestKey();
            using (var root = Registry.CurrentUser.CreateSubKey(TestKeyPath))
            {
                using (var autodeskKey = root.CreateSubKey(@"Software\Autodesk"))
                {
                    using (var accountKey = autodeskKey.CreateSubKey("Account"))
                    {
                        accountKey.SetValue("UserEmail", "autodesk.user@contoso.com");
                    }
                }

                var route = new AutodeskRoute
                {
                    RegistryRootOverride = root,
                    LocalApplicationDataOverride = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")),
                    RoamingApplicationDataOverride = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);
            }

            Assert.Contains(Storage.SavedEmails, e => e.Email == "autodesk.user@contoso.com");
            DeleteTestKey();
        }

        [Fact]
        public void Run_ConfigFile_HarvestsEmail()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string autodeskDir = Path.Combine(tempLocal, "Autodesk");
            Directory.CreateDirectory(autodeskDir);
            File.WriteAllText(Path.Combine(autodeskDir, "settings.json"), "{ \"email\": \"file.user@contoso.com\" }");

            var route = new AutodeskRoute
            {
                LocalApplicationDataOverride = tempLocal,
                RoamingApplicationDataOverride = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")),
                RegistryRootOverride = Registry.CurrentUser.CreateSubKey(TestKeyPath + "_Empty")
            };
            route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

            Assert.Contains(Storage.SavedEmails, e => e.Email == "file.user@contoso.com");
            CleanupDirectory(tempLocal);
        }

        [Fact]
        public void Run_NoAutodeskData_DoesNothing()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempLocal);

            var route = new AutodeskRoute
            {
                LocalApplicationDataOverride = tempLocal,
                RoamingApplicationDataOverride = tempLocal,
                RegistryRootOverride = Registry.CurrentUser.CreateSubKey(TestKeyPath + "_Empty")
            };
            route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

            Assert.Empty(Storage.SavedEmails);
            CleanupDirectory(tempLocal);
        }

        private static void DeleteTestKey()
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(TestKeyPath, throwOnMissingSubKey: false); }
            catch { /* cleanup best-effort */ }
        }

        private static void CleanupDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path))
                    Directory.Delete(path, recursive: true);
            }
            catch { /* cleanup best-effort */ }
        }
    }
}
