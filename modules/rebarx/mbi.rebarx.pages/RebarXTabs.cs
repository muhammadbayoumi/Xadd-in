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
        internal const string PlanId = "rebarx.plan";
        internal const string PlanTitle = "Plan";
        // The tab was called Details until #2959. Its id is kept: a window knows the tab the user chose by that id, so
        // one chosen in an open window stays chosen, and no text kept on a disk names the tab.
        internal const string DetailsId = "rebarx.details";
        internal const string DetailsTitle = "Properties";
        internal const string HelpId = "rebarx.help";
        internal const string IssuesTitle = "Issues";

        internal static readonly IReadOnlyList<(string Id, string Title)> All =
            Array.AsReadOnly(new[] { (DrawingId, DrawingTitle), (PlanId, PlanTitle),
                (DetailsId, DetailsTitle), (HelpId, "Help"), (IssuesId, IssuesTitle) });

        internal static string OpensWith(string page, string chosen = null)
        {
            if (RebarXPages.Of(page)?.ShowsDrawing != true) return null;
            if (chosen == DrawingId || chosen == PlanId) return chosen;
            return page == RebarXPages.PilesPage ? PlanId : DrawingId;
        }

        internal static DrawingBody Drawing(RebarXSheets sheets, string mark, Action<string> choose,
                                            Func<string, PagePlace> issues = null, string whyNone = null,
                                            PageSelection cage = null, bool onCage = false)
            => PileDrawingBodies.Working(sheets, mark, choose, issues, whyNone, cage, onCage || cage != null);

        internal static DrawingBody Plan(PileDrawingBodies bodies, PileInput input, string version)
            => bodies.Plan(input, version);
    }
}
