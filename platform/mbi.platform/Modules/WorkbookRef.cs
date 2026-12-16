using System;
using mbi.platform.editing;

namespace mbi.platform.modules
{
    /// <summary>
    /// A workbook as a module may know it (design 2.2.2): an opaque key and a name to show. It holds no COM object and
    /// no path, so a module can neither reach into Excel nor leak where a file lives.
    /// </summary>
    public sealed class WorkbookRef : IWorkbookInfo
    {
        /// <summary>Creates a reference from the host's key for the workbook and the name the user sees.</summary>
        public WorkbookRef(string key, string displayName)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
        }

        /// <summary>
        /// The host's key for the workbook. Its meaning is the host's; a module only compares it. The host mints it once
        /// per held <c>Workbook</c> object and never from a name or a path, so it stays the same through Save As, a rename
        /// and View &gt; New Window (design 3.2.1, STATIONX-DESIGN.md:928-930: the key is the held reference; FullName is
        /// for display only). The shell's window registry depends on that: a key that changed would open a second window.
        /// </summary>
        public string Key { get; }

        /// <summary>The workbook's name as the user sees it.</summary>
        public string DisplayName { get; }
    }
}
