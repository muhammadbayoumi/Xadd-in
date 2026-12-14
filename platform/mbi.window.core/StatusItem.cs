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
    /// </summary>
    public sealed class StatusItem
    {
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
        /// <exception cref="ArgumentNullException"><paramref name="id"/> or <paramref name="text"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="tone"/> is not one of <see cref="StatusTone"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="text"/> is empty or only white space; <paramref name="id"/> is
        /// one of the window's list; <paramref name="opensTab"/> or <paramref name="opensPage"/> is empty or only
        /// white space; or both of them are given.
        /// </exception>
        public StatusItem(
            string id,
            string text,
            StatusTone tone = StatusTone.Neutral,
            string opensTab = null,
            string opensPage = null)
        {
            CoreText.Require(id, nameof(id), "A status item needs an id that is not empty.");
            if (WindowButtons.HasId(id))
            {
                throw new ArgumentException(
                    "The id '" + id + "' is one of the window's list (#267): a status item takes an id of its own.",
                    nameof(id));
            }
            CoreText.Require(text, nameof(text), "A status item needs words that are not empty.");
            if (!Enum.IsDefined(typeof(StatusTone), tone))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(tone), tone,
                    "An item of the status line is neutral, information, a warning, an error or a success.");
            }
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

            Id = id;
            this.text = text;
            this.tone = tone;
            OpensTab = opensTab;
            OpensPage = opensPage;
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
                CoreText.Require(value, nameof(value), "A status item needs words that are not empty.");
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
                if (!Enum.IsDefined(typeof(StatusTone), value))
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(value), value,
                        "An item of the status line is neutral, information, a warning, an error or a success.");
                }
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
        /// Whether the item opens something when it is pressed: true exactly when <see cref="OpensTab"/> or
        /// <see cref="OpensPage"/> is given. An item that opens nothing only shows.
        /// </summary>
        public bool Opens
        {
            get { return OpensTab != null || OpensPage != null; }
        }
    }
}
