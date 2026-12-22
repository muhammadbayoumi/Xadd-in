using System;

namespace mbi.window.core
{
    /// <summary>
    /// One item a product puts at the end of the status line, E2 (#306, part 6c), such as the count of issues. An
    /// item opens what it reports (the owner's answer of 2026-12-14, #306 issuecomment-7703762174): it may name the
    /// tab of the side pane or the page it opens, and an item that names none only shows. Whether the product
    /// supplies what an item opens is checked by <see cref="WindowContent"/>, not here. The core gives no signal
    /// when <see cref="Text"/> or <see cref="Tone"/> changes: the window reads them again when it redraws the line,
    /// as the shell design's pull does (<c>IShellContext.Refresh(parts)</c>, docs/stationx/design-shell.md 1.4 and
    /// 6.3); a page's <c>Count</c> is read the same way (#413 item 4, settled on #438). The core holds the item as
    /// data, made and read on the window's UI thread.
    /// <para>
    /// In place of a tab or a page, an item may carry an action that pressing it runs, such as RebarX's Calculate, which
    /// writes the BBS sheet and its issues. Its <see cref="Text"/> then follows the page's state: «Calculate · inputs
    /// changed» until the action has run, then what it wrote (the owner's answer of 2026-12-16, #526
    /// issuecomment-7750097586). An item does one thing: it opens a tab, opens a page, or runs its action.
    /// </para>
    /// </summary>
    public sealed class StatusItem
    {
        private const string WordsRequiredMessage = "A status item needs words that are not empty.";

        private string text;
        private StatusTone tone;

        /// <summary>Makes one item a product puts at the end of the status line.</summary>
        /// <param name="id">The item's id, which is not one of the window's list.</param>
        /// <param name="text">What the item says, as the line shows it.</param>
        /// <param name="tone">How the window draws the item.</param>
        /// <param name="opensTab">
        /// The id of the tab of the side pane the item opens when it is pressed, or null where it opens no tab.
        /// </param>
        /// <param name="opensPage">
        /// The id of the page the item opens when it is pressed, or null where it opens no page.
        /// </param>
        /// <param name="action">
        /// What pressing the item runs, or null where it runs nothing: a job or background work, as a button's, with its
        /// condition, confirm request and run (<see cref="Place"/>).
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="id"/> or <paramref name="text"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="tone"/> is not one of <see cref="StatusTone"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="text"/> is empty or only white space; <paramref name="id"/> is
        /// one of the window's list; <paramref name="opensTab"/> or <paramref name="opensPage"/> is empty or only
        /// white space; or more than one of <paramref name="opensTab"/>, <paramref name="opensPage"/> and
        /// <paramref name="action"/> is given.
        /// </exception>
        public StatusItem(
            string id,
            string text,
            StatusTone tone = StatusTone.Neutral,
            string opensTab = null,
            string opensPage = null,
            ButtonAction action = null)
        {
            CoreText.Require(id, nameof(id), "A status item needs an id that is not empty.");
            if (WindowButtons.HasId(id))
            {
                throw new ArgumentException(
                    "The id '" + id + "' is one of the window's list (#267): a status item takes an id of its own.",
                    nameof(id));
            }
            CoreText.Require(text, nameof(text), WordsRequiredMessage);
            RequireTone(tone, nameof(tone));
            if (opensTab != null && string.IsNullOrWhiteSpace(opensTab))
            {
                throw new ArgumentException(
                    "A tab is a name, or null where the item opens none.", nameof(opensTab));
            }
            if (opensPage != null && string.IsNullOrWhiteSpace(opensPage))
            {
                throw new ArgumentException(
                    "A page is a name, or null where the item opens none.", nameof(opensPage));
            }
            if (opensTab != null && opensPage != null)
            {
                throw new ArgumentException("A status item opens one thing: a tab or a page.", nameof(opensPage));
            }
            if (action != null && (opensTab != null || opensPage != null))
            {
                throw new ArgumentException(
                    "A status item does one thing: it opens a tab, opens a page, or runs its action.", nameof(action));
            }

            Id = id;
            this.text = text;
            this.tone = tone;
            OpensTab = opensTab;
            OpensPage = opensPage;
            // Fixed: what the item runs never changes, as a ButtonAction's job never does. The place gives the item a
            // button's rules: inactive while the action cannot run or its work runs, a confirm request, and the last run.
            Place = action == null ? null : new ButtonSlot(ButtonScope.Fixed, id, null, action);
        }

        /// <summary>The item's id, which is not one of the window's list (#267).</summary>
        public string Id { get; }

        /// <summary>What the item says, as the line shows it, such as the count of issues.</summary>
        /// <exception cref="ArgumentNullException">Null is set.</exception>
        /// <exception cref="ArgumentException">A text that is empty or only white space is set.</exception>
        public string Text
        {
            get { return text; }
            set
            {
                CoreText.Require(value, nameof(value), WordsRequiredMessage);
                text = value;
            }
        }

        /// <summary>How the window draws the item.</summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// A value that is not one of <see cref="StatusTone"/> is set.
        /// </exception>
        public StatusTone Tone
        {
            get { return tone; }
            set
            {
                RequireTone(value, nameof(value));
                tone = value;
            }
        }

        /// <summary>
        /// The id of the tab of the side pane the item opens when it is pressed, or null where it opens no tab.
        /// </summary>
        public string OpensTab { get; }

        /// <summary>The id of the page the item opens when it is pressed, or null where it opens no page.</summary>
        public string OpensPage { get; }

        /// <summary>
        /// What pressing the item runs, or null where it runs nothing. The window presses it through
        /// <see cref="Place"/>.
        /// </summary>
        public ButtonAction Action
        {
            get { return Place == null ? null : Place.Action; }
        }

        /// <summary>
        /// The place that holds the item's action, with the item's id and no glyph, or null where the item has no action.
        /// The window draws the item as this place says (<see cref="ButtonSlot.State"/>, <see cref="ButtonSlot.Reason"/>,
        /// <see cref="ButtonSlot.Running"/>) and presses it with <see cref="ButtonSlot.Press"/>, or with
        /// <see cref="ButtonSlot.PressConfirmed"/> once it has asked the action's confirm request. The place is fixed: a
        /// product changes what an item runs by giving the content another item.
        /// </summary>
        public ButtonSlot Place { get; }

        /// <summary>
        /// Whether the item opens something when it is pressed: true exactly when <see cref="OpensTab"/> or
        /// <see cref="OpensPage"/> is given. An item that opens nothing and has no <see cref="Action"/> only shows.
        /// </summary>
        public bool Opens
        {
            get { return OpensTab != null || OpensPage != null; }
        }

        private static void RequireTone(StatusTone tone, string name)
        {
            if (!Enum.IsDefined(typeof(StatusTone), tone))
            {
                throw new ArgumentOutOfRangeException(
                    name, tone,
                    "An item of the status line is neutral, information, a warning, an error or a success.");
            }
        }
    }
}
