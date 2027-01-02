using System;
using mbi.platform.projects;
using mbi.window.core;

namespace mbi.window.pages
{
    /// <summary>
    /// What the places of a window's projects (<see cref="ProjectPlaces"/>) ask of the window itself (#1956, task 10). Every member is
    /// called on the window's thread but <see cref="Post"/>, and each answer is given there, once: at once, or later, as a page that
    /// ends its typing in a browser does.
    /// </summary>
    public interface IProjectWindow
    {
        /// <summary>The workbook table shown or selected on this project's current page, or null if there is none.</summary>
        string CurrentTableName(OpenProject project);

        /// <summary>Whether a cell or a new row of the project is open and holds something typed, which is not in its tables yet.</summary>
        bool IsTyping(OpenProject project);

        /// <summary>Finishes the open cell and the new row of the project, as leaving them would.</summary>
        /// <param name="project">The project.</param>
        /// <param name="ended">Null once nothing is open any more, or why the row could not be finished, in words for the user.</param>
        void EndTyping(OpenProject project, Action<string> ended);

        /// <summary>Opens the first unfinished cell of the project, if one remains.</summary>
        void GoToTyping(OpenProject project);

        /// <summary>
        /// Asks for a name and a place for the project's file, with its name and folder of now to begin with. Windows' own dialog asks
        /// before a file that is there may go.
        /// </summary>
        /// <param name="project">The project.</param>
        /// <param name="chosen">
        /// The file with its whole path, or null where the user cancelled; and whether a file is there now that the user said may go.
        /// </param>
        void AskWhere(OpenProject project, Action<string, bool> chosen);

        /// <summary>Asks for a project's file to open.</summary>
        /// <param name="chosen">The file with its whole path, or null where the user cancelled.</param>
        void AskWhatToOpen(Action<string> chosen);

        /// <summary>Asks before unsaved work goes. Cancel has the keys first and is what Esc gives, as in every card (#778).</summary>
        void Ask(ClosingQuestion question, Action<ClosingAnswer> answered);

        /// <summary>Asks before the job of a button runs, on the window's confirm card.</summary>
        void Confirm(ConfirmRequest question, Action<bool> answered);

        /// <summary>Brings a project to the front: it was opened just now, or something of it needs the user.</summary>
        void Show(OpenProject project);

        /// <summary>Minimizes the window to its button in the taskbar: the user goes on in the spreadsheet program.</summary>
        void Minimize();

        /// <summary>Shows the page of the projects (<see cref="ProjectPlaces.Start"/>, <see cref="ProjectPlaces.Rows"/>): it has something to say.</summary>
        void ShowProjects();

        /// <summary>
        /// Runs something on the window's thread, later. Called on any thread, since a save ends on another one. It never throws, and after
        /// the window has closed it does nothing.
        /// </summary>
        void Post(Action action);
    }
}
