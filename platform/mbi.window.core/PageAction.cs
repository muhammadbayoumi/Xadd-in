using System;

namespace mbi.window.core
{
    /// <summary>
    /// One action a page offers (#306, part 6): its main action, the one A2 shows in the title bar, or one of the others
    /// of the menu A2.5's ⋯ More opens (#526). Its id is the page's own: an id of the window's list (#267) is refused.
    /// </summary>
    public sealed class PageAction
    {
        /// <summary>Makes one action a page offers.</summary>
        /// <param name="id">The action's id, the page's own and none of the window's list.</param>
        /// <param name="label">
        /// The action's label: the product's own words for it, which A2's button and ⋯ More's item show.
        /// </param>
        /// <param name="glyph">The action's glyph, or null where it has none.</param>
        /// <param name="action">The action's job and emphasis, or null where its use is not decided yet.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="id"/> or <paramref name="label"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/>, <paramref name="label"/> or <paramref name="glyph"/> is empty or only white space, or
        /// <paramref name="id"/> is one of the window's list.
        /// </exception>
        public PageAction(string id, string label, string glyph, ButtonAction action)
        {
            ButtonSlot.RequireButton(id, glyph);
            CoreText.Require(label, nameof(label), "A page's action needs words that are not empty.");
            if (WindowButtons.HasId(id))
            {
                throw new ArgumentException(
                    "The id '" + id + "' is one of the window's list (#267): a page's action takes an id of its own.",
                    nameof(id));
            }

            Id = id;
            Label = label;
            Glyph = glyph;
            Action = action;
        }

        /// <summary>The action's id: the part in small letters, a dot, and the action's name.</summary>
        public string Id { get; }

        /// <summary>
        /// The action's label: the product's own words for the action, which A2's button and ⋯ More's item show, given by
        /// the product (the owner's answer of 2026-12-14, #306 issuecomment-7705789443).
        /// </summary>
        public string Label { get; }

        /// <summary>
        /// The action's glyph, a Lucide name the study gave it, or null where the study gives it none.
        /// </summary>
        public string Glyph { get; }

        /// <summary>
        /// The action's job and emphasis, or null where its use is not decided yet: the window then draws it
        /// inactive.
        /// </summary>
        public ButtonAction Action { get; }

        /// <summary>
        /// Whether the action is the page's main one, for A2: true exactly while the action is given and its emphasis
        /// is <see cref="ButtonEmphasis.Primary"/>.
        /// </summary>
        public bool IsMain
        {
            get { return Action != null && Action.Emphasis == ButtonEmphasis.Primary; }
        }

        /// <summary>
        /// Whether the action asks a question before its job runs (<see cref="ButtonAction.ConfirmText"/>). A page's
        /// banners and its empty state run their actions at once: the question is asked only by the window's confirm (G2),
        /// for A2 and the menu ⋯ More opens, so those places refuse an action that asks first (W-S6 part 3, #903).
        /// </summary>
        internal bool AsksFirst
        {
            get { return Action != null && Action.ConfirmText != null; }
        }

        // The refusal of an action that asks first, in a place that runs its actions at once (W-S6 part 3, #903).
        internal static ArgumentException AsksFirstIn(string place, PageAction action, string paramName)
        {
            return new ArgumentException(
                place + " runs its actions at once, and '" + action.Id
                    + "' asks first: put an action that asks first in the page's actions, where the window asks it.",
                paramName);
        }
    }
}
