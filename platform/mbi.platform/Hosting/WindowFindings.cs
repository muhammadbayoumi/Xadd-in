using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbi.platform.validation;

namespace mbi.platform.hosting
{
    /// <summary>
    /// A project's findings as its window reads them (#1956, task 1). The project takes a result on the thread that finished
    /// it; this posts each change to the window's dispatcher and moves <see cref="Current"/> there too, so a view never sees
    /// the set change before it is told, and its handlers may touch the shell's controls (design 3.3 rule 2).
    /// <para>
    /// A result that reaches the window after a newer change of the tables is held, never shown alone: that change brings a
    /// new run, and the held result is told with the new one, in order, so each difference still starts from the set before it.
    /// </para>
    /// </summary>
    public sealed class WindowFindings : IFindingsView, IDisposable
    {
        private readonly IFindingsView _project;
        private readonly EditService _tables;
        private readonly IShellDispatcher _dispatcher;
        private readonly Queue<FindingsChanged> _held = new Queue<FindingsChanged>();
        private bool _disposed;

        /// <summary>Follows a project's findings from now on. Created and disposed on the window's thread.</summary>
        /// <param name="project">The project's findings, which may change on any thread.</param>
        /// <param name="tables">The tables the findings are about.</param>
        /// <param name="dispatcher">The window's dispatcher.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public WindowFindings(IFindingsView project, EditService tables, IShellDispatcher dispatcher)
        {
            _project = project ?? throw new ArgumentNullException(nameof(project));
            _tables = tables ?? throw new ArgumentNullException(nameof(tables));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            Current = project.Current;
            _project.Changed += OnChanged;
        }

        /// <inheritdoc/>
        public FindingSet Current { get; private set; }

        /// <inheritdoc/>
        public event EventHandler<FindingsChanged> Changed;

        /// <summary>Stops following; a change already on its way to the window is dropped.</summary>
        public void Dispose()
        {
            _disposed = true;
            _project.Changed -= OnChanged;
        }

        private void OnChanged(object sender, FindingsChanged change) => _dispatcher.Post(() =>
        {
            if (_disposed) return;
            _held.Enqueue(change);
            if (change.Current.InputFingerprint != _tables.Current.Fingerprint) return;
            while (_held.Count > 0 && !_disposed)
            {
                FindingsChanged next = _held.Dequeue();
                Current = next.Current;
                Changed?.Invoke(this, next);
            }
        });
    }
}
