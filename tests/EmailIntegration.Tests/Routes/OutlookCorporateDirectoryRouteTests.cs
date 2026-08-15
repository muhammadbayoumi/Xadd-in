using System;
using System.IO;
using System.Text;
using System.Threading;
using mbiXaddin.EmailIntegration.Providers.Routes;
using Xunit;

namespace EmailIntegration.Tests.Routes
{
    public class OutlookCorporateDirectoryRouteTests : ProviderTestBase
    {
        [Fact]
        public void Run_HarvestsCorporateDirectoryFromOabFiles()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string oabDir = Path.Combine(tempLocal, @"Microsoft\Outlook\Offline Address Books\TestGuid");
            Directory.CreateDirectory(oabDir);
            string oabFile = Path.Combine(oabDir, "test.oab");

            try
            {
                string payload = "gal.user@fabrikam.com not-a-guid@fabrikam.com";
                File.WriteAllBytes(oabFile, Encoding.Unicode.GetBytes(payload));

                var route = new OutlookCorporateDirectoryRoute
                {
                    LocalApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Contains(Storage.SavedEmails, e => e.Email == "gal.user@fabrikam.com");
            }
            finally
            {
                CleanupDirectory(tempLocal);
            }
        }

        [Fact]
        public void Run_MissingPaths_DoesNothing()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempLocal);

            var route = new OutlookCorporateDirectoryRoute
            {
                LocalApplicationDataOverride = tempLocal
            };
            route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

            try { Directory.Delete(tempLocal, recursive: true); } catch { }

            Assert.Empty(Storage.SavedEmails);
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
