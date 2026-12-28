using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace mbi.platform.projects
{
    /// <summary>
    /// The unsaved work of one project, as it is kept beside its file so that it comes back when the program ended without a save
    /// (#1956, section 4.4): the project as it is, and what a save after it came back needs to go on as if nothing had happened.
    /// </summary>
    public sealed class RecoveryCopy
    {
        /// <summary>Puts a copy together.</summary>
        /// <param name="product">Its product, by <see cref="ProjectFormat.Product"/>.</param>
        /// <param name="name">The project's name.</param>
        /// <param name="path">Its file, with its whole path, or null while it has none.</param>
        /// <param name="keptAt">When it was as it is here.</param>
        /// <param name="content">Its tables and the questions that wait. No results: they are worked out again.</param>
        /// <param name="version">What its file was when it was last read or written here, or null where it has none.</param>
        /// <param name="names">For each table, the rows of <paramref name="version"/> it knows still: the name there, and the name now.</param>
        /// <param name="isFileOther">Whether its file is another one than <paramref name="version"/> by now, which could not be taken in.</param>
        /// <exception cref="ArgumentNullException">An argument but the path and the version is null.</exception>
        public RecoveryCopy(string product, string name, string path, DateTimeOffset keptAt, ProjectFileContent content, FileVersion version,
                            IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> names, bool isFileOther = false)
        {
            Product = product ?? throw new ArgumentNullException(nameof(product));
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Path = path;
            KeptAt = keptAt;
            Content = content ?? throw new ArgumentNullException(nameof(content));
            Version = version;
            Names = names ?? throw new ArgumentNullException(nameof(names));
            IsFileOther = isFileOther;
        }

        /// <summary>Its product, by <see cref="ProjectFormat.Product"/>.</summary>
        public string Product { get; }

        /// <summary>The project's name.</summary>
        public string Name { get; }

        /// <summary>Its file, or null while it has none.</summary>
        public string Path { get; }

        /// <summary>When the project was as it is here.</summary>
        public DateTimeOffset KeptAt { get; }

        /// <summary>Its tables and the questions that wait.</summary>
        public ProjectFileContent Content { get; }

        /// <summary>What its file was when it was last read or written here, or null where it has none.</summary>
        public FileVersion Version { get; }

        /// <summary>For each table, the rows of <see cref="Version"/> it knows still: the name there, and the name now.</summary>
        public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Names { get; }

        /// <summary>Whether its file is another one than <see cref="Version"/> by now, which could not be taken in. Then the project is unsaved, whatever it holds.</summary>
        public bool IsFileOther { get; }
    }

    /// <summary>
    /// What keeps the copies of unsaved work. The core holds no file of its own: <c>mbi.project.file</c> keeps them on a disk. Its members may
    /// be called on any thread. What goes wrong is an answer in words, never an exception, and the project goes on without its copy.
    /// </summary>
    public interface IRecoveryCopies
    {
        /// <summary>Keeps a copy, in place of the one that has this id. One that could not be written leaves the one before it.</summary>
        /// <returns>Why it was not kept, or null.</returns>
        Task<string> KeepAsync(string id, RecoveryCopy copy);

        /// <summary>Lets a copy go, so that it never comes back. One that is not there is no fault.</summary>
        /// <returns>Why it can still come back, or null.</returns>
        Task<string> ForgetAsync(string id);

        /// <summary>
        /// Takes over the copies of programs that have ended: from here on they are this program's, under the ids they have, and no other
        /// program is given them while it runs. One that cannot be read, or that a newer version wrote, stays where it is and is not told of.
        /// </summary>
        /// <returns>The copies by their ids, the newest first.</returns>
        Task<IReadOnlyList<KeyValuePair<string, RecoveryCopy>>> TakeOverAsync();
    }
}
