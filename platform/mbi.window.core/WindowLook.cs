namespace mbi.window.core
{
    /// <summary>
    /// The colour family chosen in the Look row of the window's Settings sheet (W-S6 part 5b, #961).
    /// <see cref="WindowSettings"/> keeps the choice, and the platform's <c>WindowTheme.ForSettings</c> gives its colours.
    /// </summary>
    public enum WindowLook
    {
        /// <summary>Oxygen's <c>clay</c> pack family.</summary>
        Clay,

        /// <summary>Oxygen's <c>supabase</c> pack family.</summary>
        Mint,

        /// <summary>The window's <c>mbi</c> light and dark packs, the default at install and reset.</summary>
        Mbi
    }
}
