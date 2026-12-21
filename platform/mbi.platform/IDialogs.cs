namespace mbi.platform
{
    /// <summary>
    /// The one dialog family for modules and the shell (design 2.2.3; it replaces MS's IModuleDialogs and SH's
    /// IShellDialogs). The host implements it over its own dialog helper and decides the owner window: Excel for a
    /// module's host, the window itself inside a module window.
    /// </summary>
    public interface IDialogs
    {
        /// <summary>Tells the user something they need to know, with nothing to decide.</summary>
        void Inform(string title, string message);

        /// <summary>Warns the user of something that went wrong or may go wrong, with nothing to decide.</summary>
        void Warn(string title, string message);

        /// <summary>Tells the user that something failed.</summary>
        void Error(string title, string message);

        /// <summary>
        /// Asks the user to confirm an action, on a button that names it, and answers whether they did. Cancel is the
        /// default. <paramref name="confirmLabel"/> is a short verb phrase in sentence case that names the outcome
        /// ("Apply settings", "Delete table"), 1 to 32 characters with no white space at either end, that fit the
        /// dialog beside Cancel; any other label throws <see cref="System.ArgumentException"/>. The fit is measured at
        /// the display's scale, so a label near the limit can fit at one scale and be refused at another: keep it well
        /// inside. A destructive tone is not offered yet: it is added when the first destructive confirmation appears
        /// (#778, the owner's answer C).
        /// </summary>
        bool Confirm(string title, string message, string confirmLabel);

        /// <summary>
        /// Asks the user where to save a file, as the system's save dialog does, and answers the full path they chose, or
        /// null when they cancelled. The dialog asks before it replaces a file that is there. Nothing is written here: the
        /// caller writes the file (#1315, RebarX's export of sheet 2).
        /// </summary>
        /// <param name="title">The dialog's title, such as the action's label ("Export PDF").</param>
        /// <param name="fileName">The file name the dialog starts with, its extension included.</param>
        /// <param name="filter">The kinds of file the dialog offers, as a WinForms filter ("PDF files (*.pdf)|*.pdf").</param>
        string SaveFile(string title, string fileName, string filter);
    }
}
