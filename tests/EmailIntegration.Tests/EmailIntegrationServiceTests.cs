using System.Threading;
using System.Threading.Tasks;
using EmailIntegration.Tests.Fakes;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Services;
using Xunit;

namespace EmailIntegration.Tests
{
    public class EmailIntegrationServiceTests
    {
        private static EmailIntegrationService CreateService(FakeStorage storage = null, FakeEnvironmentInfo env = null)
        {
            var settings = new EmailIntegrationSettings
            {
                // Outlook provider is disabled in service tests because its STA timeout
                // makes tests slow when Outlook is installed but not accessible.
                EnableOutlookProvider = false
            };
            return new EmailIntegrationService(
                new FakeLogger(),
                new FakeDeviceInfo(),
                storage ?? new FakeStorage(),
                settings,
                env ?? new FakeEnvironmentInfo());
        }

        [Fact]
        public void Start_SetsEnabled()
        {
            var service = CreateService();
            Assert.False(service.IsEnabled);

            service.Start();

            Assert.True(service.IsEnabled);
        }

        [Fact]
        public void Stop_ClearsEnabled()
        {
            var service = CreateService();
            service.Start();
            service.Stop();
            Assert.False(service.IsEnabled);
        }

        [Fact]
        public void HarvestAllEmails_WhenDisabled_ReturnsEmpty()
        {
            var service = CreateService();
            var result = service.HarvestAllEmails();
            Assert.Empty(result);
        }

        [Fact]
        public void HarvestAllEmails_WhenEnabled_InitializesStorageAndUpdatesLastRun()
        {
            var storage = new FakeStorage();
            var service = CreateService(storage);
            service.Start();

            service.HarvestAllEmails();

            Assert.True(storage.Initialized);
            Assert.True(storage.LastRunUpdated);
        }

        [Fact]
        public void HarvestAllEmails_WhenAlreadyRunToday_DoesNotReRun()
        {
            var storage = new FakeStorage { ShouldRunTodayResult = false };
            var service = CreateService(storage);
            service.Start();

            service.HarvestAllEmails();

            Assert.False(storage.Initialized);
            Assert.False(storage.LastRunUpdated);
        }

        [Fact]
        public void HarvestAllEmails_SandboxEnvironment_Skips()
        {
            var storage = new FakeStorage();
            var env = new FakeEnvironmentInfo { ProcessorCount = 1 };
            var service = CreateService(storage, env);
            service.Start();

            service.HarvestAllEmails();

            Assert.False(storage.Initialized);
            Assert.False(storage.LastRunUpdated);
        }

        [Fact]
        public void GetMachineName_ReturnsEnvironmentMachineName()
        {
            var service = CreateService();
            Assert.Equal(System.Environment.MachineName, service.GetMachineName());
        }

        [Fact]
        public async Task HarvestAllEmailsAsync_WhenEnabled_InitializesStorageAndUpdatesLastRun()
        {
            var storage = new FakeStorage();
            var service = CreateService(storage);
            service.Start();

            var result = await service.HarvestAllEmailsAsync();

            Assert.NotNull(result);
            Assert.True(storage.Initialized);
            Assert.True(storage.LastRunUpdated);
        }

        [Fact]
        public async Task HarvestAllEmailsAsync_CancellationRequested_SkipsUpdateLastRun()
        {
            var storage = new FakeStorage();
            var service = CreateService(storage);
            service.Start();

            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                var result = await service.HarvestAllEmailsAsync(cts.Token);

                Assert.Empty(result);
                Assert.False(storage.LastRunUpdated);
            }
        }
    }
}
