/* ========================================================================================================
 * FILE: ConfirmChain.cs
 * NAMESPACE: mbiXaddin.Infrastructure.UI
 * --------------------------------------------------------------------------------------------------------
 * The order a confirmation falls through (SX-367, study #778), kept apart from DialogHelper so a test can hold it:
 * DialogHelper reaches Excel and compiles into no test project (architecture review of #822, SHOULD-1).
 *
 *   level 1  ModernDialog, in Modern mode only;
 *   level 2  Windows' TaskDialog, when level 1 is off or fails;
 *   level 3  MessageBox, when TaskDialog fails.
 *
 * A check given first (the card's label check at the owner's real DPI) runs before any level, outside every fall:
 * a label it refuses throws to the caller, never into a fallback (#1588 gate, SHOULD-1).
 *
 * Each level answers whether the action was chosen. Each fall is reported to the caller's warning, with what
 * failed; a failure of level 3 reaches the caller, since no level is left to ask.
 * ======================================================================================================== */

using System;

namespace mbiXaddin.Infrastructure.UI
{
    internal static class ConfirmChain
    {
        /// <summary>
        /// Asks through the first level that works. <paramref name="modern"/> is null when the dialog mode is not Modern.
        /// <paramref name="check"/>, when given, runs first and what it throws reaches the caller.
        /// </summary>
        public static bool Run(Func<bool> modern, Func<bool> taskDialog, Func<bool> messageBox, Action<string> warn,
            Action check = null)
        {
            check?.Invoke();

            if (modern != null)
            {
                try { return modern(); }
                catch (Exception ex) { warn($"Modern confirm failed ({ex.GetType().Name}: {ex.Message}) — fell back to TaskDialog."); }
            }

            try { return taskDialog(); }
            catch (Exception ex) { warn($"TaskDialog confirm failed ({ex.GetType().Name}: {ex.Message}) — fell back to MessageBox."); }

            return messageBox();
        }
    }
}
