using System;
using System.Windows.Forms;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// How a Windows message box's buttons map onto <see cref="AlertCard"/> (#995 part 2a; the owner approved #887's study,
    /// «الموصى به في الـ 11», #887 -7881861473), and the answer the box's caller gets. Pure, so the add-in's bridge only
    /// dispatches and a test reaches every decision.
    /// <list type="bullet">
    /// <item><description>OK, OKCancel and RetryCancel are on the card: their Cancel (and Esc, the X) is the safe answer,
    /// so Cancel as the default (Q6 6A, #778) keeps what the caller meant.</description></item>
    /// <item><description>YesNo and YesNoCancel stay on Windows' own box until parts 2c and 2d give each caller its verbs
    /// and its safe Cancel: on the card, Cancel, Enter, Esc and the X would all answer No, and "Unsaved Work Detected"
    /// (UpdateCommand) stops only on Yes, so four ways out of five would throw unsaved workbooks away (#1588 gate,
    /// requirements MUST-1).</description></item>
    /// <item><description>AbortRetryIgnore stays on Windows' own box.</description></item>
    /// </list>
    /// The caller's default button is not mapped: Cancel is always the card's first focus and its default.
    /// </summary>
    public sealed class CardAnswers
    {
        private readonly DialogResult _action;
        private readonly DialogResult _cancel;

        private CardAnswers(string actionLabel, DialogResult action, DialogResult cancel)
        {
            ActionLabel = actionLabel;
            _action = action;
            _cancel = cancel;
        }

        /// <summary>The action's label, or null for a close-only card (one button, Close).</summary>
        public string ActionLabel { get; }

        /// <summary>Whether <paramref name="buttons"/> are asked on the card.</summary>
        /// <param name="buttons">The message box's buttons.</param>
        /// <returns>Whether <see cref="For"/> maps them.</returns>
        public static bool Maps(MessageBoxButtons buttons) =>
            buttons == MessageBoxButtons.OK || buttons == MessageBoxButtons.OKCancel || buttons == MessageBoxButtons.RetryCancel;

        /// <summary>The card for <paramref name="buttons"/>.</summary>
        /// <param name="buttons">The message box's buttons.</param>
        /// <returns>The card's label and its answers.</returns>
        /// <exception cref="NotSupportedException"><paramref name="buttons"/> stay on Windows' box (see <see cref="Maps"/>).</exception>
        public static CardAnswers For(MessageBoxButtons buttons)
        {
            switch (buttons)
            {
                case MessageBoxButtons.OK:
                    // A close-only card: whatever closes it, the box was acknowledged.
                    return new CardAnswers(null, DialogResult.OK, DialogResult.OK);
                case MessageBoxButtons.OKCancel:
                    return new CardAnswers("OK", DialogResult.OK, DialogResult.Cancel);
                case MessageBoxButtons.RetryCancel:
                    return new CardAnswers("Retry", DialogResult.Retry, DialogResult.Cancel);
                default:
                    throw new NotSupportedException($"{buttons} has no card; it stays on Windows' own box.");
            }
        }

        /// <summary>The message box's answer for the card's <paramref name="card"/> answer.</summary>
        /// <param name="card">What the card answered: OK for the action, anything else for Cancel, Esc or the X.</param>
        /// <returns>The message box's answer.</returns>
        public DialogResult Map(DialogResult card) => card == DialogResult.OK && ActionLabel != null ? _action : _cancel;

        /// <summary>
        /// Asks <paramref name="buttons"/> on the card through <paramref name="show"/>, which is given the action's label
        /// (null for a close-only card) and returns the card's answer; <see cref="DialogResult.None"/>, without showing
        /// anything, when the buttons stay on Windows' own box.
        /// </summary>
        /// <param name="buttons">The message box's buttons.</param>
        /// <param name="show">Shows the card.</param>
        /// <returns>The message box's answer, or None.</returns>
        public static DialogResult Ask(MessageBoxButtons buttons, Func<string, DialogResult> show)
        {
            if (show == null) throw new ArgumentNullException(nameof(show));
            if (!Maps(buttons)) return DialogResult.None;
            CardAnswers answers = For(buttons);
            return answers.Map(show(answers.ActionLabel));
        }

        /// <summary>
        /// A confirm on the card through <paramref name="show"/>, given the action's emphasis (destructive reads red, #778
        /// C); true only when the action was chosen.
        /// </summary>
        /// <param name="destructive">Whether the action is destructive.</param>
        /// <param name="show">Shows the card.</param>
        /// <returns>Whether the action was chosen.</returns>
        public static bool Confirm(bool destructive, Func<ButtonEmphasis, DialogResult> show)
        {
            if (show == null) throw new ArgumentNullException(nameof(show));
            return show(destructive ? ButtonEmphasis.Destructive : ButtonEmphasis.Primary) == DialogResult.OK;
        }
    }
}
