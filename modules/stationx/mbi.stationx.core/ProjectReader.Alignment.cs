using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.stationx.core
{
    public static partial class ProjectReader
    {
        // Preserve the body row for edits. A gap, a sort in Excel and a fractional No. are all legitimate.
        private static HorizontalAlignment ReadAlignment(IReadOnlyList<InputTable> tables, AlignmentStart start,
            List<Issue> issues, out IReadOnlyList<int> elementRows)
        {
            elementRows = Array.Empty<int>();
            InputTable table = FindTable(tables, StationXLayout.AlignmentTable, issues, out int[] columns);
            if (table == null) return null;

            var rows = new List<ElementRow>();
            for (int i = 0; i < table.RowCount; i++)
            {
                var row = new ElementRow(table, i, columns);
                if (row.IsEmpty) continue;
                rows.Add(row);
                row.Read(issues);
            }
            if (rows.Count == 0)
            {
                issues.Add(new Issue(Rules.NoElements, IssueSeverity.Error,
                    new[] { new SourceRef(StationXLayout.AlignmentTable, -1, null) }, AxisBlocks, null,
                    new[] { Navigate() }));
                return null;
            }

            // Never bridge a bad row by joining its two neighbours. That would invent a joint and a fix.
            if (!ElementRow.CheckNumbers(rows, issues) || start == null || rows.Any(r => r.Element == null))
                return null;

            rows.Sort((a, b) => a.Number.Value.CompareTo(b.Number.Value));
            double station = start.Station;
            foreach (var row in rows)
            {
                double next = station + row.Element.Length;
                if (double.IsInfinity(next) || next <= station)
                {
                    issues.Add(row.ImpossibleLength());
                    return null;
                }
                station = next;
            }

            var built = HorizontalAlignment.Build(start, rows.Select(r => r.Element).ToArray());
            if (built.Issues.Count > 0)
            {
                var bySource = rows.ToDictionary(r => r.Row);
                foreach (Issue issue in built.Issues)
                {
                    ElementRow first = bySource[issue.Cells[0].Row];
                    issues.Add(issue.RuleId == Rules.ClothoidJointRadius
                        ? first.Joint(issue, bySource[issue.Cells[1].Row])
                        : first.WithNumber(issue));
                }
            }
            if (!built.IsAvailable) return null;
            for (int i = 0; i < rows.Count; i++)
            {
                var point = built.Value.ElementEnds[i + 1].Point;
                if (double.IsNaN(point.E) || double.IsNaN(point.N) || double.IsInfinity(point.E) || double.IsInfinity(point.N))
                {
                    issues.Add(rows[i].ImpossibleLength());
                    return null;
                }
            }
            elementRows = rows.Select(r => r.Row).ToArray();
            return built.Value;
        }

        // Only the reader knows the original radii, including an arc's implicit end radius. Retain them
        // until any joint fixes have been made, so a fix never reconstructs a typed value from 1 / curvature.
        private sealed class ElementRow
        {
            private const int No = 0, Type = 1, Length = 2, StartRadius = 3, EndRadius = 4, Turn = 5;
            private static readonly IReadOnlyList<LayoutColumn> Fields = StationXLayout.Tables(StationXLayout.CurrentVersion)
                .Single(t => t.Name == StationXLayout.AlignmentTable).Columns;
            private readonly object[] _values;

            internal ElementRow(InputTable table, int row, int[] columns)
            {
                Row = row;
                _values = new object[Fields.Count];
                for (int i = 0; i < Fields.Count; i++)
                {
                    if (columns[i] < 0) continue; // A missing optional column reads as blank (#339).
                    object raw = table.Cell(row, columns[i]);
                    if (!Blank(raw)) _values[i] = raw;
                }
            }

            internal int Row { get; }
            internal bool IsEmpty => _values.All(v => v == null);
            internal double? Number => _values[No] as double?;
            internal HorizontalElement Element { get; private set; }
            private SourceRef Cell(int field) => new SourceRef(StationXLayout.AlignmentTable, Row, Fields[field].Header);

            internal static bool CheckNumbers(List<ElementRow> rows, List<Issue> issues)
            {
                var groups = rows.Where(r => r._values[No] == null || r.Number.HasValue)
                    .GroupBy(r => r.Number).Where(g => !g.Key.HasValue || g.Count() > 1).ToList();
                if (groups.Count == 0) return true;
                var renumber = new FixSuggestion(SuggestionKind.Renumber,
                    rows.Select((r, index) => new CellChange(r.Cell(No), index + 1d)), null);
                foreach (var group in groups)
                    issues.Add(new Issue("H-05", IssueSeverity.Error, group.Select(r => r.Cell(No)), AxisBlocks,
                        group.Key.HasValue ? new[] { IssueText.Pair("no", group.Key.Value) } : null,
                        new[] { renumber, Navigate() }));
                return false;
            }

            internal void Read(List<Issue> issues)
            {
                int before = issues.Count;
                for (int i = 0; i < Fields.Count; i++)
                {
                    object raw = _values[i];
                    if (i == No && raw == null) continue; // H-05 owns a missing sequence number.
                    var problem = ValueRules.Check(Fields[i], raw, Cell(i), AxisBlocks);
                    if (problem != null)
                        issues.Add(WithNumber(problem));
                    else if (raw is double value)
                    {
                        bool radius = i == StartRadius || i == EndRadius;
                        if (double.IsNaN(value) || double.IsInfinity(value) || (radius && value <= 0))
                            issues.Add(Error(Rules.ValueImpossible, i, "invalid-number"));
                        else if (i == Length && value <= 0)
                            issues.Add(Error(Rules.ElementLength, Length, "element-length"));
                    }
                }
                if (issues.Count != before || !Number.HasValue) return;

                double length = (double)_values[Length];
                // HorizontalAlignment's inverse scan multiplies a length by up to 1,000 before division.
                if (double.IsInfinity(length * 1000))
                {
                    issues.Add(ImpossibleLength());
                    return;
                }

                string type = ((string)_values[Type]).Trim();
                if (string.Equals(type, "Straight", StringComparison.OrdinalIgnoreCase))
                {
                    int[] ignored = new[] { StartRadius, EndRadius, Turn }.Where(f => _values[f] != null).ToArray();
                    if (ignored.Length > 0)
                    {
                        var clear = new FixSuggestion(SuggestionKind.SetCells,
                            ignored.Select(f => new CellChange(Cell(f), null)), null);
                        issues.Add(WithNumber(new Issue(Rules.ElementFieldsDoNotFit, IssueSeverity.Warning,
                            ignored.Select(Cell), null, new[] { IssueText.Pair("reason", "straight-with-curve-fields") },
                            new[] { clear, Navigate() })));
                    }
                    Element = new HorizontalElement(ElementKind.Straight, length, 0, 0, Cell(Length));
                    return;
                }

                bool arc = string.Equals(type, "Arc", StringComparison.OrdinalIgnoreCase);
                if (_values[StartRadius] == null && (arc || _values[EndRadius] == null))
                    issues.Add(Error(Rules.ElementFieldsDoNotFit, StartRadius,
                        arc ? "arc-without-radius" : "clothoid-without-radius"));
                else if (_values[Turn] == null)
                    issues.Add(Error(Rules.ElementFieldsDoNotFit, Turn, "missing-turn"));
                else if (arc && _values[EndRadius] != null && !Equals(_values[StartRadius], _values[EndRadius]))
                    issues.Add(Error(Rules.ElementFieldsDoNotFit, EndRadius, "arc-radii-differ", Set(EndRadius, null)));
                else if (!arc && Equals(_values[StartRadius], _values[EndRadius]))
                    issues.Add(Error(Rules.ElementFieldsDoNotFit, Type, "clothoid-radii-equal", Set(Type, "Arc")));
                if (issues.Count != before) return;

                var turn = string.Equals(((string)_values[Turn]).Trim(), "Left", StringComparison.OrdinalIgnoreCase)
                    ? Side.Left : Side.Right;
                double k1 = Curvature(StartRadius, turn);
                double k2 = arc ? k1 : Curvature(EndRadius, turn);
                if (double.IsInfinity(k1) || double.IsInfinity(k2))
                    issues.Add(Error(Rules.ValueImpossible, double.IsInfinity(k1) ? StartRadius : EndRadius, "curvature"));
                else if (!arc && double.IsInfinity((k2 - k1) / length))
                    issues.Add(ImpossibleLength());
                else
                    Element = new HorizontalElement(arc ? ElementKind.Arc : ElementKind.Clothoid, length, k1, k2, Cell(Length));
            }

            private double Curvature(int field, Side turn) =>
                TableFrame.Default.CurvatureFromRadius((double?)_values[field] ?? double.PositiveInfinity, turn);

            internal Issue Joint(Issue issue, ElementRow next)
            {
                bool after = next.Element.Kind == ElementKind.Clothoid;
                ElementRow target = after ? next : this;
                ElementRow neighbour = after ? this : next;
                int field = after ? StartRadius : EndRadius;
                int other = after ? EndRadius : StartRadius;
                int source = neighbour.Element.Kind == ElementKind.Arc && neighbour._values[other] == null
                    ? StartRadius : other;
                object value = neighbour.Element.Kind == ElementKind.Straight ? null : neighbour._values[source];
                // A radius alone cannot repair opposite turns or leave the clothoid with equal ends.
                bool sameSide = value == null || string.Equals(((string)target._values[Turn]).Trim(),
                    ((string)neighbour._values[Turn]).Trim(), StringComparison.OrdinalIgnoreCase);
                bool canSet = sameSide && !Equals(value, target._values[other]);
                return target.WithNumber(new Issue(issue.RuleId, issue.Severity,
                    new[] { target.Cell(field), neighbour.Cell(source) }, null, issue.Data,
                    canSet ? new[] { target.Set(field, value), Navigate() } : new[] { Navigate() }));
            }

            internal Issue ImpossibleLength() => Error(Rules.ValueImpossible, Length, "unrepresentable-length");

            private Issue Error(string rule, int field, string reason, FixSuggestion fix = null) =>
                WithNumber(new Issue(rule, IssueSeverity.Error, new[] { Cell(field) }, AxisBlocks,
                    new[] { IssueText.Pair("reason", reason) }, fix == null ? new[] { Navigate() } : new[] { fix, Navigate() }));

            private FixSuggestion Set(int field, object value) =>
                new FixSuggestion(SuggestionKind.SetCells, new[] { new CellChange(Cell(field), value) }, null);

            internal Issue WithNumber(Issue issue)
            {
                var data = Number.HasValue ? issue.Data.Concat(new[] { IssueText.Pair("no", Number.Value) }) : issue.Data;
                return new Issue(issue.RuleId, issue.Severity, issue.Cells, issue.Blocks, data,
                    issue.Fixes.Count == 0 ? new[] { Navigate() } : issue.Fixes);
            }
        }
    }
}
