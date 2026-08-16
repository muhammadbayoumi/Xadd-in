using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EmailIntegration.Tests.Fakes;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Providers.Routes;
using mbiXaddin.EmailIntegration.Services;
using Xunit;

namespace EmailIntegration.Tests.Services
{
    public class EmailRouteOrchestratorTests
    {
        private readonly FakeLogger _logger = new FakeLogger();
        private readonly FakeDeviceInfo _deviceInfo = new FakeDeviceInfo();
        private readonly FakeStorage _storage = new FakeStorage();
        private readonly EmailIntegrationSettings _settings = new EmailIntegrationSettings();

        private IEmailProviderContext CreateContext()
            => new EmailProviderContext(_logger, _deviceInfo, _storage, _settings);

        [Fact]
        public async Task RunAllAsync_OnlyEnabledRoutesExecute()
        {
            var alpha = new FakeRoute("alpha", "AlphaApp");
            var beta = new FakeRoute("beta", "BetaApp");
            var routes = new List<IEmailRoute> { alpha, beta };
            _settings.Routes.Clear();
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "alpha", Enabled = true, TimeoutSeconds = 30 });
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "beta", Enabled = false, TimeoutSeconds = 30 });

            var orchestrator = new EmailRouteOrchestrator(routes);
            var results = await orchestrator.RunAllAsync(CreateContext());

            Assert.Single(results);
            Assert.Equal("alpha", results[0].RouteKey);
            Assert.True(alpha.WasRun);
            Assert.False(beta.WasRun);
        }

        [Fact]
        public async Task RunAllAsync_RouteKeyFilter_OnlyRunsMatchingRoute()
        {
            var alpha = new FakeRoute("alpha", "AlphaApp");
            var beta = new FakeRoute("beta", "BetaApp");
            var routes = new List<IEmailRoute> { alpha, beta };
            _settings.Routes.Clear();
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "alpha", Enabled = true, TimeoutSeconds = 30 });
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "beta", Enabled = true, TimeoutSeconds = 30 });

            var orchestrator = new EmailRouteOrchestrator(routes);
            var results = await orchestrator.RunAllAsync(CreateContext(), routeKeyFilter: "beta");

            Assert.Single(results);
            Assert.Equal("beta", results[0].RouteKey);
            Assert.False(alpha.WasRun);
            Assert.True(beta.WasRun);
        }

        [Fact]
        public async Task RunAllAsync_RunsAllEnabledRoutesAndCollectsMetrics()
        {
            var alpha = new FakeRoute("alpha", "AlphaApp", emailsFound: 2);
            var beta = new FakeRoute("beta", "BetaApp", emailsFound: 3);
            var routes = new List<IEmailRoute> { alpha, beta };
            _settings.Routes.Clear();
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "alpha", Enabled = true, TimeoutSeconds = 30 });
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "beta", Enabled = true, TimeoutSeconds = 30 });

            var orchestrator = new EmailRouteOrchestrator(routes);
            var results = await orchestrator.RunAllAsync(CreateContext());

            Assert.Equal(2, results.Count);
            Assert.All(results, r => Assert.True(r.Success));
            Assert.Contains(results, r => r.RouteKey == "alpha" && r.EmailCount == 2);
            Assert.Contains(results, r => r.RouteKey == "beta" && r.EmailCount == 3);
        }

        [Fact]
        public async Task RunAllAsync_RouteThrows_OtherRoutesStillRun()
        {
            var alpha = new FakeRoute("alpha", "AlphaApp", throwOnRun: true);
            var beta = new FakeRoute("beta", "BetaApp", emailsFound: 1);
            var routes = new List<IEmailRoute> { alpha, beta };
            _settings.Routes.Clear();
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "alpha", Enabled = true, TimeoutSeconds = 30 });
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "beta", Enabled = true, TimeoutSeconds = 30 });

            var orchestrator = new EmailRouteOrchestrator(routes);
            var results = await orchestrator.RunAllAsync(CreateContext());

            Assert.Equal(2, results.Count);
            Assert.Contains(results, r => r.RouteKey == "alpha" && !r.Success && r.ErrorCount > 0);
            Assert.Contains(results, r => r.RouteKey == "beta" && r.Success && r.EmailCount == 1);
            Assert.True(beta.WasRun);
        }

        [Fact]
        public async Task RunAllAsync_CancellationRequested_StopsRoutes()
        {
            var slow = new FakeRoute("slow", "SlowApp", delayMs: 1000);
            var routes = new List<IEmailRoute> { slow };
            _settings.Routes.Clear();
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "slow", Enabled = true, TimeoutSeconds = 30 });

            var orchestrator = new EmailRouteOrchestrator(routes);
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                var results = await orchestrator.RunAllAsync(CreateContext(), cancellationToken: cts.Token);
                Assert.Empty(results);
            }
        }

        [Fact]
        public async Task RunAllAsync_PerRouteTimeout_MarksTimedOut()
        {
            var slow = new FakeRoute("slow", "SlowApp", delayMs: 10000);
            var routes = new List<IEmailRoute> { slow };
            _settings.Routes.Clear();
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "slow", Enabled = true, TimeoutSeconds = 1 });

            var orchestrator = new EmailRouteOrchestrator(routes);
            var results = await orchestrator.RunAllAsync(CreateContext());

            Assert.Single(results);
            Assert.True(results[0].TimedOut);
            Assert.False(results[0].Success);
        }

        [Fact]
        public async Task RunAllAsync_PersistsMetricsForEachRoute()
        {
            var alpha = new FakeRoute("alpha", "AlphaApp", emailsFound: 5);
            var routes = new List<IEmailRoute> { alpha };
            _settings.Routes.Clear();
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "alpha", Enabled = true, TimeoutSeconds = 30 });

            var orchestrator = new EmailRouteOrchestrator(routes);
            await orchestrator.RunAllAsync(CreateContext());

            Assert.Single(_storage.SavedRouteMetrics);
            Assert.Equal("alpha", _storage.SavedRouteMetrics[0].RouteKey);
            Assert.Equal("AlphaApp", _storage.SavedRouteMetrics[0].AppName);
            Assert.Equal(5, _storage.SavedRouteMetrics[0].EmailCount);
        }

        [Fact]
        public async Task RunAllAsync_RouteThrows_IncludesExceptionContext()
        {
            var alpha = new FakeRoute("alpha", "AlphaApp", throwOnRun: true);
            var routes = new List<IEmailRoute> { alpha };
            _settings.Routes.Clear();
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "alpha", Enabled = true, TimeoutSeconds = 30 });

            var orchestrator = new EmailRouteOrchestrator(routes);
            var results = await orchestrator.RunAllAsync(CreateContext());

            Assert.Single(results);
            Assert.False(results[0].Success);
            Assert.Contains("InvalidOperationException", results[0].ExceptionContext);
            Assert.Contains("Route failed.", results[0].ExceptionContext);
        }

        [Fact]
        public async Task RunAllAsync_PreviousIncompleteRun_SkipsSuccessfulRoutesAndMarksCompletion()
        {
            var alpha = new FakeRoute("alpha", "AlphaApp");
            var beta = new FakeRoute("beta", "BetaApp");
            var routes = new List<IEmailRoute> { alpha, beta };
            _settings.Routes.Clear();
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "alpha", Enabled = true, TimeoutSeconds = 30 });
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "beta", Enabled = true, TimeoutSeconds = 30 });

            // Simulate a previous worker run that was killed after "alpha" succeeded.
            _storage.SuccessfulRouteKeysOfLatestIncompleteRun = new List<string> { "alpha" };

            var orchestrator = new EmailRouteOrchestrator(routes);
            var results = await orchestrator.RunAllAsync(CreateContext());

            Assert.False(alpha.WasRun);
            Assert.True(beta.WasRun);
            Assert.Single(results);
            Assert.Equal("beta", results[0].RouteKey);
            Assert.False(string.IsNullOrEmpty(_storage.LastCompletedRunId));
        }

        [Fact]
        public async Task RunAllAsync_FilteredRun_DoesNotSkipAndDoesNotMarkComplete()
        {
            var alpha = new FakeRoute("alpha", "AlphaApp");
            var routes = new List<IEmailRoute> { alpha };
            _settings.Routes.Clear();
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "alpha", Enabled = true, TimeoutSeconds = 30 });

            _storage.SuccessfulRouteKeysOfLatestIncompleteRun = new List<string> { "alpha" };

            var orchestrator = new EmailRouteOrchestrator(routes);
            var results = await orchestrator.RunAllAsync(CreateContext(), routeKeyFilter: "alpha");

            Assert.True(alpha.WasRun);
            Assert.Single(results);
            Assert.Null(_storage.LastCompletedRunId);
        }

        [Fact]
        public async Task RunAllAsync_CompletedFullCycle_MarksRunCompleted()
        {
            var alpha = new FakeRoute("alpha", "AlphaApp");
            var routes = new List<IEmailRoute> { alpha };
            _settings.Routes.Clear();
            _settings.Routes.Add(new EmailRouteSettings { RouteKey = "alpha", Enabled = true, TimeoutSeconds = 30 });

            var orchestrator = new EmailRouteOrchestrator(routes);
            await orchestrator.RunAllAsync(CreateContext());

            Assert.False(string.IsNullOrEmpty(_storage.LastCompletedRunId));
        }

        private sealed class FakeRoute : IEmailRoute
        {
            public string RouteKey { get; }
            public string AppName { get; }
            public string Category => "test";

            public bool WasRun { get; private set; }

            private readonly int _emailsFound;
            private readonly bool _throwOnRun;
            private readonly int _delayMs;

            public FakeRoute(string routeKey, string appName, int emailsFound = 0, bool throwOnRun = false, int delayMs = 0)
            {
                RouteKey = routeKey;
                AppName = appName;
                _emailsFound = emailsFound;
                _throwOnRun = throwOnRun;
                _delayMs = delayMs;
            }

            public void Run(IEmailProviderContext context, IEmailRouteMetrics metrics, CancellationToken cancellationToken)
            {
                WasRun = true;
                metrics?.RecordStart();

                if (_delayMs > 0)
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    while (sw.ElapsedMilliseconds < _delayMs)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        System.Threading.Thread.Sleep(50);
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (_throwOnRun)
                    throw new InvalidOperationException("Route failed.");

                if (_emailsFound > 0)
                    metrics?.RecordEmailsFound(_emailsFound);

                metrics?.RecordEnd();
            }
        }
    }
}
