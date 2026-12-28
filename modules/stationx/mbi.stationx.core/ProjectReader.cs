using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.stationx.core
{
    /// <summary>One project read from the tables of a single snapshot (SX-3, part 1).</summary>
    public sealed class ProjectRead
    {
        internal ProjectRead(string project, string coordinates, string name, double tolerance,
                             AlignmentStart start, HorizontalAlignment alignment, IReadOnlyList<int> rows,
                             List<Issue> issues)
        {
            ProjectName = project;
            CoordinateSystem = coordinates;
            AlignmentName = name;
            MatchingTolerance = tolerance;
            Start = start;
            Alignment = alignment;
            ElementRows = Array.AsReadOnly(rows.ToArray());
            Issues = issues.AsReadOnly();
            CanCalculate = !issues.Any(i => i.Blocks.Any(b => b.Kind == OutputKind.Calculation));
            CanEdit = !issues.Any(i => i.Blocks.Any(b => b.Kind == OutputKind.Editing));
        }

        /// <summary>The optional project name.</summary>
        public string ProjectName { get; }

        /// <summary>The recorded coordinate system. Coordinates are never transformed.</summary>
        public string CoordinateSystem { get; }

        /// <summary>The optional alignment name.</summary>
        public string AlignmentName { get; }

        /// <summary>The effective matching tolerance, in metres.</summary>
        public double MatchingTolerance { get; }

        /// <summary>The start in the core's frame, or null when unavailable.</summary>
        public AlignmentStart Start { get; }

        /// <summary>The computed alignment, or null when blocked.</summary>
        public HorizontalAlignment Alignment { get; }

        /// <summary>Zero-based T2 body rows, in element order.</summary>
        public IReadOnlyList<int> ElementRows { get; }

        /// <summary>Problems, affected outputs and proposed fixes, all for this snapshot.</summary>
        public IReadOnlyList<Issue> Issues { get; }

        /// <summary>Whether the layout permits calculation. A specific output may still be blocked.</summary>
        public bool CanCalculate { get; }

        /// <summary>Whether the layout permits writing. A host may impose further restrictions.</summary>
        public bool CanEdit { get; }
    }

    /// <summary>Reads the project and its alignment without writing to either table (design 4.2 and 4.4).</summary>
    public static partial class ProjectReader
    {
        private const string Version = "Table layout version";
        private const string Tolerance = "Matching tolerance";
        private const string Station = "Alignment start station";
        private const string East = "Alignment start E";
        private const string North = "Alignment start N";
        private const string Azimuth = "Alignment start azimuth";

        private static readonly OutputKey[] AxisBlocks = { new OutputKey(OutputKind.RoadAxis, null) };
        private static readonly OutputKey[] GateBlocks =
        {
            new OutputKey(OutputKind.Editing, null), new OutputKey(OutputKind.Calculation, null),
        };

        private static readonly LayoutTable ProjectLayout = StationXLayout.Tables(StationXLayout.CurrentVersion)
            .Single(t => t.Name == StationXLayout.ProjectTable);
        private static readonly double DefaultTolerance = ProjectLayout.Settings.Single(s => s.Name == Tolerance).DefaultValue.Value;

        /// <summary>
        /// Reads visible inputs by name, independent of sheet order. Supply all tables in the snapshot so a copied
        /// or renamed table can be identified without using it as a source.
        /// </summary>
        public static ProjectRead Read(IReadOnlyList<InputTable> tables)
        {
            Check.NotNull(tables, nameof(tables));
            if (tables.Any(t => t == null)) throw new ArgumentException("An input table is null.", nameof(tables));

            var issues = new List<Issue>();
            // A future layout may give a different meaning to any column other than the version itself.
            // Locate the version first, without reporting problems with cells we do not yet understand.
            Issue gate = LayoutProblem(tables);
            if (gate != null)
            {
                issues.Add(gate);
                if (gate.RuleId == "T-07") return Blocked(issues);
            }
            InputTable project = FindTable(tables, StationXLayout.ProjectTable, issues, out int[] columns);
            if (project == null || gate != null)
            {
                FindTable(tables, StationXLayout.AlignmentTable, issues, out _);
                return Blocked(issues);
            }

            var rows = IndexSettings(project, columns, issues);
            var values = ReadSettings(project, columns[1], rows, issues);
            AlignmentStart start = null;
            if (values.ContainsKey(Station) && values.ContainsKey(East) && values.ContainsKey(North) && values.ContainsKey(Azimuth))
            {
                start = new AlignmentStart((double)values[Station], new PlanPoint((double)values[East], (double)values[North]),
                    TableFrame.Default.HeadingFromAzimuth((double)values[Azimuth]), new SourceRef(ProjectLayout.Name, rows[Station][0], "Value"));
            }

            HorizontalAlignment alignment = ReadAlignment(tables, start, issues, out var elementRows);
            values.TryGetValue("Project name", out object title);
            values.TryGetValue("Coordinate system", out object coordinates);
            values.TryGetValue("Alignment name", out object nameOfAlignment);
            double tolerance = values.TryGetValue(Tolerance, out object match) ? (double)match : DefaultTolerance;
            return new ProjectRead((string)title, (string)coordinates, (string)nameOfAlignment, tolerance, start,
                                   alignment, elementRows, issues);
        }

        private static ProjectRead Blocked(List<Issue> issues) =>
            new ProjectRead(null, null, null, DefaultTolerance, null, null, Array.Empty<int>(), issues);

        private static Dictionary<string, List<int>> IndexSettings(InputTable project, int[] columns, List<Issue> issues)
        {
            var rows = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            for (int row = 0; row < project.RowCount; row++)
            {
                object key = project.Cell(row, columns[0]);
                if (Blank(key) && Blank(project.Cell(row, columns[1]))) continue;
                var cell = new SourceRef(ProjectLayout.Name, row, "Setting");
                Issue problem = ValueRules.Check(ProjectLayout.Columns[0], key, cell, null);
                if (problem != null)
                {
                    issues.Add(problem);
                    continue;
                }
                string name = TextValue(key);
                if (!rows.TryGetValue(name, out var matches)) rows.Add(name, matches = new List<int>());
                matches.Add(row);
            }

            foreach (var pair in rows)
            {
                if (ProjectLayout.Settings.Any(s => string.Equals(s.Name, pair.Key, StringComparison.OrdinalIgnoreCase))) continue;
                issues.Add(new Issue("T-04", IssueSeverity.Info, pair.Value.Select(r => new SourceRef(ProjectLayout.Name, r, "Setting")),
                                     null, new[] { IssueText.Pair("setting", pair.Key) }));
            }

            return rows;
        }

        private static Dictionary<string, object> ReadSettings(InputTable project, int column,
            Dictionary<string, List<int>> rows, List<Issue> issues)
        {
            var values = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (LayoutSetting setting in ProjectLayout.Settings)
            {
                if (setting.Name == Version) continue;
                if (!rows.TryGetValue(setting.Name, out var found))
                {
                    var source = new SourceRef(ProjectLayout.Name, -1, "Setting");
                    if (setting.Required)
                        issues.Add(new Issue("H-01", IssueSeverity.Error, new[] { source }, AxisBlocks,
                            new[] { IssueText.Pair("setting", setting.Name) }, new[] { Navigate() }));
                    if (setting.Name == Tolerance) issues.Add(ToleranceWarning(source));
                    continue;
                }

                if (found.Count > 1)
                {
                    issues.Add(Repeated(ProjectLayout.Name, setting.Name, found, setting.Required ? AxisBlocks : null));
                    continue;
                }

                var cell = new SourceRef(ProjectLayout.Name, found[0], "Value");
                object raw = project.Cell(found[0], column);
                Issue problem = ValueRules.Check(setting, raw, cell, setting.Required ? AxisBlocks : null);
                if (problem != null)
                    issues.Add(problem);
                else if (setting.Name == Tolerance && !(raw is double t && t > 0 && t <= 1))
                    issues.Add(ToleranceWarning(cell));
                else if (setting.Type == LayoutColumnType.Text)
                    values[setting.Name] = Blank(raw) ? null : TextValue(raw);
                else if (raw is double value && !FiniteSetting(setting.Name, value))
                    issues.Add(new Issue(Rules.ValueImpossible, IssueSeverity.Error, new[] { cell }, AxisBlocks,
                        new[] { IssueText.Pair("setting", setting.Name) }, new[] { Navigate() }));
                else
                    values[setting.Name] = raw;
            }

            return values;
        }

        private static bool Blank(object value) => value == null || value is string text && string.IsNullOrWhiteSpace(text);

        private static string TextValue(object raw) =>
            raw is bool flag ? (flag ? "TRUE" : "FALSE") : Convert.ToString(raw, CultureInfo.InvariantCulture).Trim();

        private static bool FiniteSetting(string name, double value) =>
            !double.IsNaN(value) && !double.IsInfinity(value) &&
            (name != Azimuth || !double.IsInfinity(TableFrame.Default.HeadingFromAzimuth(value)));

        private static FixSuggestion Navigate() => new FixSuggestion(SuggestionKind.GoToCell, null, null);

        private static Issue Repeated(string table, string name, List<int> rows, OutputKey[] blocks) =>
            new Issue("T-03", IssueSeverity.Error, rows.Select(r => new SourceRef(table, r, "Setting")), blocks,
                      new[] { IssueText.Pair("setting", name) }, new[] { Navigate() });

        private static Issue ToleranceWarning(SourceRef cell)
        {
            var fix = cell.IsOneCell
                ? new FixSuggestion(SuggestionKind.SetCells, new[] { new CellChange(cell, DefaultTolerance) }, null)
                : Navigate();
            return new Issue("G-01", IssueSeverity.Warning, new[] { cell }, null,
                             new[] { IssueText.Pair("default", DefaultTolerance) }, new[] { fix });
        }

        // Version 1 is the first layout. A non-positive number is unreadable, never an earlier project.
        private static Issue LayoutProblem(IReadOnlyList<InputTable> tables)
        {
            InputTable project = NamedTable(tables, StationXLayout.ProjectTable);
            if (project == null) return null; // T-01 owns a missing table, T-02 a missing or ambiguous header.
            var keys = HeaderIndexes(project, "Setting");
            var values = HeaderIndexes(project, "Value");
            if (keys.Length != 1 || values.Length != 1) return null;
            var found = Enumerable.Range(0, project.RowCount)
                .Where(r => project.Cell(r, keys[0]) is string name && SameHeader(Version, name)).ToList();
            if (found.Count > 1) return Repeated(ProjectLayout.Name, Version, found, GateBlocks);

            int row = found.Count == 0 ? -1 : found[0];
            var source = new SourceRef(ProjectLayout.Name, row, "Value");
            object raw = row < 0 ? null : project.Cell(row, values[0]);
            if (raw is double version && version >= 1 && version == Math.Floor(version) && !double.IsInfinity(version))
            {
                if (version == StationXLayout.CurrentVersion) return null;
                return new Issue("T-07", IssueSeverity.Error, new[] { source }, GateBlocks,
                                 new[] { IssueText.Pair("version", version) });
            }

            bool unfinished = Blank(raw) && StationXLayout.Tables(1).All(layout =>
                tables.Any(t => string.Equals(t.Name, layout.Name, StringComparison.OrdinalIgnoreCase) && Matches(t, layout)));
            var fix = unfinished ? new FixSuggestion(SuggestionKind.FinishCreating, null, null) : Navigate();
            return new Issue("T-05", IssueSeverity.Error, new[] { source }, GateBlocks, null, new[] { fix });
        }
    }
}
