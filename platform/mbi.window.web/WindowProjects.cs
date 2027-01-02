using System;
using mbi.platform.projects;

namespace mbi.window.web
{
    /// <summary>The host's project list, page factory and optional spreadsheet program.</summary>
    public sealed class WindowProjects
    {
        /// <summary>Supplies the projects and how to make their pages for this window.</summary>
        public WindowProjects(Projects projects, Func<OpenProject, FrameProject> make, ISpreadsheet program = null)
        {
            Projects = projects ?? throw new ArgumentNullException(nameof(projects));
            Make = make ?? throw new ArgumentNullException(nameof(make));
            Program = program;
        }

        internal Projects Projects { get; }
        internal Func<OpenProject, FrameProject> Make { get; }
        internal ISpreadsheet Program { get; }
    }
}
