using mbi.platform.editing;

namespace mbi.platform.window
{
    /// <summary>
    /// How a view of a read says one of its problems: the glyph's prefix for its role (<see cref="TableProblem.IsWarning"/>),
    /// then its message. One rule for the table's grid and its record (#1054's gate: the record had its own copy); the
    /// grid's twin in TableEditor.Answers.cs moves to it with W-S7 (#1074).
    /// </summary>
    internal static class TableProblemWords
    {
        /// <summary>The problem's message after its role's prefix, as "Error: …" or "Warning: …".</summary>
        internal static string Prefixed(this TableEditorWords words, TableProblem problem) =>
            (problem.IsWarning ? words.WarningPrefix : words.ErrorPrefix) + " " + problem.Message;
    }
}
