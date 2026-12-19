namespace mbi.window.core
{
    /// <summary>
    /// What a sidebar the user turned off leaves beside the page (<see cref="WidthShare.Collapse"/>). The owner's decision
    /// of 2026-12-18 (#807 -7846441125): hidden fully, as Claude's sidebar is, by default; or its icons, as
    /// NavigationView's compact pane is. The row that chooses it comes with F's Window section (#807 -7846513733); until
    /// then nothing sets or stores it outside the tests and the gallery (#807 -7861734826).
    /// </summary>
    public enum SidebarCollapse
    {
        /// <summary>Nothing: the page takes the sidebar's width, as in Claude. The default.</summary>
        Hidden,

        /// <summary>The sidebar's icons, <see cref="WindowSizes.SidebarCompactWidth"/> wide.</summary>
        Icons,
    }
}
