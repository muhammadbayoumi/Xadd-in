using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// One row of the window's list of buttons, as the owner accepted the list on 2026-12-12 (#267, issuecomment-7645586986),
    /// with the row the owner added the same day (issuecomment-7651630187) and their answer of 2026-12-14 that each button
    /// a row names has a place of its own (issuecomment-7689255565). A row is known by its code, its part and its number as
    /// the table writes them ("A1.3"), and says whether a product may change its buttons (<see cref="Scope"/>) and whether
    /// their use is decided (<see cref="Decided"/>). By the owner's rule of 2026-12-07, a button whose use is not decided yet
    /// appears in its place, inactive, and takes no action until the list says its use is decided.
    /// <para>
    /// A row holds one of four:
    /// </para>
    /// <list type="bullet">
    /// <item><description>
    /// one button: <see cref="Buttons"/> holds it, and <see cref="ButtonPart"/> makes its place;
    /// </description></item>
    /// <item><description>
    /// several buttons: <see cref="Buttons"/> holds each one's id and glyph in the row's order, and <see cref="ButtonPart"/>
    /// makes a place for each;
    /// </description></item>
    /// <item><description>
    /// <see cref="Own"/>: the row where a product's own buttons go, in the six parts whose list has one. It is never a
    /// button of the window's;
    /// </description></item>
    /// <item><description>
    /// no button: a line, text for now, page content (one per tab, job or group), a settings control, or Windows' own window
    /// controls. It has no place here: the window gives the row its places when it draws its part.
    /// </description></item>
    /// </list>
    /// <para>
    /// An id is the part in small letters, a dot, and the button's name, as part 1 wrote "a1.back". The words of a button,
    /// its name and its tooltip, are #296's, so no row holds them.
    /// </para>
    /// </summary>
    public sealed class ButtonRow
    {
        private static readonly IReadOnlyList<NamedButton> NoButtons = Array.AsReadOnly(new NamedButton[0]);

        /// <summary>Makes a row of the list.</summary>
        /// <param name="code">The row's code: its part and its number, as "A1.3".</param>
        /// <param name="scope">Whether a product may change the row's buttons.</param>
        /// <param name="decided">Whether the buttons' use is decided.</param>
        /// <param name="buttons">The buttons the row names, in their order, or null where it names none.</param>
        /// <param name="own">Whether the row is where a product's own buttons go.</param>
        /// <exception cref="ArgumentNullException"><paramref name="code"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="code"/> is not a part and a number, <paramref name="buttons"/> holds null or two buttons with one
        /// id, or <paramref name="own"/> is given with a button or a fixed scope.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="scope"/> is neither fixed nor per product.</exception>
        public ButtonRow(string code, ButtonScope scope, bool decided, NamedButton[] buttons = null, bool own = false)
        {
            Part = PartOf(code);
            ButtonSlot.RequireScope(scope);
            int count = buttons == null ? 0 : buttons.Length;
            if (own && (count > 0 || scope != ButtonScope.PerProduct))
                throw new ArgumentException("A row that holds a product's own buttons is no button of the window's: it names no button, "
                    + "and it is per product.", nameof(own));
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
            {
                NamedButton button = buttons[i];
                if (button == null)
                    throw new ArgumentException("A row's buttons cannot hold null.", nameof(buttons));
                if (!seen.Add(button.Id))
                    throw new ArgumentException("A row's buttons cannot share the id '" + button.Id + "'.", nameof(buttons));
            }
            Code = code;
            Scope = scope;
            Decided = decided;
            Own = own;
            Buttons = count == 0 ? NoButtons : Array.AsReadOnly((NamedButton[])buttons.Clone());
        }

        /// <summary>The row's code in the table: its part and its number, as "A1.3".</summary>
        public string Code { get; }

        /// <summary>The part of the window the row is in, as its code names it: "A1".</summary>
        public string Part { get; }

        /// <summary>Whether a product may change the row's buttons: the table's scope.</summary>
        public ButtonScope Scope { get; }

        /// <summary>
        /// Whether the buttons' use is decided, as the table's state says: active, or inactive until decided. A button whose
        /// use is not decided is drawn inactive and takes no action from the window. The list changes when its use is decided.
        /// </summary>
        public bool Decided { get; }

        /// <summary>The id of the row's one button, or null where the row names no button or several.</summary>
        public string Id
        {
            get { return Buttons.Count == 1 ? Buttons[0].Id : null; }
        }

        /// <summary>
        /// The glyph of the row's one button, or null where the row names no button or several, or where the button has
        /// none. A glyph is a Lucide name the study gave the button (<see cref="NamedButton.Glyph"/>).
        /// </summary>
        public string Glyph
        {
            get { return Buttons.Count == 1 ? Buttons[0].Glyph : null; }
        }

        /// <summary>Whether the row is where a product's own buttons go, beside the window's (#267).</summary>
        public bool Own { get; }

        /// <summary>The buttons the row names, in their order: none where the row holds a product's own or no place.</summary>
        public IReadOnlyList<NamedButton> Buttons { get; }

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
