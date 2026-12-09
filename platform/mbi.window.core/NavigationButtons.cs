using System;

namespace mbi.window.core
{
    /// <summary>
    /// A1's back and forward buttons. Both are fixed: the same in every product. The history draws them, so each
    /// is active while the history can move its way and inactive while it cannot. The glyphs are those the study
    /// gave A1 (muhammadbayoumi/oxygen#5, issuecomment-7492255666).
    /// </summary>
    public static class NavigationButtons
    {
        /// <summary>The back button's id.</summary>
        public const string BackId = "a1.back";

        /// <summary>The forward button's id.</summary>
        public const string ForwardId = "a1.forward";

        /// <summary>
        /// The back button, Lucide's chevron-left: active while <see cref="NavigationHistory.CanGoBack"/>, and
        /// pressing it goes back.
        /// </summary>
        /// <param name="history">The history it draws from and moves.</param>
        /// <exception cref="ArgumentNullException"><paramref name="history"/> is null.</exception>
        public static ButtonSlot Back(NavigationHistory history)
        {
            if (history == null)
                throw new ArgumentNullException(nameof(history));
            return new ButtonSlot(ButtonScope.Fixed, BackId, "chevron-left", () => history.Back(), () => history.CanGoBack);
        }

        /// <summary>
        /// The forward button, Lucide's chevron-right: active while <see cref="NavigationHistory.CanGoForward"/>,
        /// and pressing it goes forward.
        /// </summary>
        /// <param name="history">The history it draws from and moves.</param>
        /// <exception cref="ArgumentNullException"><paramref name="history"/> is null.</exception>
        public static ButtonSlot Forward(NavigationHistory history)
        {
            if (history == null)
                throw new ArgumentNullException(nameof(history));
            return new ButtonSlot(ButtonScope.Fixed, ForwardId, "chevron-right", () => history.Forward(), () => history.CanGoForward);
        }
    }
}
