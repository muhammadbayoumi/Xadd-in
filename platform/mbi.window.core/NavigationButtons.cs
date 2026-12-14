using System;

namespace mbi.window.core
{
    /// <summary>
    /// What A1's back and forward buttons do. Both are fixed: the same in every product. The history draws them, so each
    /// is active while the history can move its way and inactive while it cannot. Their places are the list's, as rows
    /// A1.3 and A1.4 (<see cref="WindowButtons"/>), which hold their scope and their glyphs; the window builds A1 from it
    /// and gives each the action given here.
    /// </summary>
    public static class NavigationButtons
    {
        /// <summary>The back button's id.</summary>
        public const string BackId = "a1.back";

        /// <summary>The forward button's id.</summary>
        public const string ForwardId = "a1.forward";

        /// <summary>
        /// What the back button does: it goes back, and can while <see cref="NavigationHistory.CanGoBack"/>.
        /// </summary>
        /// <param name="history">The history it moves.</param>
        /// <exception cref="ArgumentNullException"><paramref name="history"/> is null.</exception>
        public static ButtonAction Back(NavigationHistory history)
        {
            if (history == null)
                throw new ArgumentNullException(nameof(history));
            return new ButtonAction(() => history.Back(), () => history.CanGoBack);
        }

        /// <summary>
        /// What the forward button does: it goes forward, and can while <see cref="NavigationHistory.CanGoForward"/>.
        /// </summary>
        /// <param name="history">The history it moves.</param>
        /// <exception cref="ArgumentNullException"><paramref name="history"/> is null.</exception>
        public static ButtonAction Forward(NavigationHistory history)
        {
            if (history == null)
                throw new ArgumentNullException(nameof(history));
            return new ButtonAction(() => history.Forward(), () => history.CanGoForward);
        }
    }
}
