using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.modules;
using mbi.platform.projects;

namespace mbi.project.file
{
    /// <summary>
    /// Keeps the copies of unsaved work on the disk, in a folder of the add-in's own (#1956, section 4.4).
    /// <para>
    /// Each running program has a folder in it, and holds one file there open. Windows lets that file go however the program ends, so whoever can
    /// open it knows that the copies beside it are nobody's any more. A process number would not tell as much, since Windows uses it again.
    /// </para>
    /// <para>
    /// A new copy is written whole, down to the disk, under a name of its own, and only then the one before it goes. So there is no moment
    /// without a whole one, and the newest whole one counts.
    /// </para>
    /// </summary>
    public sealed class RecoveryFolder : IRecoveryCopies, IDisposable
    {
        private const string InUse = "in-use", Ending = ".copy";

        // How long a program that holds a file for a moment, such as a virus scanner, is waited for: as a save does.
        private static readonly int[] Pauses = { 50, 100, 200, 400, 750 };

        private readonly string _folder;
        private readonly string _mine;
        private readonly IModuleLog _log;

        // Held for the few calls that make, take over or let go of a folder.
        private readonly object _gate = new object();
        private FileStream _held;
        private bool _hasEnded;

        /// <summary>Copies in this folder, which is made when the first one is kept.</summary>
        /// <param name="folder">The add-in's own local folder for them, with its whole path.</param>
        /// <param name="log">Where a copy that cannot be read is recorded.</param>
        /// <exception cref="ArgumentException"><paramref name="folder"/> is no whole path.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="log"/> is null.</exception>
        public RecoveryFolder(string folder, IModuleLog log)
        {
            if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathRooted(folder)) throw new ArgumentException("A folder with its whole path.", nameof(folder));
            _folder = folder;
            _mine = Path.Combine(folder, Guid.NewGuid().ToString("N"));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <inheritdoc/>
        public Task<string> KeepAsync(string id, RecoveryCopy copy) => TryAgain(() =>
        {
            byte[] bytes = RecoveryForm.Write(copy);
            lock (_gate)
            {
                if (_hasEnded) return "The program is ending.";
                Hold();
            }
            List<string> before = Of(_mine, id);
            string path = Path.Combine(_mine, NameOf(id, before.Count == 0 ? 1 : NumberOf(before[0]) + 1));
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                file.Write(bytes, 0, bytes.Length);
                file.Flush(true);
            }
            foreach (string old in before) Let(old);
            return null;
        });

        /// <inheritdoc/>
        public Task<string> ForgetAsync(string id) => TryAgain(() =>
        {
            if (Directory.Exists(_mine)) foreach (string file in Of(_mine, id)) File.Delete(file);
            return null;
        });

        /// <inheritdoc/>
        public Task<IReadOnlyList<KeyValuePair<string, RecoveryCopy>>> TakeOverAsync()
        {
            var found = new List<KeyValuePair<string, RecoveryCopy>>();
            string reason = Try(() =>
            {
                lock (_gate)
                {
                    if (_hasEnded || !Directory.Exists(_folder)) return null;
                    foreach (string other in Directory.GetDirectories(_folder).Where(f => !string.Equals(f, _mine, StringComparison.OrdinalIgnoreCase))) TakeOver(other, found);
                }
                return null;
            });
            if (reason != null) _log.Warning("The copies of unsaved work could not be looked for. " + reason);
            return Task.FromResult<IReadOnlyList<KeyValuePair<string, RecoveryCopy>>>(found.OrderByDescending(c => c.Value.KeptAt).ToList());
        }

        // Under the lock. While this program holds the other folder's file, no third one takes the same copies.
        private void TakeOver(string other, List<KeyValuePair<string, RecoveryCopy>> found)
        {
            FileStream held;
            try
            {
                held = HoldIn(other);
            }
            catch (Exception exception) when (DiskErrors.IsOfTheDisk(exception))
            {
                // Its program is running.
                return;
            }
            using (held)
            {
                foreach (IGrouping<string, string> one in Directory.GetFiles(other, "*" + Ending).GroupBy(IdOf).Where(g => g.Key.Length > 0).ToList())
                {
                    string reason = Try(() =>
                    {
                        List<string> files = Of(other, one.Key);
                        RecoveryCopy copy = null;
                        string whole = files.FirstOrDefault(file => (copy = Read(file)) != null);
                        if (whole == null) return "No copy of it can be read.";
                        Hold();
                        string mine = Path.Combine(_mine, Path.GetFileName(whole));
                        File.Move(whole, mine);
                        foreach (string file in files.Where(f => f != whole)) Let(file);
                        found.Add(new KeyValuePair<string, RecoveryCopy>(one.Key, copy));
                        return null;
                    });

                    // It stays: a newer version may have written it, or it can be had another time.
                    if (reason != null) _log.Warning("A copy of unsaved work stays where it is, in '" + other + "'. " + reason);
                }
            }
            LetFolder(other);
        }

        private static RecoveryCopy Read(string file)
        {
            try
            {
                return RecoveryForm.Read(File.ReadAllBytes(file));
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                return null;
            }
        }

        // Under the lock: this program's own folder, held from its first copy on.
        private void Hold()
        {
            if (_held != null) return;
            Directory.CreateDirectory(_mine);
            _held = HoldIn(_mine);
        }

        // The file goes by itself as it is let go, and with it Windows' word that somebody is there.
        private static FileStream HoldIn(string folder) => new FileStream(Path.Combine(folder, InUse), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);

        // The files of one copy, the newest first.
        private static List<string> Of(string folder, string id) => Directory.GetFiles(folder, id + "-*" + Ending).Where(f => IdOf(f) == id).OrderByDescending(NumberOf).ToList();

        private static string NameOf(string id, int number) => id + "-" + number.ToString("D8", CultureInfo.InvariantCulture) + Ending;

        private static string IdOf(string file)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            int at = name.LastIndexOf('-');
            return at < 1 || NumberOf(file) < 1 ? string.Empty : name.Substring(0, at);
        }

        private static int NumberOf(string file)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            int number;
            return int.TryParse(name.Substring(name.LastIndexOf('-') + 1), NumberStyles.None, CultureInfo.InvariantCulture, out number) ? number : 0;
        }

        // An older copy that cannot go now is no harm: the newest whole one counts, and the next one tries again.
        private static void Let(string file)
        {
            try
            {
                File.Delete(file);
            }
            catch (Exception exception) when (DiskErrors.IsOfTheDisk(exception))
            {
            }
        }

        // Only an empty one goes.
        private static void LetFolder(string folder)
        {
            try
            {
                Directory.Delete(folder, false);
            }
            catch (Exception exception) when (DiskErrors.IsOfTheDisk(exception))
            {
            }
        }

        private static string Try(Func<string> work)
        {
            try
            {
                return work();
            }
            catch (Exception exception) when (DiskErrors.IsOfTheDisk(exception))
            {
                return exception.Message;
            }
        }

        private static async Task<string> TryAgain(Func<string> work)
        {
            string reason = Try(work);
            for (int i = 0; reason != null && i < Pauses.Length; i++)
            {
                await Task.Delay(Pauses[i]).ConfigureAwait(false);
                reason = Try(work);
            }
            return reason;
        }

        /// <summary>Lets the folder go as the program ends. The copies in it are the next one's.</summary>
        public void Dispose()
        {
            lock (_gate)
            {
                if (_hasEnded) return;
                _hasEnded = true;
                if (_held == null) return;
                _held.Dispose();
                _held = null;
                LetFolder(_mine);
            }
        }
    }
}
