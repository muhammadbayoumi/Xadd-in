using mbiXaddin.Core;
using mbiXaddin.Core.Updates;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace mbiXaddin.Infrastructure.Update
{
    // Only verified incoming packages have a manual route. A missing local
    // subscription alone tells us nothing about the incoming signature.
    internal sealed class BackgroundStageResult
    {
        internal static readonly BackgroundStageResult Ready = new BackgroundStageResult(null, false);
        internal string ManualPublisher { get; }
        internal bool RequiresManualInstall => ManualPublisher != null;
        internal bool SignerChanged { get; }

        private BackgroundStageResult(string publisher, bool signerChanged)
        {
            ManualPublisher = publisher;
            SignerChanged = signerChanged;
        }

        internal static BackgroundStageResult Manual(string publisher, bool signerChanged)
            => new BackgroundStageResult(publisher ?? throw new ArgumentNullException(nameof(publisher)), signerChanged);
    }

    // Publish locally to the *existing* ClickOnce subscription. VSTO owns activation at
    // the next Excel start. Never edit signed XML, the ClickOnce cache or trust records.
    internal sealed class BackgroundUpdateService
    {
        // SHA-256 of the DER signing certificate in the shipped .vsto (1.0.1.90).
        // A signer rotation requires an interactive release. Never take a pin from JSON.
        internal const string Publisher = "3158c6ea900bfb1f9633f284e3c4ad87a9a95817bfe2730aac42b973b192d0d2";
        private const string Manifest = Identity.StorageKey + ".vsto";
        private const string AppManifest = Identity.StorageKey + ".dll.manifest";
        private const string Files = "Application Files";
        private static readonly XNamespace V1 = "urn:schemas-microsoft-com:asm.v1";
        private static readonly XNamespace V2 = "urn:schemas-microsoft-com:asm.v2";
        private static readonly XNamespace Ds = SignedXml.XmlDsigNamespaceUrl;
        // VSTO uses the original xmldsig namespace for SHA-256. SignedXml knows
        // the newer URIs, so register the VSTO aliases where the runtime hasn't.
        private const string ClickOnceDigest = SignedXml.XmlDsigNamespaceUrl + "sha256";
        private const string ClickOnceSignature = SignedXml.XmlDsigNamespaceUrl + "rsa-sha256";
        private readonly string _publisher;

        static BackgroundUpdateService()
        {
            if (CryptoConfig.CreateFromName(ClickOnceSignature) == null)
                CryptoConfig.AddAlgorithm(typeof(ClickOnceRsaSha256), ClickOnceSignature);
            if (CryptoConfig.CreateFromName(ClickOnceDigest) == null)
                // CryptoConfig needs a public parameterless type, not a factory.
#pragma warning disable SYSLIB0021
                CryptoConfig.AddAlgorithm(typeof(SHA256Managed), ClickOnceDigest);
#pragma warning restore SYSLIB0021
        }

        private static bool IsSha256(string method)
            => method == ClickOnceDigest || method == SignedXml.XmlDsigSHA256Url;


        internal BackgroundUpdateService(string publisher = Publisher) { _publisher = publisher; }

        // Only the layout owned by ExecuteFullInstallAsync. In particular a developer
        // checkout, arbitrary Downloads folder, network share or |vstolocal is off limits.
        internal static string ResolveManifest(string localRoot, string registered)
        {
            if (string.IsNullOrEmpty(registered) || registered.Contains("|") ||
                !Uri.TryCreate(registered, UriKind.Absolute, out var uri) || !uri.IsFile ||
                uri.IsUnc || uri.Host.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
                return null;

            string root = Path.GetFullPath(Path.Combine(localRoot, "Updates"));
            string path = Path.GetFullPath(uri.LocalPath);
            string prefix = root + Path.DirectorySeparatorChar;
            if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
            string[] parts = path.Substring(prefix.Length).Split(Path.DirectorySeparatorChar);
            if (parts.Length != 3 || parts[0].Length != 8 || !parts[0].All(Uri.IsHexDigit) ||
                !Version.TryParse(parts[1], out var initial) || initial.ToString() != parts[1] ||
                parts[2] != Manifest || !File.Exists(path)) return null;

            string current = root;
            RequireDirectory(root);
            foreach (string part in parts.Take(2))
            {
                current = Path.Combine(current, part);
                RequireDirectory(current);
            }
            RequireDirectory(Path.Combine(current, Files));
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return null;
            return path;
        }

        private static void RequireDirectory(string path)
        {
            if (!Directory.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Expected a local ClickOnce directory.");
        }

        // Local registration and the old manifest can be lost when moving between
        // machines. Neither can authorize a switch then. Never apply these catches
        // to a downloaded package, a competing installer or a different version.
        private static string FindLocalManifest(string localRoot, string registered)
        {
            try { return ResolveManifest(localRoot, registered); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is ArgumentException || ex is NotSupportedException)
            {
                return null;
            }
        }

        private static string ReadLocalPublisher(string manifest, string runningVersion)
        {
            if (manifest == null) return null;
            try
            {
                VerifyManifest(manifest, Manifest, runningVersion, out string publisher, installedCopy: true);
                return publisher;
            }
            catch (Exception ex) when (ex is CryptographicException || ex is XmlException ||
                                       ex is FormatException || ex is InvalidOperationException ||
                                       ex is FileNotFoundException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }

        internal async Task<BackgroundStageResult> StageAsync(string localRoot, Func<string> registration, string runningVersion,
            string version, string sha256, Func<string, Task> download, CancellationToken token)
        {
            if (UpdatePolicy.Decide(runningVersion, version, false).Kind != UpdateDecisionKind.UpdateAvailable)
                throw new InvalidDataException("Background staging requires a newer version.");
            token.ThrowIfCancellationRequested();
            string registered = registration();
            string manifest = FindLocalManifest(localRoot, registered);
            // Without a managed source use an isolated folder for verification
            // only. Never extract beside an arbitrary registered URL.
            string root = manifest == null ? Path.GetTempPath() : Path.GetDirectoryName(manifest);
            string work = Path.Combine(root, ".stage-" + Guid.NewGuid().ToString("N"));
            string zip = Path.Combine(work, "package.zip");
            string name = Identity.StorageKey + "_" + version.Replace('.', '_');
            string payload = Path.Combine(work, Files, name);
            string destination = Path.Combine(root, Files, name);

            // An exclusive handle also serializes two Excel processes. The file is
            // released by the OS on a crash. Never overwrite an already staged release.
            using (manifest == null ? null : new FileStream(Path.Combine(root, ".stage.lock"), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose))
            {
                token.ThrowIfCancellationRequested();
                // A previously installed signer can have expired. Authenticate the old
                // document for comparison only. The incoming signer must be valid today.
                string installed = ReadLocalPublisher(manifest, runningVersion);
                if (manifest != null && Directory.Exists(destination))
                    throw new IOException("Version directory already exists.");
                Directory.CreateDirectory(work);
                try
                {
                    await download(zip).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    string publisher = VerifyAndExtract(zip, work, version, sha256, token);
                    string next = Path.Combine(work, Manifest);

                    // Last operation is an atomic switch of the original URL. Excel
                    // always sees either the intact old release or a complete new one.
                    token.ThrowIfCancellationRequested();
                    if (registered != registration() || manifest != FindLocalManifest(localRoot, registered))
                        throw new IOException("Subscription changed during download.");
                    if (installed != ReadLocalPublisher(manifest, runningVersion))
                        throw new IOException("Installed publisher changed during download.");
                    token.ThrowIfCancellationRequested();
                    bool changed = !HashVerification.Matches(_publisher, publisher) ||
                                   (installed != null && !HashVerification.Matches(installed, publisher));
                    if (installed == null || changed)
                        return BackgroundStageResult.Manual(publisher, changed);

                    Directory.Move(payload, destination);
                    try
                    {
                        File.Replace(next, manifest, manifest + ".previous");
                        return BackgroundStageResult.Ready;
                    }
                    catch
                    {
                        Directory.Move(destination, payload);
                        throw;
                    }
                }
                finally
                {
                    // A locked temp file cannot turn a committed switch into a failure.
                    try { Directory.Delete(work, true); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        // On the user's explicit approval, the manual installer downloads the ZIP
        // again. Check those bytes and the selected signer before touching the old install.
        internal static string PrepareManualInstall(string zip, string root, string version, string sha256, string approvedPublisher)
        {
            var publisher = VerifyAndExtract(zip, root, version, sha256, CancellationToken.None);
            if (!HashVerification.Matches(approvedPublisher, publisher))
                throw new CryptographicException("The signing certificate changed after confirmation.");
            return Path.Combine(root, Manifest);
        }

        private static string VerifyAndExtract(string zip, string work, string version, string sha256, CancellationToken token)
        {
            string name = Identity.StorageKey + "_" + version.Replace('.', '_');
            string payload = Path.Combine(work, Files, name);
            using (var input = File.OpenRead(zip))
            {
                if (!HashVerification.Matches(sha256, HashUtility.Sha256Hex(input)))
                    throw new CryptographicException("Background package SHA-256 mismatch.");
                input.Position = 0;
                using (var archive = new ZipArchive(input, ZipArchiveMode.Read))
                    Extract(archive, work, version, name, token);
            }

            string next = Path.Combine(work, Manifest);
            XElement deployment = VerifyManifest(next, Manifest, version, out string publisher);
            XElement app = deployment.Elements(V2 + "dependency").Elements(V2 + "dependentAssembly").Single();
            if ((string)app.Attribute("codebase") != Files + "\\" + name + "\\" + AppManifest ||
                deployment.Descendants(V2 + "deploymentProvider").Any())
                throw new InvalidDataException("Unexpected ClickOnce application location.");

            string appPath = Path.Combine(payload, AppManifest);
            VerifyDigest(app, appPath);
            XElement application = VerifyManifest(appPath, Identity.StorageKey + ".dll", version, out string appPublisher);
            if (!HashVerification.Matches(publisher, appPublisher))
                throw new CryptographicException("ClickOnce manifests have different signers.");
            var assemblies = application.Elements(V2 + "dependency").Elements(V2 + "dependentAssembly")
                .Where(a => a.Attribute("codebase") != null);
            var files = assemblies.Concat(application.Elements(V2 + "file")).ToList();
            if (files.Count + 1 != Directory.GetFiles(payload, "*", SearchOption.AllDirectories).Length)
                throw new InvalidDataException("Unexpected files in the ClickOnce payload.");
            foreach (var file in files)
            {
                token.ThrowIfCancellationRequested();
                string relative = (string)(file.Attribute("codebase") ?? file.Attribute("name"));
                VerifyDigest(file, Inside(payload, relative + ".deploy"));
            }
            return publisher;
        }

        private static string Inside(string root, string relative)
        {
            string normalized = relative.Replace('\\', '/');
            if (normalized.Contains(":") || normalized.Split('/').Any(p => p == "" || p == "." || p == "..") ||
                !SafeZipPath.IsWithinTarget(root, normalized, out string full))
                throw new InvalidDataException("Invalid package path.");
            return full;
        }

        private static void Extract(ZipArchive zip, string work, string version, string name, CancellationToken token)
        {
            string prefix = version + "/" + Files + "/" + name + "/";
            long remaining = 256L * 1024 * 1024;
            foreach (var entry in zip.Entries)
            {
                token.ThrowIfCancellationRequested();
                string path = entry.FullName.Replace('\\', '/');
                if (path.EndsWith("/", StringComparison.Ordinal)) continue;
                if ((remaining -= entry.Length) < 0) throw new InvalidDataException("Package is too large.");
                string target;
                if (path == version + "/" + Manifest)
                    target = Path.Combine(work, Manifest);
                else if (path.StartsWith(prefix, StringComparison.Ordinal))
                {
                    string relative = path.Substring(prefix.Length);
                    // The ZIP also carries a duplicate .vsto in the payload. Only
                    // the root deployment manifest is used for activation.
                    if (relative == Manifest) continue;
                    if (relative.EndsWith(".exe.deploy", StringComparison.OrdinalIgnoreCase) ||
                        (relative != AppManifest && !relative.EndsWith(".deploy", StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidDataException("Unexpected ClickOnce file.");
                    target = Inside(Path.Combine(work, Files, name), relative);
                }
                else throw new InvalidDataException("Unexpected package layout.");
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                entry.ExtractToFile(target);
            }
        }

        private static void VerifyDigest(XElement file, string path)
        {
            XElement hash = file.Elements(V2 + "hash").Single();
            if (!IsSha256((string)hash.Element(Ds + "DigestMethod")?.Attribute("Algorithm")))
                throw new CryptographicException("Expected a SHA-256 file digest.");
            string expected = BitConverter.ToString(Convert.FromBase64String(hash.Element(Ds + "DigestValue").Value)).Replace("-", "");
            using (var input = File.OpenRead(path))
                if (!HashVerification.Matches(expected, HashUtility.Sha256Hex(input)))
                    throw new CryptographicException("ClickOnce file digest mismatch.");
        }

        private static XElement VerifyManifest(string path, string name, string version,
            out string publisher, bool installedCopy = false)
        {
            var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
            using (var reader = XmlReader.Create(path, new XmlReaderSettings
                { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 2097152 }))
                document.Load(reader);

            XmlElement signature = document.DocumentElement["Signature", SignedXml.XmlDsigNamespaceUrl];
            if (signature == null) throw new CryptographicException("Missing ClickOnce signature.");
            var signed = new SignedXml(document) { Resolver = null };
            signed.LoadXml(signature);
            var references = signed.SignedInfo.References;
            var reference = references.Count == 1 ? (Reference)references[0] : null;
            string method = signed.SignedInfo.SignatureMethod;
            if (reference == null || reference.Uri != "" || !IsSha256(reference.DigestMethod) ||
                reference.TransformChain.Count != 2 ||
                reference.TransformChain[0].Algorithm != SignedXml.XmlDsigEnvelopedSignatureTransformUrl ||
                reference.TransformChain[1].Algorithm != SignedXml.XmlDsigExcC14NTransformUrl ||
                (method != ClickOnceSignature && method != SignedXml.XmlDsigRSASHA256Url))
                throw new CryptographicException("Expected a signed ClickOnce document.");

            var certificate = signature.GetElementsByTagName("X509Certificate", SignedXml.XmlDsigNamespaceUrl)[0];
            if (certificate == null) throw new CryptographicException("Missing publisher certificate.");
            using (var cert = new X509Certificate2(Convert.FromBase64String(certificate.InnerText)))
            {
                // CheckSignature(..., true) authenticates the signed XML, not publisher trust.
                // Only a match with the local pin and installed certificate permits a silent switch.
                if (!signed.CheckSignature(cert, true))
                    throw new CryptographicException("Invalid ClickOnce signature.");
                var now = DateTime.Now;
                if (now < cert.NotBefore || (!installedCopy && now > cert.NotAfter))
                    throw new CryptographicException("ClickOnce signing certificate is outside its validity period.");
                publisher = HashUtility.Sha256Hex(cert.RawData);
            }
            var root = XElement.Parse(document.DocumentElement.OuterXml);
            var identity = root.Elements(V1 + "assemblyIdentity").Single();
            if ((string)identity.Attribute("name") != name || (string)identity.Attribute("version") != version)
                throw new InvalidDataException("ClickOnce identity does not match the expected release.");
            return root;
        }
    }

    // CryptoConfig requires a public type. All cryptography is provided by .NET.
    public sealed class ClickOnceRsaSha256 : SignatureDescription
    {
        public ClickOnceRsaSha256()
        {
            KeyAlgorithm = typeof(RSA).AssemblyQualifiedName;
            DigestAlgorithm = "SHA256";
        }

        public override HashAlgorithm CreateDigest() => SHA256.Create();

        public override AsymmetricSignatureDeformatter CreateDeformatter(AsymmetricAlgorithm key)
        {
            var verifier = new RSAPKCS1SignatureDeformatter(key);
            verifier.SetHashAlgorithm(DigestAlgorithm);
            return verifier;
        }
    }
}
