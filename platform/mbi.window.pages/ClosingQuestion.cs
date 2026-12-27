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
        /// <param name="projects">Those with unsaved work.</param>
        /// <param name="titleOf">A project's name among the others (<see cref="Projects.TitleOf"/>).</param>
        internal ClosingQuestion(IReadOnlyList<OpenProject> projects, Func<OpenProject, string> titleOf)
        {
            bool isOne = projects.Count == 1;
            List<string> noFile = projects.Where(p => p.Path == null).Select(titleOf).ToList();
            Title = "Save the changes to " + (isOne ? titleOf(projects[0]) : Counts.Of(projects.Count, "project")) + "?";
            Message = (isOne ? "" : Names(projects.Select(titleOf).ToList()) + " have changes that are not saved. ")
                    + (noFile.Count == 0 ? "" : Names(noFile) + (noFile.Count == 1 ? " has no file yet, so you name it next. " : " have no file yet, so you name them next. "))
                    + "If you don't save them, they are lost.";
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

        // Three names, and the rest by their count, as the join's banner names cells.
        private static string Names(IReadOnlyList<string> names)
        {
            if (names.Count > 3) return string.Join(", ", names.Take(3)) + " and " + Counts.Number(names.Count - 3) + " more";
            return names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];
        }
    }
}
