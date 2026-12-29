namespace mbi.window.core
{
    /// <summary>
    /// Which of Oxygen's pack families the window is drawn in: the Look row of its Settings sheet (F), F3.3 on the
    /// stage-4 reference sheet (W-S6 part 5b, #961). Clay is the <c>clay</c> family and Mint the <c>supabase</c> one. Mbi is a third choice, never the one at install (the owner, 2026-12-29, #2932).
    /// <see cref="WindowSettings"/> keeps the choice, and the platform's <c>WindowTheme.ForSettings</c> gives its colours.
    /// </summary>
    public enum WindowLook
    {
        /// <summary>
        /// Oxygen's <c>clay</c> pack family, the window's own today (rule <c>app-window-follows-claude</c>, decision
        /// 0029): the value at install.
        /// </summary>
        Clay,

        /// <summary>Oxygen's <c>supabase</c> pack family.</summary>
        Mint,

        /// <summary>The <c>mbi</c> family: from white to black, with no blue.</summary>
        Mbi
    }
}
