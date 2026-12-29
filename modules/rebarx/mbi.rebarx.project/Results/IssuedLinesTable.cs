using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// The table that keeps the bar schedule's lines of each issue (#1652), so that the next one can mark what it changed
    /// (<see cref="ScheduleIssues"/>). It has one row for each line of each issue: its Rev, the issue's place in order from 1, and the
    /// line's cells as they were printed, as text. RebarX writes it and nobody types in it, so it is none of the input tables
    /// (<see cref="RebarXTables.All"/>). Nothing writes it yet: the button that issues does (#1652, step c).
    /// </summary>
    internal static class IssuedLinesTable
    {
        private const string Rev = "Rev", Issue = "Issue";

        // The schedule's columns, whose headers the kept table repeats: Member, Bar mark, the cells, and the mass last.
        private static readonly string[] Printed = BbsSchedule.Columns.Select(c => c.Header).ToArray();

        /// <summary>The kept table, <c>RebarX_IssuedLines</c>.</summary>
        internal static TableSchema Schema { get; } = new TableSchema("IssuedLines", "RebarX_IssuedLines", new[] { Rev, Printed[0], Printed[1] },
            new[] { new ColumnSpec(Rev, ColumnType.Text, required: true, keepsTyped: true), new ColumnSpec(Issue, ColumnType.Number, required: true) }
                .Concat(Printed.Select((header, i) => new ColumnSpec(header, ColumnType.Text, required: i < 2, keepsTyped: true))).ToArray(),
            new TableSheetLayout("RebarX Issued lines"));

        /// <summary>The rows that keep these issues, in the schema's columns.</summary>
        internal static IReadOnlyList<IReadOnlyDictionary<string, CellValue>> Rows(ScheduleIssues issues)
        {
            if (issues == null) throw new ArgumentNullException(nameof(issues));
            return issues.All.SelectMany((issue, i) => issue.Lines.Select(line =>
            {
                var row = new Dictionary<string, CellValue>(StringComparer.Ordinal) { [Rev] = CellValue.FromText(issue.Rev), [Issue] = CellValue.FromNumber(i + 1) };
                string[] cells = new[] { line.Member, line.BarMark }.Concat(line.Cells).Concat(new[] { line.Mass }).ToArray();
                if (cells.Length != Printed.Length) throw new ArgumentException("A line of '" + issue.Rev + "' has other cells than the schedule.", nameof(issues));
                for (int c = 0; c < cells.Length; c++) row[Printed[c]] = cells[c].Length == 0 ? CellValue.Empty : CellValue.FromText(cells[c]);
                return (IReadOnlyDictionary<string, CellValue>)row;
            })).ToList().AsReadOnly();
        }

        /// <summary>
        /// The issues the rows keep, the oldest first, whatever the rows' order. A row with no Rev, no Issue number or no bar mark is no
        /// line of an issue, and is left out.
        /// </summary>
        internal static ScheduleIssues Read(IEnumerable<RowSnapshot> rows)
        {
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            return new ScheduleIssues(rows
                .Where(row => row[Issue].Kind == CellKind.Number && PileInput.Text(row[Rev]).Length > 0 && PileInput.Text(row[Printed[1]]).Length > 0)
                .GroupBy(row => PileInput.Text(row[Rev]), StringComparer.OrdinalIgnoreCase)
                .OrderBy(issue => issue.Min(row => row[Issue].Number)).ThenBy(issue => issue.Key, StringComparer.OrdinalIgnoreCase)
                .Select(issue => new ScheduleIssue(issue.Key, issue.Select(row =>
                {
                    string[] cells = Printed.Select(header => PileInput.Text(row[header])).ToArray();
                    return new ScheduleLine(cells[0], cells[1], cells.Skip(2).Take(cells.Length - 3), cells[cells.Length - 1]);
                }))));
        }
    }
}
