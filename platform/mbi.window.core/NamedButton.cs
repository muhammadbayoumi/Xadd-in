using System;

namespace mbi.window.core
{
    /// <summary>
    /// One button named by a <see cref="ButtonRow"/> of the window's list: its id and its glyph. A row names one, several
    /// (#267, the owner's answer of 2026-12-14, issuecomment-7689255565), or none.
    /// </summary>
    public sealed class NamedButton
    {
        /// <summary>Makes a button named by a row of the list.</summary>
        /// <param name="id">The button's id.</param>
        /// <param name="glyph">The button's glyph, or null where it has none.</param>
        /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="glyph"/> is empty or only white space.
        /// </exception>
        public NamedButton(string id, string glyph = null)
        {
            ButtonSlot.RequireButton(id, glyph);
            Id = id;
            Glyph = glyph;
        }

        /// <summary>The button's id: the part in small letters, a dot, and the button's name.</summary>
        public string Id { get; }

        /// <summary>
        /// The button's glyph, a Lucide name the study gave it, or null where the study gives it none, a submenu sign alone,
        /// or two glyphs, one for each of its states (A1.5).
        /// </summary>
        public string Glyph { get; }
    }
}
