using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.stationx.core;
using mbi.window.pages;

namespace mbi.stationx.ui
{
    /// <summary>One set of live blocks for the Report page and the workbook written by Save as.</summary>
    internal static class StationReport
    {
        private const string Sheet = "StationX Report";
        private const string T2 = StationXLayout.AlignmentTable;

        // The project keeps the last save's results. The page follows the current snapshot, even after Undo.
        internal static PageData Body(IProject project, ProjectRead read) =>
            new ResultsBody(Blocks(project.Edits.Current, read));

        internal static string Calculate(IProject project, ProjectRead read, DateTimeOffset at)
        {
            if (!read.CanEdit || !read.CanCalculate) return "Check the StationX table layout before saving.";
            WorkbookSnapshot snapshot = project.Edits.Current;
            var stamp = new ResultStamp("StationX results", at, typeof(StationReport).Assembly.GetName().Version.ToString(),
                1, project.Name, "StationX regenerates this report from the project tables on save.",
                new[] { "table layout " + StationXLayout.CurrentVersion.ToString(CultureInfo.InvariantCulture) },
                new[] { new KeyValuePair<string, string>("Project", read.ProjectName ?? string.Empty) });
            var sheet = new ResultSheet(Sheet, Blocks(snapshot, read), new ResultPageSetup(ResultOrientation.Landscape));
            var written = project.WriteResults(new ResultSheetSet(stamp, new[] { sheet }), snapshot.Fingerprint);
            return written.Status == ResultSheetsWriteStatus.Written ? null :
                "The current alignment report could not be written. Check the project and try saving a new copy.";
        }

        private static IReadOnlyList<ResultBlock> Blocks(WorkbookSnapshot snapshot, ProjectRead read)
        {
            var blocks = new List<ResultBlock> { Summary(read) };
            if (read.Alignment != null) AddElements(blocks, snapshot.Tables[T2], read);
            blocks.Add(Findings(snapshot, read));
            return blocks;
        }

        private static ResultBlock Summary(ProjectRead read)
        {
            var alignment = read.Alignment;
            var lines = new List<string>();
            if (!string.IsNullOrWhiteSpace(read.ProjectName)) lines.Add(Short("Project · " + read.ProjectName));
            if (!string.IsNullOrWhiteSpace(read.AlignmentName)) lines.Add(Short("Alignment · " + read.AlignmentName));
            if (!string.IsNullOrWhiteSpace(read.CoordinateSystem)) lines.Add(Short("Coordinate system · " + read.CoordinateSystem));
            if (alignment != null)
                lines.Add(StationDisplay.FormatStation(alignment.StartStation) + " – " + StationDisplay.FormatStation(alignment.EndStation));
            else
            {
                string rules = string.Join(", ", read.Issues.Where(i => i.Blocks.Any(b =>
                    b.Kind == OutputKind.Calculation || b.Kind == OutputKind.RoadAxis)).Select(i => i.RuleId).Distinct());
                lines.Add("Alignment not calculated" + (rules.Length == 0 ? "." : " · " + rules));
            }

            var columns = new[] { Metres("Start station (m)"), Metres("End station (m)"), Metres("Length (m)"),
                Number("Elements"), Number("Errors"), Number("Warnings"), Number("Information") };
            CellValue Count(IssueSeverity severity) => Value(read.Issues.Count(i => i.Severity == severity));
            var values = new[] { Value(alignment?.StartStation), Value(alignment?.EndStation),
                Value(alignment?.EndStation - alignment?.StartStation),
                alignment == null ? CellValue.Empty : Value(read.ElementRows.Count),
                Count(IssueSeverity.Error), Count(IssueSeverity.Warning), Count(IssueSeverity.Info) };
            return new ResultBlock("Alignment summary", lines,
                new ResultTable("StationX_ReportSummary", columns, new[] { values }));
        }

