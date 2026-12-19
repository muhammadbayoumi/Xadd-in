using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using mbi.platform.editing;

namespace mbi.platform.validation
{
    /// <summary>What a fix does (design 3.6.8; CR-S6, SR-c).</summary>
    public enum FixKind
    {
        /// <summary>
        /// Builds an edit batch from the current snapshot, submitted like any edit: written at once, one undo step,
        /// waiting when Excel is busy.
        /// </summary>
        Edit,

        /// <summary>
        /// Runs a module action through the action plumbing, with its confirmation. It joins the undo stack only when the
        /// action submits edit batches.
        /// </summary>
        Action,

        /// <summary>Goes to a cell or a field and changes nothing.</summary>
        Navigate,
    }

    /// <summary>
    /// One way to fix a finding (design 3.6.8): an edit, a module action, or a move to what the finding is about. Built
    /// only by <see cref="Edit"/>, <see cref="Action"/> and <see cref="Navigate"/>; the members of the other kinds are
    /// null, empty or <c>default</c>. The label is the module's words, shown as given (#138 -7836306178, call 3).
    /// </summary>
    public sealed class FixCommand
    {
        private static readonly IReadOnlyDictionary<string, string> NoArguments =
            new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.Ordinal));

        private FixCommand(FixKind kind, string label, bool isPrimary, Func<WorkbookSnapshot, EditBatch> build,
                           string actionId, IReadOnlyDictionary<string, string> arguments, EntityRef target)
        {
            if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("A fix names what it does.", nameof(label));
            Kind = kind;
            Label = label;
            IsPrimary = isPrimary;
            Build = build;
            ActionId = actionId;
            Arguments = arguments;
            Target = target;
        }

        /// <summary>A fix that edits the tables.</summary>
        /// <param name="label">The button's words, such as "Set side to Left".</param>
        /// <param name="isPrimary">Whether it is the finding's main fix.</param>
        /// <param name="build">
        /// Builds the batch from the snapshot current when the fix is applied. Pure: it reads the snapshot and changes
        /// nothing; the shell submits what it returns.
        /// </param>
        /// <exception cref="ArgumentException">The label is null, empty or white space.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="build"/> is null.</exception>
        public static FixCommand Edit(string label, bool isPrimary, Func<WorkbookSnapshot, EditBatch> build)
        {
            if (build == null) throw new ArgumentNullException(nameof(build));
            return new FixCommand(FixKind.Edit, label, isPrimary, build, null, NoArguments, default(EntityRef));
        }

        /// <summary>A fix that runs one of the module's actions.</summary>
        /// <param name="label">The button's words.</param>
        /// <param name="isPrimary">Whether it is the finding's main fix.</param>
        /// <param name="actionId">The module's action, as its action plumbing names it.</param>
        /// <param name="arguments">The action's arguments, copied with ordinal keys; null for none.</param>
        /// <exception cref="ArgumentException">The label or the action id is null, empty or white space.</exception>
        public static FixCommand Action(string label, bool isPrimary, string actionId,
                                        IReadOnlyDictionary<string, string> arguments)
        {
            if (string.IsNullOrWhiteSpace(actionId)) throw new ArgumentException("An action fix names its action.", nameof(actionId));
            var copy = new Dictionary<string, string>(StringComparer.Ordinal);
            if (arguments != null)
            {
                foreach (KeyValuePair<string, string> pair in arguments) copy.Add(pair.Key, pair.Value);
            }
            return new FixCommand(FixKind.Action, label, isPrimary, null, actionId,
                                  new ReadOnlyDictionary<string, string>(copy), default(EntityRef));
        }

        /// <summary>A fix that goes to a cell or a field, and changes nothing.</summary>
        /// <param name="label">The button's words, such as "Go to pile P-01".</param>
        /// <param name="isPrimary">Whether it is the finding's main fix.</param>
        /// <param name="target">Where it goes.</param>
        /// <exception cref="ArgumentException">The label is null, empty or white space, or the target is empty.</exception>
        public static FixCommand Navigate(string label, bool isPrimary, EntityRef target)
        {
            if (target.IsEmpty) throw new ArgumentException("A navigate fix names where it goes.", nameof(target));
            return new FixCommand(FixKind.Navigate, label, isPrimary, null, null, NoArguments, target);
        }

        /// <summary>What the fix does.</summary>
        public FixKind Kind { get; }

        /// <summary>The button's words, the module's, shown as given.</summary>
        public string Label { get; }

        /// <summary>Whether it is the finding's main fix; a finding has at most one.</summary>
        public bool IsPrimary { get; }

        /// <summary>An <see cref="FixKind.Edit"/> fix's batch builder; null for the other kinds.</summary>
        public Func<WorkbookSnapshot, EditBatch> Build { get; }

        /// <summary>An <see cref="FixKind.Action"/> fix's action; null for the other kinds.</summary>
        public string ActionId { get; }

        /// <summary>An <see cref="FixKind.Action"/> fix's arguments, read-only; empty for the other kinds.</summary>
        public IReadOnlyDictionary<string, string> Arguments { get; }

        /// <summary>A <see cref="FixKind.Navigate"/> fix's target; empty for the other kinds.</summary>
        public EntityRef Target { get; }
    }
}
