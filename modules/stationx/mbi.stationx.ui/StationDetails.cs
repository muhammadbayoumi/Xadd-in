using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.stationx.core;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.stationx.ui
{
    /// <summary>The selected element or a project overview, always from the current read.</summary>
    internal static class StationDetails
    {
        private const string T2 = StationXLayout.AlignmentTable;

        internal static FactsBody Body(ProjectRead read, WorkbookSnapshot snapshot, PageSelection selection)
        {
            if (selection?.TableId != T2) return Overview(read, selection?.Key);
            if (!snapshot.Tables.TryGetValue(T2, out var table)) return SelectAgain();
            int source = SelectedRow(table, selection);
            if (source < 0) return SelectAgain();

            var row = table.Rows[source];
            string title = row["No."].Kind == CellKind.Number
                ? "Element " + row["No."].Number.ToString("R", CultureInfo.InvariantCulture)
                : "Row " + (source + 1);
            var issue = read.Issues.Where(i => i.Cells.Any(c => c.Table == T2 && c.Row == source))
                .OrderByDescending(i => i.Severity).FirstOrDefault();
            if (read.Alignment == null) return new FactsBody(title, new[] { Status(read, issue) });

            // T2 can be in arbitrary sheet order. Geometry is in ascending No. order.
            for (int i = 0; i < read.ElementRows.Count; i++)
                if (read.ElementRows[i] == source)
                    return Element(title, row, read.Alignment.Details(i), selection.Column, issue);
            return SelectAgain();
        }

        internal static FactsBody ForSheet(ProjectRead read)
        {
            var axis = read.Alignment;
            if (axis == null) return new FactsBody("Alignment plan", new[] { Status(read, null) });
            var sections = new List<FactSection>
            {
                new FactSection("Sheet 01", new[] {
                    new Fact("Drawing", "Horizontal alignment"),
                    new Fact("Paper", "A3 · Landscape"),
                    new Fact("Scale", "NTS"),
                    new Fact("Orientation", "North up")
                }, card: true),
                new FactSection("Alignment", new[] {
                    new Fact("Start station", StationDisplay.FormatStation(axis.StartStation)),
                    new Fact("End station", StationDisplay.FormatStation(axis.EndStation)),
                    new Fact("Length", Metres(axis.EndStation - axis.StartStation)),
                    new Fact("Elements", read.ElementRows.Count.ToString(CultureInfo.InvariantCulture)),
                    new Fact("Warnings", read.Issues.Count(i => i.Severity == IssueSeverity.Warning).ToString(CultureInfo.InvariantCulture))
                }),
                new FactSection("Export", new[] {
                    new Fact("PDF", "A3 sheet"),
                    new Fact("CAD", "DWG + DXF")
                }, note: "CAD uses paper millimetres. For survey coordinates in metres, open Alignment and choose Results.")
            };
            return new FactsBody(string.IsNullOrWhiteSpace(read.AlignmentName) ? "Alignment plan" : read.AlignmentName, sections);
        }

        private static int SelectedRow(TableSnapshot table, PageSelection selection)
        {
            int found = -1;
            for (int i = 0; i < table.Rows.Count; i++)
            {
                var row = table.Rows[i];
                if (selection.SheetRow.HasValue && selection.SheetRow.Value != row.SheetRow) continue;
                if (!TableReading.KeyComparer.Equals(selection.Key ?? "", row.Key)) continue;
                if (found >= 0) return -1;
                found = i;
            }
            return found;
        }

        private static FactsBody SelectAgain() =>
            new FactsBody("Alignment", null, "Select a current element to see its details.");

        private static FactsBody Overview(ProjectRead read, string key)
        {
            Fact Field(string name, string value) => new Fact(name, string.IsNullOrWhiteSpace(value) ? "Not set" : value,
                string.Equals(key, name, StringComparison.OrdinalIgnoreCase));

            var sections = new List<FactSection>
            {
                new FactSection("Project", new[] {
                    Field("Project name", read.ProjectName),
                    Field("Coordinate system", read.CoordinateSystem),
                    Field("Alignment name", read.AlignmentName),
                    Field("Matching tolerance", Metres(read.MatchingTolerance))
                })
            };
            var axis = read.Alignment;
            if (axis != null)
            {
                sections.Add(new FactSection("Alignment", new[] {
                    Field("Alignment start station", StationDisplay.FormatStation(axis.StartStation)),
                    new Fact("End station", StationDisplay.FormatStation(axis.EndStation)),
                    new Fact("Length", Metres(axis.EndStation - axis.StartStation)),
                    new Fact("Elements", read.ElementRows.Count.ToString(CultureInfo.InvariantCulture))
                }, card: true, note: "Select a row or a line in Plan to inspect an element."));
            }
            else
                sections.Add(Status(read, null));
            if (read.Start != null)
            {
                var start = read.Start;
                var coordinates = new List<Fact> {
                    Field("Alignment start E", Metres(start.Point.E)),
                    Field("Alignment start N", Metres(start.Point.N)),
                    Field("Alignment start azimuth", Angle(TableFrame.Default.AzimuthFromHeading(start.Heading)))
                };
                if (axis == null)
                    coordinates.Insert(0, Field("Alignment start station", StationDisplay.FormatStation(start.Station)));
                sections.Add(new FactSection("Start point", coordinates));
            }
            return new FactsBody("Alignment overview", sections);
        }

        private static FactSection Status(ProjectRead read, Issue issue)
        {
            if (issue?.Severity != IssueSeverity.Error)
                issue = read.Issues.FirstOrDefault(i => i.Severity == IssueSeverity.Error);
            return new FactSection(null, new[] { new Fact("Alignment", "Not calculated") }, card: true,
                note: issue == null ? "Check the alignment inputs." : Explain(issue));
        }

        private static string Explain(Issue issue)
        {
            issue.Data.TryGetValue("setting", out string setting);
            return issue.RuleId + " · " + StationFindings.Title(issue, issue.Cells.FirstOrDefault(), setting);
        }

        private static FactsBody Element(string title, RowSnapshot row, AlignmentDetails detail, string column, Issue issue)
        {
            Fact Value(string name, string value) => new Fact(name, value, name == column);
            var facts = new List<Fact>
            {
                Value("Type", detail.Kind.ToString()),
                Value("Length", Metres(detail.Length)),
                Value("Start station", StationDisplay.FormatStation(detail.Start.Station)),
                Value("End station", StationDisplay.FormatStation(detail.End.Station))
            };
            var sections = new List<FactSection>
            {
                new FactSection(null, facts, card: true, note: issue == null ? null : Explain(issue))
            };
            if (detail.Kind != ElementKind.Straight)
            {
                var curve = new List<Fact>
                {
                    Value("Turn", row["Turn"].ToString().Trim()),
                    Value("Start radius", Radius(row["Start radius"])),
                    Value("End radius", Radius(row[detail.Kind == ElementKind.Arc ? "Start radius" : "End radius"])),
                    Value("Deflection", Angle(detail.Deflection))
                };
                if (detail.Kind == ElementKind.Arc)
                {
                    curve.Add(Value("Centre E", Metres(detail.Centre?.E)));
                    curve.Add(Value("Centre N", Metres(detail.Centre?.N)));
                }
                else curve.Add(Value("Clothoid A", Metres(detail.ClothoidA)));
                sections.Add(new FactSection("Curve", curve, note: "Positive deflection turns right."));
            }
            sections.Add(new FactSection("Coordinates", new[] {
                Value("Start E", Metres(detail.Start.Point.E)),
                Value("Start N", Metres(detail.Start.Point.N)),
                Value("Start azimuth", Angle(detail.StartAzimuth)),
                Value("End E", Metres(detail.End.Point.E)),
                Value("End N", Metres(detail.End.Point.N)),
                Value("End azimuth", Angle(detail.EndAzimuth))
            }, note: "Azimuths are clockwise from north."));
            return new FactsBody(title, sections);
        }

        private static string Radius(CellValue radius) => radius.IsBlank ? "Tangent" : Metres(radius.Number);
        private static string Metres(double? value) => value.HasValue
            ? value.Value.ToString("0.000", CultureInfo.InvariantCulture) + " m" : "Unavailable";
        private static string Angle(double value) => value.ToString("0.000000", CultureInfo.InvariantCulture) + "°";
    }
}
