namespace mbi.window.core
{
    /// <summary>
    /// How strongly the window draws a button: the one model's emphasis (#262, the owner's answer of 2026-12-10). The
    /// three are those of the shell design's ActionEmphasis (docs/stationx/design-shell.md 6.3), which this model
    /// replaces.
    /// </summary>
    public enum ButtonEmphasis
    {
        /// <summary>As the window's buttons are drawn: the default, and the emphasis of a button with no action.</summary>
        Secondary,

        /// <summary>
        /// A page's main action, which A2 holds (the roles the owner approved, muhammadbayoumi/oxygen#5,
        /// issuecomment-7507608871).
        /// </summary>
        Primary,

        /// <summary>Removes or overwrites something, so the window draws it as a warning, as the title menu draws Delete.</summary>
        Destructive,
    }
}
