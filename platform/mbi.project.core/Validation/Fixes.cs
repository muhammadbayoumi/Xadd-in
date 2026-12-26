using System;
using System.Collections.Generic;
using mbi.platform.editing;

namespace mbi.platform.validation
{
    /// <summary>
    /// The host's module actions, as a fix reaches them (STATIONX-DESIGN 3.6.8; SH-3 s5): the module's action plumbing,
    /// which asks its own confirmation. An action joins the undo stack only when it submits edit batches, and a structural
    /// one says in its confirmation that it cannot be undone in the window.
    /// </summary>
    public interface IFixActions
    {
        /// <summary>Runs a module action, on the UI thread, after its confirmation; the user may decline it.</summary>
        /// <param name="actionId">The module's action id, as the fix names it.</param>
        /// <param name="arguments">The fix's arguments, read-only.</param>
        void Run(string actionId, IReadOnlyDictionary<string, string> arguments);
    }

    /// <summary>Where a fix that navigates goes (3.6.8): a cell, a row or a field, shown and focused; nothing changes.</summary>
    public interface IFixNavigation
    {
        /// <summary>Shows and focuses what <paramref name="target"/> names, on the UI thread.</summary>
        void GoTo(EntityRef target);
    }

    /// <summary>
    /// Applies a finding's fix (STATIONX-DESIGN 3.6.8; design-shell.md 7.6), each kind its own way:
    /// <list type="bullet">
    /// <item>An <see cref="FixKind.Edit"/> builds its batch from the tables as last read (<see cref="EditService.Current"/>)
    /// and submits it like any edit: written at once as one undo step, or waiting while Excel is busy.</item>
    /// <item>An <see cref="FixKind.Action"/> goes to the module's action plumbing, with its confirmation
    /// (<see cref="IFixActions"/>).</item>
    /// <item>A <see cref="FixKind.Navigate"/> goes to its target (<see cref="IFixNavigation"/>) and changes nothing.</item>
    /// </list>
    /// Every member is called on the UI thread. A module's code that throws (a build, an action) reaches the caller, as
    /// any of its callbacks does, inside the shell's guard.
    /// </summary>
    public sealed class Fixes
    {
        private readonly EditService _edits;
        private readonly IFixActions _actions;
        private readonly IFixNavigation _navigation;

        /// <summary>Creates the applier.</summary>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public Fixes(EditService edits, IFixActions actions, IFixNavigation navigation)
        {
            _edits = edits ?? throw new ArgumentNullException(nameof(edits));
            _actions = actions ?? throw new ArgumentNullException(nameof(actions));
            _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        }

        /// <summary>
        /// Applies a fix. For an edit, the ticket <see cref="EditService.Submit"/> gives: written, waiting or refused, with
        /// its reason; a build that returns no batch changes nothing, and gives null. For an action or a move, null.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="fix"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The fix's kind is none of the three.</exception>
        public EditTicket Apply(FixCommand fix)
        {
            if (fix == null) throw new ArgumentNullException(nameof(fix));
            switch (fix.Kind)
            {
                case FixKind.Edit:
                    EditBatch batch = fix.Build(_edits.Current);
                    return batch == null ? null : _edits.Submit(batch);
                case FixKind.Action:
                    _actions.Run(fix.ActionId, fix.Arguments);
                    return null;
                case FixKind.Navigate:
                    _navigation.GoTo(fix.Target);
                    return null;
                default:
                    throw new ArgumentOutOfRangeException(nameof(fix), fix.Kind, "A fix edits, runs an action or navigates.");
            }
        }
    }
}
