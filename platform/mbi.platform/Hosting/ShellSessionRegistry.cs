using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.modules;

namespace mbi.platform.hosting
{
    /// <summary>
    /// The open shell windows, one per module and workbook (design 3.2.1: a window is keyed by module id and workbook).
    /// The workbook is matched by <see cref="WorkbookRef.Key"/> alone, so a second press finds the window only while the
    /// host keeps that key stable for the workbook (its doc says how). Used on the UI thread only, so it takes no lock.
    /// </summary>
    /// <typeparam name="TWindow">The window type the host keeps.</typeparam>
    public sealed class ShellSessionRegistry<TWindow> where TWindow : class
    {
        private readonly List<Entry> _entries = new List<Entry>();

        /// <summary>How many windows are held.</summary>
        public int Count => _entries.Count;

        /// <summary>Finds the window held for the module and workbook.</summary>
        public bool TryGet(string moduleId, WorkbookRef workbook, out TWindow window)
        {
            var entry = Find(moduleId, workbook);
            window = entry?.Window;
            return entry != null;
        }

        /// <summary>Holds a window for the module and workbook.</summary>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="InvalidOperationException">A window is already held for them.</exception>
        public void Add(string moduleId, WorkbookRef workbook, TWindow window)
        {
            if (moduleId == null) throw new ArgumentNullException(nameof(moduleId));
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            if (window == null) throw new ArgumentNullException(nameof(window));
            if (Find(moduleId, workbook) != null)
                throw new InvalidOperationException("A window is already open for this module and workbook.");
            _entries.Add(new Entry(moduleId, workbook.Key, window));
        }

        /// <summary>
        /// Lets go of the window held for the module and workbook, only when it is <paramref name="window"/> itself, so a
        /// late handle-destroyed of an old window never removes its replacement. Returns whether it removed one.
        /// </summary>
        public bool Remove(string moduleId, WorkbookRef workbook, TWindow window)
        {
            var entry = Find(moduleId, workbook);
            if (entry == null || !ReferenceEquals(entry.Window, window)) return false;
            _entries.Remove(entry);
            return true;
        }

        /// <summary>A copy of the module's windows, in the order they were added.</summary>
        public IReadOnlyList<TWindow> ForModule(string moduleId) =>
            _entries.Where(e => string.Equals(e.ModuleId, moduleId, StringComparison.Ordinal)).Select(e => e.Window).ToList();

        /// <summary>A copy of every window, in the order they were added.</summary>
        public IReadOnlyList<TWindow> All() => _entries.Select(e => e.Window).ToList();

        private Entry Find(string moduleId, WorkbookRef workbook)
        {
            if (moduleId == null || workbook == null) return null;
            return _entries.FirstOrDefault(e =>
                string.Equals(e.ModuleId, moduleId, StringComparison.Ordinal) &&
                string.Equals(e.WorkbookKey, workbook.Key, StringComparison.Ordinal));
        }

        private sealed class Entry
        {
            public Entry(string moduleId, string workbookKey, TWindow window)
            {
                ModuleId = moduleId;
                WorkbookKey = workbookKey;
                Window = window;
            }

            public string ModuleId { get; }

            public string WorkbookKey { get; }

            public TWindow Window { get; }
        }
    }
}
