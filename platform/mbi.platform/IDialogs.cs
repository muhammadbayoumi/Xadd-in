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

        /// <summary>Asks the user to confirm an action, on a button that names it, and answers whether they did.</summary>
        bool Confirm(string title, string message, string confirmLabel);
    }
}
