using System;
using System.IO;
using System.Text;
using System.Threading;
using mbiXaddin.EmailIntegration.Providers;
using Xunit;

namespace EmailIntegration.Tests
{
    public class OutlookCacheProviderTests : ProviderTestBase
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

                var provider = new OutlookCacheProvider
                {
                    LocalApplicationDataOverride = tempLocal
                };
                provider.Run(CreateContext(), CancellationToken.None);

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

                var provider = new OutlookCacheProvider
                {
                    LocalApplicationDataOverride = tempLocal
                };
                provider.Run(CreateContext(), CancellationToken.None);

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

            var provider = new OutlookCacheProvider
            {
                LocalApplicationDataOverride = tempLocal
            };
            provider.Run(CreateContext(), CancellationToken.None);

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
