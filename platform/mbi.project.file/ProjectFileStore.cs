using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;

namespace mbi.project.file
{
    /// <summary>What a file was when the project last read or wrote it, so that a save knows whether another program changed it since.</summary>
    public sealed class FileVersion
    {
        internal FileVersion(string hash, ProjectFileRead content)
        {
            Hash = hash;
            Content = content;
        }

        /// <summary>What the file held.</summary>
        public ProjectFileRead Content { get; }

        internal string Hash { get; }

        // The bytes a save that began here put in the file's place, or tried to. Where its answer was lost, the next save from here knows them for its
        // own. No other project holds this version, so none takes them for its own.
        internal string Tried { get; set; }
    }

    /// <summary>How opening a project's file ended.</summary>
    public sealed class ProjectFileOpened
    {
        internal ProjectFileOpened(FileProblem problem, string reason, FileVersion version)
        {
            Problem = problem;
            Reason = reason;
            Version = version;
        }

        /// <summary>What went wrong, or <see cref="FileProblem.None"/>.</summary>
        public FileProblem Problem { get; }

        /// <summary>Why the file was not opened, in words for the user; null when it was.</summary>
        public string Reason { get; }

        /// <summary>What was read, to give back with the next save; null when nothing was.</summary>
        public FileVersion Version { get; }
    }

    /// <summary>How saving a project's file ended. Where it was not saved, the file that was there is as it was.</summary>
    public sealed class ProjectFileSaved
    {
        internal ProjectFileSaved(FileProblem problem, string reason, FileVersion version, string resultsReason, string left)
        {
            Problem = problem;
            Reason = reason;
            Version = version;
            ResultsReason = resultsReason;
            Left = left;
        }

        /// <summary>What went wrong, or <see cref="FileProblem.None"/> when the project is saved.</summary>
        public FileProblem Problem { get; }

        /// <summary>Why the project was not saved, in words for the user; null when it was.</summary>
        public string Reason { get; }

        /// <summary>What the file holds now, to give back with the next save; null when the project was not saved.</summary>
        public FileVersion Version { get; }

        /// <summary>Why the project was saved without its result sheets, in words for the user, or null.</summary>
        public string ResultsReason { get; }

        /// <summary>A file of the save's own that is still in the folder, or null: the project itself or a part of it where the save could finish nothing, or the old file where it could not be cleared away. <see cref="Reason"/> says which.</summary>
        public string Left { get; }
    }

    /// <summary>
    /// Opens and saves a project's .xlsx file so that no failure costs the file that was there (#1956, section 4.3 of its design). The new file
    /// is written beside the old one and read back first, and takes its place only then, while the old one is kept under another name. A
    /// pause between two tries holds up no thread, but the disk itself does, so a window calls it away from its own thread.
    /// </summary>
    public sealed class ProjectFileStore
    {
        // How long a save waits for a program that holds the file for a moment, such as a virus scanner: 1.5 s in all, this design's own number.
        private static readonly int[] Pauses = { 50, 100, 200, 400, 750 };

        // How many names of its own a save tries before it says that there is none free.
        private const int MostNames = 200;

        internal delegate byte[] Writer(ProjectFileFormat format, ProjectFileContent content, out string resultsReason);

        private readonly ProjectFileFormat _format;
        private readonly IProjectDisk _disk;
        private readonly Writer _write;
        private readonly SemaphoreSlim _one = new SemaphoreSlim(1, 1);


        /// <summary>Opens and saves a product's files.</summary>
        /// <param name="format">What the product says of its file.</param>
        /// <exception cref="ArgumentNullException"><paramref name="format"/> is null.</exception>
        public ProjectFileStore(ProjectFileFormat format) : this(format, WindowsDisk.Instance) { }

        // A test gives a disk that fails, or a writer that writes something else.
        internal ProjectFileStore(ProjectFileFormat format, IProjectDisk disk, Writer write = null)
        {
            _format = format ?? throw new ArgumentNullException(nameof(format));
            _disk = disk;
            _write = write ?? ProjectFileWriter.Write;
        }

