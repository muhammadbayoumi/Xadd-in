namespace mbi.window.core
{
    /// <summary>
    /// Whether a product may change a button: the owner's rule for the window's buttons, set on 2026-12-07
    /// (muhammadbayoumi/oxygen#5, issuecomment-7492255666).
    /// </summary>
    public enum ButtonScope
    {
        /// <summary>The same in every product: same place, same icon, same job. A product cannot change it.</summary>
        Fixed,

        /// <summary>
        /// The pattern keeps the place. A product may leave the button out, hide it, or put another job and icon,
        /// or another button, in its place.
        /// </summary>
        PerProduct,
    }
}
