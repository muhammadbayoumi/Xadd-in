namespace mbi.window.core
{
    /// <summary>
    /// Why the window draws a button inactive: the one model's reason (#262, the owner's answer of 2026-12-10). The
    /// window says it in the button's tooltip and in its accessible description, so a user can tell a button whose use
    /// is not decided yet from one that cannot act now.
    /// </summary>
    public enum InactiveReason
    {
        /// <summary>The button is not inactive: it is active, hidden or left out.</summary>
        None,

        /// <summary>
        /// Its use is not decided yet, so its place holds no action (the owner's rule, muhammadbayoumi/oxygen#5,
        /// issuecomment-7492255666).
        /// </summary>
        NotDecided,

        /// <summary>
        /// Its job cannot act now: its condition says no, its background work is still running, or a decided place has no
        /// action yet.
        /// </summary>
        CannotActNow,
    }
}
