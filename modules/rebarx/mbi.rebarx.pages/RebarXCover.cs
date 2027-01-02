using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    /// <summary>The four settings represented by the cover drawings, in the order used by the guide.</summary>
    internal static class RebarXCover
    {
        internal static readonly IReadOnlyList<string> Columns = Array.AsReadOnly(new[]
        {
            PileTables.Cover, PileTables.BottomCover, PileTables.MinClearSpacing, PileTables.LapClearSpacing
        });

        private static readonly Lazy<RecordCover> Example = new Lazy<RecordCover>(Create);

        // A build with fewer settings still gets the ordinary rows. Match workbook headers, never their display names.
        internal static RecordCover For(IReadOnlyList<RecordSetting> rows)
        {
            if (rows.Count != Columns.Count) return null;
            for (int i = 0; i < Columns.Count; i++)
            {
                if (RebarXTables.IsLeftOut(PileTables.Settings, Columns[i])) return null;
                var spec = RebarXTables.Spec(PileTables.Settings, Columns[i]);
                if (rows[i].Row.Header != spec.Header || rows[i].Row.UnitHeader != null) return null;
                if (Columns[i] == PileTables.LapClearSpacing)
                {
                    if (spec.Type != ColumnType.Choice || spec.Choices.Count != 2) return null;
                }
                else if (spec.Type != ColumnType.Number || spec.Unit != RebarXTables.Millimetres) return null;
            }
            return Example.Value;
        }

        // Each drawing starts a fresh series. The overview is not a detail.
        internal static string DetailMark(int index) => "MBI"[index].ToString();

        private static RecordCover Create()
        {
            // Case 16, section C-C. Dimensions in millimetres, before paper scaling.
            const int count = 13, longitudinal = 32, spiral = 12, ring = 20;
            string mark = DetailMark(0);
            var laps = RebarXTables.Spec(PileTables.Settings, PileTables.LapClearSpacing).Choices;
            return new RecordCover(
                headings: new[] { "Concrete cover", "Bar spacing" },
                definitions: new[]
                {
                    "Distance from the pile face to the outermost reinforcement.",
                    "Minimum gap between the cage bottom and the pile toe."
                },
                hints: new[]
                {
                    "Leave blank to set by pile type.",
                    "Leave blank to use {default}.",
                    "The smallest gap between adjacent bars or bundles.",
                    "How to count bars where they overlap."
                },
                individual: "Each pile type needs a value.",
                scope: "Pile types can override both values.",
                bottomDefault: (int)PilePreferences.DefaultBottomCover,
                bottom: new RecordCoverBottom("Detail " + mark + " · Bottom cover", "Cage end", "Pile toe",
                    "This value is outside the example elevation."),
                side: new RecordCoverSide(diameter: 1000, count: count, longitudinal: longitudinal,
                    spiral: spiral, ring: ring, ringInset: 56, mark: mark, title: "Detail " + mark + " · Side cover",
                    face: "Pile face", outer: "Spiral",
                    steel: new[] { $"{count} H{longitudinal} bars", $"H{spiral} spiral", $"H{ring} ring" },
                    variable: "The position of the spiral depends on the pile type.",
                    contact: "At zero cover, the spiral touches the pile face.",
                    outside: "This value cannot be shown on the 1,000 mm example section."),
                captions: new[]
                {
                    "Measure from the pile face to the outer edge of the spiral.",
                    "The actual gap can be larger than the specified minimum.",
                    "Measure the clear gap between the nearest edges.",
                    "Count each overlapping pair as one group and check the gap between groups.",
                    "Check the gap as if all four bars were evenly spaced around the cage."
                },
                labels: new[] { "Pile cross-section", "Pile toe", "Between bars", "Between bundles",
                    laps[(int)LapClearSpacing.PairAsOneBar], laps[(int)LapClearSpacing.EachBarAlone] },
                toe: CoverToe.Paths);
        }
    }
}
