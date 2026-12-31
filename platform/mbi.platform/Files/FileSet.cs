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
        /// <summary>Existing full paths in the order the set will write them.</summary>
        public static IReadOnlyList<string> Replaced(IEnumerable<Target> files) =>
            files.Select(file => file.Key).Where(File.Exists).ToArray();

        /// <summary>Matching names outside the set, excluding temporary files, in name order.</summary>
        public static IReadOnlyList<string> Left(string folder, string start, IEnumerable<string> endings, IEnumerable<Target> files)
        {
            var paths = new HashSet<string>(files.Select(file => file.Key), StringComparer.OrdinalIgnoreCase);
            var suffixes = endings.ToArray();
            return Directory.EnumerateFiles(folder).Where(path => !paths.Contains(path))
                .Select(Path.GetFileName)
                .Where(name => !name.StartsWith("~", StringComparison.Ordinal)
                    && name.StartsWith(start, StringComparison.OrdinalIgnoreCase)
                    && suffixes.Any(end => name.EndsWith(end, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        /// <summary>Stages the files in order beside their destinations. Cancellation ends at the first move.</summary>
        public static void Write(string product, IReadOnlyList<Target> files, CancellationToken stop)
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Target file in files)
                if (!paths.Add(Path.GetFullPath(file.Key))) throw new ArgumentException(file.Key, nameof(files));

            var temps = new List<string>();
            // Each target a move began, with the backup of the file it replaced, or null where there was none.
            var moved = new List<KeyValuePair<string, string>>();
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
                    catch (IOException ex) when (!(ex is DirectoryNotFoundException))
                    {
                        throw new IOException(Path.GetFileName(target.Key) + Environment.NewLine + ex.Message, ex);
                    }
                }
                stop.ThrowIfCancellationRequested();
                for (int i = 0; i < files.Count; i++)
                {
                    string name = files[i].Key;
                    if (File.Exists(name))
                    {
                        string backup = Beside(name, ".bak");
                        // Listed before the call: a Replace that fails after it moved the old file to its backup puts it back.
                        moved.Add(new KeyValuePair<string, string>(name, backup));
                        try
                        {
                            File.Replace(temps[i], name, backup);
                        }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                        {
                            // Windows' own words name no file, and the user chose only one of them.
                            throw new IOException(product + " could not replace " + Path.GetFileName(name)
                                                  + ". If it is open in another program, close it there, then export again. Nothing was written.", ex);
                        }
                    }
                    else
                    {
                        File.Move(temps[i], name);
                        moved.Add(new KeyValuePair<string, string>(name, null));
                    }
                }
            }
            catch (Exception error)
            {
                RollBack(moved, temps, error);
                throw;
            }
            foreach (KeyValuePair<string, string> done in moved)
                if (done.Value != null) TryDelete(done.Value);
        }

        // A name in the file's folder that no one chose: "~<file>.<8 hex>" and the extension.
        private static string Beside(string file, string extension) =>
            Path.Combine(Path.GetDirectoryName(file), "~" + Path.GetFileName(file) + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + extension);

        internal static void RollBack(IReadOnlyList<KeyValuePair<string, string>> moved, IEnumerable<string> temps, Exception error)
        {
            var failures = new List<string>();
            for (int i = moved.Count - 1; i >= 0; i--)
            {
                string name = moved[i].Key, backup = moved[i].Value;
                if (backup == null)
                {
                    TryDelete(name);
                    continue;
                }
                // Replace can fail before or after moving the original to its backup.
                if (!File.Exists(backup)) continue;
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
                if (File.Exists(file)) File.Delete(file);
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
