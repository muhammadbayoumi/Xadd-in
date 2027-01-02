using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using mbiXaddin.Core;
using mbiXaddin.Core.Updates;
using Newtonsoft.Json.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using mbiXaddin.Infrastructure.Update;
using Xunit;

namespace Update.Tests
{
    public sealed partial class BackgroundUpdateServiceTests : IDisposable
    {
        private const string Old = "1.0.1.90", Next = "1.0.1.91";
        private const string Payload = "mbiXaddin_1_0_1_91";
        private const string App = "mbiXaddin.dll.manifest", Manifest = "mbiXaddin.vsto";
        private const string Dll = "mbiXaddin.dll.deploy";
        private readonly string _root = Directory.CreateTempSubdirectory().FullName;
        private readonly X509Certificate2 _publisher = Certificate();
        private readonly string _folder, _manifest, _oldDll, _destination;
        private readonly byte[] _original;
        private readonly byte[] _binary = Encoding.UTF8.GetBytes("new payload");
        private byte[] _nextManifest, _package;
        private string _work;

        public BackgroundUpdateServiceTests()
        {
            _folder = Path.Combine(_root, "Updates", "abcd1234", Old);
            _manifest = Path.Combine(_folder, Manifest);
            _oldDll = Path.Combine(_folder, "Application Files", "mbiXaddin_1_0_1_90", Dll);
            _destination = Path.Combine(_folder, "Application Files", Payload);
            Directory.CreateDirectory(Path.GetDirectoryName(_oldDll));
            File.WriteAllText(_oldDll, "old payload");
            _original = InstalledManifest(_publisher);
            File.WriteAllBytes(_manifest, _original);
        }

