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
    /// without a whole one, and the newest whole one counts. One that is let go while another program holds it gets a file after it that says so.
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
        private readonly IProjectDisk _disk;
        private readonly Func<string, byte[]> _read;
        private readonly Func<string, string[]> _listCopies;

        // Held for the few calls that make, take over or let go of a folder.
        private readonly object _gate = new object();
        private FileStream _held;
        private bool _hasEnded;

        // The copies that were let go and are still there, held by another program.
        private readonly HashSet<string> _toGo = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Copies in this folder, which is made when the first one is kept.</summary>
        /// <param name="folder">The add-in's own local folder for them, with its whole path.</param>
        /// <param name="log">Where a copy that cannot be read is recorded.</param>
        /// <exception cref="ArgumentException"><paramref name="folder"/> is no whole path.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="log"/> is null.</exception>
        public RecoveryFolder(string folder, IModuleLog log) : this(folder, log, WindowsDisk.Instance) { }

        // Tests can interrupt a read, write or deletion.
        internal RecoveryFolder(string folder, IModuleLog log, IProjectDisk disk, Func<string, byte[]> read = null, Func<string, string[]> listCopies = null)
        {
            _listCopies = listCopies ?? (other => Directory.GetFiles(other, "*" + Ending));
            _read = read ?? File.ReadAllBytes;
            _disk = disk;
            if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathRooted(folder)) throw new ArgumentException("A folder with its whole path.", nameof(folder));
            _folder = folder;
            _mine = Path.Combine(folder, Guid.NewGuid().ToString("N"));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <inheritdoc/>
        public Task<string> KeepAsync(string id, RecoveryCopy copy)
        {
            lock (_toGo) _toGo.Remove(id);
            return TryAgain(() =>
            {
                byte[] bytes = RecoveryForm.Write(copy);
                lock (_gate)
                {
                    if (_hasEnded) return "The program is ending.";
                    Hold();
                }
                LetGoOfLeft();
                List<string> before = Of(_mine, id);
                WriteAfter(before, id, bytes);
                foreach (string old in before.AsEnumerable().Reverse()) Let(old);
                return null;
            });
        }

        /// <inheritdoc/>
        public Task<string> ForgetAsync(string id)
        {
            // Until it is gone it is tried again with every other call, and as the program ends.
            lock (_toGo) _toGo.Add(id);
            return TryAgain(() =>
            {
                // While another program holds it, the newest file says that it is gone. So it does not come back, however this program ends.
                if (Try(() => LetGo(id)) != null) WriteAfter(Of(_mine, id), id, RecoveryForm.Gone);
                LetGoOfLeft();
                return null;
            });
        }

        private void WriteAfter(List<string> before, string id, byte[] bytes)
        {
            string path = Path.Combine(_mine, NameOf(id, before.Count == 0 ? 1 : NumberOf(before[0]) + 1));
            try
            {
                _disk.WriteNew(path, bytes, () => { });
            }
            catch (Exception exception) when (DiskErrors.IsOfTheDisk(exception))
            {
                // A disk that is full would be filled with parts of files.
                Let(path);
                throw;
            }
        }

        // The oldest goes first, so that it never stands there alone and counts.
        private string LetGo(string id)
        {
            if (Directory.Exists(_mine)) foreach (string file in Of(_mine, id).AsEnumerable().Reverse()) _disk.Delete(file);
            lock (_toGo) _toGo.Remove(id);
            return null;
        }

        private void LetGoOfLeft()
        {
            string[] left;
            lock (_toGo) left = _toGo.ToArray();
            foreach (string id in left)
            {
                // One that is kept again meanwhile is not on the list any more, and no write begins while this goes on.
                lock (_toGo) if (_toGo.Contains(id)) Try(() => LetGo(id));
            }
        }

        private volatile IReadOnlyList<string> _warnings = Array.Empty<string>();

        /// <summary>Warnings from the last completed search for unsaved work.</summary>
        public IReadOnlyList<string> RecoveryWarnings => _warnings;

        /// <inheritdoc/>
        public async Task<IReadOnlyList<KeyValuePair<string, RecoveryCopy>>> TakeOverAsync()
        {
            var found = new List<KeyValuePair<string, RecoveryCopy>>();
            try { await Search(found).ConfigureAwait(false); }
            catch (OutOfMemoryException)
            {
                // Even a retry or reporting a warning can run out of memory after files have moved.
            }
            return found;
        }

        private async Task Search(List<KeyValuePair<string, RecoveryCopy>> found)
        {
            // Only disk errors are retried. Keep the other warnings even if the folder changes hands.
            var permanent = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; ; i++)
            {
                var stay = new List<string>();
                bool isHeld = false;
                string reason = Try(() =>
                {
                    lock (_gate)
                    {
                        if (_hasEnded || !Directory.Exists(_folder)) return null;
                        string[] folders;
                        try { folders = Directory.GetDirectories(_folder); }
                        catch (OutOfMemoryException)
                        {
                            permanent[_folder] = MemoryWarning(_folder);
                            return null;
                        }
                        foreach (string other in folders)
                        {
                            if (string.Equals(other, _mine, StringComparison.OrdinalIgnoreCase) || permanent.ContainsKey(other)) continue;
                            try { isHeld |= TakeOver(other, found, stay, permanent); }
                            catch (OutOfMemoryException)
                            {
                                permanent[other] = MemoryWarning(other);
                            }
                            catch (Exception exception) when (DiskErrors.IsOfTheDisk(exception))
                            {
                                isHeld = true;
                                stay.Add("Couldn't check for unsaved work in '" + other + "'. " + exception.Message + " Restart the program to try again.");
                            }
                        }
                    }
                    return null;
                });
                if ((reason != null || isHeld) && i < Pauses.Length)
                {
                    // Another program holds one of the files, such as a virus scanner after a start.
                    await Task.Delay(Pauses[i]).ConfigureAwait(false);
                    continue;
                }
                if (reason != null) stay.Add("The copies of unsaved work could not all be looked for. " + reason);
                stay.AddRange(permanent.Values);
                foreach (string said in stay) _log.Warning(said);
                _warnings = stay.AsReadOnly();
                return;
            }
        }

        private static string MemoryWarning(string folder) =>
            "There wasn't enough memory to check for unsaved work in '" + folder + "'. Close other apps and restart the program to try again.";

        // Under the lock. While this program holds the other folder's file, no third one takes the same copies. Whether a file is held just now.
        private bool TakeOver(string other, List<KeyValuePair<string, RecoveryCopy>> found, List<string> stay, Dictionary<string, string> permanent)
        {
            FileStream held;
            try
            {
                held = HoldIn(other);
            }
            catch (Exception exception) when (DiskErrors.IsOfTheDisk(exception))
            {
                // Its program is running.
                return false;
            }
            bool isHeld = false;
            using (held)
            {
                foreach (var group in _listCopies(other).GroupBy(IdOf).Where(g => g.Key.Length > 0))
                {
                    string id = group.Key, path = group.First();
                    RecoveryCopy copy = null;
                    string cannot = null;
                    string reason = Try(() =>
                    {
                        bool isGone = false;
                        List<string> files = group.OrderByDescending(NumberOf).ToList();
                        if (files.Any(permanent.ContainsKey)) return null;
                        int at = files.FindIndex(file =>
                        {
                            path = file;
                            try
                            {
                                byte[] bytes = _read(file);
                                isGone = RecoveryForm.IsGone(bytes);
                                if (RecoveryForm.IsNewer(bytes)) cannot = "A newer version wrote it.";
                                else if (!isGone) copy = Read(bytes);
                            }
                            catch (OutOfMemoryException)
                            {
                                // An older copy must never replace one that might be whole.
                                cannot = "There wasn't enough memory to read it.";
                            }
                            return isGone || copy != null || cannot != null;
                        });
                        if (isGone)
                        {
                            foreach (string file in files.AsEnumerable().Reverse())
                            {
                                path = file;
                                File.Delete(file);
                            }
                            return null;
                        }
                        if (copy == null)
                        {
                            cannot = cannot ?? "It was not written whole.";
                            return null;
                        }

                        // The older ones first: one that cannot go now would come back by itself another time, with an old state.
                        foreach (string file in files.Skip(at + 1).Reverse())
                        {
                            path = file;
                            File.Delete(file);
                        }
                        path = files[at];
                        Hold();

                        // Reserve the slot before moving the file. Keep equal dates in discovery order.
                        var pair = new KeyValuePair<string, RecoveryCopy>(id, copy);
                        int slot = found.Count;
                        while (slot > 0 && found[slot - 1].Value.KeptAt < copy.KeptAt) slot--;
                        if (found.Count == found.Capacity) found.Capacity = Math.Max(4, found.Count * 2);
                        File.Move(path, Path.Combine(_mine, Path.GetFileName(path)));
                        found.Insert(slot, pair);
                        foreach (string part in files.Take(at)) Let(part);
                        return null;
                    });
                    isHeld |= reason != null;
                    if ((reason ?? cannot) != null)
                    {
                        string project = copy == null ? "" : " for '" + (copy.Path ?? copy.Name) + "'";
                        string warning = "Couldn't restore unsaved work" + project + " from '" + path + "'. " + (reason ?? cannot) + " The copy stays where it is. Restart the program to try again.";
                        if (cannot != null) permanent[path] = warning;
                        else stay.Add(warning);
                    }
                }
            }
            LetFolder(other);
            return isHeld;
        }

        // Null for one that was written in part.
        private static RecoveryCopy Read(byte[] bytes)
        {
            try
            {
                return RecoveryForm.Read(bytes);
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

        /// <summary>
        /// Lets the folder go. The copies in it are the next program's, so nothing is kept here any more. A program that is ending need not call it,
        /// since Windows lets it go too, and is better off without while a save is on its way: one that ends late can still bring its copy up to date.
        /// </summary>
        public void Dispose()
        {
            lock (_gate)
            {
                if (_hasEnded) return;
                _hasEnded = true;
                if (_held == null) return;
                LetGoOfLeft();
                _held.Dispose();
                _held = null;
                LetFolder(_mine);
            }
        }
    }
}
