using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// One part of the window that holds buttons, coded as the study codes it ("G4"), with its places in order. A place
    /// is a <see cref="ButtonSlot"/>. The window makes the part from the list (<see cref="WindowButtons"/>): each button
    /// each row names has its place, under its row and with the row's scope.
    /// <para>
    /// A product adds a button of its own beside the window's, as the owner answered on 2026-12-09 (#267): in the six parts
    /// whose list has a row for them, and where the list puts that row, as the owner answered on 2026-12-12
    /// (issuecomment-7651630187). The other parts refuse one. An added button follows the same rule as the window's own:
    /// it is per product, inactive until it is given a job, and it can be hidden or left out.
    /// </para>
    /// <para>
    /// No two places in a part share an id, and each id of the window's list belongs to its own row alone, as the owner
    /// answered on 2026-12-14 (#267, issuecomment-7689255565): <see cref="AddOwn(string, string, ButtonAction)"/>
    /// refuses every id of the list, and <c>Put</c> refuses any id of the list other than the one the place was made
    /// with: in a row of several buttons, a place never takes a sibling's id, as the owner answered on 2026-12-14
    /// (#267, issuecomment-7702263599). Both refuse an id another place in the part holds, hidden or left out too.
    /// A product's button always has an id of its own.
    /// </para>
    /// Not thread-safe: the window uses it on its UI thread, as it uses its places.
    /// </summary>
    public sealed class ButtonPart
    {
        // The window's places before and after the part's own row, in the table's order.
        private readonly ButtonSlot[] _beforeOwn;
        private readonly ButtonSlot[] _afterOwn;
        // The window's places in the order they were made, each with the code of its row and its index in the row: the
        // pairing the constructor makes, which PlaceOf reads back whatever id a place holds (#348 item 1).
        private readonly ButtonSlot[] _windowPlaces;
        private readonly string[] _rowCodes;
        private readonly int[] _indexesInRow;
        private readonly List<ButtonSlot> _own = new List<ButtonSlot>();
        private IReadOnlyList<ButtonSlot> _places;

        /// <summary>
        /// Makes a part of the window from the list, and gives each of its decided buttons the action the window has for
        /// it.
        /// </summary>
        /// <param name="code">The part's code, as the list writes it: "A1", "G4".</param>
        /// <param name="actionOf">
        /// The window's action for a decided button, given its id, or null where it has none yet: a product's content gives
        /// some their action, as a page gives A2 its main action. Until an action arrives, a decided place says
        /// <see cref="InactiveReason.CannotActNow"/>, never <see cref="InactiveReason.NotDecided"/>. It is asked once for
        /// each button of each decided row, and for no button whose row is not decided.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="code"/> or <paramref name="actionOf"/> is null.</exception>
        /// <exception cref="ArgumentException">The list has no part with that code.</exception>
        public ButtonPart(string code, Func<string, ButtonAction> actionOf)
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

            var beforeOwn = new List<ButtonSlot>();
            var afterOwn = new List<ButtonSlot>();
            var rowCodes = new List<string>();
            var indexesInRow = new List<int>();
            foreach (ButtonRow row in rows)
            {
                if (row.Own)
                {
                    TakesOwn = true;
                    continue;
                }
                List<ButtonSlot> target = TakesOwn ? afterOwn : beforeOwn;
                int index = 0;
                foreach (NamedButton button in row.Buttons)
                {
                    string rowId = button.Id;
                    target.Add(new ButtonSlot(row.Scope, rowId, button.Glyph,
                        row.Decided ? actionOf(rowId) : null,
                        row.Decided ? InactiveReason.CannotActNow : InactiveReason.NotDecided,
                        (place, id) => RequirePutId(place, rowId, id)));
                    rowCodes.Add(row.Code);
                    indexesInRow.Add(index);
                    index++;
                }
            }

            _beforeOwn = beforeOwn.ToArray();
            _afterOwn = afterOwn.ToArray();
            _windowPlaces = new ButtonSlot[_beforeOwn.Length + _afterOwn.Length];
            _beforeOwn.CopyTo(_windowPlaces, 0);
            _afterOwn.CopyTo(_windowPlaces, _beforeOwn.Length);
            _rowCodes = rowCodes.ToArray();
            _indexesInRow = indexesInRow.ToArray();
            Join();
        }

        /// <summary>The part's code, as the list writes it.</summary>
        public string Code { get; }

        /// <summary>The list's rows for this part, in the table's order.</summary>
        public IReadOnlyList<ButtonRow> Rows { get; }

        /// <summary>
        /// Whether a product may add a button of its own here: the list gives six parts a row for them (#267).
        /// </summary>
        public bool TakesOwn { get; }

        /// <summary>
        /// The part's places in the order the window draws them: each button under its row, and a product's own where the
        /// list puts them, in the order they were added.
        /// </summary>
        public IReadOnlyList<ButtonSlot> Places
        {
            get { return _places; }
        }

        /// <summary>
        /// The first place, in drawing order, that holds that id now, compared letter by letter, or null where none
        /// does. A place a product filled holds the product's id: find a row's place with
        /// <see cref="PlaceOf(ButtonRow, int)"/>.
        /// </summary>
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
        /// The place made for that row's button at that index (<c>row.Buttons[button]</c>), whatever id the place holds
        /// now: after a page's <c>Put</c> in A2's place, the place is still found by its row (#348 item 1). A row is
        /// compared by reference, then by <see cref="ButtonRow.Code"/> (ordinal), so a row from <see cref="Rows"/> and
        /// the same row from <c>WindowButtons</c> both find it.
        /// </summary>
        /// <param name="row">A row of the window's list.</param>
        /// <param name="button">The index of the button in the row, where the row names several.</param>
        /// <returns>
        /// The place made for that row's button, or null where the row is not one of this part's <see cref="Rows"/>,
        /// names no button (a row such as <c>A3.1</c>), or is the part's own row.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="row"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="button"/> is below 0 or not below <paramref name="row"/>'s number of buttons, for a row
        /// of this part that names buttons.
        /// </exception>
        public ButtonSlot PlaceOf(ButtonRow row, int button = 0)
        {
            if (row == null)
                throw new ArgumentNullException(nameof(row));
            ButtonRow known = RowOf(row);
            if (known == null || known.Buttons.Count == 0)
                return null;
            if (button < 0 || button >= row.Buttons.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(button), button,
                    "A row's button is one of the row's buttons: 0 or more, and below their count.");
            }
            return PlaceInRow(known.Code, button);
        }

        /// <summary>
        /// Adds a button of the product's own beside the window's buttons, where the list puts it: a product's change.
        /// </summary>
        /// <param name="id">The button's id: its own, which neither the window's list nor a place in the part has.</param>
        /// <param name="glyph">Its glyph, or null.</param>
        /// <param name="action">What it does, or null while its use is not decided, which draws it inactive.</param>
        /// <returns>The button's place, which the product may then hide, leave out, or give another job.</returns>
        /// <exception cref="InvalidOperationException">The part takes no button of a product's own.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="glyph"/> is empty or only white space, <paramref name="id"/> is one of
        /// the window's list, or a place in the part has it, hidden or left out too.
        /// </exception>
        public ButtonSlot AddOwn(string id, string glyph, ButtonAction action = null)
        {
            return AddOwn(id, glyph, action, null);
        }

        /// <summary>
        /// Adds a button of the product's own, with its label, beside the window's buttons, where the list puts it: a
        /// product's change, made as <see cref="AddOwn(string, string, ButtonAction)"/> makes one. The place keeps the
        /// label (<see cref="ButtonSlot.Label"/>), which the window draws as its text and accessible name (the owner's
        /// answer of 2026-12-14, #306 issuecomment-7705789443).
        /// </summary>
        /// <param name="button">The product's button: its id, glyph, label and what it does.</param>
        /// <returns>The button's place, which the product may then hide, leave out, or give another job.</returns>
        /// <exception cref="InvalidOperationException">The part takes no button of a product's own.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="button"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// A place in the part has the button's id, hidden or left out too.
        /// </exception>
        public ButtonSlot AddOwn(PageAction button)
        {
            if (button == null)
                throw new ArgumentNullException(nameof(button));
            return AddOwn(button.Id, button.Glyph, button.Action, button.Label);
        }

        // The one way both AddOwns make a place: made first, so a refused one adds nothing. Its check has no row: a
        // product's own never takes a list id.
        private ButtonSlot AddOwn(string id, string glyph, ButtonAction action, string label)
        {
            if (!TakesOwn)
                throw new InvalidOperationException("The part '" + Code + "' takes no button of a product's own (#267).");
            var place = new ButtonSlot(ButtonScope.PerProduct, id, glyph, action, InactiveReason.NotDecided,
                (slot, nextId) => RequirePutId(slot, null, nextId));
            RequirePutId(place, null, id);
            place.Label = label;
            _own.Add(place);
            Join();
            return place;
        }

        /// <summary>
        /// Removes every button the product added to this part, and leaves the window's own as they are: a page's actions
        /// give way to the next page's. A part that takes none keeps what it held.
        /// <para>
        /// A removed place keeps its action's run, if one is running: the part reaches none of them afterwards, so the
        /// window holds each run in D5 (<see cref="ActivityList.Hold"/>) when it starts (#348 item 5).
        /// </para>
        /// </summary>
        public void ClearOwn()
        {
            _own.Clear();
            Join();
        }

        // The rule the owner answered on 2026-12-14 (#267, issuecomment-7689255565), on every Put and on AddOwn: an id of
        // the window's list stays on the place it names (ownRowId is null for a product's own), and no two places in the
        // part share an id. Putting the place's own id back is allowed.
        private void RequirePutId(ButtonSlot place, string ownRowId, string id)
        {
            if (WindowButtons.HasId(id) && id != ownRowId)
                throw new ArgumentException("The id '" + id + "' is one of the window's list (#267), and belongs to its own row: "
                    + "a product's button takes an id of its own.", nameof(id));
            ButtonSlot taken = this[id];
            if (taken != null && !ReferenceEquals(taken, place))
                throw new ArgumentException("The part '" + Code + "' already has a button '" + id + "': "
                    + "a product's button takes an id of its own.", nameof(id));
        }

        // The places in the order the window draws them: down the rows, with the product's own at their row.
        private void Join()
        {
            var places = new List<ButtonSlot>(_beforeOwn.Length + _own.Count + _afterOwn.Length);
            places.AddRange(_beforeOwn);
            places.AddRange(_own);
            places.AddRange(_afterOwn);
            _places = places.AsReadOnly();
        }

        // The part's row that stands for a row: the same row, or the one with its code, as the window's list gives the
        // row again outside the part.
        private ButtonRow RowOf(ButtonRow row)
        {
            foreach (ButtonRow own in Rows)
                if (ReferenceEquals(own, row) || string.Equals(own.Code, row.Code, StringComparison.Ordinal))
                    return own;
            return null;
        }

        // The window's place, not a product's own, that holds that id now, or null: a product's Put may have given a
        // per-product place an id of its own, which a page's action of the same id would then clash with (#497).
        internal ButtonSlot WindowPlaceHolding(string id)
        {
            foreach (ButtonSlot place in _windowPlaces)
                if (place.Id == id)
                    return place;
            return null;
        }

        // The window's place made for a row's button, by the row's code and the button's index in it: never by the id
        // the place holds, since a product may change it.
        private ButtonSlot PlaceInRow(string code, int button)
        {
            for (int i = 0; i < _windowPlaces.Length; i++)
            {
                if (_indexesInRow[i] == button && string.Equals(_rowCodes[i], code, StringComparison.Ordinal))
                    return _windowPlaces[i];
            }
            return null;
        }
    }
}
