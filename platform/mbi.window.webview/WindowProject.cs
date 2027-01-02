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
    public sealed class WindowProject : IProject, IProjectData, IDisposable
    {
        private readonly IProject _project;
        private readonly WindowFindings _findings;

        /// <param name="project">The project. Whoever opened it closes it, after this is disposed.</param>
        /// <param name="checks">Its checks.</param>
        /// <param name="window">The window.</param>
        /// <param name="log">Takes what a listener to the findings throws, such as a product's own column.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public WindowProject(IProject project, Validator checks, IShellDispatcher window, IModuleLog log)
        {
            _project = project ?? throw new ArgumentNullException(nameof(project));
            if (window == null) throw new ArgumentNullException(nameof(window));
            _findings = new WindowFindings(checks, project.Edits, new Guarded(window, log));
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
        public ProjectFileResults Results => _project.Results;

        /// <inheritdoc/>
        public ReadResult ReadResults(TableSchema schema) => _project.ReadResults(schema);

        /// <inheritdoc/>
        public ResultSheetsWrite WriteResults(ResultSheetSet results, string inputFingerprint) => _project.WriteResults(results, inputFingerprint);

        /// <summary>The project's own document; null too for a project that keeps none.</summary>
        public string ProjectData => (_project as IProjectData)?.ProjectData;

        /// <inheritdoc/>
        public event Action DataChanged
        {
            add { if (_project is IProjectData data) data.DataChanged += value; }
            remove { if (_project is IProjectData data) data.DataChanged -= value; }
        }

        /// <inheritdoc/>
        /// <exception cref="NotSupportedException">The project keeps no document.</exception>
        public EditTicket ReplaceData(string description, string data) =>
            (_project as IProjectData ?? throw new NotSupportedException("This project keeps no document.")).ReplaceData(description, data);

        /// <summary>The window's dispatcher catches nothing, and what a listener throws would reach Excel.</summary>
        private sealed class Guarded : IShellDispatcher
        {
            private readonly IShellDispatcher _window;
            private readonly IModuleLog _log;

            public Guarded(IShellDispatcher window, IModuleLog log)
            {
                _window = window;
                _log = log;
            }

            public bool IsUiThread => _window.IsUiThread;

            public void Post(Action action) => _window.Post(() => ModuleGuard.Run(_log, "Telling what the checks found", action));
        }

        /// <summary>Tells no more findings. The project stays open.</summary>
        public void Dispose() => _findings.Dispose();
    }
}
