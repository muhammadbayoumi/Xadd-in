using mbi.platform.editing;
using mbi.platform.validation;

namespace mbi.platform.window
{
    /// <summary>
    /// How the table's grid and its record say a finding: the prefix of its severity, then its message. One rule for both
    /// (#1054's gate: the record had its own copy; the grid's went with #1074).
    /// </summary>
    internal static class TableProblemWords
    {
        /// <summary>
        /// A read's problem after its severity's prefix (<see cref="TableFindings.SeverityOf"/>), as "Error: …" or
        /// "Warning: …".
        /// </summary>
        internal static string Prefixed(this TableEditorWords words, TableProblem problem) =>
            words.Prefixed(TableFindings.SeverityOf(problem), problem.Message);

        /// <summary>The message after the prefix of <paramref name="severity"/>: an error's, or else a warning's.</summary>
        internal static string Prefixed(this TableEditorWords words, Severity severity, string message) =>
            (severity == Severity.Error ? words.ErrorPrefix : words.WarningPrefix) + " " + message;

        /// <summary>What stands on a row as a whole, after its own prefix, as the row's first cell says it (#1698).</summary>
        internal static string RowPrefixed(this TableEditorWords words, Severity severity, string message) =>
            (severity == Severity.Error ? words.RowErrorPrefix : words.RowWarningPrefix) + " " + message;
    }
}
