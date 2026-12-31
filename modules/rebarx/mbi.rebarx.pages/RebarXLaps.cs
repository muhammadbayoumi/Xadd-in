using System;
using System.Collections.Generic;
using System.Globalization;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    /// <summary>Illustrations for the four settings and the fixed lap minimum, in record order.</summary>
    internal static class RebarXLaps
    {
        internal static readonly IReadOnlyList<string> Columns = Array.AsReadOnly(new[]
        {
            PileTables.LapLongitudinal, PileTables.LapSpiral, PileTables.LapRing, PileTables.BundleLapStagger
        });

        private static readonly Lazy<RecordLaps> Guide = new Lazy<RecordLaps>(Create);

        internal static RecordLaps For(IReadOnlyList<RecordSetting> rows)
        {
            if (rows.Count != Columns.Count + 1) return null;
            for (int i = 0; i < Columns.Count; i++)
            {
                if (RebarXTables.IsLeftOut(PileTables.Settings, Columns[i])) return null;
                var spec = RebarXTables.Spec(PileTables.Settings, Columns[i]);
                if (rows[i].Row.Header != spec.Header || rows[i].Row.UnitHeader != null) return null;
                if (Columns[i] == PileTables.BundleLapStagger)
                {
                    if (spec.Type != ColumnType.Choice || spec.Choices.Count != 2) return null;
                }
                else if (spec.Type != ColumnType.Number || spec.Unit != "d") return null;
            }
            var minimum = rows[Columns.Count].Row;
            return minimum.IsFixed && minimum.Label == RebarXSettings.MinimumLapLabel
                && minimum.FixedValue == RebarXSettings.MinimumLapValue && minimum.FixedUnit == RebarXSettings.MinimumLapUnit
                ? Guide.Value : null;
        }

        // Use exactly the material cells the record shows, including edits that are waiting to be saved.
        internal static LapGrades Grades(Func<string, CellValue> values) => new LapGrades(
            PileInput.Text(values(RebarXTables.HeaderOf(PileTables.Settings, PileTables.SteelGrade))),
            PileInput.Text(values(RebarXTables.HeaderOf(PileTables.Settings, PileTables.ConcreteGrade))));

        internal static string Materials(LapGrades grades, NumberFormatInfo numbers) =>
            string.Format(numbers, "Concrete {0:0.##} MPa · Steel {1:0} MPa", grades.Concrete, grades.Steel);

        // These are the blank multipliers, before any diameter-specific minimum or bundle adjustment.
        internal static (double Small, double Large) Range(LapGrades grades, BarRole role)
        {
            const double from = PilePreferences.LargeBarFrom;
            double small = grades.LapInBars(role, from - 1);
            return (small, role == BarRole.Ring ? small : grades.LapInBars(role, from));
        }

        private static RecordLapDefaults Defaults(Func<string, CellValue> values, NumberFormatInfo numbers)
        {
            var grades = Grades(values);
            var bars = Range(grades, BarRole.Longitudinal);
            var spiral = Range(grades, BarRole.Spiral);
            var ring = Range(grades, BarRole.Ring);
            // Keep the ordinary rows for strengths so small that a multiplier would overflow the guide.
            bool Fits(double value) => value > 0 && value <= int.MaxValue && value == Math.Truncate(value);
            if (!Fits(bars.Small) || !Fits(bars.Large) || !Fits(spiral.Small) || !Fits(spiral.Large) || !Fits(ring.Small))
                return null;
            return new RecordLapDefaults(Materials(grades, numbers), ((int)bars.Small, (int)bars.Large),
                ((int)spiral.Small, (int)spiral.Large), (int)ring.Small);
        }

        private static RecordLaps Create()
        {
            const int threshold = (int)PilePreferences.LargeBarFrom;
            var stagger = RebarXTables.Spec(PileTables.Settings, PileTables.BundleLapStagger).Choices;
            return new RecordLaps(
                headings: new[] { "Lap lengths", "Bundled bars" },
                hints: new[]
                {
                    "Overlap between longitudinal bars.",
                    "Overlap measured along the spiral.",
                    "Overlap at the ends of a lapped ring.",
                    "Distance between the starts of adjacent laps.",
                    "Applies to longitudinal bars and spirals only."
                },
                scope: "d is the bar diameter.",
                threshold: threshold, below: $"Under {threshold} mm", from: $"From {threshold} mm",
                stagger: new[] { stagger[(int)BundleLapStagger.OnePointThreeLaps], stagger[(int)BundleLapStagger.OneLap] },
                labels: new[] { "Longitudinal bars", "Spiral", "Lapped ring", "Bundled bars", "Minimum lap" },
                captions: new[]
                {
                    "Leave blank to use the material grades and bar diameter.",
                    $"Automatic spiral laps are at least {PilePreferences.LeastLapSpiral:0}d.",
                    "A welded ring uses its weld length instead.",
                    $"Three-bar bundles add {(PilePreferences.BundleOfThreeLap - 1) * 100:0}% to automatic longitudinal laps only.",
                    "Automatic laps are raised to the minimum. Shorter typed laps are rejected."
                },
                mark: RebarXCover.DetailMark(0), lap: "Lap length", offset: "Stagger", defaults: Defaults);
        }
    }
}