        private byte[] InstalledManifest(X509Certificate2 signer)
        {
            var app = Sign(signer, "mbiXaddin.dll", Old,
                $"<dependency><dependentAssembly codebase='mbiXaddin.dll'>{Digest(File.ReadAllBytes(_oldDll))}</dependentAssembly></dependency>");
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(_oldDll), App), app);
            return Sign(signer, Manifest, Old,
                $@"<dependency><dependentAssembly codebase='Application Files\mbiXaddin_1_0_1_90\{App}'>{Digest(app)}</dependentAssembly></dependency>");
        }

        [Fact]
        public async Task Stages_at_original_url_with_backup_and_previous_payload_intact()
        {
            var result = await Stage();
            Assert.False(result.RequiresManualInstall);
            Assert.False(result.SignerChanged);
            Assert.Null(result.ManualPublisher);
            Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
            Assert.Equal(_original, File.ReadAllBytes(_manifest + ".previous"));
            Assert.Equal(_binary, File.ReadAllBytes(Path.Combine(_destination, Dll)));
            Assert.Equal("old payload", File.ReadAllText(_oldDll));
            Assert.Empty(Directory.GetDirectories(_folder, ".stage-*"));
        }

        [Fact]
        public void Rejects_unmanaged_and_developer_installations()
        {
            string url = new Uri(_manifest).AbsoluteUri;
            Assert.Equal(_manifest, BackgroundUpdateService.ResolveManifest(_root, url));
            Assert.Null(BackgroundUpdateService.ResolveManifest(_root, url + "|vstolocal"));
            Assert.Null(BackgroundUpdateService.ResolveManifest(_root, "https://example.org/mbiXaddin.vsto"));
            Assert.Null(BackgroundUpdateService.ResolveManifest(_root, "file://server/share/mbiXaddin.vsto"));
            Assert.Null(BackgroundUpdateService.ResolveManifest(Path.Combine(_root, "elsewhere"), url));
            Assert.Null(BackgroundUpdateService.ResolveManifest(_root, null));
        }

        [Fact]
        public async Task Duplicate_staging_does_not_overwrite_a_pending_release()
        {
            await Stage();
            byte[] ready = File.ReadAllBytes(_manifest);
            await Assert.ThrowsAsync<InvalidDataException>(() => Stage());
            Assert.Equal(ready, File.ReadAllBytes(_manifest));
            Assert.Equal(_original, File.ReadAllBytes(_manifest + ".previous"));
        }

        [Fact]
        public async Task Busy_subscription_is_not_a_manual_fallback()
        {
            using var held = new FileStream(Path.Combine(_root, "Updates", ".update.lock"),
                FileMode.Create, FileAccess.ReadWrite, FileShare.None);
            await Assert.ThrowsAnyAsync<IOException>(() => Stage());
            AssertUnchanged();
        }

        public enum LocalFault { MissingManifest, MissingFiles, BadXml, BadSignature, Unregistered }

        [Theory]
        [InlineData(LocalFault.MissingManifest, false)]
        [InlineData(LocalFault.MissingManifest, true)]
        [InlineData(LocalFault.MissingFiles, false)]
        [InlineData(LocalFault.MissingFiles, true)]
        [InlineData(LocalFault.BadXml, false)]
        [InlineData(LocalFault.BadXml, true)]
        [InlineData(LocalFault.BadSignature, false)]
        [InlineData(LocalFault.BadSignature, true)]
        [InlineData(LocalFault.Unregistered, false)]
        [InlineData(LocalFault.Unregistered, true)]
        public async Task Unavailable_subscription_offers_only_the_verified_candidate(LocalFault fault, bool changed)
        {
            string files = Path.Combine(_folder, "Application Files");
            if (fault == LocalFault.MissingManifest) File.Delete(_manifest);
            if (fault == LocalFault.MissingFiles) Directory.Delete(files, true);
            if (fault == LocalFault.BadXml) File.WriteAllText(_manifest, "<assembly");
            if (fault == LocalFault.BadSignature) File.WriteAllBytes(_manifest, Tamper(_original));
            var before = File.Exists(_manifest) ? File.ReadAllBytes(_manifest) : null;

            using var other = changed ? Certificate() : null;
            var signer = other ?? _publisher;
            var result = await Stage(signer: signer, unregistered: fault == LocalFault.Unregistered);

            Assert.True(result.RequiresManualInstall);
            Assert.Equal(changed, result.SignerChanged);
            Assert.Equal(Fingerprint(signer), result.ManualPublisher, ignoreCase: true);
            if (before == null) Assert.False(File.Exists(_manifest));
            else Assert.Equal(before, File.ReadAllBytes(_manifest));
            if (fault == LocalFault.MissingFiles) Assert.False(Directory.Exists(files));
            else Assert.Equal("old payload", File.ReadAllText(_oldDll));
            AssertNoStage();
        }

        [Theory]
        [InlineData(Fault.TamperedSignature, typeof(CryptographicException))]
        [InlineData(Fault.PayloadDigest, typeof(CryptographicException))]
        [InlineData(Fault.ChangedRegistration, typeof(IOException))]
        public async Task Missing_local_manifest_does_not_excuse_incoming_failure_or_registration_change(Fault fault, Type expected)
        {
            File.Delete(_manifest);
            await Assert.ThrowsAsync(expected, () => Stage(fault));
            Assert.False(File.Exists(_manifest));
            Assert.Equal("old payload", File.ReadAllText(_oldDll));
            AssertNoStage();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task New_certificate_requires_manual_install_even_for_the_same_key(bool reuseKey)
        {
            using var key = reuseKey ? _publisher.GetRSAPrivateKey() : RSA.Create(2048);
            using var renewed = Issue(key, -1, 30);
            var result = await Stage(signer: renewed);
            Assert.True(result.RequiresManualInstall);
            Assert.True(result.SignerChanged);
            Assert.Equal(Fingerprint(renewed), result.ManualPublisher, ignoreCase: true);
            AssertUnchanged();
        }

        [Fact]
        public async Task Background_install_resumes_only_after_registered_and_pinned_certificates_both_match()
        {
            using var renewed = Certificate();
            // Updating the pin alone must not silently switch an old subscription.
            var before = await Stage(signer: renewed, pinned: renewed);
            Assert.True(before.RequiresManualInstall);
            Assert.True(before.SignerChanged);
            AssertUnchanged();

            var registered = InstalledManifest(renewed);
            File.WriteAllBytes(_manifest, registered);
            var stalePin = await Stage(signer: renewed);
            Assert.True(stalePin.RequiresManualInstall);
            Assert.True(stalePin.SignerChanged);
            AssertUnchanged(registered);

            var after = await Stage(signer: renewed, pinned: renewed);
            Assert.False(after.RequiresManualInstall);
            Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
            Assert.Equal(registered, File.ReadAllBytes(_manifest + ".previous"));
        }

        [Fact]
        public async Task Manual_install_rechecks_the_approved_certificate_and_zip_before_using_the_package()
        {
            using var replacement = Certificate();
            var result = await Stage(signer: replacement);
            string zip = Path.Combine(_root, "download.zip");
            File.WriteAllBytes(zip, _package);
            string hash = Convert.ToHexString(SHA256.HashData(_package));
            string root = Path.Combine(_root, "manual", Next);
            string path = BackgroundUpdateService.PrepareManualInstall(zip, root, Next, hash, result.ManualPublisher);
            Assert.Equal(Path.Combine(root, Manifest), path);
            Assert.Equal(_nextManifest, File.ReadAllBytes(path));
            Assert.Equal(_binary, File.ReadAllBytes(Path.Combine(root, "Application Files", Payload, Dll)));

            Assert.Throws<CryptographicException>(() => BackgroundUpdateService.PrepareManualInstall(
                zip, Path.Combine(_root, "other", Next), Next, hash, Fingerprint(_publisher)));
            Assert.Throws<CryptographicException>(() => BackgroundUpdateService.PrepareManualInstall(
                zip, Path.Combine(_root, "bad", Next), Next, new string('0', 64), result.ManualPublisher));
            AssertUnchanged();
        }

        [Fact]
        public async Task Expired_installed_certificate_allows_manual_renewal()
        {
            using var key = RSA.Create(2048);
            using var expired = Issue(key, -30, -1);
            var original = InstalledManifest(expired);
            File.WriteAllBytes(_manifest, original);
            var result = await Stage(pinned: expired, signer: _publisher);
            Assert.True(result.RequiresManualInstall);
            Assert.Equal(Fingerprint(_publisher), result.ManualPublisher, ignoreCase: true);
            AssertUnchanged(original);
        }

        [Theory]
        [InlineData(-30, -1)]
        [InlineData(1, 30)]
        public async Task Rejects_incoming_certificate_outside_validity_window(int start, int end)
        {
            using var key = RSA.Create(2048);
            using var invalid = Issue(key, start, end);
            await Assert.ThrowsAsync<CryptographicException>(() => Stage(signer: invalid));
            AssertUnchanged();
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Both_manifests_must_have_the_same_signer(bool changedDeployment)
        {
            using var other = Certificate();
            await Assert.ThrowsAsync<CryptographicException>(() =>
                Stage(signer: changedDeployment ? other : _publisher, appSigner: changedDeployment ? _publisher : other));
            AssertUnchanged();
        }

        public enum Fault { None, ZipHash, TamperedSignature, TamperedDeployment, PayloadDigest, ZipPath, Cancel, Exe, ExtraFile, ChangedRegistration, MissingRoot, WrongVersion }

        [Theory]
        [InlineData(Fault.TamperedSignature)]
        [InlineData(Fault.TamperedDeployment)]
        [InlineData(Fault.PayloadDigest)]
        public async Task Changed_publisher_still_requires_intact_manifests_and_payload(Fault fault)
        {
            using var other = Certificate();
            await Assert.ThrowsAsync<CryptographicException>(() => Stage(fault, signer: other));
            AssertUnchanged();
        }

        [Theory]
        [InlineData(Fault.ZipHash, typeof(CryptographicException))]
        [InlineData(Fault.TamperedSignature, typeof(CryptographicException))]
        [InlineData(Fault.TamperedDeployment, typeof(CryptographicException))]
        [InlineData(Fault.PayloadDigest, typeof(CryptographicException))]
        [InlineData(Fault.ZipPath, typeof(InvalidDataException))]
        [InlineData(Fault.Cancel, typeof(OperationCanceledException))]
        [InlineData(Fault.Exe, typeof(InvalidDataException))]
        [InlineData(Fault.ExtraFile, typeof(InvalidDataException))]
        [InlineData(Fault.ChangedRegistration, typeof(IOException))]
        public async Task Failed_stage_leaves_original_subscription_untouched(Fault fault, Type expected)
        {
            await Assert.ThrowsAsync(expected, () => Stage(fault));
            AssertUnchanged();
        }

        private void AssertUnchanged(byte[] original = null)
        {
            Assert.Equal(original ?? _original, File.ReadAllBytes(_manifest));
            Assert.Equal("old payload", File.ReadAllText(_oldDll));
            AssertNoStage();
        }

        private void AssertNoStage()
        {
            Assert.False(File.Exists(_manifest + ".previous"));
            Assert.False(Directory.Exists(_destination));
            Assert.Empty(Directory.GetDirectories(_folder, ".stage-*"));
            if (_work != null) Assert.False(Directory.Exists(_work));
        }

        private string Package(Fault fault = Fault.None,
            X509Certificate2 signer = null, X509Certificate2 appSigner = null, string version = Next)
        {
            signer ??= _publisher;
            string payload = "mbiXaddin_" + version.Replace('.', '_');
            var app = Sign(appSigner ?? signer, "mbiXaddin.dll", version,
                $"<dependency><dependentAssembly codebase='mbiXaddin.dll'>{Digest(_binary)}</dependentAssembly></dependency>");
            if (fault == Fault.TamperedSignature) app = Tamper(app);

            _nextManifest = Sign(signer, Manifest, fault == Fault.WrongVersion ? Old : version,
                $@"<dependency><dependentAssembly codebase='Application Files\{payload}\{App}'>{Digest(app)}</dependentAssembly></dependency>");
            if (fault == Fault.TamperedDeployment) _nextManifest = Tamper(_nextManifest);
            var prefix = $"{version}/Application Files/{payload}/";
            using var data = new MemoryStream();
            using (var zip = new ZipArchive(data, ZipArchiveMode.Create, leaveOpen: true))
            {
                void Add(string name, byte[] bytes)
                {
                    using var entry = zip.CreateEntry(name).Open();
                    entry.Write(bytes);
                }
                Add(prefix + Manifest, _original); // nested copy must never be installed
                if (fault != Fault.MissingRoot) Add($"{version}/{Manifest}", _nextManifest);
                Add(prefix + App, app);
                Add(prefix + Dll, fault == Fault.PayloadDigest ? new byte[] { 1 } : _binary);
                if (fault == Fault.Exe) Add(prefix + "other.exe.deploy", _binary);
                if (fault == Fault.ExtraFile) Add(prefix + "other.dll.deploy", _binary);
                if (fault == Fault.ZipPath) Add(prefix + "../escape.deploy", _binary);
            }

            _package = data.ToArray();
            var hash = fault == Fault.ZipHash ? new string('0', 64) : Convert.ToHexString(SHA256.HashData(_package));
            return hash;
        }

        private async Task<BackgroundStageResult> Stage(Fault fault = Fault.None,
            X509Certificate2 signer = null, X509Certificate2 appSigner = null, X509Certificate2 pinned = null,
            bool unregistered = false)
        {
            var hash = Package(fault, signer, appSigner);
            var service = new BackgroundUpdateService(Fingerprint(pinned ?? _publisher));
            using var cancel = new CancellationTokenSource();
            var registered = unregistered ? null : new Uri(_manifest).AbsoluteUri;
            return await service.StageAsync(_root, () => registered, Old, Next, hash, path =>
            {
                _work = Path.GetDirectoryName(path);
                File.WriteAllBytes(path, _package);
                if (fault == Fault.Cancel) cancel.Cancel();
                if (fault == Fault.ChangedRegistration) registered = null;
                return Task.CompletedTask;
            }, cancel.Token);
        }

        private sealed class State : IUpdateState
        {
            internal UpdateStatus Status;
            internal UpdateAvailability Offer;
            public void SetUpdateStatus(UpdateStatus status) => Status = status;
            public void SetUpdateResult(UpdateAvailability info, UpdateStatus status = UpdateStatus.UpdateAvailable)
            {
                Offer = info;
                Status = status;
            }
            public void SetUpdateError(string error) => Status = UpdateStatus.Error;
        }

        private readonly State _state = new();
        private string _feed, _registration;
        private int _downloads, _launches;
        private bool _interrupted;
        private Func<string, Task<int>> _installer;

        private void Feed(string hash, bool? background, bool required = false, string version = Next)
        {
            var info = new JObject
            {
                ["version"] = version, ["sha256"] = hash, ["isRequired"] = required,
                ["url"] = $"https://github.com/muhammadbayoumi/mbiX-hub/releases/download/v{version}/{version}.zip"
            };
            if (background.HasValue) info["isBackground"] = background.Value;
            _feed = info.ToString();
        }

        private Task Download(string url, string path, CancellationToken token)
        {
            _downloads++;
            if (_interrupted) throw new HttpRequestException("Interrupted");
            File.WriteAllBytes(path, _package);
            return Task.CompletedTask;
        }

        private UpdateSession Session(string running = Old, IUpdateState state = null) => new UpdateSession(state ?? _state,
            new BackgroundUpdateService(Convert.ToHexString(SHA256.HashData(_publisher.RawData))),
            _root, running, () => _registration,
            () => _feed == null ? throw new HttpRequestException("Offline") : Task.FromResult(_feed),
            Download, path => { _launches++; return _installer(path); }, _ => { });

        private string Prepare(Fault fault = Fault.None)
        {
            _registration = new Uri(_manifest).AbsoluteUri;
            return Package(fault);
        }

        [Theory]
        [InlineData(null, false)]
        [InlineData(false, false)]
        [InlineData(true, true)]
        public async Task Manual_and_required_downloads_preserve_the_registered_source_and_allow_retry(bool? background, bool required)
        {
            Feed(Prepare(), background, required);
            var session = Session();
            var offer = await session.CheckAsync();
            Assert.False(offer.BackgroundStarted);
            Assert.Equal(required, offer.IsRequired);
            _interrupted = true;
            await Assert.ThrowsAsync<HttpRequestException>(() => session.InstallAsync(offer, Download));
            Assert.Equal(UpdateStatus.Error, _state.Status);
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
            Assert.Equal("old payload", File.ReadAllText(_oldDll));
            Assert.Empty(Directory.GetDirectories(Path.Combine(_root, "Updates"), ".stage-*"));

            _interrupted = false;
            await session.InstallAsync(await session.CheckAsync(), Download);
            Assert.Equal(UpdateStatus.RestartRequired, _state.Status);
            Assert.Equal(_original, File.ReadAllBytes(_manifest + ".previous"));
            Assert.Equal("old payload", File.ReadAllText(_oldDll));
            Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
            Assert.True((await session.CheckAsync()).PendingRestart);
            Assert.Equal(0, _launches);
            Assert.Equal(2, _downloads);
            Assert.False((await Session(Next).CheckAsync()).PendingRestart);
            Assert.Equal(UpdateStatus.UpToDate, _state.Status);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Policy_flip_and_reconnect_reuse_verified_files_instead_of_reinstalling(bool required)
        {
            string hash = Prepare();
            Feed(hash, true);
            var session = Session();
            Assert.True((await session.CheckAsync()).BackgroundStarted);
            await session.Transfer;
            Assert.Equal(UpdateStatus.BackgroundReady, _state.Status);

            Feed(hash, false, required);
            _interrupted = true;
            var result = await session.CheckAsync();
            Assert.True(result.PendingRestart);
            Assert.False(result.IsUpdateAvailable);
            Assert.Equal(required, _state.Offer.IsRequired);
            Assert.Equal(UpdateStatus.RestartRequired, _state.Status);
            Assert.True((await Session().CheckAsync()).PendingRestart);
            Assert.Equal(_original, File.ReadAllBytes(_manifest + ".previous"));
            Assert.Equal(_nextManifest, File.ReadAllBytes(_manifest));
            Assert.Equal(_binary, File.ReadAllBytes(Path.Combine(_destination, Dll)));
            Assert.Equal("old payload", File.ReadAllText(_oldDll));
            _feed = null;
            Assert.True((await session.CheckAsync()).PendingRestart);
            Assert.Equal(UpdateStatus.RestartRequired, _state.Status);
            Assert.Equal(required, _state.Offer.IsRequired);
            Feed(hash, true);
            Assert.True((await session.CheckAsync()).PendingRestart);
            Assert.Equal(UpdateStatus.BackgroundReady, _state.Status);
            Assert.False(_state.Offer.IsRequired);
            Assert.Equal(1, _downloads);
            Assert.Equal(0, _launches);
        }

        [Theory]
        [InlineData("manifest")]
        [InlineData("payload")]
        [InlineData("registration")]
        [InlineData("hash")]
        [InlineData("session")]
        public async Task A_version_in_memory_is_not_proof_that_the_deployment_is_ready(string missing)
        {
            string hash = Prepare();
            Feed(hash, true);
            var session = Session();
            await session.CheckAsync();
            await session.Transfer;
            Assert.Equal(UpdateStatus.BackgroundReady, _state.Status);
            Feed(hash, false);
            Assert.True((await session.CheckAsync()).PendingRestart);
            Feed(missing == "hash" ? new string('a', 64) : hash, true);
            if (missing == "manifest") File.Delete(_manifest);
            if (missing == "session") Directory.Delete(_folder, true);
            if (missing == "registration") _registration = null;
            if (missing == "payload") File.WriteAllText(Path.Combine(_destination, Dll), "broken");
            Assert.False((await session.CheckAsync()).PendingRestart);
            await session.Transfer;
            Assert.NotEqual(UpdateStatus.BackgroundReady, _state.Status);
            Assert.NotEqual(UpdateStatus.RestartRequired, _state.Status);
            Assert.Equal(0, _launches);
            if (missing == "hash")
            {
                Assert.Equal(UpdateStatus.Error, _state.Status);
                Assert.Equal(1, _downloads);
            }
            else
            {
                // Recovery verifies a fresh ZIP in isolation before offering a manual install.
                var repair = await session.CheckAsync();
                Assert.True(repair.IsUpdateAvailable);
                Assert.Equal(Fingerprint(_publisher), repair.ManualPublisher, ignoreCase: true);
                Assert.Equal(2, _downloads);
            }
        }

        [Theory]
        [InlineData(Fault.TamperedDeployment)]
        [InlineData(Fault.ZipHash)]
        [InlineData(Fault.TamperedSignature)]
        [InlineData(Fault.PayloadDigest)]
        [InlineData(Fault.MissingRoot)]
        [InlineData(Fault.WrongVersion)]
        public async Task Rejected_content_is_never_offered_as_a_manual_fallback(Fault fault)
        {
            string hash = Prepare(fault);
            Feed(hash, true);
            var session = Session();
            await session.CheckAsync();
            await session.Transfer;
            Assert.Equal(UpdateStatus.Error, _state.Status);
            Feed(hash, false);
            Assert.False((await session.CheckAsync()).IsUpdateAvailable);
            Assert.Equal(1, _downloads);
            Assert.Equal(0, _launches);
            Assert.Equal(_original, File.ReadAllBytes(_manifest));

            // A transfer with different bytes may be retried. A verified digest for
            // invalid content stays rejected even if the feed changes to manual.
            var manual = Session();
            var offer = await manual.CheckAsync();
            Assert.Equal(fault == Fault.ZipHash, offer.IsUpdateAvailable);
            var failure = await Record.ExceptionAsync(() => manual.InstallAsync(offer, Download));
            Assert.True(failure is CryptographicException or InvalidDataException);
            Assert.Equal(fault == Fault.ZipHash ? 2 : 1, _downloads);
            Assert.Equal(0, _launches);
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
            Feed(Prepare(), false);
            Assert.True((await session.CheckAsync()).IsUpdateAvailable);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("SKIP")]
        [InlineData("NONE")]
        [InlineData("xx")]
        public async Task Missing_or_invalid_hash_blocks_even_a_required_install(string hash)
        {
            Prepare();
            Feed(hash, false, true);
            var session = Session();
            var result = await session.CheckAsync();
            Assert.False(result.IsUpdateAvailable);
            Assert.Equal(UpdateStatus.Error, _state.Status);
            Assert.Equal(0, _downloads);
            Assert.Equal(0, _launches);
        }

        [Theory]
        [InlineData(-500)]
        [InlineData(-300)]
        [InlineData(0)]
        public async Task Cancelled_failed_or_unregistered_install_never_claims_success(int exit)
        {
            string hash = Prepare();
            _registration = null; // no managed subscription
            Feed(hash, false, true);
            var session = Session();
            var offer = await session.CheckAsync();
            _installer = path => Task.FromResult(exit);
            if (exit == 0)
                await Assert.ThrowsAsync<IOException>(() => session.InstallAsync(offer, Download, ApprovePublisher));
            else
                await Assert.ThrowsAsync<InvalidOperationException>(() => session.InstallAsync(offer, Download, ApprovePublisher));
            Assert.Equal(UpdateStatus.Error, _state.Status);
            Assert.Null(_registration);
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
            Assert.True((await session.CheckAsync()).IsUpdateAvailable);
            Assert.Equal(1, _launches);

            _installer = path => { _registration = new Uri(path).AbsoluteUri; return Task.FromResult(0); };
            await session.InstallAsync(await session.CheckAsync(), Download, ApprovePublisher);
            Assert.Equal(UpdateStatus.RestartRequired, _state.Status);
            Assert.Equal(2, _launches);
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public async Task Certificate_change_waits_for_consent_and_rechecks_the_new_source(bool background, bool required)
        {
            using var replacement = Certificate();
            _registration = new Uri(_manifest).AbsoluteUri;
            Feed(Package(signer: replacement), background, required);
            var session = Session();
            var offer = await session.CheckAsync();
            if (background)
            {
                await session.Transfer;
                offer = await session.CheckAsync();
                Assert.Equal(Fingerprint(replacement), offer.ManualPublisher, ignoreCase: true);
            }
            int prompts = 0;
            await session.InstallAsync(offer, Download, fingerprint =>
            {
                Assert.Equal(Fingerprint(replacement), fingerprint, ignoreCase: true);
                prompts++;
                return false;
            });
            Assert.Equal(1, prompts);
            Assert.Equal(1, _downloads);
            Assert.Equal(0, _launches);
            Assert.Equal(UpdateStatus.UpdateAvailable, _state.Status);
            AssertUnchanged();

            _installer = path => { _registration = new Uri(path).AbsoluteUri; return Task.FromResult(0); };
            await session.InstallAsync(await session.CheckAsync(), Download, fingerprint =>
            {
                Assert.Equal(Fingerprint(replacement), fingerprint, ignoreCase: true);
                prompts++;
                return true;
            });
            Assert.Equal(2, prompts);
            Assert.Equal(2, _downloads);
            Assert.Equal(1, _launches);
            Assert.Equal(UpdateStatus.RestartRequired, _state.Status);
            Assert.True((await session.CheckAsync()).PendingRestart);
            AssertUnchanged();
        }

        [Fact]
        public async Task Background_network_failure_keeps_the_verified_manual_route_available()
        {
            Feed(Prepare(), true);
            _interrupted = true;
            var session = Session();
            await session.CheckAsync();
            await session.Transfer;
            Assert.Equal(UpdateStatus.UpdateAvailable, _state.Status);
            _interrupted = false;
            var manual = await session.CheckAsync();
            Assert.False(manual.BackgroundStarted);
            await session.InstallAsync(manual, Download);
            Assert.Equal(UpdateStatus.RestartRequired, _state.Status);
            Assert.Equal(_original, File.ReadAllBytes(_manifest + ".previous"));
        }

        [Fact]
        public async Task A_failed_install_outside_the_managed_folder_preserves_the_original_registration()
        {
            Feed(Prepare(), false);
            var outside = Path.Combine(_root, Manifest);
            File.WriteAllBytes(outside, _original);
            _registration = new Uri(outside).AbsoluteUri;
            _installer = path => Task.FromResult(-500);
            var session = Session();
            var offer = await session.CheckAsync();
            await Assert.ThrowsAsync<InvalidOperationException>(() => session.InstallAsync(offer, Download, ApprovePublisher));
            Assert.Equal(1, _launches);
            Assert.Equal(new Uri(outside).AbsoluteUri, _registration);
            Assert.Equal(_original, File.ReadAllBytes(outside));
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
            Assert.Equal(UpdateStatus.Error, _state.Status);
        }

        [Fact]
        public async Task Wait_for_installer_exit_and_exact_registration_without_duplicate_downloads()
        {
            Feed(Prepare(), false, true);
            _registration = null;
            var session = Session();
            var offer = await session.CheckAsync();
            var started = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var exit = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            _installer = path => { started.SetResult(path); return exit.Task; };
            var operation = session.InstallAsync(offer, Download, ApprovePublisher);
            string manifest = await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.EndsWith(Path.Combine(Next, Manifest), manifest);
            Assert.Equal(_nextManifest, File.ReadAllBytes(manifest));
            Assert.Equal(UpdateStatus.Installing, _state.Status);
            Assert.False(operation.IsCompleted);
            Assert.False((await session.CheckAsync()).IsUpdateAvailable);
            await Assert.ThrowsAsync<InvalidOperationException>(() => session.InstallAsync(offer, Download, ApprovePublisher));
            Assert.False((await Session().CheckAsync()).IsUpdateAvailable);
            _registration = new Uri(manifest).AbsoluteUri;
            exit.SetResult(0);
            await operation;
            Assert.Equal(UpdateStatus.RestartRequired, _state.Status);
            Assert.True((await Session().CheckAsync()).PendingRestart);
            Assert.Equal(UpdateStatus.RestartRequired, _state.Status);
            Assert.Equal(2, _downloads); // initial verification and one user-approved installation
            Assert.Equal(1, _launches);
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
        }

        [Fact]
        public async Task Lock_failure_then_offline_cannot_restore_an_old_optional_receipt()
        {
            var hash = Prepare();
            Feed(hash, true);
            var session = Session();
            await session.CheckAsync();
            await session.Transfer;
            Assert.Equal(UpdateStatus.BackgroundReady, _state.Status);

            // Simulate a receipt from a client before mandatory and conflict flags were persisted.
            string path = _manifest + ".pending";
            File.WriteAllLines(path, File.ReadAllLines(path)[..5]);
            Feed(new string('a', 64), false, true);
            using (new FileStream(Path.Combine(_root, "Updates", ".update.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.NotNull((await session.CheckAsync()).ErrorMessage);
                Assert.True(_state.Offer.IsRequired);
            }
            _feed = null;
            Assert.False((await session.CheckAsync()).PendingRestart);
            Assert.True(_state.Offer.IsRequired);
            Assert.Equal(UpdateStatus.Error, _state.Status);

            Feed(hash, false, true);
            Assert.True((await session.CheckAsync()).PendingRestart);
            Assert.Equal(UpdateStatus.RestartRequired, _state.Status);
            _feed = null;
            Assert.True((await Session().CheckAsync()).IsRequired);
            Assert.Equal(1, _downloads);
        }

        [Fact]
        public async Task Second_session_stays_mandatory_while_first_holds_lock_then_reuses_pending_release()
        {
            Feed(Prepare(), false, true);
            var first = Session();
            var offer = await first.CheckAsync();
            var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var resume = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var transfer = first.InstallAsync(offer, async (url, path, token) =>
            {
                started.SetResult(true);
                await resume.Task;
                await Download(url, path, token);
            });
            var other = new State();
            var second = Session(state: other);
            try
            {
                await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
                var busy = await second.CheckAsync().WaitAsync(TimeSpan.FromSeconds(10));
                Assert.NotNull(busy.ErrorMessage);
                Assert.True(busy.IsRequired);
                Assert.False(busy.IsUpdateAvailable);
                Assert.True(other.Offer.IsRequired);
                Assert.Equal(UpdateStatus.Error, other.Status);
            }
            finally
            {
                resume.TrySetResult(true);
                await transfer;
            }

            Assert.True((await second.CheckAsync()).PendingRestart);
            Assert.True(other.Offer.IsRequired);
            Assert.Equal(UpdateStatus.RestartRequired, other.Status);
            Assert.Equal(1, _downloads);
            Assert.Equal(0, _launches);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Pending_digest_conflict_survives_offline_and_another_process_until_publication_matches(bool required)
        {
            string hash = Prepare();
            Feed(hash, true);
            var session = Session();
            await session.CheckAsync();
            await session.Transfer;
            Assert.Equal(UpdateStatus.BackgroundReady, _state.Status);

            Feed(new string('a', 64), false, required);
            var mismatch = await session.CheckAsync();
            Assert.NotNull(mismatch.ErrorMessage);
            Assert.Equal(required, _state.Offer.IsRequired);
            Assert.Equal(UpdateStatus.Error, _state.Status);

            _feed = null;
            var other = new State();
            var reopened = Session(state: other);
            foreach (var check in new[] { session, reopened })
            {
                var offline = await check.CheckAsync();
                Assert.False(offline.PendingRestart);
                Assert.False(offline.IsUpdateAvailable);
                Assert.NotNull(offline.ErrorMessage);
                Assert.Equal(required, offline.IsRequired);
            }
            Assert.Equal(UpdateStatus.Error, other.Status);
            if (required) Assert.True(other.Offer.IsRequired);

            Feed(hash, true);
            Assert.True((await reopened.CheckAsync()).PendingRestart);
            Assert.Equal(UpdateStatus.BackgroundReady, other.Status);
            Assert.False(other.Offer.IsRequired);
            _feed = null;
            Assert.True((await Session().CheckAsync()).PendingRestart);
            Assert.Equal(1, _downloads);
            Assert.Equal(0, _launches);
        }

        [Fact]
        public async Task Newer_correction_after_digest_conflict_requires_consent_and_preserves_existing_files()
        {
            string hash = Prepare();
            Feed(hash, true);
            var session = Session();
            await session.CheckAsync();
            await session.Transfer;
            byte[] prepared = File.ReadAllBytes(_manifest);
            Feed(new string('a', 64), false, true);
            Assert.NotNull((await session.CheckAsync()).ErrorMessage);

            const string correction = "1.0.1.92";
            Feed(Package(version: correction), false, true, correction);
            var update = await session.CheckAsync();
            Assert.True(update.IsUpdateAvailable);
            Assert.True(update.IsRequired);
            Assert.False(update.PendingRestart);
            await session.InstallAsync(update, Download, _ => false);
            Assert.Equal(0, _launches);
            Assert.Equal(prepared, File.ReadAllBytes(_manifest));

            _installer = path => { _registration = new Uri(path).AbsoluteUri; return Task.FromResult(0); };
            await session.InstallAsync(await session.CheckAsync(), Download, ApprovePublisher);
            Assert.Equal(1, _launches);
            Assert.Equal(prepared, File.ReadAllBytes(_manifest));
            Assert.Equal(_original, File.ReadAllBytes(_manifest + ".previous"));
            var pending = await Session().CheckAsync();
            Assert.True(pending.PendingRestart);
            Assert.True(pending.IsRequired);
            Assert.Equal(correction, pending.NewVersion);
        }

        [Theory]
        [InlineData("payload-moved")]
        [InlineData("receipt-written")]
        [InlineData("missing-dll")]
        [InlineData("bad-receipt")]
        [InlineData("bad-signature")]
        public async Task Interrupted_or_damaged_source_recovers_only_after_confirmation_in_a_new_location(string fault)
        {
            var hash = Prepare();
            Feed(hash, true);
            var before = Session();
            await before.CheckAsync();
            await before.Transfer;
            Assert.Equal(UpdateStatus.BackgroundReady, _state.Status);
            if (fault == "payload-moved" || fault == "receipt-written")
                File.WriteAllBytes(_manifest, _original);
            if (fault == "payload-moved") File.Delete(_manifest + ".pending");
            if (fault == "missing-dll") File.Delete(Path.Combine(_destination, Dll));
            if (fault == "bad-receipt") File.WriteAllText(_manifest + ".pending", "partial");
            if (fault == "bad-signature") File.WriteAllBytes(_manifest, Tamper(_nextManifest));
            var original = File.ReadAllBytes(_manifest);

            Feed(hash, false, true);
            var repair = Session();
            var retry = await repair.CheckAsync();
            Assert.True(retry.IsRequired);
            Assert.True(retry.IsUpdateAvailable);
            Assert.False(retry.PendingRestart);
            int prompts = 0;
            await repair.InstallAsync(retry, Download, fingerprint =>
            {
                prompts++;
                Assert.Equal(Fingerprint(_publisher), fingerprint, ignoreCase: true);
                return false;
            });
            Assert.Equal(1, prompts);
            Assert.Equal(0, _launches);
            Assert.Equal(UpdateStatus.UpdateAvailable, _state.Status);
            Assert.True(_state.Offer.IsRequired);
            Assert.Equal(new Uri(_manifest).AbsoluteUri, _registration);

            _installer = path =>
            {
                Assert.NotEqual(_manifest, path);
                Assert.Equal(_nextManifest, File.ReadAllBytes(path));
                _registration = new Uri(path).AbsoluteUri;
                return Task.FromResult(0);
            };
            await repair.InstallAsync(await repair.CheckAsync(), Download, ApprovePublisher);
            Assert.Equal(1, _launches);
            Assert.Equal(3, _downloads);
            Assert.Equal(original, File.ReadAllBytes(_manifest));
            Assert.Equal(_original, File.ReadAllBytes(_manifest + ".previous"));
            Assert.Equal("old payload", File.ReadAllText(_oldDll));
            Assert.True(Directory.Exists(_destination));
            _feed = null;
            Assert.True((await Session().CheckAsync()).PendingRestart);
            Assert.True(_state.Offer.IsRequired);
            Assert.Equal(UpdateStatus.RestartRequired, _state.Status);
            Assert.Equal(1, _launches);
        }

        [Fact]
        public async Task Local_failure_before_download_does_not_blacklist_the_candidate_after_repair()
        {
            Feed(Prepare(), false, true);
            File.WriteAllBytes(_manifest, Tamper(_original));
            var session = Session();
            var offer = await session.CheckAsync();
            await Assert.ThrowsAsync<InvalidOperationException>(() => session.InstallAsync(offer, Download));
            Assert.Equal(0, _downloads);
            Assert.Equal(0, _launches);

            File.WriteAllBytes(_manifest, _original);
            var retry = await session.CheckAsync();
            Assert.True(retry.IsUpdateAvailable);
            await session.InstallAsync(retry, Download);
            Assert.Equal(UpdateStatus.RestartRequired, _state.Status);
            Assert.Equal(1, _downloads);
            Assert.Equal(0, _launches);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Background_recovery_preverifies_pinned_signer_and_waits_for_explicit_consent(bool missingRegistration)
        {
            Feed(Prepare(), true);
            if (missingRegistration) _registration = null;
            else Directory.Delete(Path.Combine(_folder, "Application Files"), true);
            var session = Session();
            Assert.True((await session.CheckAsync()).BackgroundStarted);
            await session.Transfer;
            var manual = await session.CheckAsync();
            Assert.True(manual.IsUpdateAvailable);
            Assert.False(manual.ManualStage.SignerChanged);
            Assert.Equal(1, _downloads);
            int prompts = 0;
            await session.InstallAsync(manual, Download, fingerprint =>
            {
                prompts++;
                Assert.Equal(Fingerprint(_publisher), fingerprint, ignoreCase: true);
                return false;
            });
            Assert.Equal(1, prompts);
            Assert.Equal(1, _downloads);
            Assert.Equal(0, _launches);
            Assert.Equal(UpdateStatus.UpdateAvailable, _state.Status);
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Restored_source_cannot_override_a_conflicting_mandatory_publication_offline(bool registration)
        {
            string hash = Prepare();
            Feed(hash, true);
            var session = Session();
            await session.CheckAsync();
            await session.Transfer;
            Assert.Equal(UpdateStatus.BackgroundReady, _state.Status);

            var registered = _registration;
            var dll = Path.Combine(_destination, Dll);
            if (registration) _registration = null;
            else File.Delete(dll);
            Feed(new string('a', 64), false, true);
            Assert.True((await session.CheckAsync()).IsRequired);

            _registration = registered;
            if (!registration) File.WriteAllBytes(dll, _binary);
            _feed = null;
            foreach (var retry in new[] { session, Session() })
            {
                var offline = await retry.CheckAsync();
                Assert.False(offline.PendingRestart);
                Assert.False(offline.IsUpdateAvailable);
                Assert.True(offline.IsRequired);
                Assert.True(_state.Offer.IsRequired);
                Assert.Equal(UpdateStatus.Error, _state.Status);
            }

            Feed(hash, true);
            Assert.True((await session.CheckAsync()).PendingRestart);
            Assert.False(_state.Offer.IsRequired);
            Assert.Equal(UpdateStatus.BackgroundReady, _state.Status);
            Assert.Equal(1, _downloads);
            Assert.Equal(0, _launches);
        }

        [Fact]
        public async Task Damaged_required_payload_keeps_its_restriction_in_a_new_offline_process_until_activation()
        {
            Feed(Prepare(), false, true);
            var session = Session();
            await session.InstallAsync(await session.CheckAsync(), Download);
            // A process already running Next must not erase the restriction for its older peers.
            Assert.False((await Session(Next).CheckAsync()).IsUpdateAvailable);
            File.Delete(Path.Combine(_destination, Dll));
            _feed = null;
            var other = new State();
            var offline = await Session(state: other).CheckAsync();
            Assert.True(offline.IsRequired);
            Assert.False(offline.PendingRestart);
            Assert.Equal(UpdateStatus.Error, other.Status);
            Assert.True(other.Offer.IsRequired);

            var loaded = new State();
            Assert.False((await Session(Next, loaded).CheckAsync()).IsRequired);
            Assert.Null(loaded.Offer);
        }

        [Fact]
        public async Task Installer_success_during_shutdown_is_verified_once_and_reused_by_the_next_process()
        {
            Feed(Prepare(), false, true);
            _registration = null;
            var session = Session();
            var entered = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var exit = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            _installer = path => { entered.TrySetResult(path); return exit.Task; };
            var install = session.InstallAsync(await session.CheckAsync(), Download, ApprovePublisher);
            string installed = await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(File.Exists(installed + ".installing"));
            Assert.False(File.Exists(installed + ".pending"));
            var stop = session.StopAsync();
            _registration = new Uri(installed).AbsoluteUri;
            exit.SetResult(0);
            await Task.WhenAll(install, stop);

            Assert.False(File.Exists(installed + ".installing"));
            Assert.True(File.Exists(installed + ".pending"));
            var retry = await Session().CheckAsync();
            Assert.True(retry.PendingRestart);
            Assert.True(retry.IsRequired);
            Assert.False(retry.IsUpdateAvailable);
            Assert.Equal(1, _launches);
            Assert.Equal(2, _downloads);
        }

        [Fact]
        public async Task An_unconfirmed_registered_installer_neither_announces_success_nor_offers_a_duplicate()
        {
            Feed(Prepare(), false, true);
            _registration = null;
            var first = Session();
            _installer = path => { _registration = new Uri(path).AbsoluteUri; return Task.FromResult(0); };
            await first.InstallAsync(await first.CheckAsync(), Download, ApprovePublisher);
            string source = new Uri(_registration).LocalPath;
            // Recreate the disk state after registration but before the installer reports its exit.
            File.Move(source + ".pending", source + ".installing");
            var retry = await Session().CheckAsync();
            Assert.NotNull(retry.ErrorMessage);
            Assert.True(retry.IsRequired);
            Assert.False(retry.IsUpdateAvailable);
            Assert.False(retry.PendingRestart);
            Assert.Equal(UpdateStatus.Error, _state.Status);
            Assert.Equal(1, _launches);
            Assert.Null((await Session(Next).CheckAsync()).ErrorMessage);
            Assert.Equal(UpdateStatus.UpToDate, _state.Status);
        }

        [Fact]
        public async Task Offline_start_restores_a_mandatory_publication_without_fetching_or_downloading()
        {
            Feed(Prepare(), false, true);
            Assert.True((await Session().CheckAsync()).IsRequired);
            var state = new State();
            int requests = 0;
            var session = new UpdateSession(state, new BackgroundUpdateService(), _root, Old,
                () => null, () => { requests++; return Task.FromResult(_feed); }, Download, null, _ => { });
            var offline = await session.CheckOfflineAsync();
            Assert.Equal(0, requests);
            Assert.Equal(0, _downloads);
            Assert.True(offline.IsRequired);
            Assert.False(offline.IsUpdateAvailable);
            Assert.True(state.Offer.IsRequired);
            Assert.Equal(UpdateStatus.Error, state.Status);
        }

        [Theory]
        [InlineData("digest")]
        [InlineData("mandatory")]
        [InlineData("manual")]
        public async Task A_peer_can_revoke_background_publication_during_download(string change)
        {
            var hash = Prepare();
            Feed(hash, true);
            var first = new UpdateSession(_state, new BackgroundUpdateService(Fingerprint(_publisher)),
                _root, Old, () => _registration, () => Task.FromResult(_feed), async (url, path, token) =>
                {
                    await Download(url, path, token);
                    Feed(change == "digest" ? new string('b', 64) : hash, change != "manual", change != "manual");
                    var peer = await Session(state: new State()).CheckAsync();
                    Assert.NotNull(peer.ErrorMessage);
                }, null, _ => { });
            Assert.True((await first.CheckAsync()).BackgroundStarted);
            await first.Transfer;
            Assert.Equal(UpdateStatus.Error, _state.Status);
            Assert.Equal(change != "manual", _state.Offer.IsRequired);
            Assert.False(File.Exists(_manifest + ".pending"));
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
            Assert.False(Directory.Exists(_destination));
        }

        [Theory]
        [InlineData("registration")]
        [InlineData("payload")]
        [InlineData("lock")]
        public async Task A_later_correction_cannot_revive_an_inaccessible_conflicting_receipt(string fault)
        {
            Feed(Prepare(), true);
            var first = Session();
            await first.CheckAsync();
            await first.Transfer;
            var registration = _registration;
            string dll = Path.Combine(_destination, Dll);
            if (fault == "registration") _registration = null;
            if (fault == "payload") File.Delete(dll);
            Feed(new string('b', 64), false, true);
            using (fault == "lock" ? new FileStream(Path.Combine(_root, "Updates", ".update.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None) : null)
                Assert.True((await Session().CheckAsync()).IsRequired);
            _registration = registration;
            if (fault == "payload") File.WriteAllBytes(dll, _binary);

            const string correction = "1.0.1.92";
            Feed(Package(version: correction), false, true, correction);
            var repair = Session();
            var update = await repair.CheckAsync();
            Assert.True(update.IsUpdateAvailable);
            Assert.False(update.PendingRestart);
            Assert.Equal(correction, update.NewVersion);
            await repair.InstallAsync(update, Download, _ => false);
            Assert.Equal(0, _launches);
            Assert.Equal(registration, _registration);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task A_full_withdrawal_unlocks_the_running_release_without_reviving_the_receipt_offline(bool busy)
        {
            var hash = Prepare();
            Feed(hash, false, true);
            var session = Session();
            await session.InstallAsync(await session.CheckAsync(), Download);
            Assert.True((await session.CheckAsync()).IsRequired);
            Feed(new string('a', 64), false, false, Old);
            using (busy ? new FileStream(Path.Combine(_root, "Updates", ".update.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None) : null)
            {
                var withdrawn = await session.CheckAsync();
                if (busy) Assert.Contains("before restarting", withdrawn.ErrorMessage);
                else Assert.Null(withdrawn.ErrorMessage);
                Assert.False(withdrawn.IsRequired);
                Assert.False(withdrawn.PendingRestart);
                Assert.Equal(busy ? UpdateStatus.Error : UpdateStatus.UpToDate, _state.Status);
            }
            var cold = new State();
            var offline = await Session(state: cold).CheckOfflineAsync();
            Assert.False(offline.PendingRestart);
            Assert.False(offline.IsRequired);
            Assert.Null(cold.Offer);
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
            Assert.False(File.Exists(_manifest + ".pending"));
            Assert.Equal(_original, File.ReadAllBytes(_manifest + ".previous"));
            Feed(hash, false, true);
            var republished = await session.CheckAsync();
            Assert.False(republished.PendingRestart);
            Assert.True(republished.IsUpdateAvailable);
            Assert.True(republished.IsRequired);
            Assert.Equal(1, _downloads);
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public async Task An_open_peer_observes_a_cached_withdrawal_without_claiming_a_live_check(bool prepared, bool offlineOnly)
        {
            var hash = Prepare();
            Feed(hash, false, true);
            var first = Session();
            var update = await first.CheckAsync();
            if (prepared) await first.InstallAsync(update, Download);
            Assert.True(_state.Offer.IsRequired);
            Feed(new string('a', 64), false, false, Old);
            Assert.False((await Session(state: new State()).CheckAsync()).IsRequired);
            _feed = null;
            var local = await (offlineOnly ? first.CheckOfflineAsync() : first.CheckAsync());
            Assert.False(local.IsRequired);
            Assert.False(local.PendingRestart);
            Assert.False(local.IsUpdateAvailable);
            Assert.Equal(offlineOnly, local.ErrorMessage == null);
            Assert.Equal(UpdateStatus.RequirementWithdrawn, _state.Status);
            Feed(hash, false, true);
            var back = await first.CheckAsync();
            Assert.True(back.IsRequired);
            Assert.False(back.PendingRestart);
            Assert.True(back.IsUpdateAvailable);
            Assert.Equal(prepared ? 1 : 0, _downloads);
        }

        [Fact]
        public async Task Withdrawing_a_newer_mandate_also_unlocks_the_earlier_prepared_update_offline()
        {
            Feed(Prepare(), true);
            var first = Session();
            await first.CheckAsync();
            await first.Transfer;
            const string later = "1.0.1.92";
            var hash = Package(version: later);
            Feed(hash, false, true, later);
            Assert.True((await first.CheckAsync()).IsRequired);
            Feed(hash, true, false, later);
            var withdrawn = await first.CheckAsync();
            Assert.True(withdrawn.PendingRestart);
            Assert.False(withdrawn.IsRequired);
            Assert.False(_state.Offer.IsRequired);
            var cold = await Session().CheckOfflineAsync();
            Assert.True(cold.PendingRestart);
            Assert.False(cold.IsRequired);
            Assert.Equal(1, _downloads);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Host_loss_prevents_a_duplicate_and_recovery_waits_for_exit_and_consent(bool registered)
        {
            Feed(Prepare(), false, true);
            _registration = null;
            _installer = path =>
            {
                if (registered) _registration = new Uri(path).AbsoluteUri;
                throw new IOException("Host lost");
            };
            var first = Session();
            var offer = await first.CheckAsync();
            await Assert.ThrowsAsync<IOException>(() => first.InstallAsync(offer, Download, ApprovePublisher));
            var retry = await Session().CheckAsync();
            Assert.False(retry.IsUpdateAvailable);
            Assert.False(retry.PendingRestart);
            Assert.NotNull(retry.ErrorMessage);
            await Assert.ThrowsAsync<IOException>(() => Session().InstallAsync(offer, Download, ApprovePublisher));

            const string correction = "1.0.1.92";
            Feed(Package(version: correction), false, true, correction);
            var service = new BackgroundUpdateService(Fingerprint(_publisher)) { InstallerRunning = () => true };
            var busy = new UpdateSession(_state, service, _root, Old, () => _registration,
                () => Task.FromResult(_feed), Download, null, _ => { });
            Assert.False((await busy.CheckAsync()).IsUpdateAvailable);
            var recovery = Session();
            var next = await recovery.CheckAsync();
            Assert.True(next.IsUpdateAvailable);
            Assert.Equal(correction, next.NewVersion);
            await recovery.InstallAsync(next, Download, _ => false);
            Assert.Equal(1, _launches);
            _installer = path => { _registration = new Uri(path).AbsoluteUri; return Task.FromResult(0); };
            await recovery.InstallAsync(await recovery.CheckAsync(), Download, ApprovePublisher);
            Assert.Equal(2, _launches);
            Assert.True((await Session().CheckAsync()).PendingRestart);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Withdrawing_the_offer_during_consent_invalidates_the_old_click(bool required)
        {
            var hash = Prepare();
            Feed(hash, false, required);
            var check = Session();
            var stale = await check.CheckAsync();
            Feed(hash, false, false, Old);
            Assert.False((await Session().CheckAsync()).IsUpdateAvailable);
            Assert.Equal(UpdateStatus.UpToDate, _state.Status);
            await check.InstallAsync(stale, Download);
            Assert.Equal(UpdateStatus.UpToDate, _state.Status);
            Assert.Equal(0, _downloads);
            Assert.Equal(0, _launches);
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
        }

        [Fact]
        public async Task Failure_to_launch_the_installer_does_not_leave_a_false_in_progress_marker()
        {
            Feed(Prepare(), false, true);
            _registration = null;
            _installer = _ => throw new BackgroundUpdateService.InstallerNotStartedException(new FileNotFoundException());
            var first = Session();
            var offer = await first.CheckAsync();
            await Assert.ThrowsAsync<BackgroundUpdateService.InstallerNotStartedException>(
                () => first.InstallAsync(offer, Download, ApprovePublisher));
            Assert.False(File.Exists(Path.Combine(_root, "Updates", ".installing")));
            Assert.True((await Session().CheckAsync()).IsUpdateAvailable);
        }

        [Theory]
        [InlineData(App)]
        [InlineData(Dll)]
        public async Task Partial_installed_payload_loss_requires_a_fresh_manual_source(string missing)
        {
            File.Delete(Path.Combine(Path.GetDirectoryName(_oldDll), missing));
            Feed(Prepare(), true);
            var session = Session();
            Assert.True((await session.CheckAsync()).BackgroundStarted);
            await session.Transfer;
            Assert.Equal(UpdateStatus.UpdateAvailable, _state.Status);
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
            Assert.False(File.Exists(_manifest + ".pending"));
            var offer = await session.CheckAsync();
            Assert.Equal(Fingerprint(_publisher), offer.ManualPublisher, ignoreCase: true);
            await session.InstallAsync(offer, Download, _ => false);
            Assert.Equal(0, _launches);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task An_old_version_after_a_fresh_start_can_repair_activation_only_by_manual_approval(bool republished)
        {
            var hash = Prepare();
            Feed(hash, false, true);
            var session = Session();
            await session.InstallAsync(await session.CheckAsync(), Download);
            Assert.True((await Session().CheckAsync()).PendingRestart);
            var staged = File.ReadAllBytes(_manifest);
            var stagedAt = File.GetLastWriteTimeUtc(_manifest + ".pending");
            if (republished)
            {
                Feed(new string('b', 64), false, true);
                Assert.NotNull((await session.CheckAsync()).ErrorMessage);
                Feed(hash, false, true);
                Assert.Equal(stagedAt, File.GetLastWriteTimeUtc(_manifest + ".pending"));
            }
            var service = new BackgroundUpdateService(Fingerprint(_publisher))
            {
                HostStartedUtc = stagedAt.AddSeconds(1)
            };
            var reopened = new UpdateSession(_state, service, _root, Old, () => _registration,
                () => Task.FromResult(_feed), Download, path =>
                {
                    _launches++;
                    _registration = new Uri(path).AbsoluteUri;
                    return Task.FromResult(0);
                }, _ => { });
            var repair = await reopened.CheckAsync();
            Assert.False(repair.PendingRestart);
            Assert.True(repair.IsUpdateAvailable);
            Assert.True(repair.IsRequired);
            await reopened.InstallAsync(repair, Download, _ => false);
            Assert.Equal(0, _launches);
            await reopened.InstallAsync(await reopened.CheckAsync(), Download, ApprovePublisher);
            Assert.Equal(1, _launches);
            Assert.NotEqual(new Uri(_manifest).AbsoluteUri, _registration);
            Assert.Equal(staged, File.ReadAllBytes(_manifest));
            Assert.Equal(_original, File.ReadAllBytes(_manifest + ".previous"));
            Assert.True((await Session().CheckAsync()).PendingRestart);
            Assert.False((await Session(Next).CheckAsync()).IsUpdateAvailable);
        }

        [Fact]
        public async Task New_digest_during_publisher_confirmation_revokes_the_previous_approval()
        {
            Feed(Prepare(), false);
            _registration = null;
            var session = Session();
            var offer = await session.CheckAsync();
            await Assert.ThrowsAsync<BackgroundUpdateService.PublicationChangedException>(() =>
                session.InstallAsync(offer, Download, publisher =>
                {
                    BackgroundUpdateService.RecordPublication(_root,
                        new UpdateAvailability(Next, offer.DownloadUrl, null, new string('b', 64), true), true);
                    return ApprovePublisher(publisher);
                }));
            Assert.True(_state.Offer.IsRequired);
            Assert.Equal(0, _launches);
            Assert.Equal(1, _downloads);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task A_legacy_full_zip_install_can_keep_only_a_matching_nested_deployment(bool matching)
        {
            string nested = Path.Combine(Path.GetDirectoryName(_oldDll), Manifest);
            var contents = matching ? _original : Tamper(_original);
            File.WriteAllBytes(nested, contents);
            Feed(Prepare(), true);
            var session = Session();
            await session.CheckAsync();
            await session.Transfer;
            Assert.Equal(matching ? UpdateStatus.BackgroundReady : UpdateStatus.UpdateAvailable, _state.Status);
            Assert.Equal(matching ? _nextManifest : _original, File.ReadAllBytes(_manifest));
            Assert.Equal(contents, File.ReadAllBytes(nested));
            Assert.Equal(0, _launches);
        }

        private bool ApprovePublisher(string fingerprint)
        {
            Assert.Equal(Fingerprint(_publisher), fingerprint, ignoreCase: true);
            return true;
        }

        private static byte[] Tamper(byte[] xml) =>
            Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(xml).Replace("<assembly ", "<assembly changed='yes' "));

        private static string Fingerprint(X509Certificate2 cert) => Convert.ToHexString(SHA256.HashData(cert.RawData));

        private static string Digest(byte[] bytes) =>
            $"<hash><ds:DigestMethod Algorithm='{SignedXml.XmlDsigSHA256Url}'/>" +
            $"<ds:DigestValue>{Convert.ToBase64String(SHA256.HashData(bytes))}</ds:DigestValue></hash>";

        private static X509Certificate2 Certificate()
        {
            using var key = RSA.Create(2048);
            return Issue(key, -1, 1);
        }

        private static X509Certificate2 Issue(RSA key, int start, int end)
        {
            var request = new CertificateRequest("CN=Test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(start), DateTimeOffset.UtcNow.AddDays(end));
        }

        private static byte[] Sign(X509Certificate2 cert, string name, string version, string body)
        {
            var xml = new XmlDocument { PreserveWhitespace = true };
            xml.LoadXml($"<assembly xmlns='urn:schemas-microsoft-com:asm.v2' xmlns:ds='{SignedXml.XmlDsigNamespaceUrl}'>" +
                $"<assemblyIdentity xmlns='urn:schemas-microsoft-com:asm.v1' name='{name}' version='{version}'/>{body}</assembly>");
            using var key = cert.GetRSAPrivateKey();
            var signed = new SignedXml(xml) { SigningKey = key };
            signed.SignedInfo.CanonicalizationMethod = SignedXml.XmlDsigExcC14NTransformUrl;
            signed.SignedInfo.SignatureMethod = SignedXml.XmlDsigRSASHA256Url;
            var reference = new Reference("") { DigestMethod = SignedXml.XmlDsigSHA256Url };
            reference.AddTransform(new XmlDsigEnvelopedSignatureTransform());
            reference.AddTransform(new XmlDsigExcC14NTransform());
            signed.AddReference(reference);
            signed.KeyInfo.AddClause(new KeyInfoX509Data(cert));
            signed.ComputeSignature();
            xml.DocumentElement.AppendChild(xml.ImportNode(signed.GetXml(), true));
            return Encoding.UTF8.GetBytes(xml.OuterXml);
        }

        public void Dispose()
        {
            _publisher.Dispose();
            Directory.Delete(_root, true);
        }
    }
}
