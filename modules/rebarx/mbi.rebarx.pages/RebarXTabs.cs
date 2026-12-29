using System;
using System.Collections.Generic;
using mbi.rebarx.ui;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    /// <summary>The side tabs in window order. The caller owns the choices and the project's drawings.</summary>
    internal static class RebarXTabs
    {
        internal const string IssuesId = "rebarx.issues";
        internal const string DrawingId = "rebarx.drawing";
        internal const string DrawingTitle = "Drawing";
        // The tab was called Details until #2959. Its id is kept: a window knows the tab the user chose by that id, so
        // one chosen in an open window stays chosen, and no text kept on a disk names the tab.
        internal const string DetailsId = "rebarx.details";
        internal const string DetailsTitle = "Properties";
        internal const string HelpId = "rebarx.help";
        internal const string IssuesTitle = "Issues";

        internal static readonly IReadOnlyList<(string Id, string Title)> All =
            Array.AsReadOnly(new[] { (DrawingId, DrawingTitle),
                (DetailsId, DetailsTitle), (HelpId, "Help"), (IssuesId, IssuesTitle) });

        internal static string OpensWith(string page) => RebarXPages.Of(page)?.ShowsDrawing == true ? DrawingId : null;

        internal static DrawingBody Drawing(RebarXSheets sheets, string mark, Action<string> choose,
                                            PageSelection cage = null, PileDrawingBodies bodies = null, string whyNone = null,
                                            Func<string, PagePlace> issues = null, bool onCage = false, bool onPiles = false, RebarXRead read = null)
            => (bodies ?? new PileDrawingBodies()).Working(sheets, mark, choose, issues, whyNone, cage, onCage || cage != null, onPiles, read);
    }
}
