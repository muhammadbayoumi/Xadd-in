using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// One part of the window that holds buttons, coded as the study codes it ("G4"), with its places in order. A place
    /// is a <see cref="ButtonSlot"/>. The window makes the part from the list (<see cref="WindowButtons"/>): each row that
    /// is one button has its place, under its row and with the row's scope.
    /// <para>
    /// A product adds a button of its own beside the window's, as the owner answered on 2026-12-09 (#267): in the six parts
    /// whose list has a row for them, and where the list puts that row, as the owner answered on 2026-12-12
    /// (issuecomment-7651630187). The other parts refuse one. An added button follows the same rule as the window's own:
    /// it is per product, inactive until it is given a job, and it can be hidden or left out.
    /// </para>
    /// Not thread-safe: the window uses it on its UI thread, as it uses its places.
    /// </summary>
    public sealed class ButtonPart
    {
        // The window's place under each of the part's rows, in the rows' order, or null where the row is not one button.
        private readonly ButtonSlot[] _under;

        // The part's row for a product's own, as an index into the rows, or -1 where it has none.
        private readonly int _ownRow;
        private readonly List<ButtonSlot> _own = new List<ButtonSlot>();
        private IReadOnlyList<ButtonSlot> _places;

        /// <summary>
        /// Makes a part of the window from the list, and gives each of its decided buttons the action the window has for
        /// it.
        /// </summary>
        /// <param name="code">The part's code, as the list writes it: "A1", "G4".</param>
        /// <param name="actionOf">
        /// The window's action for a decided button, or null where it has none yet: a product's content gives some their
        /// action, as a page gives A2 its main action. It is asked once for each row that is one button and is decided.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="code"/> or <paramref name="actionOf"/> is null.</exception>
        /// <exception cref="ArgumentException">The list has no part with that code.</exception>
        public ButtonPart(string code, Func<ButtonRow, ButtonAction> actionOf)
        {
            if (code == null)
                throw new ArgumentNullException(nameof(code));
            if (actionOf == null)
                throw new ArgumentNullException(nameof(actionOf));
            List<ButtonRow> rows = WindowButtons.In(code);
            if (rows.Count == 0)
                throw new ArgumentException("The window's list of buttons (#267) has no part '" + code + "'.", nameof(code));
            Code = code;
            Rows = rows.AsReadOnly();
            _under = new ButtonSlot[rows.Count];
            _ownRow = -1;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Own)
                    _ownRow = i;
                else if (rows[i].Id != null)
                    _under[i] = new ButtonSlot(rows[i].Scope, rows[i].Id, rows[i].Glyph, rows[i].Decided ? actionOf(rows[i]) : null);
            }
            Join();
        }

        /// <summary>The part's code, as the list writes it.</summary>
        public string Code { get; }

        /// <summary>The list's rows for this part, in the table's order.</summary>
        public IReadOnlyList<ButtonRow> Rows { get; }

        /// <summary>
        /// Whether a product may add a button of its own here: the list gives six parts a row for them (#267).
        /// </summary>
        public bool TakesOwn
        {
            get { return _ownRow >= 0; }
        }

        /// <summary>
        /// The part's places in the order the window draws them: each button under its row, and a product's own where the
        /// list puts them, in the order they were added.
        /// </summary>
        public IReadOnlyList<ButtonSlot> Places
        {
            get { return _places; }
        }

        /// <summary>The place with that id, or null where the part has none.</summary>
        /// <param name="id">A button's id.</param>
        public ButtonSlot this[string id]
        {
            get
            {
                foreach (ButtonSlot place in _places)
                    if (place.Id == id)
                        return place;
                return null;
            }
        }

        /// <summary>
        /// Adds a button of the product's own beside the window's buttons, where the list puts it: a product's change.
        /// </summary>
        /// <param name="id">The button's id, which no place in the part has.</param>
        /// <param name="glyph">Its glyph, or null.</param>
        /// <param name="action">What it does, or null while its use is not decided, which draws it inactive.</param>
        /// <returns>The button's place, which the product may then hide, leave out, or give another job.</returns>
        /// <exception cref="InvalidOperationException">The part takes no button of a product's own.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="glyph"/> is empty or only white space, or the part already has a place
        /// with that id.
        /// </exception>
        public ButtonSlot AddOwn(string id, string glyph, ButtonAction action = null)
        {
            if (!TakesOwn)
                throw new InvalidOperationException("The part '" + Code + "' takes no button of a product's own (#267).");
            // The place is made first, so a refused one adds nothing.
            var place = new ButtonSlot(ButtonScope.PerProduct, id, glyph, action);
            if (this[id] != null)
                throw new ArgumentException("The part '" + Code + "' already has a button '" + id + "': a product's own button has an id of its own, "
                    + "or the product puts its button in that place.", nameof(id));
            _own.Add(place);
            Join();
            return place;
        }

        /// <summary>
        /// Removes every button the product added to this part, and leaves the window's own as they are: a page's actions
        /// give way to the next page's. A part that takes none keeps what it held.
        /// </summary>
        public void ClearOwn()
        {
            _own.Clear();
            Join();
        }

        // The places in the order the window draws them: down the rows, with the product's own at their row.
        private void Join()
        {
            var places = new List<ButtonSlot>();
            for (int i = 0; i < _under.Length; i++)
            {
                if (i == _ownRow)
                    places.AddRange(_own);
                if (_under[i] != null)
                    places.Add(_under[i]);
            }
            _places = places.AsReadOnly();
        }
    }
}
