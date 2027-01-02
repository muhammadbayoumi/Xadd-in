using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Update;
using Xunit;

namespace Update.Tests
{
    public sealed partial class BackgroundUpdateServiceTests
    {
        private async Task StageSkippedVersion()
        {
            _registration = new Uri(_manifest).AbsoluteUri;
            Feed(Package(version: Correction), true, version: Correction);
            var session = Session();
            Assert.True((await session.CheckAsync()).BackgroundStarted);
            await session.Transfer;
            Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
            Assert.Equal(_original, File.ReadAllBytes(_manifest + ".previous"));
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public async Task Intermediate_release_replaces_withdrawn_build_without_downgrading_the_host(bool required, bool background)
        {
            await StageSkippedVersion();
            Feed(Package(), background, required);
            var session = Session();
            var offer = await session.CheckAsync();
            Assert.False(offer.PendingRestart);
            Assert.Equal(Next, offer.NewVersion);
            Assert.Equal(required, offer.IsRequired);
            if (background)
            {
                Assert.True(offer.BackgroundStarted);
                await session.Transfer;
            }
            else
            {
                Assert.True(offer.IsUpdateAvailable);
                Assert.Equal(_original, File.ReadAllBytes(_manifest));
                Assert.False(File.Exists(_manifest + ".pending"));
                await session.InstallAsync(offer, Download);
            }
            Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
            Assert.Equal(_original, File.ReadAllBytes(_manifest + ".previous"));
            Assert.Equal(0, _launches);
        }

        [Fact]
        public async Task Withdrawal_below_the_running_release_restores_only_the_running_release()
        {
            await StageSkippedVersion();
            Feed(new string('a', 64), false, version: "1.0.1.89");
            var result = await Session().CheckAsync();
            Assert.Null(result.ErrorMessage);
            Assert.False(result.PendingRestart);
            Assert.False(result.IsUpdateAvailable);
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
            Assert.False(File.Exists(_manifest + ".pending"));
            Assert.Equal(1, _downloads);
        }

        [Fact]
        public async Task Intermediate_mandate_survives_a_busy_source_and_offline_retry()
        {
            await StageSkippedVersion();
            byte[] staged = _nextManifest;
            Feed(Package(), false, true);
            using (new FileStream(Path.Combine(_root, "Updates", ".update.lock"),
                       FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                var busy = await Session().CheckAsync();
                Assert.True(busy.IsRequired);
                Assert.False(busy.PendingRestart);
                Assert.Equal(staged, File.ReadAllBytes(_manifest));
            }
            var offline = await Session().CheckOfflineAsync();
            Assert.True(offline.IsRequired);
            Assert.False(offline.PendingRestart);
            Assert.False(offline.IsUpdateAvailable);
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
            var retry = await Session().CheckAsync();
            Assert.Equal(Next, retry.NewVersion);
            Assert.True(retry.IsRequired);
            Assert.True(retry.IsUpdateAvailable);
        }

        [Theory]
        [InlineData("withdrawn")]
        [InlineData("newer")]
        [InlineData("offline")]
        public async Task Loaded_build_stays_protected_after_its_host_exits_even_without_a_matching_check(string policy)
        {
            await PrepareOptional();
            var loaded = new BackgroundUpdateService(Fingerprint(_publisher));
            using (loaded.TrackHost(_root, ex => throw new IOException(ex)))
            {
                var session = new UpdateSession(new State(), loaded, _root, Next, () => _registration,
                    () => Task.FromResult(_feed), Download, _ => throw new InvalidOperationException(), _ => { });
                if (policy == "offline")
                {
                    File.Delete(Path.Combine(_root, "Updates", ".publication"));
                    await session.CheckOfflineAsync();
                }
                else
                {
                    Feed(new string('b', 64), false, version: policy == "withdrawn" ? Old : Correction);
                    await session.CheckAsync();
                }
            }
            Feed(new string('a', 64), false, version: Old);
            var old = await Session().CheckAsync();
            Assert.False(old.PendingRestart);
            Assert.NotNull(old.ErrorMessage);
            Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
            Assert.True(File.Exists(_manifest + ".pending"));
        }

        [Fact]
        public async Task Peer_arrival_before_its_first_check_defers_the_restore()
        {
            await PrepareOptional();
            var service = new BackgroundUpdateService(Fingerprint(_publisher));
            using var first = service.TrackHost(_root, ex => throw new IOException(ex));
            var session = new UpdateSession(_state, service, _root, Old, () => _registration,
                () => Task.FromResult(_feed), Download, _ => throw new InvalidOperationException(), _ => { });
            Feed(new string('a', 64), false, version: Old);
            using (new BackgroundUpdateService().TrackHost(_root, ex => throw new IOException(ex)))
            {
                Assert.NotNull((await session.CheckAsync()).ErrorMessage);
                Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
            }
            Assert.Null((await session.CheckAsync()).ErrorMessage);
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
        }

        private async Task<string> StageForCleanup()
        {
            await PrepareOptional();
            Feed(Package(version: Correction), true, version: Correction);
            var upgrade = Session(Next);
            await upgrade.CheckAsync();
            await upgrade.Transfer;
            Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
            return Path.GetDirectoryName(_oldDll);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task One_locked_file_defers_all_cleanup_and_allows_retry_in_the_same_host(bool lockManifest)
        {
            var folder = await StageForCleanup();
            var loaded = Session(Correction);
            var app = Path.Combine(folder, App);
            using (new FileStream(lockManifest ? app : _oldDll, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Assert.Null((await loaded.CheckAsync()).ErrorMessage);
                Assert.True(File.Exists(app));
                Assert.Equal("old payload", File.ReadAllText(_oldDll));
                Assert.False(File.Exists(folder + ".retiring"));
            }
            await loaded.CheckAsync();
            Assert.False(Directory.Exists(folder));
            Assert.False(File.Exists(folder + ".retiring"));
            Assert.True(File.Exists(Path.Combine(_destination, Dll)));
        }

        [Theory]
        [InlineData("resume")]
        [InlineData("foreign")]
        [InlineData("unrelated folder")]
        [InlineData("unmarked")]
        [InlineData("changed")]
        [InlineData("wrong marker")]
        public async Task Cleanup_resumes_only_a_known_signed_inventory(string condition)
        {
            var folder = await StageForCleanup();
            string app = Path.Combine(folder, App);
            string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(app)));
            if (condition != "unmarked")
                File.WriteAllText(folder + ".retiring", condition == "wrong marker" ? new string('0', 64) : hash);
            if (condition == "changed") File.WriteAllText(_oldDll, "changed");
            else File.Delete(_oldDll);
            if (condition == "foreign") File.WriteAllText(Path.Combine(folder, "notes.txt"), "keep");
            if (condition == "unrelated folder") Directory.CreateDirectory(Path.Combine(folder, "user"));
            await Session(Correction).CheckAsync();
            Assert.Equal(condition != "resume", Directory.Exists(folder));
            Assert.Equal(condition != "resume", File.Exists(app));
            if (condition == "foreign") Assert.Equal("keep", File.ReadAllText(Path.Combine(folder, "notes.txt")));
            if (condition == "unrelated folder") Assert.True(Directory.Exists(Path.Combine(folder, "user")));
            Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
        }
    }
}
