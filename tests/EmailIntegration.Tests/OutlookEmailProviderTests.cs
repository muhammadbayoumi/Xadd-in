using System;
using System.Threading;
using mbiXaddin.EmailIntegration.Providers;
using Xunit;

namespace EmailIntegration.Tests
{
    public class OutlookEmailProviderTests : ProviderTestBase
    {
        [SkippableFact]
        public void Run_ActiveStores_SkippedWhenOutlookUnavailable()
        {
            Skip.If(Type.GetTypeFromProgID("Outlook.Application") != null,
                "Outlook is installed; skipping because it would launch the real application.");

            var provider = new OutlookEmailProvider();
            var exception = Record.Exception(() => provider.Run(CreateContext(), CancellationToken.None));
            Assert.Null(exception);
        }

        [Fact]
        public void Run_WhenScanDisabled_DoesNothing()
        {
            var provider = new OutlookEmailProvider
            {
                ScanActiveStores = false
            };
            provider.Run(CreateContext(), CancellationToken.None);
            Assert.Empty(Storage.SavedEmails);
        }
    }
}
