using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbi.platform.validation;

namespace mbi.platform.hosting
{
    /// <summary>
    /// A project's findings as its window reads them (#1956, task 1). The project takes a result on the thread that finished
    /// it; this tells the window about it inside the window's dispatcher and moves <see cref="Current"/> there too, so a view
    /// never sees the set change before it is told, and its handlers may touch the shell's controls (design 3.3 rule 2).
    /// <para>
    /// It tells the project's latest set only, and only while no newer check waits or runs: a result that a change or a
    /// restart overtook on its way to the window is never shown, since the newer check brings its own. So the difference it
    /// tells is its own, from the set the window last saw.
    /// </para>
    /// </summary>
    public sealed class WindowFindings : IFindingsView, IDisposable
    {
        private readonly Validator _project;
        private readonly EditService _tables;
        private readonly IShellDispatcher _dispatcher;
        private readonly List<ModelChange> _changes = new List<ModelChange>();
        private bool _disposed;

        /// <summary>Follows a project's findings from now on. Created and disposed on the window's thread.</summary>
        /// <param name="project">The project's checks, which may end on any thread.</param>
        /// <param name="tables">The tables they check. They change on the window's thread.</param>
        /// <param name="dispatcher">The window's dispatcher.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public WindowFindings(Validator project, EditService tables, IShellDispatcher dispatcher)
        {
            _project = project ?? throw new ArgumentNullException(nameof(project));
            _tables = tables ?? throw new ArgumentNullException(nameof(tables));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            Current = project.Current;
            _tables.ModelChanged += OnModelChanged;
            _project.Changed += OnChanged;
        }

        /// <inheritdoc/>
        public FindingSet Current { get; private set; }

        /// <inheritdoc/>
        public event EventHandler<FindingsChanged> Changed;

        /// <summary>Stops following; a result already on its way to the window is dropped.</summary>
        public void Dispose()
        {
            _disposed = true;
            _project.Changed -= OnChanged;
            _tables.ModelChanged -= OnModelChanged;
        }

        // The comparison reads a change only for its rekeys, as the project's own does.
        private void OnModelChanged(object sender, ModelChange change)
        {
            if (change.Rekeyed.Count > 0) _changes.Add(change);
        }

        private void OnChanged(object sender, FindingsChanged change) => _dispatcher.Post(Tell);

        private void Tell()
        {
            if (_disposed || _project.Pending) return;
            FindingSet latest = _project.Current;
            if (ReferenceEquals(latest, Current)) return;   // told already, by the result before it
            FindingsChanged change = FindingsDiff.Compare(Current, latest, _changes);
            _changes.Clear();
            Current = latest;
            Changed?.Invoke(this, change);
        }
    }
}
