using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbi.rebarx.core
{
    /// <summary>
    /// The user's own lines of the drawing sheet's notes block, PROJECT NOTES, printed under the model's notes (#681;
    /// docs/rebarx/pages/2026-12-17-drawing-sheet-notes): the lines of one Settings cell, one note a line, as the
    /// owner chose on #610 step 6. This class has the lines alone; the reading gives it the cell.
    /// </summary>
    public static class ProjectNotes
    {
        /// <summary>
        /// The notes in one cell, in their order. A line ends at U+000A (a line feed, which Excel's Alt+Enter types),
        /// at U+000D (a carriage return), or at the pair U+000D U+000A, which is one break. Each line is trimmed with
        /// <see cref="string.Trim()"/>; a line left empty is left out, and no other line is left out or changed: its
        /// text and case are as typed, with no number or bullet added. There is no limit on the lines, and the list
        /// is not the caller's to change.
        /// </summary>
        /// <param name="cell">The cell's text. Null, empty or blank, it gives an empty list.</param>
        public static IReadOnlyList<string> Lines(string cell)
        {
            var lines = new List<string>();
            if (cell != null)
            {
                int start = 0;
                for (int i = 0; i < cell.Length; i++)
                {
                    if (cell[i] != '\n' && cell[i] != '\r') continue;
                    AddTrimmed(lines, cell.Substring(start, i - start));
                    start = i + 1;
                    // A carriage return that a line feed follows is one break with it, not two.
                    if (cell[i] == '\r' && start < cell.Length && cell[start] == '\n')
                    {
                        start++;
                        i++;
                    }
                }
                AddTrimmed(lines, cell.Substring(start));
            }
            return new ReadOnlyCollection<string>(lines);
        }

        /// <summary>Adds a line trimmed, unless nothing is left of it.</summary>
        private static void AddTrimmed(List<string> lines, string line)
        {
            line = line.Trim();
            if (line.Length != 0) lines.Add(line);
        }
    }
}
