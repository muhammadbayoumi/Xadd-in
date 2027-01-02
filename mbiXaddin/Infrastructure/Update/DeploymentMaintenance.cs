using mbiXaddin.Core;
using mbiXaddin.Core.Updates;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace mbiXaddin.Infrastructure.Update
{
    internal sealed partial class BackgroundUpdateService
    {
        private Func<bool> OtherHostRunning = () => false;
        private string _maintained;

        // Each add-in host holds its own marker for its lifetime. Closing the handle
        // (including process exit) releases it without inspecting any Excel processes.
        internal IDisposable TrackHost(string localRoot, Action<string> warn)
        {
            OtherHostRunning = () => true; // Uncertain ownership must disable pruning.
            try
            {
                var updates = Path.Combine(localRoot, "Updates");
                Directory.CreateDirectory(updates);
                RequireDirectory(updates);
                string marker = Path.Combine(updates, ".host-" + Guid.NewGuid().ToString("N") + ".lock");
                // Serialize arrival with the last peer check before replacing the root.
                FileStream lease;
                using (LockPublication(updates))
                    lease = new FileStream(marker, FileMode.CreateNew, FileAccess.Write,
                        FileShare.None, 1, FileOptions.DeleteOnClose);
                OtherHostRunning = () =>
                {
                    RequireDirectory(updates);
                    var hosts = Directory.GetFiles(updates, ".host-*.lock");
                    return hosts.Length != 1 || !string.Equals(hosts[0], marker, StringComparison.OrdinalIgnoreCase);
                };
                return lease;
            }
            catch (Exception ex) when (LocalProblem(ex))
            {
                warn(ex.Message);
                return null;
            }
        }

        // Called under the publication lock. A withdrawn digest cannot match a receipt.
        // A subsequent explicit publication of that exact version takes precedence.
        private static void WithdrawNewerPublications(string feed, string version)
        {
            var ceiling = new Version(version);
            var prefix = Path.GetFileName(feed) + ".";
            foreach (string file in Directory.GetFiles(Path.GetDirectoryName(feed), prefix + "*"))
            {
                // On Windows the wildcard also matches the extensionless feed.
                string name = Path.GetFileName(file);
                if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string suffix = name.Substring(prefix.Length);
                if (Version.TryParse(suffix, out var archived) && archived.ToString() == suffix && archived > ceiling)
                    WriteAtomic(file, new[] { suffix, "", "False", "True" });
            }
        }

        private static bool LocalProblem(Exception e) => e is IOException || e is UnauthorizedAccessException ||
            e is InvalidDataException || e is CryptographicException || e is XmlException ||
            e is FormatException || e is InvalidOperationException || e is ArgumentException ||
            e is NotSupportedException || e is System.ComponentModel.Win32Exception;

        // The running version is independent of the current feed. Confirm activation
        // even when the first check is offline or the release has already been pulled.
        internal string Reconcile(string localRoot, Func<string> registration, string running,
            UpdateAvailability policy, CancellationToken token, Action<string> warn)
        {
            string root = FindLocalManifest(localRoot, registration());
            string updates = Path.Combine(localRoot, "Updates");
            if (root == null || (!File.Exists(root + ".pending") && !File.Exists(Path.Combine(updates, ".installing"))))
                return null;
            bool restoring = policy != null && UpdatePolicy.Decide(running, policy.Version, false).Kind == UpdateDecisionKind.UpToDate;
            try
            {
                using (LockUpdates(localRoot))
                {
                    if (root != FindLocalManifest(localRoot, registration())) return null;
                    RecoverSilentInstall(updates, root, running, registration, localRoot, token);
                    if (!File.Exists(root + ".pending")) return null;
                    var receipt = File.ReadAllLines(root + ".pending");
                    if (receipt.Length == 0 || !Version.TryParse(receipt[0], out var target))
                        throw new InvalidDataException("Invalid update receipt.");
                    if (target == new Version(running))
                    {
                        restoring = false;
                        if (_maintained == root || (receipt.Length != 5 && receipt.Length != 7) ||
                            !string.Equals(root, receipt[2], StringComparison.OrdinalIgnoreCase) ||
                            !HashVerification.Matches(receipt[4], FileHash(root)) ||
                            !HashVerification.Matches(_publisher, ReadLocalPublisher(root, running, token)) ||
                            root != FindLocalManifest(localRoot, registration())) return null;

                        // A verified local load protects the source even after this host
                        // exits. Only a matching publication can also authorize cleanup.
                        WriteAtomic(root + ".activated", new[] { receipt[4] });
                        if (policy?.Version != running || !HashVerification.IsValid(policy.Sha256) ||
                            !HashVerification.Matches(receipt[1], policy.Sha256) ||
                            receipt.Length != 7 || !bool.TryParse(receipt[3], out _) ||
                            !bool.TryParse(receipt[5], out _) || !bool.TryParse(receipt[6], out bool conflict) || conflict)
                            return null;
                        if (Busy(updates, root) || OtherHostRunning()) return null;
                        if (Prune(root, running, () => root == FindLocalManifest(localRoot, registration()), token, warn))
                            _maintained = root;
                        return null;
                    }
                    if (target < new Version(running) || policy == null || new Version(policy.Version) >= target ||
                        !HashVerification.IsValid(policy.Sha256)) return null;
                    restoring = true;
                    RestoreRunning(updates, root, running, policy, () => root == FindLocalManifest(localRoot, registration()), token);
                }
            }
            catch (Exception ex) when (LocalProblem(ex))
            {
                warn(ex.Message);
                if (restoring)
                    return "The update source could not be confirmed. Close other Excel sessions and check again before restarting Excel. " +
                        "If recovery fails, repair the add-in from a verified release.";
            }
            return null;
        }

        // Excel can exit after launching VSTOInstaller. A subsequent host actually running
        // the signed target can finish its receipt without starting another installer.
        private void RecoverSilentInstall(string updates, string root, string running, Func<string> registration,
            string localRoot, CancellationToken token)
        {
            string active = Path.Combine(updates, ".installing");
            if (!RegularFile(active) || InstallerRunning()) return;
            var fields = File.ReadAllLines(active);
            if (fields.Length != 7 || fields[0] != running || fields[2] != root || fields[3] != "False" ||
                fields[5] != "False" || fields[6] != "False" || !HashVerification.IsValid(fields[1]) ||
                !HashVerification.Matches(fields[4], FileHash(root)) ||
                !HashVerification.Matches(_publisher, ReadLocalPublisher(root, running, token)) ||
                root != FindLocalManifest(localRoot, registration())) return;
            WriteAtomic(root + ".pending", fields);
            File.Delete(active);
            File.Delete(Path.Combine(updates, ".installer.pid"));
        }

        private bool Busy(string updates, string root) => File.Exists(root + ".installing") ||
            File.Exists(Path.Combine(updates, ".installing")) || InstallerRunning();

        private void RestoreRunning(string updates, string root, string running, UpdateAvailability policy,
            Func<bool> stillRegistered, CancellationToken token)
        {
            var staged = ReadReceipt(root, running, token);
            string backup = root + ".previous";
            if (staged == null || Busy(updates, root) || OtherHostRunning() ||
                (File.Exists(root + ".cached") && HashVerification.Matches(staged.ManifestHash, File.ReadAllText(root + ".cached").Trim())) ||
                (File.Exists(root + ".activated") && HashVerification.Matches(staged.ManifestHash, File.ReadAllText(root + ".activated").Trim())) ||
                !RegularFile(backup) || !HashVerification.Matches(_publisher, ReadLocalPublisher(backup, running, token)))
                throw new InvalidDataException("No verified rollback to the running build is available.");

            // Verify the exact bytes to be switched. File.Replace leaves the old root
            // intact on failure. A crash after the switch leaves a mismatched receipt,
            // which cannot confer readiness or authorize a new installation.
            string restore = root + ".restore-" + Guid.NewGuid().ToString("N");
            try
            {
                File.Copy(backup, restore);
                if (!HashVerification.Matches(_publisher, ReadLocalPublisher(restore, running, token)))
                    throw new InvalidDataException("The recovery copy changed.");
                using (LockPublication(updates))
                {
                    var latest = ReadPublication(Path.Combine(updates, ".publication"), out _);
                    if (latest?.Version != policy.Version || !HashVerification.Matches(policy.Sha256, latest.Sha256) ||
                        latest.IsRequired != policy.IsRequired || !stillRegistered() || OtherHostRunning() ||
                        Busy(updates, root) || !HashVerification.Matches(staged.ManifestHash, FileHash(root)))
                        throw new IOException("The publication or registered deployment changed during recovery.");
                    token.ThrowIfCancellationRequested();
                    File.Replace(restore, root, null);
                    File.Delete(root + ".pending");
                }
            }
            finally { if (File.Exists(restore)) File.Delete(restore); }
        }

        private static bool RegularFile(string path) => File.Exists(path) &&
            (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;

        // Never follow directory links, including during verification of a local copy.
        private static IEnumerable<string> LocalFiles(string directory, HashSet<string> allowed = null)
        {
            RequireDirectory(directory);
            foreach (string file in Directory.GetFiles(directory))
            {
                if (!RegularFile(file)) throw new InvalidDataException("Redirected ClickOnce file.");
                yield return file;
            }
            foreach (string child in Directory.GetDirectories(directory))
            {
                if (allowed != null && !ContainsPayloadFiles(allowed, child))
                    throw new IOException("Unexpected directory in the retired payload.");
                foreach (string file in LocalFiles(child, allowed)) yield return file;
            }
        }

        private static bool ContainsPayloadFiles(HashSet<string> verified, string child) =>
            verified.Any(file => file.StartsWith(child + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));

        private bool Prune(string root, string running, Func<bool> stillRegistered, CancellationToken token, Action<string> warn)
        {
            string backup = root + ".previous";
            if (!RegularFile(backup)) return false;
            string previous;
            using (var reader = XmlReader.Create(backup, new XmlReaderSettings
                { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 2097152 }))
                previous = (string)XElement.Load(reader).Elements(V1 + "assemblyIdentity").Single().Attribute("version");
            if (!Version.TryParse(previous, out var keep) || keep.Revision < 0 || keep.ToString() != previous ||
                keep >= new Version(running) || !HashVerification.Matches(_publisher, ReadLocalPublisher(backup, previous, token)))
                return false;

            // Only payloads older than both verified roots in this registered source.
            // Leave other subscriptions and any unrecognised or damaged files intact.
            bool complete = true;
            string prefix = Identity.StorageKey + "_";
            string files = Path.Combine(Path.GetDirectoryName(root), Files);
            foreach (string dir in Directory.GetDirectories(files, prefix + "*"))
            {
                token.ThrowIfCancellationRequested();
                string name = Path.GetFileName(dir);
                string version = name.Substring(prefix.Length).Replace('_', '.');
                if (!Version.TryParse(version, out var old) || old.Revision < 0 || old >= keep ||
                    name != prefix + old.ToString().Replace('.', '_')) continue;
                try
                {
                    RequireDirectory(dir);
                    string app = Path.Combine(dir, AppManifest);
                    if (!RegularFile(app)) continue;
                    var signed = VerifyManifest(app, Identity.StorageKey + ".dll", version, out string signer, true);
                    if (!HashVerification.Matches(_publisher, signer)) continue;
                    string legacy = Path.Combine(dir, Manifest);
                    if (File.Exists(legacy))
                    {
                        if (!RegularFile(legacy)) continue;
                        VerifyManifest(legacy, Manifest, version, out string originalSigner, true);
                        if (!HashVerification.Matches(_publisher, originalSigner)) continue;
                    }
                    string marker = dir + ".retiring";
                    string hash = FileHash(app);
                    bool resume = File.Exists(marker);
                    if (resume && (!RegularFile(marker) || !HashVerification.Matches(hash, File.ReadAllText(marker).Trim())))
                        continue;
                    var verified = VerifyPayload(dir, signed, legacy, true, token, resume);
                    if (!stillRegistered() || OtherHostRunning()) return false;
                    token.ThrowIfCancellationRequested();
                    DeletePayload(dir, verified, app, marker, hash, resume);
                }
                catch (Exception ex) when (LocalProblem(ex))
                {
                    complete = false; // A later check in this host can retry a transient lock.
                    warn(ex.Message);
                }
            }
            return complete;
        }

        private static void DeletePayload(string dir, HashSet<string> verified, string app,
            string marker, string hash, bool resume)
        {
            // Acquire the whole set before deleting anything. Share only deletion,
            // so an open payload file defers the entire operation on Windows.
            var handles = new List<FileStream>();
            try
            {
                foreach (string file in LocalFiles(dir, verified))
                {
                    if (!verified.Contains(file) || (File.GetAttributes(file) & FileAttributes.ReadOnly) != 0)
                        throw new IOException("The retired payload changed.");
                    handles.Add(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Delete));
                }
                if ((!resume && handles.Count != verified.Count) ||
                    !handles.Any(file => string.Equals(file.Name, app, StringComparison.OrdinalIgnoreCase)))
                    throw new IOException("The retired payload changed.");
                // A crash or filesystem failure after this point is resumable. Keep
                // the signed manifest until all other files and subfolders are gone.
                if (!resume) WriteAtomic(marker, new[] { hash });
                foreach (var file in handles)
                    if (!string.Equals(file.Name, app, StringComparison.OrdinalIgnoreCase)) File.Delete(file.Name);
            }
            finally
            {
                foreach (var handle in handles) handle.Dispose();
            }
            DeleteEmptyChildren(dir, verified);
            if (!RegularFile(app) || !HashVerification.Matches(hash, FileHash(app)))
                throw new IOException("The retired manifest changed.");
            File.Delete(app);
            Directory.Delete(dir);
            File.Delete(marker);
        }

        private static void DeleteEmptyChildren(string dir, HashSet<string> verified)
        {
            RequireDirectory(dir);
            foreach (var child in Directory.GetDirectories(dir))
            {
                if (!ContainsPayloadFiles(verified, child)) throw new IOException("The retired payload changed.");
                DeleteEmptyChildren(child, verified);
                Directory.Delete(child);
            }
        }
    }
}
