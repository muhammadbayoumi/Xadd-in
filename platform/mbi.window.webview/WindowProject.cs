using System;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;

namespace mbi.window.webview
{
    /// <summary>
    /// A project as one window sees it: all of it is the project's own, but its findings are told on the window's thread. Its checks
    /// end on another one, and the window's tables follow them.
    /// </summary>
    public sealed class WindowProject : IProject, IDisposable
    {
        private readonly IProject _project;
        private readonly WindowFindings _findings;

        /// <param name="project">The project. Whoever opened it closes it, after this is disposed.</param>
        /// <param name="checks">Its checks.</param>
        /// <param name="window">The window.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public WindowProject(IProject project, Validator checks, IShellDispatcher window)
        {
            _project = project ?? throw new ArgumentNullException(nameof(project));
            _findings = new WindowFindings(checks, project.Edits, window);
        }

        /// <inheritdoc/>
        public string Key => _project.Key;

        /// <inheritdoc/>
        public string Name => _project.Name;

        /// <inheritdoc/>
        public EditService Edits => _project.Edits;

        /// <inheritdoc/>
        public IContentHasher Hasher => _project.Hasher;

        /// <inheritdoc/>
        public IFindingsView Findings => _findings;

        /// <inheritdoc/>
        public string ReadOnlyReason => _project.ReadOnlyReason;

        /// <inheritdoc/>
        public void Check() => _project.Check();

        /// <inheritdoc/>
        public ReadResult ReadResults(TableSchema schema) => _project.ReadResults(schema);

        /// <inheritdoc/>
        public ResultSheetsWrite WriteResults(ResultSheetSet results, string inputFingerprint) => _project.WriteResults(results, inputFingerprint);

        /// <summary>Tells no more findings. The project stays open.</summary>
        public void Dispose() => _findings.Dispose();
    }
}