        private static void AddElements(List<ResultBlock> blocks, TableSnapshot elements, ProjectRead read)
        {
            var geometry = new List<IReadOnlyList<CellValue>>();
            var coordinates = new List<IReadOnlyList<CellValue>>();
            var curves = new List<IReadOnlyList<CellValue>>();
            for (int i = 0; i < read.ElementRows.Count; i++)
            {
                // The alignment is ordered by No. The table can have any order and fractional keys.
                RowSnapshot row = elements.Rows[read.ElementRows[i]];
                AlignmentDetails d = read.Alignment.Details(i);
                CellValue no = row["No."];
                bool straight = d.Kind == ElementKind.Straight;
                // Keep the entered radius at full precision instead of taking a reciprocal twice.
                var start = straight ? CellValue.Empty : row["Start radius"];
                var end = d.Kind == ElementKind.Arc ? start : straight ? CellValue.Empty : row["End radius"];
                geometry.Add(new[] { no, Text(d.Kind.ToString()), Value(d.Start.Station), Value(d.End.Station),
                    Value(d.Length), start, end, straight ? CellValue.Empty : row["Turn"] });
                coordinates.Add(new[] { no, Value(d.Start.Point.E), Value(d.Start.Point.N), Value(d.StartAzimuth),
                    Value(d.End.Point.E), Value(d.End.Point.N), Value(d.EndAzimuth) });
                if (!straight)
                    curves.Add(new[] { no, Text(d.Kind.ToString()), Value(d.Deflection), Value(d.Centre?.E),
                        Value(d.Centre?.N), Value(d.ClothoidA) });
            }

            blocks.Add(new ResultBlock("Horizontal elements", new[] { "A blank radius indicates a straight tangent." },
                new ResultTable("StationX_ReportAlignment", new[] { Number("No."), Words("Type"),
                    Metres("Start station (m)"), Metres("End station (m)"), Metres("Length (m)"),
                    Metres("Start radius (m)"), Metres("End radius (m)"), Words("Turn") }, geometry)));
            blocks.Add(new ResultBlock("Coordinates", new[] { "Azimuths are clockwise from north." },
                new ResultTable("StationX_ReportCoordinates", new[] { Number("No."), Metres("Start E (m)"),
                    Metres("Start N (m)"), Angle("Start azimuth (°)"), Metres("End E (m)"), Metres("End N (m)"),
                    Angle("End azimuth (°)") }, coordinates)));
            if (curves.Count > 0)
                blocks.Add(new ResultBlock("Curve details", new[] { "Right turns have positive deflection. A is the clothoid parameter." },
                    new ResultTable("StationX_ReportCurves", new[] { Number("No."), Words("Type"), Angle("Deflection (°)"),
                        Metres("Centre E (m)"), Metres("Centre N (m)"), Metres("A (m)") }, curves)));
        }

        private static ResultBlock Findings(WorkbookSnapshot snapshot, ProjectRead read)
        {
            var rows = new List<IReadOnlyList<CellValue>>();
            foreach (Issue issue in read.Issues)
            {
                SourceRef source = issue.Cells.FirstOrDefault();
                string setting = issue.Data.TryGetValue("setting", out string key) ? key : null;
                var positions = new List<int>();
                foreach (var cell in issue.Cells)
                {
                    if (cell.Row < 0 || cell.Table == null || !snapshot.Tables.TryGetValue(cell.Table, out var table)
                        || cell.Row >= table.Rows.Count) continue;
                    var row = table.Rows[cell.Row];
                    if (setting == null && cell.Table == StationXLayout.ProjectTable) setting = row.Key;
                    positions.Add(row.SheetRow - table.HeaderRow);
                }
                string numbers = string.Join(", ", positions.Distinct().Select(n => n.ToString(CultureInfo.InvariantCulture)));
                rows.Add(new[] { Text(issue.RuleId), Text(issue.Severity.ToString()), Text(source.Table), Text(numbers),
                    Text(source.Column), Text(StationFindings.Title(issue, source, setting)) });
            }
            return new ResultBlock("Issues", new[] { rows.Count == 0 ? "No issues found." : "Rows count from the first data row in each input table." },
                new ResultTable("StationX_ReportIssues", new[] { Words("Rule"), Words("Severity"), Words("Table"),
                    Words("Rows"), Words("Column"), Words("Message") }, rows));
        }

        private static ResultColumn Number(string header) => new ResultColumn(header, ResultColumnKind.Number);
        private static ResultColumn Metres(string header) => new ResultColumn(header, ResultColumnKind.Number, "0.000");
        private static ResultColumn Angle(string header) => new ResultColumn(header, ResultColumnKind.Number, "0.000000");
        private static ResultColumn Words(string header) => new ResultColumn(header, ResultColumnKind.Text);
        private static CellValue Value(double? number) => number.HasValue && Math.Abs(number.Value) <= double.MaxValue
            ? CellValue.FromNumber(number.Value) : CellValue.Empty;
        private static CellValue Text(string value) => string.IsNullOrEmpty(value) ? CellValue.Empty : CellValue.FromText(Short(value));

        // A label or diagnostic can be longer than its input. Keep it within one Excel cell.
        private static string Short(string s) => s.Length <= 32767 ? s :
            s.Substring(0, char.IsHighSurrogate(s[32765]) ? 32765 : 32766) + "…";
    }
}
