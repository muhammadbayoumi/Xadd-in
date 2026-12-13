using System;

namespace mbi.window.core
{
    /// <summary>
    /// One row of the window's list of buttons, as the owner accepted the list on 2026-12-12 (#267, issuecomment-7645586986,
    /// with the row the owner added the same day, issuecomment-7651630187). A row is known by its code, its part and its
    /// number as the table writes them ("A1.3"), and says whether a product may change its button (<see cref="Scope"/>)
    /// and whether its use is decided (<see cref="Decided"/>). By the owner's rule of 2026-12-07, a button whose use is not
    /// decided yet appears in its place, inactive, and takes no action until the list says its use is decided.
    /// <para>
    /// The list counts each row as a button, but one place holds one button. So a row is one of three:
    /// </para>
    /// <list type="bullet">
    /// <item><description>
    /// one button, with its <see cref="Id"/> and its <see cref="Glyph"/>. <see cref="ButtonPart"/> makes its place;
    /// </description></item>
    /// <item><description>
    /// <see cref="Own"/>: the row where a product's own buttons go, in the six parts whose list has one. It is never a
    /// button of the window's;
    /// </description></item>
    /// <item><description>
    /// neither: a row that names several buttons, or one for each tab, job or group, or a line, or a setting. It has no id
    /// and no place of its own. The window gives it its places when it draws its part.
    /// </description></item>
    /// </list>
    /// <para>
    /// An id is the part in small letters, a dot, and the button's name, as part 1 wrote "a1.back". The words of a button,
    /// its name and its tooltip, are #296's, so no row holds them.
    /// </para>
    /// </summary>
    public sealed class ButtonRow
    {
        /// <summary>Makes a row of the list.</summary>
        /// <param name="code">The row's code: its part and its number, as "A1.3".</param>
        /// <param name="scope">Whether a product may change the row's button.</param>
        /// <param name="decided">Whether the button's use is decided.</param>
        /// <param name="id">The button's id, or null where the row is not one button.</param>
        /// <param name="glyph">The button's glyph, or null where it has none.</param>
        /// <param name="own">Whether the row is where a product's own buttons go.</param>
        /// <exception cref="ArgumentNullException"><paramref name="code"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="code"/> is not a part and a number, <paramref name="id"/> or <paramref name="glyph"/> is empty or
        /// only white space, or <paramref name="own"/> is given with an id, a glyph or a fixed scope.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="scope"/> is neither fixed nor per product.</exception>
        public ButtonRow(string code, ButtonScope scope, bool decided, string id = null, string glyph = null, bool own = false)
        {
            Part = PartOf(code);
            if (scope != ButtonScope.Fixed && scope != ButtonScope.PerProduct)
                throw new ArgumentOutOfRangeException(nameof(scope), scope, "A button is fixed or per product.");
            // Null is the one way to say a row has no id or no glyph, so a blank one is refused where it is given.
            if (id != null && string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A button's id is text, or null where the row is not one button.", nameof(id));
            if (glyph != null && string.IsNullOrWhiteSpace(glyph))
                throw new ArgumentException("A glyph is a name, or null where the button has none.", nameof(glyph));
            if (own && (id != null || glyph != null || scope != ButtonScope.PerProduct))
                throw new ArgumentException("A row that holds a product's own buttons is no button of the window's: it has no id and no glyph, "
                    + "and it is per product.", nameof(own));
            Code = code;
            Scope = scope;
            Decided = decided;
            Id = id;
            Glyph = glyph;
            Own = own;
        }

        /// <summary>The row's code in the table: its part and its number, as "A1.3".</summary>
        public string Code { get; }

        /// <summary>The part of the window the row is in, as its code names it: "A1".</summary>
        public string Part { get; }

        /// <summary>Whether a product may change the row's button: the table's scope.</summary>
        public ButtonScope Scope { get; }

        /// <summary>
        /// Whether the button's use is decided, as the table's state says: active, or inactive until decided. A button whose
        /// use is not decided is drawn inactive and takes no action. The list changes when its use is decided.
        /// </summary>
        public bool Decided { get; }

        /// <summary>The button's id, or null where the row is not one button.</summary>
        public string Id { get; }

        /// <summary>
        /// The button's glyph, a Lucide name the study gave it, or null where it has none, or where the study gives it two,
        /// one for each of its states.
        /// </summary>
        public string Glyph { get; }

        /// <summary>Whether the row is where a product's own buttons go, beside the window's (#267).</summary>
        public bool Own { get; }

        // The code is a part, one dot, and a number: "A1.3", "B1a.6" and "G4.10". The part is what stands before the dot.
        private static string PartOf(string code)
        {
            if (code == null)
                throw new ArgumentNullException(nameof(code));
            string[] pieces = code.Split('.');
            string part = pieces[0];
            string number = pieces.Length == 2 ? pieces[1] : "";
            bool numbered = !string.IsNullOrWhiteSpace(part) && number.Length > 0;
            for (int i = 0; numbered && i < number.Length; i++)
                numbered = number[i] >= '0' && number[i] <= '9';
            if (!numbered)
                throw new ArgumentException("A row's code is its part and its number, as A1.3.", nameof(code));
            return part;
        }
    }
}
