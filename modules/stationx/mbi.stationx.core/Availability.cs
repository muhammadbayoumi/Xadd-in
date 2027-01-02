using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.stationx.core
{
    /// <summary>
    /// Which outputs of a StationX project can be calculated, and which Errors stop the ones that cannot.
    /// </summary>
    public sealed class Availability
    {
        private static readonly IReadOnlyList<Issue> Empty = new ReadOnlyCollection<Issue>(new Issue[0]);

        private readonly Issue[] _issues;
        private readonly OutputKey[] _leftOut;

        private Availability(Issue[] issues, OutputKey[] leftOut)
        {
            _issues = issues;
            _leftOut = leftOut;
        }

        /// <summary>
        /// Summarizes availability from the project's <paramref name="issues"/> and the outputs
        /// <paramref name="leftOut"/> because their input could not be passed to the core.
        /// </summary>
        /// <param name="issues">The issues raised while reading and building the project.</param>
        /// <param name="leftOut">The outputs the caller could not give good input for.</param>
        public static Availability Of(IReadOnlyList<Issue> issues, IReadOnlyList<OutputKey> leftOut)
        {
            Check.NotNull(issues, nameof(issues));
            Check.NotNull(leftOut, nameof(leftOut));
            Issue[] copiedIssues = issues.ToArray();
            for (int i = 0; i < copiedIssues.Length; i++)
            {
                if (copiedIssues[i] == null)
                    throw new ArgumentException("Issue " + i + " is null.", nameof(issues));
            }
            OutputKey[] copiedLeftOut = leftOut.ToArray();
            return new Availability(copiedIssues, copiedLeftOut);
        }

        /// <summary>
        /// Whether the output named by <paramref name="kind"/> and <paramref name="subject"/> can be calculated:
        /// true when no Error blocks it and it is not in the left-out set.
        /// </summary>
        /// <param name="kind">The kind of output.</param>
        /// <param name="subject">Its subject, such as an axis's name; null for a single output.</param>
        public bool IsAvailable(OutputKind kind, string subject)
        {
            CheckKind(kind);
            var key = new OutputKey(kind, subject);
            return !IsLeftOut(key) && BlockedBy(kind, subject).Count == 0;
        }

        /// <summary>
        /// Every Error that blocks the output named by <paramref name="kind"/> and <paramref name="subject"/>, each
        /// once, in the order passed to <see cref="Of"/>; empty when none does.
        /// </summary>
        /// <param name="kind">The kind of output.</param>
        /// <param name="subject">Its subject, such as an axis's name; null for a single output.</param>
        public IReadOnlyList<Issue> BlockedBy(OutputKind kind, string subject)
        {
            CheckKind(kind);
            var key = new OutputKey(kind, subject);
            var blocking = new List<Issue>();
            foreach (Issue issue in _issues)
            {
                if (issue.Severity != IssueSeverity.Error) continue;
                if (BlocksOutput(issue, key) && !blocking.Contains(issue))
                    blocking.Add(issue);
            }
            return blocking.Count == 0 ? Empty : new ReadOnlyCollection<Issue>(blocking);
        }

        private bool IsLeftOut(OutputKey key)
        {
            foreach (OutputKey entry in _leftOut)
            {
                if (SameKey(entry, key)) return true;
            }
            return false;
        }

        private static bool BlocksOutput(Issue issue, OutputKey key)
        {
            foreach (OutputKey block in issue.Blocks)
            {
                if (SameKey(block, key)) return true;
            }
            return false;
        }

        private static bool SameKey(OutputKey a, OutputKey b)
        {
            return a.Kind == b.Kind && string.Equals(a.Subject, b.Subject, StringComparison.Ordinal);
        }

        private static void CheckKind(OutputKind kind)
        {
            if (!Enum.IsDefined(typeof(OutputKind), kind))
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown output kind.");
        }
    }
}
