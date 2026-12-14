using System;

namespace mbi.window.core
{
    /// <summary>
    /// One action a page offers (#306, part 6): its main action, the one A2 shows in the title bar, or one of the others
    /// of its title menu, G1. Its id is the page's own: an id of the window's list (#267) is refused.
    /// </summary>
    public sealed class PageAction
    {
        /// <summary>Makes one action a page offers.</summary>
        /// <param name="id">The action's id, the page's own and none of the window's list.</param>
        /// <param name="glyph">The action's glyph, or null where it has none.</param>
        /// <param name="action">The action's job and emphasis, or null where its use is not decided yet.</param>
        /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="glyph"/> is empty or only white space, or <paramref name="id"/> is
        /// one of the window's list.
        /// </exception>
        public PageAction(string id, string glyph, ButtonAction action)
        {
            ButtonSlot.RequireButton(id, glyph);
            if (WindowButtons.HasId(id))
            {
                throw new ArgumentException(
                    "The id '" + id + "' is one of the window's list (#267): a page's action takes an id of its own.",
                    nameof(id));
            }

            Id = id;
            Glyph = glyph;
            Action = action;
        }

        /// <summary>The action's id: the part in small letters, a dot, and the action's name.</summary>
        public string Id { get; }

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
    }
}
