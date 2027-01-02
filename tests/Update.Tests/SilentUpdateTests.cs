using System;
using System.IO;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Update;
using Xunit;

namespace Update.Tests
{
    public sealed partial class BackgroundUpdateServiceTests
    {
        private string ActiveInstaller => Path.Combine(_root, "Updates", ".installing");

        private UpdateSession WithSilentInstaller(Func<string, Task<int>> start) =>
            new UpdateSession(_state, new BackgroundUpdateService(Fingerprint(_publisher)) { InstallSilently = start },
                _root, Old, () => _registration, () => Task.FromResult(_feed), Download,
                path => { _launches++; return Task.FromResult(0); }, _ => { });

        [Fact]
        public async Task Silent_install_waits_for_exit_and_a_later_host_confirms_activation()
        {
            Feed(Prepare(), true);
            var started = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var exit = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            int runs = 0;
            var session = WithSilentInstaller(path => { runs++; started.TrySetResult(path); return exit.Task; });
            Assert.True((await session.CheckAsync()).BackgroundStarted);
            try
            {
                Assert.Equal(_manifest, await started.Task.WaitAsync(TimeSpan.FromSeconds(10)));
                Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
                Assert.Equal(_original, File.ReadAllBytes(_manifest + ".previous"));
                Assert.Equal(UpdateStatus.Installing, _state.Status);
                Assert.True(File.Exists(ActiveInstaller));
                Assert.False(File.Exists(_manifest + ".pending"));
                Assert.False((await session.CheckAsync()).PendingRestart);
                Assert.NotNull((await Session(state: new State()).CheckAsync()).ErrorMessage);
            }
            finally { exit.TrySetResult(0); }
            await session.Transfer;
            Assert.Equal(UpdateStatus.BackgroundReady, _state.Status);
            Assert.True((await session.CheckOfflineAsync()).PendingRestart);
            Assert.True((await Session().CheckAsync()).PendingRestart);
            Assert.False(File.Exists(ActiveInstaller));
            Assert.False(File.Exists(_manifest + ".activated"));
            Assert.Equal(1, runs);
            Assert.Equal(1, _downloads);
            Assert.Equal(0, _launches);
            await Session(Next).CheckAsync();
            Assert.Equal(File.ReadAllText(_manifest + ".cached"), File.ReadAllText(_manifest + ".activated"));
        }

        [Theory]
        [InlineData(-300)]
        [InlineData(-400)]
        [InlineData(null)]
        public async Task Silent_failure_restores_the_signed_source_and_requires_user_action(int? code)
        {
            Feed(Prepare(), true);
            var session = WithSilentInstaller(path => code.HasValue ? Task.FromResult(code.Value)
                : throw new BackgroundUpdateService.InstallerNotStartedException(new IOException()));
            await session.CheckAsync();
            await session.Transfer;
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
            Assert.Equal("old payload", File.ReadAllText(_oldDll));
            Assert.False(File.Exists(ActiveInstaller));
            Assert.False(File.Exists(_manifest + ".pending"));
            Assert.False(File.Exists(_manifest + ".cached"));
            Assert.Equal(UpdateStatus.UpdateAvailable, _state.Status);
            var retry = await session.CheckAsync();
            Assert.False(retry.BackgroundStarted);
            Assert.Equal(Fingerprint(_publisher), retry.ManualPublisher, ignoreCase: true);
            Assert.Equal(1, _downloads);
            Assert.Equal(0, _launches);
        }

        [Theory]
        [InlineData("required")]
        [InlineData("manual")]
        [InlineData("missing")]
        [InlineData("changed")]
        [InlineData("invalid")]
        public async Task Only_verified_same_publisher_optional_background_updates_can_install_silently(string scenario)
        {
            int runs = 0;
            var session = WithSilentInstaller(path => { runs++; return Task.FromResult(0); });
            using var other = Certificate();
            string hash = Prepare(scenario == "invalid" ? Fault.PayloadDigest : Fault.None);
            if (scenario == "changed") hash = Package(signer: other);
            if (scenario == "missing") _registration = null;
            Feed(hash, scenario != "manual", scenario == "required");
            var offer = await session.CheckAsync();
            await session.Transfer;
            if (scenario == "manual" || scenario == "required")
            {
                await session.InstallAsync(offer, Download);
                Assert.Equal(UpdateStatus.RestartRequired, _state.Status);
            }
            else
            {
                Assert.Equal(_original, File.ReadAllBytes(_manifest));
                Assert.Equal(scenario == "invalid" ? UpdateStatus.Error : UpdateStatus.UpdateAvailable, _state.Status);
            }
            Assert.Equal(0, runs);
            Assert.Equal(0, _launches);
        }

