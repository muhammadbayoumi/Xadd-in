using System;

namespace mbi.window.core
{
    /// <summary>
    /// What the window asks before a button's job runs: the confirm card's title, its message, and the label of the button
    /// that answers yes (#887, build part 1, #994; the owner approved the study on 2026-12-20, #887 -7881861473). Cancel is
    /// always beside the label, and it is the card's first focus and its default (#778). Whether the label reads as
    /// destructive comes from the action's <see cref="ButtonEmphasis"/>, not from here: one flag, in one place.
    /// <para>
    /// The label follows <c>IDialogs.Confirm</c>'s contract: a short verb phrase in sentence case that names the outcome
    /// ("Delete page"), 1 to <see cref="MaxLabelLength"/> characters, with no white space at either end. Whether it fits
    /// beside Cancel is measured by the card at the window's scale, since the core holds no fonts.
    /// </para>
    /// </summary>
    public sealed class ConfirmRequest
    {
        /// <summary>The longest label, in characters (#822).</summary>
        public const int MaxLabelLength = 32;

        /// <summary>A question to ask before the job runs.</summary>
        /// <param name="title">The card's title: the question itself ("Delete “Bar schedule”?").</param>
        /// <param name="message">What the answer does, in one or more sentences, or null when the title says it all.</param>
        /// <param name="label">The words on the button that answers yes.</param>
        /// <exception cref="ArgumentException">
        /// <paramref name="title"/> is null, empty or only white space; <paramref name="message"/> is empty or only white
        /// space; or <paramref name="label"/> is null, empty, longer than <see cref="MaxLabelLength"/>, or has white space
        /// at either end.
        /// </exception>
        public ConfirmRequest(string title, string message, string label)
        {
            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("A confirm asks a question: its title is that question.", nameof(title));
            if (message != null && string.IsNullOrWhiteSpace(message))
                throw new ArgumentException("A confirm's message says what the answer does, or is null.", nameof(message));
            if (string.IsNullOrWhiteSpace(label))
                throw new ArgumentException("A confirm names its action on its button.", nameof(label));
            if (label.Trim() != label)
                throw new ArgumentException("A confirm label has no white space at either end.", nameof(label));
            if (label.Length > MaxLabelLength)
                throw new ArgumentException("A confirm label has at most " + MaxLabelLength + " characters.", nameof(label));
            Title = title;
            Message = message;
            Label = label;
        }

        /// <summary>The card's title: the question.</summary>
        public string Title { get; }

        /// <summary>What the answer does, or null.</summary>
        public string Message { get; }

        /// <summary>The words on the button that answers yes.</summary>
        public string Label { get; }
    }
}
