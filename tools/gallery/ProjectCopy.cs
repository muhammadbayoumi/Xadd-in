using System;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using mbi.window.webview;

namespace mbi.gallery
{
    /// <summary>The window owns the pages and their subscriptions. The caller owns the open project.</summary>
    internal static class ProjectCopy
    {
        private const string PressAgain = ", then press New window again.";

        /// <summary>Said after a refusal for want of tables, where Excel has changes that the file has not.</summary>
        internal const string NotSaved = "Excel has changes in this workbook that are not saved. Save it" + PressAgain;

        /// <summary>Why a workbook's file cannot be read, in words for the user; null where it can be tried.</summary>
        /// <param name="folder">Excel's Path: empty for a workbook that has no file yet.</param>
        /// <param name="whole">Excel's FullName: a web address for one opened from OneDrive or SharePoint.</param>
        internal static string WhyNoFile(string folder, string whole)
        {
            if (string.IsNullOrEmpty(folder)) return "This workbook has no file yet. Save it in Excel" + PressAgain;
            return whole.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? "This workbook is open from OneDrive or SharePoint, and the web window reads only a file on this computer or on a network drive. "
                    + "Save a copy in a folder outside OneDrive, open that copy" + PressAgain
                : null;
        }

        /// <summary>
        /// Opens a file. One that is open already is read again, so that the user sees what was saved since, except where that would lose
        /// what was typed, or where a window shows it: a cell being typed there counts in no project yet.
        /// </summary>
        /// <param name="projects">The open projects.</param>
        /// <param name="path">The file.</param>
        /// <param name="isShown">Whether a window shows the project.</param>
        internal static ProjectOpened Open(Projects projects, string path, Func<OpenProject, bool> isShown)
        {
            ProjectOpened opened = projects.OpenAsync(path).GetAwaiter().GetResult();
            if (!opened.WasOpen || opened.Project.HasUnsavedWork || isShown(opened.Project)) return opened;
            projects.Close(opened.Project);
            return projects.OpenAsync(path).GetAwaiter().GetResult();
        }

        /// <summary>Adds an open copy to a window, with the banner that says so.</summary>
        /// <param name="title">Its title now, for a window that can hold two files of one name; its name where this is null.</param>
        internal static void Add(ProductWindow shown, OpenProject open, IPagedProduct owner, IModuleLog log, Func<string> title = null)
        {
            var project = new WindowProject(open, (Validator)open.Findings, shown.Window, log);
            var pages = owner.CreatePages(project, open.Work);
            shown.Window.Disposed += (s, e) => ModuleGuard.Run(log, "Closing the pages", () =>
            {
                try { pages.Dispose(); }
                finally { project.Dispose(); }
            });

            var banner = new PageBanner("not-saved", "This is a copy of " + open.Name
                + ". Nothing you type here is saved, and closing Excel loses it. Your file does not change.", BannerKind.Info, stays: true);
            foreach (var group in pages.Content.Groups)
                foreach (var element in group.Elements)
                    foreach (var page in element.Pages) page.Show(banner);
            shown.Add(new FrameProject(project, pages, LucideIcons.ShapesOf(owner.Product.Glyph), title));
        }
    }
}
