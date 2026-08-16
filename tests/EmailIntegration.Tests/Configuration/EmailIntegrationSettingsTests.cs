using System.Linq;
using mbiXaddin.EmailIntegration.Configuration;
using Xunit;

namespace EmailIntegration.Tests.Configuration
{
    public class EmailIntegrationSettingsTests
    {
        [Fact]
        public void GetWorkerTimeoutSeconds_CoversSumOfEnabledRouteTimeoutsPlusMargin()
        {
            var settings = new EmailIntegrationSettings();
            // Disable every default route, then enable two with known timeouts so the expected
            // sum is deterministic (EnsureDefaultRoutes re-adds missing entries otherwise).
            foreach (var route in settings.Routes)
                route.Enabled = false;
            settings.Routes[0].Enabled = true;
            settings.Routes[0].TimeoutSeconds = 100;
            settings.Routes[1].Enabled = true;
            settings.Routes[1].TimeoutSeconds = 200;
            settings.WorkerTimeoutMarginSeconds = 60;

            int budget = settings.GetWorkerTimeoutSeconds();

            Assert.Equal(360, budget);
        }

        [Fact]
        public void GetWorkerTimeoutSeconds_DefaultSettings_CoversEveryEnabledRoute()
        {
            var settings = new EmailIntegrationSettings();

            int budget = settings.GetWorkerTimeoutSeconds();
            int routeSum = settings.Routes.Where(r => r.Enabled).Sum(r => r.TimeoutSeconds);

            Assert.True(budget > routeSum, "Worker budget must exceed the summed route budget.");
        }
    }
}
