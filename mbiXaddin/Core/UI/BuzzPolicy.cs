/* ========================================================================================================
 * FILE: BuzzPolicy.cs  (Core.UI)
 * --------------------------------------------------------------------------------------------------------
 * The one decision behind the dialog "buzz" — the shake, the red border flash and the beep that tell a
 * user their click landed outside a modal dialog that still needs an answer.
 *
 * WHY IT IS A TYPE OF ITS OWN. The decision lived inline in FluentDialog, which is a WinForms Form and so
 * compiles into no test project. It got one case wrong, and the way it was wrong is instructive:
 * WM_NCACTIVATE(FALSE) arrives on EVERY loss of activation, and CLOSING a dialog is a loss of activation
 * — so every dialog beeped at the user on the way out, after they had already answered it. Worse, the
 * beep came with a 240 ms shake animation started on a form that ShowDialog's caller was about to
 * dispose, whose timer then ticked against a disposed form and threw inside a timer tick on the UI
 * thread. In a VSTO add-in that is how Excel ends up disabling the add-in.
 *
 * The owner found it by listening: one sound on appearance (correct), one per click outside (correct),
 * and one after closing (this). Four plausible mechanisms had been written down from reading the code and
 * none of them was this one.
 *
 * So the condition is here, pure and tested, and FluentDialog supplies the flags it reads.
 * ======================================================================================================== */

namespace mbiXaddin.Core.UI
{
    /// <summary>Decides whether a dialog should buzz. Pure, so the one case that shipped wrong is covered.</summary>
    public static class BuzzPolicy
    {
        /// <summary>
        /// True when the buzz should play.
        /// </summary>
        /// <param name="enabled">The dialog opts into buzzing at all (FileListDialog does not).</param>
        /// <param name="suppressed">
        /// Temporarily off — a dropdown is open over the dialog, so a click on it is not "outside".
        /// </param>
        /// <param name="alreadyBuzzing">A buzz is mid-animation; a second would stack on it.</param>
        /// <param name="closing">
        /// The dialog is going away. THE case that was missing: closing deactivates the window, which is
        /// indistinguishable from Excel taking focus unless the caller says which one it is.
        /// </param>
        /// <param name="disposed">The form is disposed or disposing — nothing may touch it.</param>
        /// <param name="visible">A hidden dialog is not one the user can be clicking outside of.</param>
        public static bool ShouldBuzz(
            bool enabled,
            bool suppressed,
            bool alreadyBuzzing,
            bool closing,
            bool disposed,
            bool visible)
        {
            if (!enabled || suppressed) return false;
            if (alreadyBuzzing) return false;

            // Any of these three means the window is on its way out or already gone. The buzz is a prompt
            // to answer the dialog; once it is closing there is nothing left to answer.
            if (closing || disposed || !visible) return false;

            return true;
        }
    }
}