        [Theory]
        [InlineData("registration")]
        [InlineData("payload")]
        [InlineData("backup")]
        [InlineData("manifest")]
        public async Task A_changed_source_cannot_be_reported_ready_or_restored_blindly(string change)
        {
            Feed(Prepare(), true);
            var session = WithSilentInstaller(path =>
            {
                if (change == "registration") _registration = null;
                if (change == "payload") File.WriteAllText(Path.Combine(_destination, Dll), "modified");
                if (change == "backup") File.WriteAllText(path + ".previous", "unverified");
                if (change == "manifest") File.WriteAllText(path, "changed");
                return Task.FromResult(change == "backup" ? -300 : 0);
            });
            await session.CheckAsync();
            await session.Transfer;
            Assert.Equal(UpdateStatus.Error, _state.Status);
            Assert.False(File.Exists(_manifest + ".pending"));
            Assert.True(File.Exists(ActiveInstaller));
            Assert.Equal("old payload", File.ReadAllText(_oldDll));
            Assert.Equal(0, _launches);
        }

        [Fact]
        public async Task Shutdown_during_silent_install_still_records_the_completed_subscription()
        {
            Feed(Prepare(), true);
            var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var exit = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var session = WithSilentInstaller(path => { started.TrySetResult(true); return exit.Task; });
            await session.CheckAsync();
            await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var stop = session.StopAsync();
            exit.SetResult(0);
            await stop;
            Assert.False(File.Exists(ActiveInstaller));
            Assert.False(File.Exists(_manifest + ".activated"));
            Assert.True((await Session().CheckAsync()).PendingRestart);
            Assert.Equal(1, _downloads);
        }

        [Fact]
        public async Task A_new_mandate_during_silent_install_is_not_reported_as_background_ready()
        {
            var hash = Prepare();
            Feed(hash, true);
            var session = WithSilentInstaller(async path =>
            {
                Feed(hash, true, required: true);
                await Session(state: new State()).CheckAsync();
                return 0;
            });
            await session.CheckAsync();
            await session.Transfer;
            Assert.NotEqual(UpdateStatus.BackgroundReady, _state.Status);
            var check = await session.CheckAsync();
            Assert.True(check.IsRequired);
            Assert.True(check.PendingRestart);
            Assert.Equal(UpdateStatus.RestartRequired, _state.Status);
            Assert.Equal(1, _downloads);
        }

        [Fact]
        public async Task Lost_host_requires_a_verified_load_before_recovering_a_silent_receipt()
        {
            Feed(Prepare(), true);
            var session = WithSilentInstaller(path => Task.FromException<int>(new IOException("Installer result unknown")));
            await session.CheckAsync();
            await session.Transfer;
            Assert.Equal(UpdateStatus.Error, _state.Status);
            Assert.True(File.Exists(ActiveInstaller));
            Assert.False((await Session().CheckAsync()).PendingRestart);
            Assert.False(File.Exists(_manifest + ".activated"));
            await Session(Next).CheckAsync();
            Assert.False(File.Exists(ActiveInstaller));
            Assert.True(File.Exists(_manifest + ".activated"));
            Assert.Equal(1, _downloads);
        }

        [Fact]
        public async Task Withdrawal_during_silent_installer_does_not_claim_to_downgrade_ClickOnce()
        {
            Feed(Prepare(), true);
            var session = WithSilentInstaller(async path =>
            {
                Feed(new string('a', 64), false, version: Old);
                await Session(state: new State()).CheckAsync();
                return 0;
            });
            await session.CheckAsync();
            await session.Transfer;
            Assert.NotEqual(UpdateStatus.BackgroundReady, _state.Status);
            var check = await session.CheckAsync();
            Assert.NotNull(check.ErrorMessage);
            Assert.False(check.PendingRestart);
            Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
            Assert.Equal(_original, File.ReadAllBytes(_manifest + ".previous"));
            Assert.False(File.Exists(_manifest + ".activated"));
        }
    }
}
