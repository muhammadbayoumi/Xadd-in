using System;

namespace mbi.window.web
{
    /// <summary>The file dialogs and window commands supplied by the host.</summary>
    public interface IWindowHost
    {
        /// <summary>Asks where to save, starting with the project's name and current path, if any.
        /// Returns the chosen path or null, and whether the user approved replacing an existing file. The answer comes once, also on cancellation.</summary>
        void AskWhere(string name, string path, Action<string, bool> chosen);

        /// <summary>Asks which file to open and returns its path, or null on cancellation.</summary>
        void AskWhatToOpen(Action<string> chosen);

        /// <summary>Minimizes the window.</summary>
        void Minimize();

        /// <summary>
        /// The page asks the user something about closing. The window can be minimized then, or behind another: the taskbar closes it there too.
        /// </summary>
        void ComeInSight();
    }
}