        /// <summary>Opens a project's file. Another program may have it open: what it saved last is read.</summary>
        /// <param name="path">The file, with its whole path.</param>
        public async Task<ProjectFileOpened> OpenAsync(string path)
        {
            CheckPath(path);
            byte[] bytes = null;
            Exception error = await Try(() => bytes = _disk.Read(path, ProjectFileReader.MostBytes), path).ConfigureAwait(false);
            if (error != null)
            {
                FileProblem problem = DiskErrors.Meaning(error, path, _disk);
                return new ProjectFileOpened(problem, DiskErrors.Said(problem, path, false, error), null);
            }
            ProjectFileRead read = ProjectFileReader.ReadBytes(bytes, _format);
            return read.Outcome == FileOutcome.Read ? new ProjectFileOpened(FileProblem.None, null, new FileVersion(HashOf(bytes), read))
                : new ProjectFileOpened(FileProblem.NotReadable, read.Reason, null);
        }

        /// <summary>Saves a project.</summary>
        /// <param name="path">The file, with its whole path.</param>
        /// <param name="content">What it is to hold.</param>
        /// <param name="version">What the file was when the project last read or wrote it, or null for a file the project has not met: a new one, or Save as.</param>
        /// <param name="over">Whether a file that is there and that the project has not met may go, since the user said so.</param>
        public async Task<ProjectFileSaved> SaveAsync(string path, ProjectFileContent content, FileVersion version, bool over = false)
        {
            CheckPath(path);
            if (content == null) throw new ArgumentNullException(nameof(content));

            // One save at a time: a later one never overtakes one that waits for a held file.
            await _one.WaitAsync().ConfigureAwait(false);
            try
            {
                return await SaveOne(path, content, version, over).ConfigureAwait(false);
            }
            finally
            {
                _one.Release();
            }
        }

        private async Task<ProjectFileSaved> SaveOne(string path, ProjectFileContent content, FileVersion version, bool over)
        {
            if (version?.Content.ReadOnlyReason != null) return Not(FileProblem.NewerVersion, version.Content.ReadOnlyReason + UnderAnotherName);
            string refusal = ProjectFileWriter.Refusal(_format, content);
            if (refusal != null) return Not(FileProblem.Content, refusal);

            string resultsReason;
            byte[] bytes = _write(_format, content, out resultsReason);
            ProjectFileRead written = ProjectFileReader.ReadBytes(bytes, _format);
            if (!Holds(written, content))
                return Not(FileProblem.Other, "The project was not saved: what " + _format.Product + " wrote did not read back as the project. The file that was there is as it was. Please report this.");
            var saved = new FileVersion(HashOf(bytes), written);

            // The file that is there now is the one the project knows, or nothing goes over it.
            var old = new OldFile();
            Exception error = await Try(() => Look(path, version, over, saved.Hash, old), path).ConfigureAwait(false);
            if (error != null) return Failed(error, path, false, null, null);
            if (old.Stop != null) return old.Stop;
            if (old.IsSaved) return new ProjectFileSaved(FileProblem.None, null, saved, resultsReason, null);

            // Beside it, under a name of its own.
            string file;
            for (int i = 0; ; i++)
            {
                bool made = false;
                file = OwnName(path);

                // Once: no other program knows this name, so none can hold the file.
                error = await Try(() => _disk.WriteNew(file, bytes, () => made = true), path, 0).ConfigureAwait(false);
                if (error == null) break;
                if (made) return Failed(error, path, false, null, null, true, await Clear(file).ConfigureAwait(false) ? null : file);
                if (DiskErrors.Meaning(error, path, _disk) != FileProblem.AlreadyThere) return Failed(error, path, false, null, null);
                if (i == MostNames) return NoName(path, null);
            }
            string backup = OwnName(path);
            for (int i = 0; backup == file || _disk.Exists(backup); i++)
            {
                // Never one that is there: Windows would put the old file over it.
                if (i == MostNames) return NoName(path, await Clear(file).ConfigureAwait(false) ? null : file);
                backup = OwnName(path);
            }

            // In its place. While it waits for a program that holds the old file, that program may save it, so it is looked at again each time.
            if (version != null) version.Tried = saved.Hash;
            bool asked = false;
            error = await Try(() =>
            {
                Look(path, version, over, saved.Hash, old);
                if (old.Stop != null || old.IsSaved) return;
                asked |= old.There;
                if (old.There) _disk.Replace(file, path, backup);
                else _disk.Move(file, path);
            }, path).ConfigureAwait(false);
            if (error == null && old.Stop != null)
                return new ProjectFileSaved(old.Stop.Problem, old.Stop.Reason, null, null, await Clear(file).ConfigureAwait(false) ? null : file);
            if (error == null || Holds(path, saved.Hash))
            {
                string left = await Clear(file).ConfigureAwait(false) ? null : file;
                return asked && old.There ? await SetAside(path, file, backup, old, saved, resultsReason, left).ConfigureAwait(false)
                    : new ProjectFileSaved(FileProblem.None, null, saved, resultsReason, left);
            }

            // It failed. The file that was there comes first: where Windows had taken it away already, it is put back. Only a disk that shows a file
            // in the project's place loses the new one; a drive that went away shows nothing, and then nothing is deleted.
            if (asked && !_disk.Exists(path) && _disk.Exists(backup)) await Try(() => _disk.Move(backup, path), path).ConfigureAwait(false);
            if (_disk.Exists(path)) return Failed(error, path, true, await Clear(file).ConfigureAwait(false) ? null : file, asked && _disk.Exists(backup) ? backup : null);
            bool shown = _disk.Exists(file);
            return Failed(error, path, true, file, asked && (!shown || _disk.Exists(backup)) ? backup : null, shown);
        }

