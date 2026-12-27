using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using mbi.platform.projects;

namespace mbi.project.file
{
    /// <summary>Opens and saves the .xlsx files of any product's projects on the disk (<see cref="ProjectFileStore"/>).</summary>
    public sealed class ProjectFiles : IProjectFiles
    {
        // One for each product, since it is the store that lets no save overtake another.
        private readonly Dictionary<ProjectFormat, ProjectFileStore> _stores = new Dictionary<ProjectFormat, ProjectFileStore>();

        /// <inheritdoc/>
        public string WholePath(string path)
        {
            ProjectFileStore.CheckPath(path);
            try
            {
                return Path.GetFullPath(path);
            }
            catch (PathTooLongException)
            {
                // .NET Framework refuses it here already. Opening or saving it says so to the user.
                return path;
            }
        }

        /// <inheritdoc/>
        public Task<ProjectFileOpened> OpenAsync(ProjectFormat format, string path) => StoreOf(format).OpenAsync(path);

        /// <inheritdoc/>
        public Task<ProjectFileSaved> SaveAsync(ProjectFormat format, string path, ProjectFileContent content, FileVersion version, bool over) =>
            StoreOf(format).SaveAsync(path, content, version, over);

        /// <inheritdoc/>
        public FileVersion Remembered(ProjectFileRead content) => new DiskVersion(null, content);

        private ProjectFileStore StoreOf(ProjectFormat format)
        {
            lock (_stores)
            {
                ProjectFileStore store;
                if (!_stores.TryGetValue(format, out store)) _stores.Add(format, store = new ProjectFileStore(format));
                return store;
            }
        }
    }
}
