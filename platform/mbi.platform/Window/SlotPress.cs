using System;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// A press on a place, the one way the window's controls press a button (#887, build part 1, #994; G2). A place whose
    /// action asks first (<see cref="ButtonSlot.Confirm"/>) shows the window's confirm card, and only a yes runs the job,
    /// through <see cref="ButtonSlot.PressConfirmed"/> with the action that was asked about: an action put in the place
    /// while the card was open runs nothing. A place that does not ask runs at once, as <see cref="ButtonSlot.Press"/>.
    /// </summary>
    public static class SlotPress
    {
        private static readonly ConditionalWeakTable<Form, Func<ConfirmRequest, ButtonEmphasis, bool>> Askers =
            new ConditionalWeakTable<Form, Func<ConfirmRequest, ButtonEmphasis, bool>>();

        /// <summary>
        /// Gives <paramref name="window"/> its confirm: the window's view asks on its card over the window (G2). A window
        /// with none refuses a press that asks first, as <see cref="ButtonSlot.Press"/> does.
        /// </summary>
        /// <param name="window">The window.</param>
        /// <param name="ask">Shows the question and answers whether the user said yes.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static void SetAsker(Form window, Func<ConfirmRequest, ButtonEmphasis, bool> ask)
        {
            if (window == null) throw new ArgumentNullException(nameof(window));
            if (ask == null) throw new ArgumentNullException(nameof(ask));
            Askers.Remove(window);
            Askers.Add(window, ask);
        }

        /// <summary>Presses <paramref name="slot"/> from a control in a window: asks first where its action asks.</summary>
        /// <param name="from">The control pressed, or a control in the same window.</param>
        /// <param name="slot">The place.</param>
        /// <returns>Whether the job ran or the work started.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="slot"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The place asks first and the window has no confirm.</exception>
        public static bool Press(Control from, ButtonSlot slot)
        {
            if (slot == null) throw new ArgumentNullException(nameof(slot));
            ConfirmRequest asked = slot.Confirm;
            if (asked == null || slot.State != mbi.window.core.ButtonState.Active)
                return slot.Press();
            ButtonAction action = slot.Action;
            Form window = from?.FindForm() ?? Form.ActiveForm;
            while (window != null && window.Owner != null && !Askers.TryGetValue(window, out _))
                window = window.Owner;
            Func<ConfirmRequest, ButtonEmphasis, bool> ask;
            if (window == null || !Askers.TryGetValue(window, out ask))
                return slot.Press();
            return ask(asked, action.Emphasis) && slot.PressConfirmed(action);
        }

        /// <summary>Presses <paramref name="slot"/> from an item on a strip or a menu, as <see cref="Press(Control, ButtonSlot)"/>.</summary>
        /// <param name="from">The item pressed.</param>
        /// <param name="slot">The place.</param>
        /// <returns>Whether the job ran or the work started.</returns>
        public static bool Press(ToolStripItem from, ButtonSlot slot)
        {
            Control owner = from?.Owner;
            // An item on a drop-down menu belongs to the strip or the control that opened it.
            var drop = owner as ToolStripDropDown;
            while (drop != null)
            {
                owner = drop.OwnerItem?.Owner ?? (drop as ContextMenuStrip)?.SourceControl;
                drop = owner as ToolStripDropDown;
            }
            return Press(owner, slot);
        }
    }
}
