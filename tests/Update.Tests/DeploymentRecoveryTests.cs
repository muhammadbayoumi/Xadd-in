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
        private const string Correction = "1.0.1.92";

        private async Task PrepareOptional()
        {
            Feed(Prepare(), true);
            var first = Session();
            Assert.True((await first.CheckAsync()).BackgroundStarted);
            await first.Transfer;
            Assert.Equal(UpdateStatus.BackgroundReady, _state.Status);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Withdrawal_restores_the_verified_running_root_and_offers_the_correction(bool required)
        {
            await PrepareOptional();
            Feed(new string('a', 64), false, version: Old);
            Assert.False((await Session().CheckAsync()).PendingRestart);
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
            Assert.False(File.Exists(_manifest + ".pending"));
            Assert.True(File.Exists(Path.Combine(_destination, Dll)));
            Assert.False((await Session().CheckOfflineAsync()).PendingRestart);
            Feed(Package(version: Correction), true, required, Correction);
            var session = Session();
            var update = await session.CheckAsync();
            Assert.Equal(Correction, update.NewVersion);
            Assert.Equal(required, update.IsRequired);
            Assert.False(update.PendingRestart);
            if (required) await session.InstallAsync(update, Download);
            else await session.Transfer;
            Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
            Assert.Equal(_original, File.ReadAllBytes(_manifest + ".previous"));
            Assert.Equal(0, _launches);
        }

        [Theory]
        [InlineData("missing")]
        [InlineData("busy")]
        [InlineData("tampered")]
        [InlineData("no backup")]
        public async Task Withdrawal_cannot_be_forgotten_when_restore_is_deferred(string fault)
        {
            await PrepareOptional();
            var oldUrl = _registration;
            var staged = _nextManifest;
            Feed(Package(version: Correction), false, true, Correction);
            await Session().CheckAsync(); // a newer mandate may already be in the cache
            if (fault == "missing") _registration = null;
            if (fault == "tampered") File.WriteAllText(_oldDll, "broken");
            if (fault == "no backup") File.Delete(_manifest + ".previous");
            Feed(new string('a', 64), false, version: Old);
            using (fault == "busy" ? new FileStream(Path.Combine(_root, "Updates", ".update.lock"),
                       FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None) : null)
            {
                var withdrawn = await Session().CheckAsync();
                Assert.False(withdrawn.PendingRestart);
                Assert.False(withdrawn.IsRequired);
                Assert.Equal(staged, File.ReadAllBytes(_manifest));
            }
            _registration = oldUrl;
            const string latest = "1.0.1.93";
            Feed(Package(version: latest), false, true, latest);
            var session = Session();
            var corrected = await session.CheckAsync();
            Assert.Equal(latest, corrected.NewVersion);
            Assert.True(corrected.IsRequired);
            Assert.False(corrected.PendingRestart);
            Assert.False((await Session().CheckOfflineAsync()).PendingRestart);
            await session.InstallAsync(corrected, Download, _ => false);
            Assert.Equal(0, _launches);
            Assert.Equal(staged, File.ReadAllBytes(_manifest));
            _installer = path => { _registration = new Uri(path).AbsoluteUri; return Task.FromResult(0); };
            await session.InstallAsync(await session.CheckAsync(), Download, ApprovePublisher);
            Assert.Equal(1, _launches);
            Assert.NotEqual(oldUrl, _registration);
            Assert.Equal(_nextManifest, File.ReadAllBytes(new Uri(_registration).LocalPath));
            Assert.Equal(staged, File.ReadAllBytes(_manifest));
        }

        [Fact]
        public async Task An_older_host_cannot_roll_back_a_build_another_host_loaded()
        {
            await PrepareOptional();
            await Session(Next).CheckAsync();
            Feed(new string('a', 64), false, version: Old);
            var peer = await Session().CheckAsync();
            Assert.False(peer.PendingRestart);
            Assert.NotNull(peer.ErrorMessage);
            Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
        }

        [Fact]
        public async Task Repeated_upgrades_retain_two_versions_after_the_last_peer_exits()
        {
            _registration = new Uri(_manifest).AbsoluteUri;
            var running = Old;
            var files = Path.Combine(_folder, "Application Files");
            for (int n = 91; n <= 95; n++)
            {
                string version = "1.0.1." + n;
                bool background = n != 91 && n != 94;
                Feed(Package(version: version), background, version: version);
                var update = Session(running);
                var offer = await update.CheckAsync();
                if (background) await update.Transfer;
                else await update.InstallAsync(offer, Download);
                Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
                var deployment = new BackgroundUpdateService(Fingerprint(_publisher));
                using var host = deployment.TrackHost(_root, message => throw new IOException(message));
                var loaded = new UpdateSession(_state, deployment, _root, version, () => _registration,
                    () => Task.FromResult(_feed), Download, _ => throw new InvalidOperationException(), _ => { });
                using (new BackgroundUpdateService().TrackHost(_root, message => throw new IOException(message)))
                {
                    await loaded.CheckAsync();
                    Assert.Equal(n == 91 ? 2 : 3, Directory.GetDirectories(files).Length);
                }
                await loaded.CheckOfflineAsync();
                Assert.Equal(2, Directory.GetDirectories(files).Length);
                foreach (string keep in new[] { running, version })
                    Assert.True(File.Exists(Path.Combine(files, "mbiXaddin_" + keep.Replace('.', '_'), Dll)));
                running = version;
            }
            Assert.Equal(5, _downloads);
            Assert.Equal(0, _launches);
        }

        [Fact]
        public async Task A_feed_downgrade_never_replaces_an_activated_release()
        {
            await PrepareOptional();
            var loaded = Session(Next);
            await loaded.CheckAsync();
            Feed(new string('a', 64), false, version: Old);
            await loaded.CheckAsync();
            Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
            Assert.Equal(_original, File.ReadAllBytes(_manifest + ".previous"));
        }

        [Fact]
        public async Task Confirmed_load_prunes_only_old_verified_payloads_in_this_registration()
        {
            await PrepareOptional();
            var previous = _nextManifest;
            Feed(Package(version: Correction), true, version: Correction);
            var second = Session(Next);
            await second.CheckAsync();
            await second.Transfer;
            Assert.Equal(previous, File.ReadAllBytes(_manifest + ".previous"));
            Assert.True(File.Exists(_oldDll));
            var files = Path.Combine(_folder, "Application Files");
            var foreign = Path.Combine(files, "mbiXaddin_1_0_1_77");
            Directory.CreateDirectory(foreign);
            File.WriteAllText(Path.Combine(foreign, Dll), "foreign");
            var other = Path.Combine(_root, "Updates", "deafbeef");
            Directory.CreateDirectory(other);
            File.WriteAllText(Path.Combine(other, Manifest), "other");
            await Session(Next).CheckOfflineAsync();
            Assert.True(File.Exists(_oldDll));
            await Session(Correction).CheckAsync();
            Assert.False(Directory.Exists(Path.GetDirectoryName(_oldDll)));
            Assert.Equal("other", File.ReadAllText(Path.Combine(other, Manifest)));
            Assert.Equal("foreign", File.ReadAllText(Path.Combine(foreign, Dll)));
            Assert.True(File.Exists(Path.Combine(_destination, Dll)));
            Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
            Assert.Equal(previous, File.ReadAllBytes(_manifest + ".previous"));
            Assert.Equal(3, Directory.GetDirectories(files).Length);
        }

        [Theory]
        [InlineData("untracked")]
        [InlineData("changed")]
        [InlineData("backup")]
        [InlineData("marker")]
        [InlineData("receipt")]
        [InlineData("receipt policy")]
        public async Task Uncertain_ownership_or_recovery_state_prevents_deletion(string fault)
        {
            await PrepareOptional();
            Feed(Package(version: Correction), true, version: Correction);
            var second = Session(Next);
            await second.CheckAsync();
            await second.Transfer;
            if (fault == "untracked") File.WriteAllText(Path.Combine(Path.GetDirectoryName(_oldDll), "notes.txt"), "keep");
            if (fault == "changed") File.WriteAllText(_oldDll, "changed");
            if (fault == "backup") File.WriteAllText(_manifest + ".previous", "broken");
            if (fault == "marker") File.WriteAllText(_manifest + ".installing", "unfinished");
            if (fault == "receipt") File.WriteAllText(_manifest + ".pending", "truncated");
            if (fault == "receipt policy")
            {
                var receipt = File.ReadAllLines(_manifest + ".pending");
                receipt[6] = "True";
                File.WriteAllLines(_manifest + ".pending", receipt);
            }
            await Session(Correction).CheckAsync();
            Assert.True(File.Exists(_oldDll));
            Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
        }
    }
}