        // The old file, which now has the backup's name, goes; but not before it is seen to be the one that was looked at. Another program can have
        // saved in the moment between, and then what it saved is put back.
        private async Task<ProjectFileSaved> SetAside(string path, string file, string backup, OldFile old, FileVersion saved, string resultsReason, string left)
        {
            byte[] aside = null;
            Exception error = await Try(() => aside = _disk.Read(backup, ProjectFileReader.MostBytes), backup).ConfigureAwait(false);
            if (error != null) return new ProjectFileSaved(FileProblem.None, null, saved, resultsReason, backup);
            if ((aside == null ? null : HashOf(aside)) == old.Hash)
                return new ProjectFileSaved(FileProblem.None, null, saved, resultsReason, await Clear(backup).ConfigureAwait(false) ? left : backup);

            string name = "'" + Path.GetFileName(path) + "'";
            error = await Try(() => _disk.Replace(backup, path, file), path).ConfigureAwait(false);
            if (error == null || (aside != null && Holds(path, HashOf(aside))))
            {
                // What that took away in turn is this project, which goes; or something saved a moment later still, which does not.
                if (Holds(file, saved.Hash) || !_disk.Exists(file)) return new ProjectFileSaved(FileProblem.Changed, Changed(name), null, null, await Clear(file).ConfigureAwait(false) ? null : file);
                return new ProjectFileSaved(FileProblem.Changed, Changed(name) + " It was saved there twice, and the other one is kept in " + Kept(file), null, null, file);
            }
            return new ProjectFileSaved(FileProblem.Changed, "Another program saved " + name + " at the same moment, and " + name + " now holds this project. What the other one saved is kept in " + Kept(backup), null, null, backup);
        }

        // What stands at the project's path, as a save finds it.
        private sealed class OldFile
        {
            internal bool There;

            // Of its bytes; null where they are too many to be a project's.
            internal string Hash;

            // Of the bytes that were found to be ones that may go.
            internal string Known;

