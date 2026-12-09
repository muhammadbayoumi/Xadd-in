using System;

namespace mbi.window.core
{
    /// <summary>
    /// One place in the window for a button. The owner's rule of 2026-12-07 (muhammadbayoumi/oxygen#5,
    /// issuecomment-7492255666), with their answer of 2026-12-09 on what adding a button means (#267):
    /// <list type="bullet">
    /// <item><description>a button whose use is not decided yet still appears in its place, inactive;</description></item>
    /// <item><description>a fixed button is the same in every product, and a product cannot change it;</description></item>
    /// <item><description>a per-product button may be left out, hidden, or given another job and icon;</description></item>
    /// <item><description>a product may add a new button of its own beside the buttons already there.</description></item>
    /// </list>
    /// A place carries the first three: <see cref="LeaveOut"/>, <see cref="Hide"/>, and <see cref="Put"/>, which may
    /// change the id too where the name changes with the job. The fourth adds a place, so it belongs to the parts that
    /// hold the places, which wait for the list of the window's buttons (#267).
    /// The window sets each place's scope and the button that starts in it. A button is known by its id, text the
    /// window maps to its name. Its glyph is a Lucide name, or null where it has none. Not thread-safe: the window
    /// uses it on its UI thread. StationX's shell design models a page's actions another way, as ActionDescriptor
    /// (docs/stationx/design-shell.md 6.3); which model the window keeps is #262.
    /// </summary>
    public sealed class ButtonSlot
    {
        private Action _press;
        private Func<bool> _canPress;
        private bool _hidden;
        private bool _leftOut;

        /// <summary>Makes a place with its scope and the button that starts in it.</summary>
        /// <param name="scope">Whether a product may change the place.</param>
        /// <param name="id">The button's id.</param>
        /// <param name="glyph">The button's glyph, or null.</param>
        /// <param name="press">The button's job, or null while its use is not decided, which draws it inactive.</param>
        /// <param name="canPress">Whether the job can act now, or null when it always can.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="scope"/> is neither fixed nor per product.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="glyph"/> is empty or only white space, or <paramref name="canPress"/>
        /// is given without a job.
        /// </exception>
        public ButtonSlot(ButtonScope scope, string id, string glyph, Action press = null, Func<bool> canPress = null)
        {
            if (scope != ButtonScope.Fixed && scope != ButtonScope.PerProduct)
                throw new ArgumentOutOfRangeException(nameof(scope), scope, "A place is fixed or per product.");
            Require(id, glyph, press, canPress);
            Scope = scope;
            Set(id, glyph, press, canPress);
        }

        /// <summary>Whether a product may change this place.</summary>
        public ButtonScope Scope { get; }

        /// <summary>The id of the button in this place now.</summary>
        public string Id { get; private set; }

        /// <summary>The glyph of the button in this place now, or null.</summary>
        public string Glyph { get; private set; }

        /// <summary>How the window draws this place now.</summary>
        public ButtonState State
        {
            get
            {
                if (_leftOut)
                    return ButtonState.LeftOut;
                if (_hidden)
                    return ButtonState.Hidden;
                if (_press == null || (_canPress != null && !_canPress()))
                    return ButtonState.Inactive;
                return ButtonState.Active;
            }
        }

        /// <summary>Does the button's job, if it is active.</summary>
        /// <returns>Whether the job ran.</returns>
        public bool Press()
        {
            if (State != ButtonState.Active)
                return false;
            _press();
            return true;
        }

        /// <summary>
        /// Puts another job and icon, or another button, in this per-product place: a product's change. A place left
        /// out takes the button and is drawn again. A hidden place stays hidden until <see cref="Show"/>.
        /// </summary>
        /// <param name="id">The id of the button put here.</param>
        /// <param name="glyph">Its glyph, or null.</param>
        /// <param name="press">Its job, or null while its use is not decided, which draws it inactive.</param>
        /// <param name="canPress">Whether the job can act now, or null when it always can.</param>
        /// <exception cref="InvalidOperationException">The place is fixed.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="glyph"/> is empty or only white space, or <paramref name="canPress"/>
        /// is given without a job.
        /// </exception>
        public void Put(string id, string glyph, Action press = null, Func<bool> canPress = null)
        {
            RequirePerProduct();
            Require(id, glyph, press, canPress);
            Set(id, glyph, press, canPress);
            _leftOut = false;
        }

        /// <summary>Stops drawing this per-product place's button until <see cref="Show"/>: a product's change.</summary>
        /// <exception cref="InvalidOperationException">The place is fixed, or its button was left out.</exception>
        public void Hide()
        {
            RequirePerProduct();
            RequireNotLeftOut();
            _hidden = true;
        }

        /// <summary>Draws a hidden button again: a product's change.</summary>
        /// <exception cref="InvalidOperationException">The place is fixed, or its button was left out.</exception>
        public void Show()
        {
            RequirePerProduct();
            RequireNotLeftOut();
            _hidden = false;
        }

        /// <summary>
        /// Leaves this per-product place's button out of the product: a product's change. It is not drawn, and only
        /// <see cref="Put"/> fills the place again.
        /// </summary>
        /// <exception cref="InvalidOperationException">The place is fixed.</exception>
        public void LeaveOut()
        {
            RequirePerProduct();
            _leftOut = true;
            _hidden = false;
        }

        private void Set(string id, string glyph, Action press, Func<bool> canPress)
        {
            Id = id;
            Glyph = glyph;
            _press = press;
            _canPress = canPress;
        }

        private void RequirePerProduct()
        {
            if (Scope == ButtonScope.Fixed)
                throw new InvalidOperationException("The button '" + Id + "' is fixed: a product cannot change it.");
        }

        private void RequireNotLeftOut()
        {
            if (_leftOut)
                throw new InvalidOperationException("The button '" + Id + "' was left out: put a button in its place instead.");
        }

        private static void Require(string id, string glyph, Action press, Func<bool> canPress)
        {
            if (id == null)
                throw new ArgumentNullException(nameof(id));
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A button needs an id that is not empty.", nameof(id));
            // Null is the one way to say a button has no glyph, so a blank name is refused where it is put.
            if (glyph != null && string.IsNullOrWhiteSpace(glyph))
                throw new ArgumentException("A glyph is a name, or null where the button has none.", nameof(glyph));
            if (press == null && canPress != null)
                throw new ArgumentException("A condition needs a job to act on.", nameof(canPress));
        }
    }
}
