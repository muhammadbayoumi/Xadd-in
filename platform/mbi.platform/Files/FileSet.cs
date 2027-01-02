using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Target = System.Collections.Generic.KeyValuePair<string, System.Action<System.IO.Stream>>;

namespace mbi.platform.files
{
    /// <summary>Writes a set of files together on the calling thread.</summary>
    public static class FileSet
    {
        internal sealed class Move
        {
            internal readonly string Name, Backup;
            internal bool Replaced;

            internal Move(string name, string backup)
            {
                Name = name;
                Backup = backup;
            }
        }

        /// <summary>Existing full paths in the order the set will write them.</summary>
        public static IReadOnlyList<string> Replaced(IEnumerable<Target> files) =>
            files.Select(file => Path.GetFullPath(file.Key)).Where(File.Exists).ToArray();

        /// <summary>Matching names outside the set, excluding temporary files, in name order.</summary>
        public static IReadOnlyList<string> Left(string folder, string start, IEnumerable<string> endings, IEnumerable<Target> files)
        {
            var paths = new HashSet<string>(files.Select(file => Path.GetFullPath(file.Key)), StringComparer.OrdinalIgnoreCase);
            var suffixes = endings.ToArray();
            return Directory.EnumerateFiles(Path.GetFullPath(folder)).Where(path => !paths.Contains(path))
                .Select(Path.GetFileName)
                .Where(name => !name.StartsWith("~", StringComparison.Ordinal)
                    && name.StartsWith(start, StringComparison.OrdinalIgnoreCase)
                    && suffixes.Any(end => name.EndsWith(end, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        /// <summary>Stages the files in order beside their destinations. Cancellation ends at the first move.</summary>
        public static void Write(string product, IReadOnlyList<Target> files, CancellationToken stop) =>
            Write(product, files, stop, File.Replace);

        /// <summary>Replaces only the paths returned by Replaced that the caller approved.</summary>
        public static void Write(string product, IReadOnlyList<Target> files, IReadOnlyList<string> approved, CancellationToken stop) =>
            Write(product, files, stop, File.Replace, approved: approved ?? throw new ArgumentNullException(nameof(approved)));

        internal static void Write(string product, IReadOnlyList<Target> files, CancellationToken stop,
            Action<string, string, string> replace, Func<string, string> backupName = null, IReadOnlyList<string> approved = null)
        {
            var allowed = approved == null ? null : new HashSet<string>(approved.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
            files = files.Select(file => new Target(Path.GetFullPath(file.Key), file.Value)).ToArray();
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Target file in files)
                if (!paths.Add(file.Key)) throw new ArgumentException(file.Key, nameof(files));

            var locks = new List<Mutex>();
            var temps = new List<string>();
            // Each target a move began, with the backup of the file it replaced, or null where there was none.
            var moved = new List<Move>();
            bool replacementFailed = false;
            string appeared = null;
            try
            {
                foreach (Target target in files)
                {
                    stop.ThrowIfCancellationRequested();
                    string temp = Beside(target.Key, ".tmp");
                    try
                    {
                        using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            temps.Add(temp);
                            target.Value(stream);
                        }
                    }
                    catch (Exception ex) when (ex is UnauthorizedAccessException || (ex is IOException && !(ex is DirectoryNotFoundException)))
                    {
                        throw Named(target.Key, ex);
                    }
                }
                stop.ThrowIfCancellationRequested();
                // Hold each folder through rollback. No wait on a competing writer and no thread switch.
                foreach (string folder in paths.Select(Path.GetDirectoryName).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    // Stable FNV-1a over the full path. A collision only asks the second writer to retry.
                    ulong hash = 14695981039346656037UL;
                    foreach (char c in folder.ToUpperInvariant()) hash = unchecked((hash ^ c) * 1099511628211UL);
                    var gate = new Mutex(true, @"Local\mbi.FileSet." + hash.ToString("X16"), out bool created);
                    if (!created)
                    {
                        gate.Dispose();
                        throw new IOException("Another export is writing to " + folder + ". Wait until it finishes, then export again.");
                    }
                    locks.Add(gate);
                }
                if (allowed != null)
                    foreach (var file in files)
                        if (!allowed.Contains(file.Key) && File.Exists(file.Key))
                            throw new IOException(Path.GetFileName(file.Key) + " appeared during export. Nothing changed. Export again.");
                // Check Stop immediately before the first move. Once it begins, finish or roll back the whole set.
                for (int i = 0; i < files.Count; i++)
                {
                    string name = files[i].Key;
                    // For an unapproved path only a no-overwrite move can win, even if it appears during the move.
                    bool canReplace = allowed == null || allowed.Contains(name);
                    if (canReplace && File.Exists(name))
                    {
                        string backup;
                        do { backup = backupName == null ? Beside(name, ".bak") : backupName(name); }
                        while (File.Exists(backup) || Directory.Exists(backup));
                        // Listed before the call: a Replace that fails after it moved the old file to its backup puts it back.
                        if (i == 0) stop.ThrowIfCancellationRequested();
                        var move = new Move(name, backup);
                        moved.Add(move);
                        try
                        {
                            replace(temps[i], name, backup);
                            move.Replaced = true;
                        }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                        {
                            // Windows' own words name no file, and the user chose only one of them.
                            replacementFailed = true;
                            throw new IOException(product + " could not replace " + Path.GetFileName(name)
                                                  + ". If it is open in another program, close it there, then export again.", ex);
                        }
                    }
                    else
                    {
                        if (i == 0) stop.ThrowIfCancellationRequested();
                        try { File.Move(temps[i], name); }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                        {
                            if (!canReplace && File.Exists(name))
                                appeared = Path.GetFileName(name) + " appeared during export.";
                            throw Named(name, ex);
                        }
                        moved.Add(new Move(name, null));
                    }
                }
            }
            catch (Exception error)
            {
                RollBack(moved, temps, error);
                if (appeared != null) throw new IOException(appeared + " Nothing changed. Export again.", error);
                if (replacementFailed) throw new IOException(error.Message + " Nothing was written.", error.InnerException);
                throw;
            }
            finally
            {
                foreach (var gate in locks)
                    using (gate) gate.ReleaseMutex();
            }
            foreach (Move done in moved)
                if (done.Backup != null) TryDelete(done.Backup);
        }

        private static IOException Named(string file, Exception ex) =>
            new IOException(Path.GetFileName(file) + Environment.NewLine + ex.Message, ex);

        // A name in the file's folder that no one chose: "~<file>.<8 hex>" and the extension.
        private static string Beside(string file, string extension) =>
            Path.Combine(Path.GetDirectoryName(file), "~" + Path.GetFileName(file) + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + extension);

        // We do not detect another user replacing a file between moves.
        internal static void RollBack(IReadOnlyList<Move> moved, IEnumerable<string> temps, Exception error)
        {
            var failures = new List<string>();
            for (int i = moved.Count - 1; i >= 0; i--)
            {
                string name = moved[i].Name, backup = moved[i].Backup;
                if (backup == null)
                {
                    if (!TryDelete(name))
                        failures.Add(Path.GetFileName(name) + " was written and could not be removed.");
                    continue;
                }
                // Replace can fail before or after moving the original to its backup.
                if (!moved[i].Replaced && !File.Exists(backup) && File.Exists(name)) continue;
                try
                {
                    if (File.Exists(name)) File.Replace(backup, name, null);
                    else File.Move(backup, name);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    failures.Add(Path.GetFileName(name) + " was not put back. Your earlier copy is here: " + backup);
                }
            }
            foreach (string temp in temps) TryDelete(temp);
            if (failures.Count != 0)
                throw new IOException(error.Message + Environment.NewLine + string.Join(Environment.NewLine, failures), error);
        }

        // Deletes a file the export made, where it can; one it cannot is left, and the export's own error, if any, is shown.
        private static bool TryDelete(string file)
        {
            try
            {
                File.Delete(file);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
