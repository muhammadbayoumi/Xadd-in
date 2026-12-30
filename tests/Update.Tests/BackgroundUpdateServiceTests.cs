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
        private byte[] _nextManifest;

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
            await Stage();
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

        public enum Fault { None, ZipHash, OtherPublisher, TamperedSignature, PayloadDigest, ZipPath, Cancel, Exe, ExtraFile, ChangedRegistration }

        [Theory]
        [InlineData(Fault.ZipHash, typeof(CryptographicException))]
        [InlineData(Fault.OtherPublisher, typeof(CryptographicException))]
        [InlineData(Fault.TamperedSignature, typeof(CryptographicException))]
        [InlineData(Fault.PayloadDigest, typeof(CryptographicException))]
        [InlineData(Fault.ZipPath, typeof(InvalidDataException))]
        [InlineData(Fault.Cancel, typeof(OperationCanceledException))]
        [InlineData(Fault.Exe, typeof(InvalidDataException))]
        [InlineData(Fault.ExtraFile, typeof(InvalidDataException))]
        [InlineData(Fault.ChangedRegistration, typeof(IOException))]
        public async Task Failed_stage_leaves_original_subscription_untouched(Fault fault, Type expected)
        {
            await Assert.ThrowsAsync(expected, () => Stage(fault));
            Assert.Equal(_original, File.ReadAllBytes(_manifest));
            Assert.Equal("old payload", File.ReadAllText(_oldDll));
            Assert.False(File.Exists(_manifest + ".previous"));
            Assert.False(Directory.Exists(_destination));
            Assert.Empty(Directory.GetDirectories(_folder, ".stage-*"));
        }

        private async Task Stage(Fault fault = Fault.None)
        {
            using var other = fault == Fault.OtherPublisher ? Certificate() : null;
            var signer = other ?? _publisher;
            var app = Sign(signer, "mbiXaddin.dll", Next,
                $"<dependency><dependentAssembly codebase='mbiXaddin.dll'>{Digest(_binary)}</dependentAssembly></dependency>");
            if (fault == Fault.TamperedSignature)
                app = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(app).Replace("<assembly ", "<assembly changed='yes' "));

            _nextManifest = Sign(signer, Manifest, Next,
                $@"<dependency><dependentAssembly codebase='Application Files\{Payload}\{App}'>{Digest(app)}</dependentAssembly></dependency>");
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

            var package = data.ToArray();
            var hash = fault == Fault.ZipHash ? new string('0', 64) : Convert.ToHexString(SHA256.HashData(package));
            var service = new BackgroundUpdateService(Convert.ToHexString(SHA256.HashData(_publisher.RawData)));
            using var cancel = new CancellationTokenSource();
            var registered = new Uri(_manifest).AbsoluteUri;
            await service.StageAsync(_root, () => registered, Old, Next, hash, path =>
            {
                File.WriteAllBytes(path, package);
                if (fault == Fault.Cancel) cancel.Cancel();
                if (fault == Fault.ChangedRegistration) registered = null;
                return Task.CompletedTask;
            }, cancel.Token);
        }

        private static string Digest(byte[] bytes) =>
            $"<hash><ds:DigestMethod Algorithm='{SignedXml.XmlDsigSHA256Url}'/>" +
            $"<ds:DigestValue>{Convert.ToBase64String(SHA256.HashData(bytes))}</ds:DigestValue></hash>";

        private static X509Certificate2 Certificate()
        {
            using var key = RSA.Create(2048);
            var request = new CertificateRequest("CN=Test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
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
