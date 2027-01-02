using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using mbi.platform.editing;
using mbi.stationx.core;

namespace mbi.stationx.project
{
    /// <summary>
    /// StationX's three project tables, with no window and no Excel: one settings row for the whole project, one row
    /// for each alignment, and the horizontal elements of each alignment.
    /// </summary>
    internal static class StationXTables
    {
        /// <summary>The project's settings, one row with no key: <c>StationX_Settings</c>.</summary>
        internal static TableSchema Settings { get; } = new TableSchema(
            "Settings",
            "StationX_Settings",
            Array.Empty<string>(),
            new[]
            {
                new ColumnSpec("Project name", ColumnType.Text, required: false, keepsTyped: true),
                new ColumnSpec("Coordinate system", ColumnType.Text, required: false, keepsTyped: true),
                new ColumnSpec("Matching tolerance", ColumnType.Number, required: false, unit: "m", numberFormat: "0.000"),
            },
            new TableSheetLayout(
                "StationX Settings",
                "StationX Settings",
                "The project's settings, in one row, for all its alignments."));

        /// <summary>One row for each alignment, keyed by Name: <c>StationX_Alignments</c>.</summary>
        internal static TableSchema Alignments { get; } = new TableSchema(
            "Alignments",
            "StationX_Alignments",
            new[] { "Name" },
            new[]
            {
                new ColumnSpec("Name", ColumnType.Text, required: true, keepsTyped: true),
                new ColumnSpec("Start station", ColumnType.Number, required: true, unit: "m", numberFormat: "0.000"),
                new ColumnSpec("Start E", ColumnType.Number, required: true, unit: "m", numberFormat: "0.000"),
                new ColumnSpec("Start N", ColumnType.Number, required: true, unit: "m", numberFormat: "0.000"),
                new ColumnSpec("Start azimuth", ColumnType.Number, required: true, unit: "\u00B0", numberFormat: "0.000000"),
            },
            new TableSheetLayout(
                "StationX Alignments",
                "StationX Alignments",
                "One row for each alignment, such as the main road or a ramp, and where it starts. Lengths in metres; the azimuth in decimal degrees, clockwise from north."));

        /// <summary>The horizontal elements of each alignment, keyed by Alignment and No.: <c>StationX_AlignmentElements</c>.</summary>
        internal static TableSchema AlignmentElements { get; } = new TableSchema(
            "AlignmentElements",
            "StationX_AlignmentElements",
            new[] { "Alignment", "No." },
            new[]
            {
                new ColumnSpec("Alignment", ColumnType.Text, required: true, keepsTyped: true),
                new ColumnSpec("No.", ColumnType.Number, required: true, numberFormat: "0.###"),
                new ColumnSpec("Type", ColumnType.Choice, required: true, choices: Enum.GetNames(typeof(ElementKind))),
                new ColumnSpec("Length", ColumnType.Number, required: true, unit: "m", numberFormat: "0.000"),
                new ColumnSpec("Start radius", ColumnType.Number, required: false, unit: "m", numberFormat: "0.000"),
                new ColumnSpec("End radius", ColumnType.Number, required: false, unit: "m", numberFormat: "0.000"),
                new ColumnSpec("Turn", ColumnType.Choice, required: false, choices: new[] { "Left", "Right" }),
            },
            new TableSheetLayout(
                "StationX Alignment elements",
                "StationX Alignment elements",
                "The horizontal elements of each alignment, in order of No. Lengths and radii in metres; a blank radius is infinite."));

        /// <summary>The three tables, in order: <see cref="Settings"/>, <see cref="Alignments"/>, <see cref="AlignmentElements"/>.</summary>
        internal static IReadOnlyList<TableSchema> All { get; } = Array.AsReadOnly(new[] { Settings, Alignments, AlignmentElements });

        /// <summary>
        /// The one row a new project starts with: <c>Matching tolerance</c> is 0.030, and every other column is left out
        /// so it starts blank.
        /// </summary>
        internal static IReadOnlyDictionary<string, CellValue> StartingSettingsRow()
        {
            return new ReadOnlyDictionary<string, CellValue>(new Dictionary<string, CellValue>(StringComparer.Ordinal)
            {
                ["Matching tolerance"] = CellValue.FromNumber(0.030),
            });
        }
    }
}