            // It holds the very bytes being saved.
            internal bool IsSaved;

            // Why it may not go, or null.
            internal ProjectFileSaved Stop;
        }

        private void Look(string path, FileVersion version, bool over, string saving, OldFile old)
        {
            old.Stop = null;
            old.IsSaved = false;
            old.Hash = null;
            old.There = _disk.Exists(path);
            if (!old.There) return;
            if (version == null && !over)
            {
                old.Stop = Not(FileProblem.AlreadyThere, DiskErrors.Said(FileProblem.AlreadyThere, path, true, null));
                return;
            }
            byte[] now = _disk.Read(path, ProjectFileReader.MostBytes);
            old.Hash = now == null ? null : HashOf(now);
            old.IsSaved = old.Hash == saving;

            // The one the project knows, one found good a moment ago, or one a save of this project's wrote though its answer was lost.
            if (old.IsSaved || (now != null && (old.Hash == version?.Hash || old.Hash == old.Known || old.Hash == version?.Tried))) old.Known = old.Hash;
            if (now != null && old.Hash == old.Known) return;

            ProjectFileRead read = ProjectFileReader.ReadBytes(now, _format);
            if (read.ReadOnlyReason != null) old.Stop = Not(FileProblem.NewerVersion, read.ReadOnlyReason + UnderAnotherName);
            else if (version != null && !IsSame(read, version.Content)) old.Stop = Not(FileProblem.Changed, Changed("'" + Path.GetFileName(path) + "'"));
            else old.Known = old.Hash;
        }

        // Excel writes other bytes each time, also when nothing was changed. What counts is what they hold.
        private static bool IsSame(ProjectFileRead read, ProjectFileRead known) =>
            read.Outcome == FileOutcome.Read && read.OpenQuestions == known.OpenQuestions && read.Date1904 == known.Date1904 && read.Tables.Zip(known.Tables, (a, b) => IsSame(a, b, true)).All(same => same);

        private const string UnderAnotherName = " Save the project under another name.";

        private static string Changed(string name) => "Another program changed " + name + " since this project last read or saved it. Save the project under another name to keep both.";

        // A name beside the project's file that is no longer than its own, so that a path Windows takes for the one is taken for the other. The ending
        // keeps OneDrive from sending it anywhere.
        private static string OwnName(string path)
        {
            const string Letters = "0123456789abcdefghijklmnopqrstuvwxyz";
            byte[] random = Guid.NewGuid().ToByteArray();
            int length = Math.Max(1, Math.Min(8, Path.GetFileName(path).Length - "~.tmp".Length));
            return Path.Combine(Path.GetDirectoryName(path), "~" + new string(random.Take(length).Select(b => Letters[b % Letters.Length]).ToArray()) + ".tmp");
        }

        // A disk call, tried again for a short while where another program holds the file. The error, or null.
        private async Task<Exception> Try(Action call, string path, int pauses = int.MaxValue)
        {
            for (int i = 0; ; i++)
            {
                try
                {
                    call();
                    return null;
                }
                catch (Exception error) when (DiskErrors.IsOfTheDisk(error))
                {
                    if (i == Math.Min(pauses, Pauses.Length) || DiskErrors.Meaning(error, path, _disk) != FileProblem.Held) return error;
                }
                await _disk.Pause(Pauses[i]).ConfigureAwait(false);
            }
        }

        // Deletes a file of the save's own; whether it is gone. It is not asked first whether it is there: a disk that cannot tell says no, and the
        // file would be left with nothing said. Windows takes the deletion of a file that is not there for done.
        private async Task<bool> Clear(string file) => await Try(() => _disk.Delete(file), file).ConfigureAwait(false) == null;

        // Whether the file on the disk is the one just written, whatever Windows said of putting it there: a network can lose the answer alone.
        private bool Holds(string path, string hash)
        {
            try
            {
                byte[] now = _disk.Exists(path) ? _disk.Read(path, ProjectFileReader.MostBytes) : null;
                return now != null && HashOf(now) == hash;
            }
            catch (Exception error) when (DiskErrors.IsOfTheDisk(error))
            {
                return false;
            }
        }

