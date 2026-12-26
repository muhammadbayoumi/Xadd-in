using System;

namespace mbi.platform.window
{
    /// <summary>One choice of a <c>ChoiceRow</c>: its words, and why it carries the error glyph, where it does.</summary>
    public sealed class ChoiceRowItem
    {
        /// <summary>Makes a choice.</summary>
        /// <param name="text">Its words, which are also its name in UI Automation.</param>
        /// <param name="error">
        /// Why it carries Windows' error glyph, in the words its tooltip says; null or blank where it carries none.
        /// </param>
        /// <exception cref="ArgumentException"><paramref name="text"/> is null, empty or white space.</exception>
        public ChoiceRowItem(string text, string error = null)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("A choice has words.", nameof(text));
            Text = text;
            Error = string.IsNullOrWhiteSpace(error) ? null : error;
        }

        /// <summary>The choice's words.</summary>
        public string Text { get; }

        /// <summary>Why the choice carries the error glyph, or null where it carries none.</summary>
        public string Error { get; }
    }

    /// <summary>
    /// One part of the line under a <c>ChoiceRow</c>: words, then a value. The value takes its kind's look, as the
    /// tables draw a value of that kind (#1377 Q1 A, -7954919905):
    /// - a typed value is upright, in the grid's text colour, <c>foreground</c>;
    /// - a value worked out is italic, as a derived column's are;
    /// - another table's value taken as it is is italic and lighter, with «↓» after it.
    /// The words around the values are drawn in the line's colour. The row puts « · » between parts.
    /// </summary>
    public sealed class ChoiceRowRun
    {
        /// <summary>Makes a part of the line.</summary>
        /// <param name="words">What comes before the value, such as "cover "; may be empty.</param>
        /// <param name="value">The value, such as "75 mm"; may be empty.</param>
        /// <param name="kind">
        /// Where the value comes from where nobody typed it (<see cref="FallbackKind"/>): another table's value taken as it is,
        /// or a value worked out. Null draws the value as a typed one.
        /// </param>
        /// <param name="description">
        /// What the value's own cell says of it besides the value, such as where a value nobody typed comes from
        /// (<see cref="BlankFallback.Description"/>, <see cref="DerivedColumn.Description"/>). A screen reader hears it after
        /// the value, as it hears a cell's (#1299 stage 5 round 6). Null or empty says nothing more.
        /// </param>
        /// <exception cref="ArgumentException">
        /// Both <paramref name="words"/> and <paramref name="value"/> are empty, or a <paramref name="description"/> is
        /// given with no value to describe.
        /// </exception>
        public ChoiceRowRun(string words, string value = null, FallbackKind? kind = null, string description = null)
        {
            Words = words ?? string.Empty;
            Value = value ?? string.Empty;
            if (Words.Length + Value.Length == 0) throw new ArgumentException("A part of the line has words or a value.", nameof(words));
            Kind = kind;
            Description = string.IsNullOrEmpty(description) ? null : description;
            if (Description != null && Value.Length == 0)
                throw new ArgumentException("A part's description says what its cell says of its value, so it needs a value.", nameof(description));
        }

        /// <summary>What comes before the value.</summary>
        public string Words { get; }

        /// <summary>The value.</summary>
        public string Value { get; }

        /// <summary>Where the value comes from where nobody typed it, which decides its look; null for a typed value.</summary>
        public FallbackKind? Kind { get; }

        /// <summary>What the value's own cell says of it besides the value, or null where it says nothing more.</summary>
        public string Description { get; }

        /// <summary>
        /// The part as a screen reader reads it: its words and value, a value without its mark, as a cell's; then, after a
        /// comma, what the value's cell says of it (<see cref="Description"/>), where Narrator pauses as it does between a
        /// cell's value and its description (#1299 stage 5 round 6).
        /// </summary>
        public override string ToString() => Description == null ? Words + Value : Words + Value + ", " + Description;
    }
}
