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

    // Both update routes share this verifier and publisher. VSTO owns activation at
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

        // Only the layout owned by this updater. In particular a developer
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

        // The source stays in place until ClickOnce actually loads the replacement. A receipt
        // identifies the downloaded archive, never authorizes it. Recheck the signed files on disk
        // on every reconnect, including checks from another Excel process.
        internal sealed class PendingUpdate
        {
            internal string Version { get; }
            internal string Sha256 { get; }
            internal bool Manual { get; }
            internal string ManifestHash { get; }
            internal bool Required { get; }
            internal bool Conflict { get; }

            internal bool CanRecoverWith(string version)
                => Conflict && UpdatePolicy.Decide(Version, version, false).Kind == UpdateDecisionKind.UpdateAvailable;

            internal PendingUpdate(string version, string sha256, bool manual, string manifestHash, bool required, bool conflict)
            {
                Version = version;
                Sha256 = sha256;
                Manual = manual;
                ManifestHash = manifestHash;
                Required = required;
                Conflict = conflict;
            }
        }

        private static FileStream LockUpdates(string localRoot)
        {
            string updates = Path.Combine(localRoot, "Updates");
            Directory.CreateDirectory(updates);
            RequireDirectory(updates);
            return new FileStream(Path.Combine(updates, ".update.lock"), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        }

        // Keep the last server decision independently of the registered deployment. This
        // file can restrict offline use, but cannot authorize a download or installation.
        // A competing process may hold .update.lock while a newer decision arrives.
        internal static void RecordPublication(string localRoot, UpdateAvailability published, bool manual)
        {
            string folder = Path.Combine(localRoot, "Updates");
            Directory.CreateDirectory(folder);
            RequireDirectory(folder);
            string path = Path.Combine(folder, ".publication");
            // A second process that has loaded the new version may still have older
            // peers. Each reader compares the recorded offer with its own running version.
            bool valid = BackgroundUpdatePolicy.IsValidPackage(published.Version, published.DownloadUrl, published.Sha256);
            WriteAtomic(path, new[] { new Version(published.Version).ToString(), valid ? published.Sha256 : "",
                published.IsRequired.ToString(), manual.ToString() });
        }

        internal static UpdateAvailability OfflinePolicy(string localRoot, string runningVersion, out bool manual)
        {
            manual = false;
            string folder = Path.Combine(localRoot, "Updates");
            string path = Path.Combine(folder, ".publication");
            if (!File.Exists(path)) return null;
            RequireDirectory(folder);
            string[] fields = File.ReadAllLines(path);
            if (fields.Length != 4 || !Version.TryParse(fields[0], out _) ||
                !bool.TryParse(fields[2], out bool required) || !bool.TryParse(fields[3], out manual))
                throw new InvalidDataException("Reconnect to verify the last update policy.");
            if (UpdatePolicy.Decide(runningVersion, fields[0], required).Kind != UpdateDecisionKind.UpdateAvailable)
                return null;
            return new UpdateAvailability(fields[0], null, null, fields[1], required);
        }

        internal PendingUpdate ReadPending(string localRoot, Func<string> registration, string runningVersion,
            UpdateAvailability published, CancellationToken token)
        {
            using (LockUpdates(localRoot))
            {
                string path = FindLocalManifest(localRoot, registration());
                var pending = ReadLocalReceipt(path, runningVersion, token, out _);
                if (pending == null) return null;
                if (path != FindLocalManifest(localRoot, registration()))
                    throw new IOException("The add-in registration changed during verification.");

                // An offline check, including one in another Excel process, must not forget a
                // rejected digest or lift a mandatory update. Only matching publication clears it.
                if (published == null) return pending;
                bool same = published.Version == pending.Version;
                bool conflict = same
                    ? !BackgroundUpdatePolicy.IsValidPackage(published.Version, published.DownloadUrl, published.Sha256)
                        || !HashVerification.Matches(published.Sha256, pending.Sha256)
                    : pending.Conflict;
                bool required = published.IsRequired || (pending.Required && (!same || conflict));
                if (conflict != pending.Conflict || required != pending.Required)
                {
                    WriteReceipt(path, pending.Version, pending.Sha256, pending.Manual, pending.ManifestHash, required, conflict);
                    pending = new PendingUpdate(pending.Version, pending.Sha256, pending.Manual, pending.ManifestHash, required, conflict);
                }
                return pending;
            }
        }

        private PendingUpdate ReadLocalReceipt(string path, string runningVersion, CancellationToken token, out bool damaged)
        {
            damaged = false;
            try { return ReadReceipt(path, runningVersion, token); }
            catch (Exception ex) when (ex is InvalidDataException || ex is CryptographicException ||
                                       ex is XmlException || ex is FormatException || ex is InvalidOperationException ||
                                       ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                // A crash between moving the payload, writing the receipt and replacing the
                // manifest can leave a partial deployment. Preserve it for manual recovery.
                damaged = true;
                return null;
            }
        }

        private PendingUpdate ReadReceipt(string path, string runningVersion, CancellationToken token)
        {
            if (path == null) return null;
            string receiptPath = path + ".pending";
            bool interrupted = !File.Exists(receiptPath);
            if (interrupted)
            {
                // The host may have exited while Windows was still processing a trust
                // prompt. The registered URL alone does not prove a successful exit.
                receiptPath = path + ".installing";
                if (!File.Exists(receiptPath)) return null;
            }
            string[] receipt = File.ReadAllLines(receiptPath);
            // Five-line receipts predate the persisted mandatory and conflict flags.
            bool required = false, conflict = false;
            if ((receipt.Length != 5 && receipt.Length != 7) ||
                (receipt.Length == 7 && (!bool.TryParse(receipt[5], out required) || !bool.TryParse(receipt[6], out conflict))) ||
                !Version.TryParse(receipt[0], out var parsed) ||
                parsed.Revision < 0 || parsed.ToString() != receipt[0] ||
                !HashVerification.IsValid(receipt[1]) || !HashVerification.IsValid(receipt[4]) ||
                !string.Equals(path, receipt[2], StringComparison.OrdinalIgnoreCase) ||
                !bool.TryParse(receipt[3], out bool manual))
                throw new InvalidDataException("Invalid update receipt.");

            string version = receipt[0];
            if (UpdatePolicy.Decide(runningVersion, version, false).Kind != UpdateDecisionKind.UpdateAvailable)
                return null; // This process already loaded this release or a newer one.
            if (!HashVerification.Matches(receipt[4], FileHash(path)))
                throw new InvalidDataException("The prepared deployment manifest changed.");
            string publisher = VerifyDeployment(path, version, token);
            if (!manual && !HashVerification.Matches(_publisher, publisher))
                throw new CryptographicException("Unexpected signing certificate for the staged release.");
            if (interrupted)
                throw new IOException("The installer result is unknown. Finish the installer and reopen Excel to confirm activation.");
            return new PendingUpdate(version, receipt[1], manual, receipt[4], required, conflict);
        }

        private static string FileHash(string path)
        {
            using (var input = File.OpenRead(path)) return HashUtility.Sha256Hex(input);
        }

        // Never overwrite a pending release or reuse an orphaned version directory.
        // A newer correction for a conflicting publication needs a fresh, approved source.
        private string CheckSource(string existing, string runningVersion, string version, string name, CancellationToken token)
        {
            if (existing == null) return null;
            var pending = ReadLocalReceipt(existing, runningVersion, token, out bool damaged);
            if (pending != null)
            {
                if (pending.CanRecoverWith(version)) return null;
                throw new InvalidDataException("An update is already pending. Close and reopen Excel.");
            }
            if (damaged || Directory.Exists(Path.Combine(Path.GetDirectoryName(existing), Files, name))) return null;
            return ReadLocalPublisher(existing, runningVersion);
        }

        // Both routes use the same lock, archive verifier and registered deployment URL. Only
        // an explicit manual request may launch VSTOInstaller for migration or a new signer.
        internal async Task<BackgroundStageResult> StageAsync(string localRoot, Func<string> registration, string runningVersion,
            string version, string sha256, Func<string, Task> download, CancellationToken token,
            Func<string, Task<int>> install = null, string approvedPublisher = null,
            bool required = false, bool canConfirm = true, Action rejectPackage = null)
        {
            if (UpdatePolicy.Decide(runningVersion, version, false).Kind != UpdateDecisionKind.UpdateAvailable ||
                !Version.TryParse(version, out var parsed) || parsed.Revision < 0 || parsed.ToString() != version ||
                !HashVerification.IsValid(sha256))
                throw new InvalidDataException("Invalid update version or checksum.");

            using (LockUpdates(localRoot))
            {
                token.ThrowIfCancellationRequested();
                string registered = registration();
                string existing = FindLocalManifest(localRoot, registered);
                string name = Identity.StorageKey + "_" + version.Replace('.', '_');
                string installed = CheckSource(existing, runningVersion, version, name, token);
                if (installed == null && install != null && !canConfirm)
                    throw new InvalidOperationException("Manual recovery requires publisher confirmation.");

                string updates = Path.Combine(localRoot, "Updates");
                string work = Path.Combine(updates, ".stage-" + Guid.NewGuid().ToString("N"));
                string zip = Path.Combine(work, "package.zip");
                string release = Path.Combine(work, version);
                Directory.CreateDirectory(work);
                try
                {
                    await download(zip).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    string next = Path.Combine(release, Manifest);
                    string publisher = approvedPublisher;
                    try
                    {
                        if (approvedPublisher == null)
                            publisher = VerifyAndExtract(zip, release, version, sha256, token);
                        else
                            next = PrepareManualInstall(zip, release, version, sha256, approvedPublisher, token);
                    }
                    catch (Exception ex) when (ex is CryptographicException || ex is InvalidDataException)
                    {
                        // Only a rejected download belongs in the session's package blacklist.
                        rejectPackage?.Invoke();
                        throw;
                    }
                    string manifestHash = FileHash(next);
                    if (registered != registration() || existing != FindLocalManifest(localRoot, registered))
                        throw new IOException("Subscription changed during download.");
                    if (installed != CheckSource(existing, runningVersion, version, name, token))
                        throw new IOException("Installed publisher or deployment changed during download.");
                    token.ThrowIfCancellationRequested();

                    bool changed = !HashVerification.Matches(_publisher, publisher) ||
                        (installed != null && !HashVerification.Matches(installed, publisher));
                    if (installed == null || changed)
                    {
                        if (approvedPublisher == null || install == null)
                            return BackgroundStageResult.Manual(publisher, changed);
                        await InstallNewSourceAsync(localRoot, registration, release, version, sha256,
                            manifestHash, install, token, required).ConfigureAwait(false);
                        return BackgroundStageResult.Ready;
                    }

                    // An existing subscription already has an activation mechanism. Publish beside
                    // it without uninstalling, clearing trust, or asking Excel to close.
                    string destination = Path.Combine(Path.GetDirectoryName(existing), Files, name);
                    string payload = Path.Combine(release, Files, name);
                    token.ThrowIfCancellationRequested();
                    Directory.Move(payload, destination);
                    bool receiptWritten = false;
                    try
                    {
                        WriteReceipt(existing, version, sha256, install != null, manifestHash, required);
                        receiptWritten = true;
                        File.Replace(next, existing, existing + ".previous");
                        return BackgroundStageResult.Ready;
                    }
                    catch
                    {
                        if (receiptWritten) File.Delete(existing + ".pending");
                        Directory.Move(destination, payload);
                        throw;
                    }
                }
                finally
                {
                    // This is the only directory the updater may delete.
                    try { Directory.Delete(work, true); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        // On the user's explicit approval, the manual installer downloads the ZIP
        // again. Check those bytes and the selected signer before touching the old install.
        internal static string PrepareManualInstall(string zip, string root, string version, string sha256,
            string approvedPublisher, CancellationToken token = default)
        {
            var publisher = VerifyAndExtract(zip, root, version, sha256, token);
            if (!HashVerification.Matches(approvedPublisher, publisher))
                throw new CryptographicException("The signing certificate changed after confirmation.");
            return Path.Combine(root, Manifest);
        }

        private static string VerifyAndExtract(string zip, string release, string version, string sha256,
            CancellationToken token)
        {
            string name = Identity.StorageKey + "_" + version.Replace('.', '_');
            try
            {
                using (var input = File.OpenRead(zip))
                {
                    if (!HashVerification.Matches(sha256, HashUtility.Sha256Hex(input)))
                        throw new CryptographicException("Update package SHA-256 mismatch.");
                    input.Position = 0;
                    using (var archive = new ZipArchive(input, ZipArchiveMode.Read))
                        Extract(archive, release, version, name, token);
                }
                return VerifyDeployment(Path.Combine(release, Manifest), version, token);
            }
            catch (Exception ex) when (ex is FormatException || ex is InvalidOperationException || ex is XmlException)
            {
                throw new InvalidDataException("Invalid ClickOnce package structure.", ex);
            }
        }

        private async Task InstallNewSourceAsync(string localRoot, Func<string> registration, string release,
            string version, string sha256, string manifestHash, Func<string, Task<int>> install, CancellationToken token, bool required)
        {
            // VSTO may still reference a candidate even after an error. Never sweep a session.
            string session = Path.Combine(localRoot, "Updates", Guid.NewGuid().ToString("N").Substring(0, 8));
            string target = Path.Combine(session, version);
            if (Directory.Exists(session)) throw new IOException("Update session already exists.");
            Directory.CreateDirectory(session);
            Directory.Move(release, target);
            string installed = Path.Combine(target, Manifest);
            string marker = installed + ".installing";
            WriteAtomic(marker, ReceiptFields(installed, version, sha256, true, manifestHash, required, false));
            token.ThrowIfCancellationRequested();
            int code = await install(installed).ConfigureAwait(false);
            if (code != 0)
            {
                File.Delete(marker);
                throw new InvalidOperationException($"Installation was cancelled or failed (VSTO {code}).");
            }
            // The installer has committed its changes. Shutdown can cancel a download,
            // but must not discard the successful outcome. Every reader revalidates
            // the registered files even if Excel exits during the final verification.
            if (!string.Equals(installed, ResolveManifest(localRoot, registration()), StringComparison.OrdinalIgnoreCase)
                || !HashVerification.Matches(manifestHash, FileHash(installed)))
                throw new IOException("VSTO did not register the expected deployment manifest.");
            File.Move(marker, installed + ".pending");
            VerifyDeployment(installed, version, CancellationToken.None);
        }

        private static void WriteReceipt(string manifest, string version, string hash, bool manual, string manifestHash,
            bool required, bool conflict = false)
        {
            WriteAtomic(manifest + ".pending", ReceiptFields(manifest, version, hash, manual, manifestHash, required, conflict));
        }

        private static string[] ReceiptFields(string manifest, string version, string hash, bool manual, string manifestHash,
            bool required, bool conflict)
            => new[] { version, hash, manifest, manual.ToString(), manifestHash, required.ToString(), conflict.ToString() };

        private static void WriteAtomic(string path, string[] fields)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllLines(temp, fields);
                if (!File.Exists(path))
                {
                    try { File.Move(temp, path); return; }
                    catch (IOException) when (File.Exists(path)) { } // another process published first
                }
                File.Replace(temp, path, null);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        private static string VerifyDeployment(string manifest, string version, CancellationToken token)
        {
            string name = Identity.StorageKey + "_" + version.Replace('.', '_');
            string payload = Path.Combine(Path.GetDirectoryName(manifest), Files, name);
            if (!File.Exists(manifest) || !Directory.Exists(payload))
                throw new InvalidDataException("Missing root deployment manifest or version payload.");
            RequireDirectory(payload);
            XElement deployment = VerifyManifest(manifest, Manifest, version, out string publisher);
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
                if (File.Exists(target)) throw new InvalidDataException("Duplicate ClickOnce file.");
                entry.ExtractToFile(target);
            }
        }

        private static void VerifyDigest(XElement file, string path)
        {
            if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Missing or redirected ClickOnce file.");
            XElement hash = file.Elements(V2 + "hash").Single();
            if (!IsSha256((string)hash.Element(Ds + "DigestMethod")?.Attribute("Algorithm")))
                throw new CryptographicException("Expected a SHA-256 file digest.");
            string expected = BitConverter.ToString(Convert.FromBase64String((string)hash.Element(Ds + "DigestValue") ?? "")).Replace("-", "");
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
