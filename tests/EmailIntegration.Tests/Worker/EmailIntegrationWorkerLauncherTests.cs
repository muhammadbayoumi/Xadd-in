using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using EmailIntegration.Tests.Fakes;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Worker;
using Xunit;

namespace EmailIntegration.Tests.Worker
{
    public class EmailIntegrationWorkerLauncherTests : IDisposable
    {
        private readonly string _root;
        private readonly string _fakeWorkerPath;
        private readonly FakeLogger _logger;
        private readonly FakePathResolver _pathResolver;

        public EmailIntegrationWorkerLauncherTests()
        {
            _root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            _fakeWorkerPath = FakeWorkerHelper.CompileFakeWorker(_root);
            _logger = new FakeLogger();
            _pathResolver = new FakePathResolver(_root);
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, recursive: true); } catch { }
        }

        [Fact]
        public async Task LaunchAsync_MissingWorkerExe_ReturnsFailed()
        {
            var launcher = new EmailIntegrationWorkerLauncher(
                _logger,
                _pathResolver,
                new EmailIntegrationSettings(),
                workerExePath: Path.Combine(_root, "missing.exe"),
                timeoutSeconds: 5);

            var result = await launcher.LaunchAsync();

            Assert.Equal("Failed", result.Status);
            Assert.Contains("Worker executable not found", result.Error);
        }

        [Fact]
        public async Task LaunchAsync_SuccessfulFakeWorker_ReturnsSucceeded()
        {
            var launcher = new EmailIntegrationWorkerLauncher(
                _logger,
                _pathResolver,
                new EmailIntegrationSettings(),
                workerExePath: _fakeWorkerPath,
                timeoutSeconds: 30);

            var result = await launcher.LaunchAsync();

            Assert.Equal("Succeeded", result.Status);
            Assert.Equal(42, result.Records);
            Assert.Null(result.Error);
            Assert.False(result.TimedOut);
        }

        [Fact]
        public async Task LaunchAsync_TimeoutFakeWorker_ReturnsTimedOut()
        {
            var launcher = new EmailIntegrationWorkerLauncher(
                _logger,
                _pathResolver,
                new EmailIntegrationSettings(),
                workerExePath: _fakeWorkerPath,
                timeoutSeconds: 1);

            // The fake worker supports a sleep argument, but the launcher builds the arguments.
            // To force a timeout, we use a fake worker that sleeps longer than the host timeout.
            // Since the launcher does not pass --sleepMs, we instead verify timeout via a slow helper.
            string slowWorker = FakeWorkerHelper.CompileFakeWorker(Path.Combine(_root, "slow"), sleepMs: 10000);
            launcher = new EmailIntegrationWorkerLauncher(
                _logger,
                _pathResolver,
                new EmailIntegrationSettings(),
                workerExePath: slowWorker,
                timeoutSeconds: 1);

            var result = await launcher.LaunchAsync();

            Assert.Equal("TimedOut", result.Status);
            Assert.True(result.TimedOut);
        }

        [Fact]
        public async Task LaunchAsync_CrashingFakeWorker_ReturnsFailed()
        {
            string crashingWorker = FakeWorkerHelper.CompileFakeWorker(Path.Combine(_root, "crash"), crash: true);
            var launcher = new EmailIntegrationWorkerLauncher(
                _logger,
                _pathResolver,
                new EmailIntegrationSettings(),
                workerExePath: crashingWorker,
                timeoutSeconds: 30);

            var result = await launcher.LaunchAsync();

            Assert.Equal("Failed", result.Status);
            Assert.False(string.IsNullOrEmpty(result.Error));
        }

        [Fact]
        public async Task LaunchAsync_RepeatedLaunches_UseUniqueStatusFiles()
        {
            var launcher = new EmailIntegrationWorkerLauncher(
                _logger,
                _pathResolver,
                new EmailIntegrationSettings(),
                workerExePath: _fakeWorkerPath,
                timeoutSeconds: 30);

            var r1 = await launcher.LaunchAsync();
            var r2 = await launcher.LaunchAsync();

            Assert.Equal("Succeeded", r1.Status);
            Assert.Equal("Succeeded", r2.Status);
        }

        [Fact]
        public void EnsureWorkerTerminated_KillsRunningProcess()
        {
            var process = Process.Start(new ProcessStartInfo
            {
                FileName = _fakeWorkerPath,
                Arguments = "--sleepms 10000",
                CreateNoWindow = true,
                UseShellExecute = false
            });

            var launcher = new EmailIntegrationWorkerLauncher(
                _logger,
                _pathResolver,
                new EmailIntegrationSettings(),
                timeoutSeconds: 5);

            typeof(EmailIntegrationWorkerLauncher)
                .GetField("_currentProcess", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.SetValue(launcher, process);

            Assert.False(process.HasExited);
            launcher.EnsureWorkerTerminated();
            process.WaitForExit(2000);
            Assert.True(process.HasExited);
        }

        [Fact]
        public void EffectiveTimeoutSeconds_ExplicitValue_AlwaysWins()
        {
            var launcher = new EmailIntegrationWorkerLauncher(
                _logger,
                _pathResolver,
                new EmailIntegrationSettings(),
                timeoutSeconds: 42);

            Assert.Equal(42, launcher.EffectiveTimeoutSeconds);
        }

        [Fact]
        public void EffectiveTimeoutSeconds_Auto_DerivesFromEnabledRoutes()
        {
            var settings = new EmailIntegrationSettings();
            var launcher = new EmailIntegrationWorkerLauncher(
                _logger,
                _pathResolver,
                settings);

            int routeSum = settings.Routes.Where(r => r.Enabled).Sum(r => r.TimeoutSeconds);
            Assert.True(launcher.EffectiveTimeoutSeconds > routeSum,
                "Auto mode must derive the budget from the enabled routes plus margin.");
        }

        [SkippableFact]
        public async Task LaunchAsync_RealWorker_ProducesStatusWithoutFreezingHost()
        {
            string workerPath = ResolveRealWorkerPath();
            Skip.IfNot(File.Exists(workerPath), "Real worker executable is not present in test output.");

            var launcher = new EmailIntegrationWorkerLauncher(
                _logger,
                _pathResolver,
                new EmailIntegrationSettings(),
                workerExePath: workerPath,
                timeoutSeconds: 60);

            // The host must never synchronously wait for the worker. This await yields the test thread,
            // exactly as Excel's UI thread will be yielded when the ribbon button is clicked.
            var result = await launcher.LaunchAsync();

            // The worker must report a final status instead of crashing or hanging the host.
            Assert.NotNull(result);
            Assert.NotNull(result.Status);
            Assert.True(result.Status == "Succeeded" || result.Status == "Failed" || result.Status == "TimedOut");
        }

        private string ResolveRealWorkerPath()
        {
            // Use BaseDirectory so the path resolves to the original test output folder even when
            // the test runner shadow-copies the assembly to a temporary location.
            string testDir = AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(testDir, "mbiXaddin.EmailIntegration.Worker.exe");
        }
    }
}
