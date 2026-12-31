using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    /// <summary>The five settings represented in the pile head elevation. The unit is part of the projection row.</summary>
    internal static class RebarXHead
    {
        internal static readonly IReadOnlyList<string> Columns = Array.AsReadOnly(new[]
        {
            PileTables.Projection, PileTables.Embedment, PileTables.TransverseBelowHead,
            PileTables.SpiralIntoCap, PileTables.SpiralIntoCapLength
        });

        private static readonly Lazy<RecordHead> Guide = new Lazy<RecordHead>(Create);

        // Compact labels for the settings list. The workbook, edit addresses and Help cards keep their names.
        internal static string DisplayName(string header)
        {
            switch (header)
            {
                case "Spiral and rings 75 mm from head": return "First spiral and ring";
                case "Spiral into the pile cap": return "Extend spiral into cap";
                case "Spiral height in the pile cap": return "Spiral height in cap";
                default: return header;
            }
        }

        internal static RecordHead For(IReadOnlyList<RecordSetting> rows)
        {
            if (rows.Count != Columns.Count || RebarXTables.IsLeftOut(PileTables.Settings, PileTables.ProjectionUnit))
                return null;
            var units = RebarXTables.Spec(PileTables.Settings, PileTables.ProjectionUnit);
            if (units.Type != ColumnType.Choice || units.Choices.Count != 2
                || units.Choices[(int)ProjectionUnit.BarDiameters] != "d"
                || units.Choices[(int)ProjectionUnit.Millimetres] != RebarXTables.Millimetres) return null;

            for (int i = 0; i < Columns.Count; i++)
            {
                string key = Columns[i];
                if (RebarXTables.IsLeftOut(PileTables.Settings, key)) return null;
                var column = RebarXTables.Spec(PileTables.Settings, key);
                var row = rows[i].Row;
                bool projection = key == PileTables.Projection;
                if (row.Header != column.Header || row.UnitHeader != (projection ? units.Header : null)) return null;
                if (key == PileTables.TransverseBelowHead || key == PileTables.SpiralIntoCap)
                {
                    if (column.Type != ColumnType.Boolean) return null;
                }
                else if (column.Type != ColumnType.Number || column.Unit != (projection ? units.Choices[0] : RebarXTables.Millimetres))
                    return null;
            }
            return Guide.Value;
        }

        private static RecordHead Create()
        {
            const int setback = (int)PilePreferences.FirstTransverseBelowHead;
            return new RecordHead(
                headings: new[] { "Projection & embedment", "Spiral & rings" },
                hints: new[]
                {
                    "From pile cut-off to the ends of the bars.",
                    "Depth of the pile head inside the cap.",
                    $"Start at least {setback} mm below the pile cut-off.",
                    "Add a separate spiral and rings around the projecting bars.",
                    "Height above cut-off when the extension is on."
                },
                captions: new[]
                {
                    "Leave blank for development length (Ld). Enter 0 for no projection.",
                    "Measure from the cap soffit to the pile cut-off. Leave blank for no embedment.",
                    "When off, the first turn and ring can start at the pile cut-off.",
                    $"The shortest projecting bar must extend more than {setback} mm above cut-off.",
                    $"Leave blank to stop {setback} mm below the shortest projecting bar end."
                },
                labels: new[] { "Bar projection", "Embedment", "First turn and ring", "Cap reinforcement", "Spiral height" },
                units: RebarXTables.Spec(PileTables.Settings, PileTables.ProjectionUnit).Choices,
                setback: setback, cutOff: "Pile cut-off", soffit: "Cap soffit", ends: "Bar ends",
                automatic: "Ld", scope: "d is the bar diameter.",
                unitNames: new[] { "Diameters", "Millimetres" },
                exampleDiameter: 25, example: "Example with Ø{d} bars", flush: "No projection");
        }
    }
}
