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
