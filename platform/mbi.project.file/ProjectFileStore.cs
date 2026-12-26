using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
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

        /// <summary>A file of the save's own that is still in the folder, or null: the project itself where the save could finish nothing, or the old file where it could not be cleared away.</summary>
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

        internal delegate byte[] Writer(ProjectFileFormat format, ProjectFileContent content, out string resultsReason);

        private readonly ProjectFileFormat _format;
        private readonly IProjectDisk _disk;
        private readonly Writer _write;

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
            if (version?.Content.ReadOnlyReason != null) return Not(FileProblem.NewerVersion, version.Content.ReadOnlyReason + " Save the project under another name.");
            string refusal = ProjectFileWriter.Refusal(_format, content);
            if (refusal != null) return Not(FileProblem.Content, refusal);

            string resultsReason;
            byte[] bytes = _write(_format, content, out resultsReason);
            ProjectFileRead written = ProjectFileReader.ReadBytes(bytes, _format);
            if (!Holds(written, content))
                return Not(FileProblem.Other, "The project was not saved: what " + _format.Product + " wrote did not read back as the project. The file that was there is as it was. Please report this.");
            var saved = new FileVersion(HashOf(bytes), written);

            // The file that is there now is the one the project knows, or nothing goes over it.
            bool there = false;
            ProjectFileSaved stop = null;
            Exception error = await Try(() =>
            {
                there = _disk.Exists(path);
                if (there) stop = Stop(path, version, over);
            }, path).ConfigureAwait(false);
            if (error != null) return Failed(error, path, null);
            if (stop != null) return stop;

            string folder = Path.GetDirectoryName(path), own = Path.Combine(folder, "~" + Guid.NewGuid().ToString("N").Substring(0, 8)), file = own + ".new.tmp", backup = own + ".old.tmp";
            // Once: no other program knows this file's name, so none can hold it.
            error = await Try(() => _disk.WriteNew(file, bytes), path, 0).ConfigureAwait(false);
            if (error != null)
            {
                await Clear(file).ConfigureAwait(false);
                return Failed(error, path, null);
            }

            error = await Try(() =>
            {
                if (there) _disk.Replace(file, path, backup);
                else _disk.Move(file, path);
            }, path).ConfigureAwait(false);
            if (error == null || Holds(path, saved.Hash))
                return new ProjectFileSaved(FileProblem.None, null, saved, resultsReason, there && !await Clear(backup).ConfigureAwait(false) ? backup : null);

            // It failed. The file that was there comes first: where Windows had taken it away already, it is put back. Only a disk that shows it
            // loses the new one; a drive that went away shows nothing, and then nothing is deleted.
            if (there && !_disk.Exists(path) && _disk.Exists(backup)) await Try(() => _disk.Move(backup, path), path).ConfigureAwait(false);
            if (there && _disk.Exists(path)) return Failed(error, path, await Clear(file).ConfigureAwait(false) ? null : file);
            if (!there && !_disk.Exists(file)) return Failed(error, path, null);
            return Failed(error, path, file);
        }

        // Why the file that is there may not go, or null.
        private ProjectFileSaved Stop(string path, FileVersion version, bool over)
        {
            string name = "'" + Path.GetFileName(path) + "'";
            if (version == null) return over ? null : Not(FileProblem.AlreadyThere, DiskErrors.Said(FileProblem.AlreadyThere, path, true, null));
            byte[] now = _disk.Read(path, ProjectFileReader.MostBytes);
            if (now != null && HashOf(now) == version.Hash) return null;

            // Excel writes other bytes each time, also when nothing was changed. What counts is what they hold.
            ProjectFileRead read = ProjectFileReader.ReadBytes(now, _format);
            return read.Outcome == FileOutcome.Read && read.ReadOnlyReason == null && read.OpenQuestions == version.Content.OpenQuestions && read.Date1904 == version.Content.Date1904 &&
                   read.Tables.Zip(version.Content.Tables, (a, b) => IsSame(a, b, true)).All(same => same) ? null
                : Not(FileProblem.Changed, "Another program changed " + name + " since this project last read or saved it. Save the project under another name to keep both.");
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

        private ProjectFileSaved Failed(Exception error, string path, string left)
        {
            FileProblem problem = DiskErrors.Meaning(error, path, _disk);
            string reason = DiskErrors.Said(problem, path, true, error);
            return new ProjectFileSaved(problem, left == null ? reason : reason + " Until then the project is in '" + Path.GetFileName(left) + "' in the same folder.", null, null, left);
        }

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

        private static void CheckPath(string path)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            if (string.IsNullOrEmpty(Path.GetFileName(path)) || string.IsNullOrEmpty(Path.GetDirectoryName(path))) throw new ArgumentException("A file with its whole path.", nameof(path));
        }
    }
}
