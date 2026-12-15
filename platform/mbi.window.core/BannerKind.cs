namespace mbi.window.core
{
    /// <summary>
    /// How much a banner at the top of a page holds back the user's work (#306, part 6c2), which tells the window how
    /// to draw it.
    /// </summary>
    public enum BannerKind
    {
        /// <summary>A fact the user may want, such as the page being read-only.</summary>
        Info,

        /// <summary>Something to look at; the work goes on.</summary>
        Warning,

        /// <summary>
        /// The page's work cannot go on until its cause ends, such as a failed area or a busy host.
        /// </summary>
        StopsWork
    }
}
