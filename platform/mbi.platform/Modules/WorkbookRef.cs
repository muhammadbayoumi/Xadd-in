using System;

namespace mbi.platform.modules
{
    /// <summary>
    /// A workbook as a module may know it (design 2.2.2): an opaque key and a name to show. It holds no COM object and
    /// no path, so a module can neither reach into Excel nor leak where a file lives.
    /// </summary>
    public sealed class WorkbookRef
    {
        /// <summary>Creates a reference from the host's key for the workbook and the name the user sees.</summary>
        public WorkbookRef(string key, string displayName)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
        }

        /// <summary>The host's key for the workbook. Its meaning is the host's; a module only compares it.</summary>
        public string Key { get; }

        /// <summary>The workbook's name as the user sees it.</summary>
        public string DisplayName { get; }
    }
}
