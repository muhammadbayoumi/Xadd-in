using System;
using System.Threading.Tasks;

namespace mbi.platform.projects
{
    /// <summary>
    /// What opens and saves projects' files. The core holds no file of its own: <c>mbi.project.file</c> keeps them on a disk (#1956). Its
    /// members may be called on any thread. What goes wrong with a file is an answer with its reason, never an exception.
    /// </summary>
    public interface IProjectFiles
    {
        /// <summary>A file's path in the one form two paths of the same file are compared in, letter case aside.</summary>
        /// <exception cref="ArgumentException"><paramref name="path"/> is no file with its whole path.</exception>
        string WholePath(string path);

        /// <summary>Opens a project's file.</summary>
        /// <param name="format">The product's.</param>
        /// <param name="path">The file, with its whole path.</param>
        Task<ProjectFileOpened> OpenAsync(ProjectFormat format, string path);

        /// <summary>Saves a project.</summary>
        /// <param name="format">The product's.</param>
        /// <param name="path">The file, with its whole path.</param>
        /// <param name="content">What it is to hold.</param>
        /// <param name="version">What the file was when the project last read or wrote it, or null for a file the project has not met: a new one, or Save as.</param>
        /// <param name="over">Whether a file that is there and that the project has not met may go, since the user said so.</param>
        Task<ProjectFileSaved> SaveAsync(ProjectFormat format, string path, ProjectFileContent content, FileVersion version, bool over);

        /// <summary>
        /// The version of a file that another program wrote with this in it, such as Excel with an open workbook of the project. The file was not read, so
        /// the next save looks whether it holds this still.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="content"/> is null.</exception>
        FileVersion Remembered(ProjectFileRead content);
    }

    /// <summary>
    /// What a file was when the project last read or wrote it, so that a save knows whether another program changed it since. Whoever
    /// keeps the files adds what it tells them apart by. One project holds it, and no other.
    /// </summary>
    public abstract class FileVersion
    {
        /// <summary>Says what the file held.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="content"/> is null.</exception>
        protected FileVersion(ProjectFileRead content)
        {
            Content = content ?? throw new ArgumentNullException(nameof(content));
        }

        /// <summary>What the file held.</summary>
        public ProjectFileRead Content { get; private set; }

        /// <summary>The same file, read by a version of the product that knows more tables.</summary>
        internal void ReadAgain(ProjectFileRead content) => Content = content;
    }

    /// <summary>Why a project's file was not opened or saved.</summary>
    public enum FileProblem
    {
        /// <summary>Nothing went wrong.</summary>
        None,

        /// <summary>The file was read, and holds no project this version can open.</summary>
        NotReadable,

        /// <summary>The file is a sound workbook that holds none of the product's tables.</summary>
        NoTables,

        /// <summary>The file is open here as another project.</summary>
        OpenHere,

        /// <summary>The project holds something no .xlsx file can.</summary>
        Content,

        /// <summary>The file must never be saved over: a newer version wrote it.</summary>
        NewerVersion,

        /// <summary>Another program changed the file since the project last read or wrote it.</summary>
        Changed,

        /// <summary>A file of this name is there, and nobody said that it may go.</summary>
        AlreadyThere,

        /// <summary>Another program has the file open.</summary>
        Held,

        /// <summary>The file is marked read-only.</summary>
        ReadOnlyFile,

        /// <summary>The user may not write there.</summary>
        NotAllowed,

        /// <summary>The file is not there.</summary>
        FileGone,

        /// <summary>The folder is not there.</summary>
        FolderGone,

        /// <summary>The path is longer than Windows takes.</summary>
        PathTooLong,

        /// <summary>The drive or the network place does not answer.</summary>
        DriveGone,

        /// <summary>The disk is full.</summary>
        DiskFull,

        /// <summary>The file is kept online only, and could not be fetched.</summary>
        OnlineOnly,

        /// <summary>Anything else.</summary>
        Other,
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
}