        private static ProjectFileSaved Not(FileProblem problem, string reason) => new ProjectFileSaved(problem, reason, null, null, null);

        // A save that failed: why, and where the project, and the file that was there, are kept meanwhile.
        private ProjectFileSaved Failed(Exception error, string path, bool besideIt, string left, string old, bool shown = true, string part = null)
        {
            FileProblem problem = DiskErrors.Meaning(error, path, _disk);
            string reason = DiskErrors.Said(problem, path, true, error, besideIt);
            string kept = shown ? " is kept in " : " may be in ";
            if (left != null) reason += " The project" + kept + Kept(left);
            if (old != null) reason += " The file that was there" + kept + Kept(old);
            if (part != null) reason += " A part of the project that was written before this is left in '" + Path.GetFileName(part) + "' in the same folder. It is of no use and can be deleted.";
            return new ProjectFileSaved(problem, reason, null, null, left ?? part);
        }

        private static string Kept(string file) => "'" + Path.GetFileName(file) + "' in the same folder. To open it, give it the ending .xlsx.";

        private static ProjectFileSaved NoName(string path, string left) => new ProjectFileSaved(FileProblem.Other, "'" + Path.GetFileName(path) +
            "' could not be saved: its folder is full of files with names like '~a.tmp', which a save needs for a moment. Clear them away, then save again.", null, null, left);

        // Whether a file read back is the project it was written from: every value, under the headers the writer gives, and in its row.
        private static bool Holds(ProjectFileRead read, ProjectFileContent content) =>
            read.Outcome == FileOutcome.Read && read.Missing.Count == 0 && read.Unread.Count == 0 && read.OpenQuestions == content.OpenQuestions && read.Date1904 == content.Date1904 &&
            read.Tables.All(table => IsSame(table, content.Tables.First(t => t.TableId == table.TableId), false));

        // Two tables cell by cell. Rows that are blank at the end are no data. As written, a header can have a new name, an error the name a file has for
        // it, and a number can be read one bit off by .NET Framework.
        private static bool IsSame(TableContent read, TableContent other, bool exactly)
        {
            IReadOnlyList<string> headers = exactly ? other.Headers : ProjectFileWriter.ColumnNames(other.Headers);
            if (!read.Headers.SequenceEqual(headers, StringComparer.Ordinal)) return false;
            for (int r = 0; r < Math.Max(read.Rows.Count, other.Rows.Count); r++)
            {
                for (int c = 0; c < headers.Count; c++)
                {
                    CellValue a = r < read.Rows.Count ? read.Rows[r][c] : CellValue.Empty, b = r < other.Rows.Count ? other.Rows[r][c] : CellValue.Empty;
                    if (a.Equals(b)) continue;
                    if (exactly || a.Kind != b.Kind) return false;
                    if (a.Kind == CellKind.Error) continue;
                    if (a.Kind != CellKind.Number || Math.Abs(a.Number - b.Number) > Math.Abs(b.Number) * 1e-15) return false;
                }
            }
            return true;
        }

        private static string HashOf(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(bytes));
        }

        // Refused before anything is written: a name Windows does not take, or a path that would mean another folder a moment later.
        private static void CheckPath(string path)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            int slash = path.LastIndexOfAny(new[] { '\\', '/' });
            string root = path.IndexOfAny(Path.GetInvalidPathChars()) >= 0 ? string.Empty : Path.GetPathRoot(path);
            if (slash < 0 || slash == path.Length - 1 || path.IndexOfAny(Path.GetInvalidFileNameChars(), slash + 1) >= 0 || !(root.StartsWith(@"\\", StringComparison.Ordinal) || root.Length == 3))
                throw new ArgumentException("A file with its whole path.", nameof(path));
        }
    }
}
