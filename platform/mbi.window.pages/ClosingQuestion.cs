using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.projects;
using mbi.platform.validation;

namespace mbi.window.pages
{
    /// <summary>What the user says to a <see cref="ClosingQuestion"/>.</summary>
    public enum ClosingAnswer
    {
        /// <summary>Nothing closes.</summary>
        Cancel,

        /// <summary>The projects are saved, then closed.</summary>
        Save,

        /// <summary>What is not saved goes.</summary>
        DontSave,
    }

    /// <summary>The question before projects with unsaved work close (#1956, section 4.4, pictures 13 and 14): once for all of them, by their names.</summary>
    public sealed class ClosingQuestion
    {
        /// <summary>Asks about these projects.</summary>
        /// <param name="projects">Those with unsaved work, and those of which a save is on its way.</param>
        /// <param name="titleOf">A project's name among the others (<see cref="Projects.TitleOf"/>).</param>
        internal ClosingQuestion(IReadOnlyList<OpenProject> projects, Func<OpenProject, string> titleOf)
        {
            bool isOne = projects.Count == 1;
            string Of(IEnumerable<OpenProject> some, string one, string several) => Names(some.Select(titleOf).ToList(), one, several);
            List<OpenProject> changed = projects.Where(p => p.HasUnsavedWork).ToList();
            Title = (changed.Count == 0 ? "Save " : "Save the changes to ") + (isOne ? titleOf(projects[0]) : Counts.Of(projects.Count, "project")) + "?";
            Message = (isOne ? "" : Of(changed, " has changes that are not saved. ", " have changes that are not saved. "))
                    + Of(changed.Where(p => p.Path == null), " has no file yet, so you name it next. ", " have no file yet, so you name them next. ")
                    + Of(projects.Except(changed), " is still being saved. ", " are still being saved. ")
                    + (changed.Count == 0 ? "If you don't save, the file may be missing, or not have everything." : "If you don't save them, they are lost.")
                    + (projects.Any(p => p.HasBook) ? " What went into an open workbook already stays in it." : "");
            Save = isOne ? "Save" : projects.Count == 2 ? "Save both" : "Save all";
        }

        /// <summary>The question.</summary>
        public string Title { get; }

        /// <summary>What the answers do.</summary>
        public string Message { get; }

        /// <summary>The words on the main button, <see cref="ClosingAnswer.Save"/>.</summary>
        public string Save { get; }

        /// <summary>The words on the button that lets the work go.</summary>
        public string DontSave => "Don't save";

        /// <summary>The words on the button that closes nothing.</summary>
        public string Cancel => "Cancel";

        // "Tower A, Ramp and Bridge have changes that are not saved. ", or nothing where there are none.
        private static string Names(IReadOnlyList<string> names, string one, string several) =>
            names.Count == 0 ? "" : JoinWords.All(names) + (names.Count == 1 ? one : several);
    }
}
