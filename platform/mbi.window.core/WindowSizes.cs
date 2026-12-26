namespace mbi.window.core
{
    /// <summary>
    /// The window's sizes, in logical pixels at 100 % display scale, which the window scales by its DPI. The owner
    /// approved them on 2026-12-09, the page's floor included (muhammadbayoumi/oxygen#5, issuecomment-7550606294), all
    /// but the top row's height, which came with the roles of the parts on 2026-12-08 (issuecomment-7508587188). The
    /// rest were measured on 2026-12-09 in Claude 18.57950.1 for Windows and set beside Supabase and Microsoft's
    /// guidance (issuecomment-7549358657). The window copies Claude's on the owner's order of 2026-12-07
    /// (issuecomment-7483463136), which the design profile does not follow yet (#234). A width counts its part's 1-pixel
    /// edge, and a height its part's 1-pixel line. <see cref="WidthShare"/> shares the window's width by them.
    /// </summary>
    public static class WindowSizes
    {
        /// <summary>
        /// The window's narrowest width, as Claude's: room for a side pane at its narrowest beside the page at its floor.
        /// </summary>
        public const int MinimumWidth = 600;

        /// <summary>
        /// The sidebar's width when the window opens: 320, NavigationView's <c>OpenPaneLength</c>. Fluent's value, not
        /// measured in Claude: the owner chose Fluent's values over measuring (#181 -7740804949, -7741202976); Oxygen rule
        /// app-window-widths-from-fluent (decision 0031). Today's window does not drag it; the web window does, from
        /// <see cref="SidebarNarrowest"/> to <see cref="SidebarWidest"/>.
        /// </summary>
        public const int SidebarWidth = 320;

        /// <summary>
        /// The narrowest the web window's sidebar is dragged, and narrows to before it hides: 216, measured in the owner's
        /// picture of Claude's window with its edges dragged, 2026-12-26 (#1969 -8095263006).
        /// </summary>
        public const int SidebarNarrowest = 216;

        /// <summary>The widest the web window's sidebar is dragged: 420, from the same pictures (#1969 -8095263006).</summary>
        public const int SidebarWidest = 420;

        /// <summary>
        /// The sidebar's width with its icons only: 48, NavigationView's <c>CompactPaneLength</c>, which its menu button
        /// closes the open pane to in <c>Left</c> mode
        /// (https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.navigationview.compactpanelength).
        /// Fluent's value, not measured in Claude, and Supabase's too (<c>SIDEBAR_WIDTH_ICON</c>, <c>sidebar.tsx@86c813ec:22</c>):
        /// the owner's answer, #181 -7741202976; Oxygen's mandate. Where it shows, <see cref="WidthShare"/> says (#807).
        /// </summary>
        public const int SidebarCompactWidth = 48;

        /// <summary>
        /// The side pane's width when it opens: 320, SplitView's <c>OpenPaneLength</c> default
        /// (https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.splitview.openpanelength).
        /// The owner answered "320 by default, no drag" (#181 -7741202976); Claude gives no default, as its pane is dragged,
        /// so Clay takes Fluent's (Oxygen rule app-window-source-per-pack, decision 0034). It narrows to
        /// <see cref="SidePaneNarrowest"/> by <see cref="WidthShare"/>'s rule. Today's window's only: the web window drags
        /// the pane, which opens at <see cref="DraggedSidePaneNarrowest"/>.
        /// </summary>
        public const int SidePaneWidth = 320;

        /// <summary>
        /// The web window's side pane as it opens, and the narrowest its edge is dragged: 332, from the owner's pictures of
        /// Claude's window, 2026-12-26 (#1969 -8095263006). A window that narrows still takes it down to
        /// <see cref="SidePaneNarrowest"/>.
        /// </summary>
        public const int DraggedSidePaneNarrowest = 332;

        /// <summary>
        /// The window's shortest height, as Claude's. At it the page keeps 315 between the top row and the status line.
        /// </summary>
        public const int MinimumHeight = 400;

        /// <summary>
        /// The page's narrowest width, and the one change from Claude, whose page shrank to 91 beside an open side pane.
        /// It is WCAG 2.2's reflow width (1.4.10, Level AA), which WCAG2ICT applies to software as written.
        /// </summary>
        public const int PageFloor = 320;

        /// <summary>The side pane's narrowest width: what the window's minimum width leaves beside the page's floor.</summary>
        public const int SidePaneNarrowest = 280;

        /// <summary>The Activity panel's width, as Claude's.</summary>
        public const int ActivityPanelWidth = 320;

        /// <summary>The narrowest window that shows the Activity panel. Under it the panel hides by itself, as Claude's does.</summary>
        public const int ActivityPanelShownFrom = 1040;

        /// <summary>The widest window that hides the sidebar, as Claude's does: shown at 701, hidden at 700.</summary>
        public const int SidebarHiddenUpTo = 700;

        /// <summary>
        /// The top row's height: 44, as the roles of the parts give it (issuecomment-7507608871), and its 1-pixel line,
        /// both as measured in Claude (issuecomment-7483940503).
        /// </summary>
        public const int TopRowHeight = 45;

        /// <summary>The status line's height, under the page only, as Claude's line is and Supabase's footer.</summary>
        public const int StatusLineHeight = 40;
    }
}
