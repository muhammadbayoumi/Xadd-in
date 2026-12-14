using System;

namespace mbi.window.core
{
    /// <summary>
    /// What the status line shows at its start, E1 (#306, part 6c): the line's state, and a few words such as the
    /// last action's result. The window makes a new message whenever the line changes. A long message goes in a
    /// banner on the page or in D5, not here (the study's E row, muhammadbayoumi/oxygen
    /// drafts/mbi-window/parts). The core holds the message as data, made and read on the window's UI thread.
    /// </summary>
    public sealed class LineMessage
    {
        /// <summary>Makes what the status line shows at its start.</summary>
        /// <param name="state">The line's state, which says how E1 is drawn and whether it offers Retry (E1.1).</param>
        /// <param name="words">
        /// The product's or the window's few words, such as the last action's result, or null for none.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="state"/> is not one of <see cref="LineState"/>.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="words"/> is empty or only white space.</exception>
        public LineMessage(LineState state, string words = null)
        {
            if (!Enum.IsDefined(typeof(LineState), state))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(state), state, "A line is ready, is loading, is running, or waits for the host.");
            }
            if (words != null && string.IsNullOrWhiteSpace(words))
            {
                throw new ArgumentException(
                    "A line's words are null, or words that are not empty.", nameof(words));
            }

            State = state;
            Words = words;
        }

        /// <summary>The line's state, which E1 shows at its start.</summary>
        public LineState State { get; }

        /// <summary>
        /// The product's or the window's few words, such as the last action's result, or null for none.
        /// </summary>
        public string Words { get; }

        /// <summary>
        /// Whether the line offers Retry (E1.1): true exactly while <see cref="State"/> is
        /// <see cref="LineState.WaitingForHost"/>, the one state beside which Retry is drawn.
        /// </summary>
        public bool CanRetry
        {
            get { return State == LineState.WaitingForHost; }
        }

        /// <summary>
        /// A message of <see cref="LineState.Ready"/> with no words. The property gives the same object each time.
        /// </summary>
        public static LineMessage Ready { get; } = new LineMessage(LineState.Ready);
    }
}
