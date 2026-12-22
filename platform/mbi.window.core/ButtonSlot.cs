using System;
using System.Threading.Tasks;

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
    /// A place carries the first three: <see cref="LeaveOut"/>, <see cref="Hide"/>, and <c>Put</c>, which may
    /// change the id too where the name changes with the job. The fourth adds a place, which a <see cref="ButtonPart"/>
    /// holds where the list puts it (<see cref="ButtonPart.AddOwn(string, string, ButtonAction)"/>, #267).
    /// <para>
    /// The window's buttons have one model, the owner's answer of 2026-12-10 (#262, option B): what the button in a
    /// place does is a <see cref="ButtonAction"/>, so an inactive button says why (<see cref="Reason"/>), and a button
    /// carries an emphasis, a confirm request and a shortcut, and may start work in the background (<see cref="Running"/>).
    /// </para>
    /// The window sets each place's scope and the button that starts in it. A button is known by its id, text the
    /// window maps to its name. Its glyph is a Lucide name, or null where it has none. Not thread-safe: the window
    /// uses it on its UI thread; only a <see cref="ButtonRun"/> is used from the work's thread too.
    /// </summary>
    public sealed class ButtonSlot
    {
        private ButtonAction _action;
        private InactiveReason _reasonWithoutAction;
        private bool _hidden;
        private bool _leftOut;

        // The id the place was made with, and the reason it was made to give without an action. A Put that brings
        // that id back without an action sets that reason again, not always NotDecided: a decided place whose
        // action has not arrived goes on saying CannotActNow.
        private readonly string _madeId;
        private readonly InactiveReason _madeReason;

        private readonly Action<ButtonSlot, string> _checkPutId;

        /// <summary>Makes a place with its scope and the button that starts in it, given its job as a delegate.</summary>
        /// <param name="scope">Whether a product may change the place.</param>
        /// <param name="id">The button's id.</param>
        /// <param name="glyph">The button's glyph, or null.</param>
        /// <param name="press">The button's job, or null while its use is not decided, which draws it inactive.</param>
        /// <param name="canPress">Whether the job can act now, or null when it always can.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="scope"/> is neither fixed nor per product.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="glyph"/> is empty or only white space, <paramref name="press"/> is an
        /// async method, or <paramref name="canPress"/> is given without a job.
        /// </exception>
        public ButtonSlot(ButtonScope scope, string id, string glyph, Action press = null, Func<bool> canPress = null)
        {
            RequireScope(scope);
            RequireButton(id, glyph);
            Scope = scope;
            _reasonWithoutAction = InactiveReason.NotDecided;
            _madeId = id;
            _madeReason = InactiveReason.NotDecided;
            Set(id, glyph, ToAction(press, canPress), null);
        }

        /// <summary>
        /// Refuses, when the code is built, a job that returns a task, as <see cref="ButtonAction"/> does: give such work
        /// as a <see cref="ButtonAction"/> that runs in the background. A null job with a condition binds here too, and a
        /// condition needs a job anyway.
        /// </summary>
        /// <param name="scope">Whether a product may change the place.</param>
        /// <param name="id">The button's id.</param>
        /// <param name="glyph">The button's glyph, or null.</param>
        /// <param name="press">The job that returns a task.</param>
        /// <param name="canPress">Whether it can act now.</param>
        /// <exception cref="ArgumentException">Always, where code reaches it without the compiler.</exception>
        [Obsolete(ButtonAction.WorkThatWaits, true)]
        public ButtonSlot(ButtonScope scope, string id, string glyph, Func<Task> press, Func<bool> canPress = null)
            : this(scope, id, glyph, ButtonAction.RefuseWorkThatWaits(nameof(press)))
        {
        }

        /// <summary>Makes a place with its scope and the button that starts in it, given what the button does.</summary>
        /// <param name="scope">Whether a product may change the place.</param>
        /// <param name="id">The button's id.</param>
        /// <param name="glyph">The button's glyph, or null.</param>
        /// <param name="action">What the button does, or null while its use is not decided, which draws it inactive.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="scope"/> is neither fixed nor per product.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="id"/> or <paramref name="glyph"/> is empty or only white space.</exception>
        public ButtonSlot(ButtonScope scope, string id, string glyph, ButtonAction action)
            : this(scope, id, glyph, action, InactiveReason.NotDecided, null)
        {
        }

        // Used by ButtonPart, which keeps the ids of its places distinct and each window id on its own row (#267):
        // the check runs on every Put before the place changes. The reason is CannotActNow where the button is decided and
        // its action has not arrived.
        internal ButtonSlot(ButtonScope scope, string id, string glyph, ButtonAction action,
            InactiveReason reasonWithoutAction, Action<ButtonSlot, string> checkPutId)
        {
            RequireScope(scope);
            RequireButton(id, glyph);
            Scope = scope;
            _reasonWithoutAction = reasonWithoutAction;
            _madeId = id;
            _madeReason = reasonWithoutAction;
            _checkPutId = checkPutId;
            Set(id, glyph, action, null);
        }

        /// <summary>Whether a product may change this place.</summary>
        public ButtonScope Scope { get; }

        /// <summary>The id of the button in this place now.</summary>
        public string Id { get; private set; }

        /// <summary>The glyph of the button in this place now, or null.</summary>
        public string Glyph { get; private set; }

        /// <summary>
        /// The product's words for the button in this place now, which the window draws as its text and its accessible
        /// name, or null where the button is the window's own: its words are the window's (plan #296). It is null when
        /// the place is made; <see cref="Put(PageAction)"/> and <see cref="ButtonPart.AddOwn(PageAction)"/> set it (the
        /// owner's answer of 2026-12-14, #306 issuecomment-7705789443), and every other <c>Put</c> clears it.
        /// </summary>
        public string Label { get; internal set; }

        /// <summary>
        /// What the button in this place does now, or null while its use is not decided, or while a decided button's action
        /// has not arrived. Where it asks first, the window keeps the action whose confirm request it shows, and hands that
        /// same action to <see cref="PressConfirmed"/>.
        /// </summary>
        public ButtonAction Action
        {
            get { return _action; }
        }

        /// <summary>How the window draws this place now.</summary>
        public ButtonState State
        {
            get
            {
                if (_leftOut)
                    return ButtonState.LeftOut;
                if (_hidden)
                    return ButtonState.Hidden;
                return WhyInactive() == InactiveReason.None ? ButtonState.Active : ButtonState.Inactive;
            }
        }

        /// <summary>
        /// Why the button is inactive, which its tooltip and its accessible description say: its use is not decided yet, or
        /// its job cannot act now. None while it is active, hidden or left out.
        /// </summary>
        public InactiveReason Reason
        {
            get { return _leftOut || _hidden ? InactiveReason.None : WhyInactive(); }
        }

        /// <summary>
        /// The condition's own words for why the job cannot act now, or null: where the condition says yes or gives no
        /// words (none, or only white space), where there is no job, and while the button is hidden or left out. The
        /// window says its own words for the other reasons: a use not decided yet, and work still running.
        /// </summary>
        public string ReasonText
        {
            get
            {
                if (_leftOut || _hidden || _action == null || _action.CanRun())
                    return null;
                return _action.WhyNot();
            }
        }

        /// <summary>How strongly the window draws the button: secondary while it has no action.</summary>
        public ButtonEmphasis Emphasis
        {
            get { return _action == null ? ButtonEmphasis.Secondary : _action.Emphasis; }
        }

        /// <summary>What the window asks before the job runs, or null where it runs at once or has no job.</summary>
        public ConfirmRequest Confirm
        {
            get { return _action == null ? null : _action.Confirm; }
        }

        /// <summary>The key that presses the button, or null.</summary>
        public ButtonShortcut Shortcut
        {
            get { return _action == null ? null : _action.Shortcut; }
        }

        /// <summary>
        /// The last run of the background work of the action in this place, running or ended, or null before its first
        /// press. The run is the action's, not the place's: it carries on when the place changes, comes back when the
        /// action is put back, and keeps the action's button inactive wherever it is put while it runs.
        /// </summary>
        public ButtonRun Running
        {
            get { return _action == null ? null : _action.LastRun; }
        }

        /// <summary>
        /// Does the button's job, or starts its work, if it is active. A job with a confirm request runs only through
        /// <see cref="PressConfirmed"/>, once the window has asked.
        /// </summary>
        /// <returns>Whether the job ran or the work started.</returns>
        /// <exception cref="InvalidOperationException">
        /// The button is active and has a confirm request, or its work returned no task.
        /// </exception>
        public bool Press()
        {
            if (State != ButtonState.Active)
                return false;
            if (_action.Confirm != null)
                throw new InvalidOperationException("The button '" + Id + "' asks first: the window shows its action's confirm card, then hands that action to PressConfirmed.");
            Run();
            return true;
        }

        /// <summary>
        /// Does the job of the action the user was asked about, or starts its work, once the user has answered yes to its
        /// confirm request: if the place still holds that action and the button is active. The window's confirm (G2) calls
        /// it. While the question is open, the window's thread still runs other work, which may put another action in the
        /// place; the yes then runs nothing, since it was not given to that action.
        /// </summary>
        /// <param name="asked">The action whose confirm request the window showed, as <see cref="Action"/> gave it.</param>
        /// <returns>Whether the job ran or the work started.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="asked"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The button's work returned no task.</exception>
        public bool PressConfirmed(ButtonAction asked)
        {
            if (asked == null)
                throw new ArgumentNullException(nameof(asked));
            if (!ReferenceEquals(asked, _action) || State != ButtonState.Active)
                return false;
            Run();
            return true;
        }

        /// <summary>
        /// Puts another job and icon, or another button, in this per-product place: a product's change. A place left
        /// out takes the button and is drawn again. A hidden place stays hidden until <see cref="Show"/>. Put back with
        /// the id it was made with and no action, the place says again the reason it said when it was made.
        /// </summary>
        /// <param name="id">The id of the button put here.</param>
        /// <param name="glyph">Its glyph, or null.</param>
        /// <param name="press">Its job, or null while its use is not decided, which draws it inactive.</param>
        /// <param name="canPress">Whether the job can act now, or null when it always can.</param>
        /// <exception cref="InvalidOperationException">The place is fixed.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="glyph"/> is empty or only white space, <paramref name="press"/> is an
        /// async method, <paramref name="canPress"/> is given without a job, or the place is in a <see cref="ButtonPart"/>
        /// and <paramref name="id"/> is an id of the window's list other than the one this place was made with, or
        /// another place in the same part holds it.
        /// </exception>
        public void Put(string id, string glyph, Action press = null, Func<bool> canPress = null)
        {
            RequirePerProduct();
            RequireButton(id, glyph);
            ButtonAction action = ToAction(press, canPress);
            if (_checkPutId != null)
                _checkPutId(this, id);
            Set(id, glyph, action, null);
            _reasonWithoutAction = string.Equals(id, _madeId, StringComparison.Ordinal) ? _madeReason : InactiveReason.NotDecided;
            _leftOut = false;
        }

        /// <summary>
        /// Refuses, when the code is built, a job that returns a task, as <see cref="ButtonAction"/> does: give such work
        /// as a <see cref="ButtonAction"/> that runs in the background. A null job with a condition binds here too, and a
        /// condition needs a job anyway.
        /// </summary>
        /// <param name="id">The id of the button put here.</param>
        /// <param name="glyph">Its glyph, or null.</param>
        /// <param name="press">The job that returns a task.</param>
        /// <param name="canPress">Whether it can act now.</param>
        /// <exception cref="ArgumentException">Always, where code reaches it without the compiler.</exception>
        [Obsolete(ButtonAction.WorkThatWaits, true)]
        public void Put(string id, string glyph, Func<Task> press, Func<bool> canPress = null)
        {
            ButtonAction.RefuseWorkThatWaits(nameof(press));
        }

        /// <summary>
        /// Puts another button, with what it does, in this per-product place: a product's change. A place left out takes
        /// the button and is drawn again. A hidden place stays hidden until <see cref="Show"/>. Put back with the id it
        /// was made with and no action, the place says again the reason it said when it was made.
        /// </summary>
        /// <param name="id">The id of the button put here.</param>
        /// <param name="glyph">Its glyph, or null.</param>
        /// <param name="action">What it does, or null while its use is not decided, which draws it inactive.</param>
        /// <exception cref="InvalidOperationException">The place is fixed.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="glyph"/> is empty or only white space, or the place is in a
        /// <see cref="ButtonPart"/> and <paramref name="id"/> is an id of the window's list other than the one this
        /// place was made with, or another place in the same part holds it.
        /// </exception>
        public void Put(string id, string glyph, ButtonAction action)
        {
            RequirePerProduct();
            RequireButton(id, glyph);
            if (_checkPutId != null)
                _checkPutId(this, id);
            Set(id, glyph, action, null);
            _reasonWithoutAction = string.Equals(id, _madeId, StringComparison.Ordinal) ? _madeReason : InactiveReason.NotDecided;
            _leftOut = false;
        }

        /// <summary>
        /// Puts a product's button, with its label, in this per-product place: as
        /// <see cref="Put(string, string, ButtonAction)"/> does, with the same checks in the same order, and the place
        /// then keeps the button's label (<see cref="Label"/>), which the window draws as its text and accessible name
        /// (the owner's answer of 2026-12-14, #306 issuecomment-7705789443). A refused put leaves the label as it was.
        /// </summary>
        /// <param name="button">The product's button: its id, glyph, label and what it does.</param>
        /// <exception cref="ArgumentNullException"><paramref name="button"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The place is fixed.</exception>
        /// <exception cref="ArgumentException">
        /// The place is in a <see cref="ButtonPart"/> and another place in the same part holds the button's id.
        /// </exception>
        public void Put(PageAction button)
        {
            if (button == null)
                throw new ArgumentNullException(nameof(button));
            Put(button.Id, button.Glyph, button.Action);
            Label = button.Label;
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
        /// <c>Put</c> fills the place again.
        /// </summary>
        /// <exception cref="InvalidOperationException">The place is fixed.</exception>
        public void LeaveOut()
        {
            RequirePerProduct();
            _leftOut = true;
            _hidden = false;
        }

        private InactiveReason WhyInactive()
        {
            if (_action == null)
                return _reasonWithoutAction;
            if (_action.IsRunning || !_action.CanRun())
                return InactiveReason.CannotActNow;
            return InactiveReason.None;
        }

        private void Run()
        {
            if (_action.RunsInBackground)
                _action.Start();
            else
                _action.Run();
        }

        // Sets what the place holds, its label included. A label comes only from a product's button (Put(PageAction)):
        // every other Put gives null, since a button put by its id alone is not the product's labelled one.
        private void Set(string id, string glyph, ButtonAction action, string label)
        {
            Id = id;
            Glyph = glyph;
            _action = action;
            Label = label;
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

        internal static void RequireScope(ButtonScope scope)
        {
            if (scope != ButtonScope.Fixed && scope != ButtonScope.PerProduct)
                throw new ArgumentOutOfRangeException(nameof(scope), scope, "A place is fixed or per product.");
        }

        internal static void RequireButton(string id, string glyph)
        {
            if (id == null)
                throw new ArgumentNullException(nameof(id));
            RequireNonBlankId(id);
            RequireGlyph(glyph);
        }

        internal static void RequireNonBlankId(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A button needs an id that is not empty.", nameof(id));
        }

        internal static void RequireGlyph(string glyph)
        {
            // Null is the one way to say a button has no glyph, so a blank name is refused where it is put.
            if (glyph != null && string.IsNullOrWhiteSpace(glyph))
                throw new ArgumentException("A glyph is a name, or null where the button has none.", nameof(glyph));
        }

        private static ButtonAction ToAction(Action press, Func<bool> canPress)
        {
            if (press == null && canPress != null)
                throw new ArgumentException("A condition needs a job to act on.", nameof(canPress));
            return press == null ? null : new ButtonAction(ButtonAction.RequireJob(press, nameof(press)), canPress);
        }
    }
}
