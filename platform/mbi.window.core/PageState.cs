namespace mbi.window.core
{
    /// <summary>
    /// What an open page shows in C, the main area, besides its banners (#306, part 6c2). A page shows its banners in
    /// every state.
    /// </summary>
    public enum PageState
    {
        /// <summary>The page shows its content.</summary>
        Content,

        /// <summary>
        /// The page has nothing to show yet, and says what to do (the shell design's <c>EmptyState</c>,
        /// docs/stationx/design-shell.md 5.4).
        /// </summary>
        Empty,

        /// <summary>
        /// The page reads its data (the shell design's <c>LoadingState</c>, docs/stationx/design-shell.md 5.4).
        /// </summary>
        Loading
    }
}
