using System;
using System.Collections.Generic;
using System.Globalization;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    /// <summary>What the calculation takes when a Settings cell is left blank.</summary>
    internal static class RebarXSettingsBlanks
    {
        private static readonly Dictionary<string, Func<Func<string, CellValue>, RecordBlank>> ByHeader = Build();

        internal static Func<Func<string, CellValue>, RecordBlank> Of(string header) =>
            header != null && ByHeader.TryGetValue(header, out var blank) ? blank : null;

        private static string Header(string column) => RebarXTables.HeaderOf(PileTables.Settings, column);
        private static string Format(double number) => RebarXSettings.Number(number);
        private static RecordBlank Words(string words) => new RecordBlank(CellValue.Empty, words);

        private static Dictionary<string, Func<Func<string, CellValue>, RecordBlank>> Build()
        {
            var blanks = new Dictionary<string, Func<Func<string, CellValue>, RecordBlank>>(StringComparer.Ordinal);
            void Add(string column, RecordBlank blank)
            {
                if (!RebarXTables.IsLeftOut(PileTables.Settings, column))
                    blanks.Add(Header(column), _ => blank);
            }
            void Number(string column, double value, string words = null) =>
                Add(column, new RecordBlank(CellValue.FromNumber(value), words));

            foreach (var choice in RebarXTables.BlankChoices(PileTables.Settings))
                blanks.Add(choice.Key, _ => new RecordBlank(choice.Value));

            Add(PileTables.ConcreteGrade, Words(Format(LapGrades.DefaultConcrete) + " MPa"));
            Add(PileTables.SteelGrade, Words(Format(LapGrades.DefaultSteel) + " MPa"));
            Add(RebarXTables.BarSizes, new RecordBlank(CellValue.FromText(RebarXTables.DefaultBarSizes)));
            Add(PileTables.MaxAggregateSize, Words("Keep minimum spacing"));
            Add(PileTables.Cover, Words("By pile type"));
            Number(RebarXTables.TitleColumnWidth, RebarXSheets.DefaultSize.DefaultTitleColumnWidth);
            Number(PileTables.BottomCover, PilePreferences.DefaultBottomCover);
            Number(PileTables.MinClearSpacing, PilePreferences.DefaultMinClearSpacing);
            Number(PileTables.StockLength, PilePreferences.DefaultStockLength);
            blanks.Add(Header(PileTables.LapLongitudinal), row => Lap(row, BarRole.Longitudinal));
            blanks.Add(Header(PileTables.LapSpiral), row => Lap(row, BarRole.Spiral));
            blanks.Add(Header(PileTables.LapRing), row => Lap(row, BarRole.Ring));
            Add(PileTables.Projection, Words("Development length (Ld)"));
            // DefaultEmbedment starts a new project. Clearing the cell leaves no embedment.
            Number(PileTables.Embedment, 0);
            Add(PileTables.SpiralIntoCapLength, Words(Format(PilePreferences.FirstTransverseBelowHead) + " mm below bar ends"));
            Add(PileTables.BarsPastZoneChangeLength, Words("No typed length"));
            blanks.Add(Header(PileTables.MaxLiftedCageLength), LiftLimit);
            Number(PileTables.OverCasting, PileLevels.DefaultOverCasting);
            Number(PileTables.PositionTolerance, PilePreferences.DefaultPositionTolerance);
            Number(PileTables.VerticalityTolerance, PilePreferences.DefaultVerticalityTolerance,
                   "1:" + Format(PilePreferences.DefaultVerticalityTolerance));
            Number(PileTables.CslTubeDiameter, CslTubes.DefaultTubeDiameter);
            Number(PileTables.CslAboveCutOff, CslTubes.DefaultAboveCutOff);
            Number(PileTables.SpacerFewest, Spacers.DefaultFewestPerLevel);
            Number(PileTables.SpacerSpacing, Spacers.DefaultLevelSpacing);
            return blanks;
        }

        private static RecordBlank LiftLimit(Func<string, CellValue> row)
        {
            string header = Header(PileTables.StockLength);
            CellValue stock = row(header);
            if (stock.Kind != CellKind.Number) return Words(header);
            double used = UsedStock(stock.Number, row(Header(PileTables.RoundAsCode)));
            return new RecordBlank(CellValue.FromNumber(used), header + " \u00b7 " + Format(used) + " mm");
        }

        // V-01 replaces a stock length it cannot use, so the core says which one the limit follows, not the cell.
        private static double UsedStock(double typed, CellValue roundAsCode)
        {
            bool code = roundAsCode.Kind == CellKind.Boolean ? roundAsCode.Boolean : PilePreferences.DefaultRoundAsCode;
            var preferences = new PilePreferences(typed, double.NaN, double.NaN, double.NaN,
                                                  PilePreferences.DefaultMinClearSpacing, roundAsCode: code);
            return PileSchedule.Build(new PileProject(preferences, null, null, null, null, null)).Preferences.CageLimit;
        }

        private static RecordBlank Lap(Func<string, CellValue> row, BarRole role)
        {
            var grades = new LapGrades(PileInput.Text(row(Header(PileTables.SteelGrade))),
                                       PileInput.Text(row(Header(PileTables.ConcreteGrade))));
            string Diameters(double bar) => grades.LapInBars(role, bar).ToString("0.##", CultureInfo.InvariantCulture) + "d";
            const double from = PilePreferences.LargeBarFrom;
            string small = Diameters(from - 1);
            if (role == BarRole.Ring) return Words(small);
            string large = Diameters(from);
            return Words(small == large ? small : small + " to " + Format(from - 1) + " mm, " + large + " from " + Format(from) + " mm");
        }
    }
}
