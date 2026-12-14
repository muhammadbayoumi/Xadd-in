using System;

namespace mbi.platform.modules
{
    /// <summary>
    /// One press of a module's entry button (design 2.2.2): which command, the workbook behind the window it came from,
    /// and that window. A later button is a new command id, not a change to the contract.
    /// </summary>
    public sealed class EntryContext
    {
        /// <summary>Creates the context of one press.</summary>
        public EntryContext(string commandId, WorkbookRef workbook, IntPtr ownerWindow)
        {
            CommandId = commandId ?? throw new ArgumentNullException(nameof(commandId));
            Workbook = workbook;
            OwnerWindow = ownerWindow;
        }

        /// <summary>The entry command pressed, such as "open".</summary>
        public string CommandId { get; }

        /// <summary>The workbook behind the window the press came from; null when there is none.</summary>
        public WorkbookRef Workbook { get; }

        /// <summary>The handle of the window the press came from (design 3.2.1).</summary>
        public IntPtr OwnerWindow { get; }
    }
}
