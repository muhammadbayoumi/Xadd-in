using System;
using System.IO;
using System.Text;
using System.Threading;
using mbiXaddin.EmailIntegration.Providers.Routes;
using Xunit;

namespace EmailIntegration.Tests.Routes
{
    public class OutlookSocialGraphRouteTests : ProviderTestBase
    {
        [Fact]
        public void Run_HarvestsSocialGraphFromRoamCache()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string roamCacheDir = Path.Combine(tempLocal, @"Microsoft\Outlook\RoamCache");
            Directory.CreateDirectory(roamCacheDir);
            string streamFile = Path.Combine(roamCacheDir, "Stream_autocomplete_1.dat");

            try
            {
                string payload = "user1@outlook.com user2@contoso.com";
                File.WriteAllBytes(streamFile, Encoding.Unicode.GetBytes(payload));

                var route = new OutlookSocialGraphRoute
                {
                    LocalApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Equal(2, Storage.SavedEmails.Count);
                Assert.Contains(Storage.SavedEmails, e => e.Email == "user1@outlook.com");
                Assert.Contains(Storage.SavedEmails, e => e.Email == "user2@contoso.com");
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

            var route = new OutlookSocialGraphRoute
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
