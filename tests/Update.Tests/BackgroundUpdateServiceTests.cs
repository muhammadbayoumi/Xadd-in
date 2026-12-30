using System;
using System.IO;
using System.IO.Compression;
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
    public sealed class BackgroundUpdateServiceTests : IDisposable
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
            _original = Sign(_publisher, Manifest, Old, "");
            File.WriteAllBytes(_manifest, _original);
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
            using var held = new FileStream(Path.Combine(_folder, ".stage.lock"),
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

            var registered = Sign(renewed, Manifest, Old, "");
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
            var original = Sign(expired, Manifest, Old, "");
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

        public enum Fault { None, ZipHash, TamperedSignature, TamperedDeployment, PayloadDigest, ZipPath, Cancel, Exe, ExtraFile, ChangedRegistration }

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

        private async Task<BackgroundStageResult> Stage(Fault fault = Fault.None,
            X509Certificate2 signer = null, X509Certificate2 appSigner = null, X509Certificate2 pinned = null,
            bool unregistered = false)
        {
            signer ??= _publisher;
            var app = Sign(appSigner ?? signer, "mbiXaddin.dll", Next,
                $"<dependency><dependentAssembly codebase='mbiXaddin.dll'>{Digest(_binary)}</dependentAssembly></dependency>");
            if (fault == Fault.TamperedSignature) app = Tamper(app);

            _nextManifest = Sign(signer, Manifest, Next,
                $@"<dependency><dependentAssembly codebase='Application Files\{Payload}\{App}'>{Digest(app)}</dependentAssembly></dependency>");
            if (fault == Fault.TamperedDeployment) _nextManifest = Tamper(_nextManifest);
            var prefix = $"{Next}/Application Files/{Payload}/";
            using var data = new MemoryStream();
            using (var zip = new ZipArchive(data, ZipArchiveMode.Create, leaveOpen: true))
            {
                void Add(string name, byte[] bytes)
                {
                    using var entry = zip.CreateEntry(name).Open();
                    entry.Write(bytes);
                }
                Add($"{Next}/{Manifest}", _nextManifest);
                Add(prefix + App, app);
                Add(prefix + Dll, fault == Fault.PayloadDigest ? new byte[] { 1 } : _binary);
                if (fault == Fault.Exe) Add(prefix + "other.exe.deploy", _binary);
                if (fault == Fault.ExtraFile) Add(prefix + "other.dll.deploy", _binary);
                if (fault == Fault.ZipPath) Add(prefix + "../escape.deploy", _binary);
            }

            _package = data.ToArray();
            var hash = fault == Fault.ZipHash ? new string('0', 64) : Convert.ToHexString(SHA256.HashData(_package));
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
