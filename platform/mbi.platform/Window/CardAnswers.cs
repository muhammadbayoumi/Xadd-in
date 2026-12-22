using System;
using System.Windows.Forms;

namespace mbi.platform.window
{
    /// <summary>
    /// How a Windows message box's buttons map onto <see cref="AlertCard"/> (#995 part 2a; the owner approved #887's study,
    /// «الموصى به في الـ 11», #887 -7881861473). Pure: it decides the card's labels and turns the card's answer
    /// (<see cref="DialogResult.OK"/> for the action, <see cref="DialogResult.No"/> for the second answer, anything else
    /// for Cancel, Esc or the X) into what the message box's caller expects.
    /// <para>
    /// The caller's default button is not mapped: Cancel is always the card's first focus and its default (Q6 6A, #778),
    /// so Enter never runs the action unasked. Every action reads Primary here; a destructive one comes with part 2d.
    /// </para>
    /// </summary>
    public sealed class CardAnswers
    {
        private readonly DialogResult _action;
        private readonly DialogResult _second;
        private readonly DialogResult _cancel;

        private CardAnswers(string actionLabel, DialogResult action, string secondLabel, DialogResult second, DialogResult cancel)
        {
            ActionLabel = actionLabel;
            SecondLabel = secondLabel;
            _action = action;
            _second = second;
            _cancel = cancel;
        }

        /// <summary>The action's label, or null for a close-only card (one button, Close).</summary>
        public string ActionLabel { get; }

        /// <summary>The second answer's label (between Cancel and the action), or null.</summary>
        public string SecondLabel { get; }

        /// <summary>Whether <paramref name="buttons"/> has a card. AbortRetryIgnore stays on Windows' own box.</summary>
        /// <param name="buttons">The message box's buttons.</param>
        /// <returns>Whether <see cref="For"/> maps them.</returns>
        public static bool Maps(MessageBoxButtons buttons) =>
            buttons == MessageBoxButtons.OK || buttons == MessageBoxButtons.OKCancel || buttons == MessageBoxButtons.YesNo
            || buttons == MessageBoxButtons.YesNoCancel || buttons == MessageBoxButtons.RetryCancel;

        /// <summary>The card for <paramref name="buttons"/>.</summary>
        /// <param name="buttons">The message box's buttons.</param>
        /// <returns>The card's labels and its answers.</returns>
        /// <exception cref="NotSupportedException"><paramref name="buttons"/> has no card (see <see cref="Maps"/>).</exception>
        public static CardAnswers For(MessageBoxButtons buttons)
        {
            switch (buttons)
            {
                case MessageBoxButtons.OK:
                    // A close-only card: whatever closes it, the box was acknowledged.
                    return new CardAnswers(null, DialogResult.OK, null, DialogResult.OK, DialogResult.OK);
                case MessageBoxButtons.OKCancel:
                    return new CardAnswers("OK", DialogResult.OK, null, DialogResult.Cancel, DialogResult.Cancel);
                case MessageBoxButtons.YesNo:
                    // No Cancel on the box: Cancel, Esc and the X answer No.
                    return new CardAnswers("Yes", DialogResult.Yes, null, DialogResult.No, DialogResult.No);
                case MessageBoxButtons.YesNoCancel:
                    return new CardAnswers("Yes", DialogResult.Yes, "No", DialogResult.No, DialogResult.Cancel);
                case MessageBoxButtons.RetryCancel:
                    return new CardAnswers("Retry", DialogResult.Retry, null, DialogResult.Cancel, DialogResult.Cancel);
                default:
                    throw new NotSupportedException($"{buttons} has no card; it stays on Windows' own box.");
            }
        }

        /// <summary>The message box's answer for the card's <paramref name="card"/> answer.</summary>
        /// <param name="card">What the card answered: OK for the action, No for the second answer, else Cancel.</param>
        /// <returns>The message box's answer.</returns>
        public DialogResult Map(DialogResult card) =>
            card == DialogResult.OK && ActionLabel != null ? _action
            : card == DialogResult.No && SecondLabel != null ? _second
            : _cancel;
    }
}
