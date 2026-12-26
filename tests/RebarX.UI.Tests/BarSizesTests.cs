using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// Settings' Bar sizes column, the project's bar list (#1301, part a): the list a new project starts with, the reading
    /// (<see cref="PileInput.BarSizes"/>) and the cell's own check (V-01, <see cref="RebarXTables.CheckBarSizes"/>) as the
    /// platform runs it in a read. Pure: the cells go through the platform's own reader, as a press reads them, and no window
    /// opens. The in-cell lists are part c's, the window's.
    /// </summary>
    public class BarSizesTests
    {
        /// <summary>The column's header, as the owner's study names it (docs/rebarx/pages/2026-12-21-data-entry).</summary>
        private const string Header = "Bar sizes";

        /// <summary>BS 4449's preferred sizes, mm: the list a new project starts with.</summary>
        private static readonly double[] Default = { 8, 10, 12, 16, 20, 25, 32, 40 };

        [Fact]
        public void BarSizes_DefaultList()
        {
            // A blank cell, and no snapshot at all.
            Assert.Equal(Default, PileInput.BarSizes(SettingsWith(null)));
            Assert.Equal(Default, PileInput.BarSizes(null));
            Assert.Equal(CellValue.FromText(RebarXTables.DefaultBarSizes), RebarXTables.StartingSettingsRow()[Header]);
        }

        /// <summary>
        /// No Settings row, an error the platform reports, and a workbook made before the column, whose cells read as empty: the
        /// default list each, and the reading says nothing of its own.
        /// </summary>
        [Fact]
        public void BarSizes_WithoutARowAnErrorCellOrTheColumn_IsTheDefaultList()
        {
            Assert.Equal(Default, PileInput.BarSizes(Sheet.Read(RebarXTables.Settings)));

            TableSnapshot error = SettingsWith(Sheet.Error(2042));
            Assert.Equal(Default, PileInput.BarSizes(error));
            Assert.Equal(TableRuleIds.ErrorValue, Assert.Single(error.Problems).RuleId);

            // The headers lack the column, as a Settings table made before it holds them.
            object[] headers = RebarXTables.Settings.Columns.Select(c => (object)c.Header)
                                           .Where(h => !Equals(h, RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.BarSizes))).ToArray();
            TableSnapshot before = Sheet.ReadUnder(RebarXTables.Settings, headers, Example.SettingsRow());
            Assert.Equal(Default, PileInput.BarSizes(before));
            Assert.Equal(TableRuleIds.MissingOptionalHeader, Assert.Single(before.Problems).RuleId);
        }

        [Theory]
        [InlineData("16,12 , 25", "16, 12, 25")]     // the order typed, each entry trimmed
        [InlineData("12, 12, 16", "12, 16")]         // a size repeated is kept once, at its first place
        public void BarSizes_Typed_ReadsInOrder(string typed, string expected)
        {
            Assert.Equal(expected, Show(PileInput.BarSizes(SettingsWith(typed))));
        }

        [Fact]
        public void BarSizes_OneNumber_IsAListOfOne()
        {
            TableSnapshot settings = SettingsWith(20);

            Assert.Equal(new[] { 20.0 }, PileInput.BarSizes(settings));
            Assert.Empty(settings.Problems);
        }

        /// <summary>
        /// An entry that is no bar size, one case each: the first entry refused is named, in V-01's words, and a number cell
        /// that is no whole number is refused as an entry is.
        /// </summary>
        [Theory]
        [InlineData("8, 10x", "10x")]      // letters after the digits
        [InlineData("8, 12.5", "12.5")]    // a point
        [InlineData("8, 2 5", "2 5")]      // a space inside: digits alone or refused, not read as 25 or 45
        [InlineData("8, 4.", "4.")]        // a point whose digits alone would fall in range
        [InlineData("8, 3", "3")]          // under the core's smallest bar
        [InlineData("8, 61", "61")]        // over the core's largest bar
        [InlineData("8,,10", "")]          // an empty entry: two commas with nothing between
        [InlineData("-8", "-8")]           // a sign
        [InlineData(12.5, "12.5")]         // a number cell that is no whole number
        public void BarSizes_BadValue_IsV01(object typed, string refused)
        {
            TableSnapshot settings = SettingsWith(typed);

            TableProblem problem = Assert.Single(settings.Problems);
            Assert.Equal(Header, problem.Header);
            Assert.Equal(PileRules.ValueImpossible, problem.RuleId);
            Assert.Equal("Bar sizes holds \"" + refused + "\", which is not a whole number of millimetres from 4 to 60.", problem.Message);
        }

        [Fact]
        public void BarSizes_Bounds_Accepted()
        {
            TableSnapshot settings = SettingsWith("4, 60");

            Assert.Equal(new[] { 4.0, 60.0 }, PileInput.BarSizes(settings));
            Assert.Empty(settings.Problems);
        }

        [Fact]
        public void BarSizes_BadEntry_ReadsTheRest()
        {
            TableSnapshot settings = SettingsWith("8, x, 16");

            // The reading keeps what the check accepts, and the check, not the reading, tells the user of the rest.
            Assert.Equal(new[] { 8.0, 16.0 }, PileInput.BarSizes(settings));
            Assert.Equal(PileRules.ValueImpossible, Assert.Single(settings.Problems).RuleId);
        }

        [Fact]
        public void BarSizes_InDesignAndCode_AfterBarShapeReference()
        {
            // The study's order (docs/rebarx/pages/2026-12-21-data-entry/build.py): the bar shapes' reference, then the sizes;
            // since #1556 the reference keeps its box beside it (the owner's «فى settings بجانب الكود», -7964274316).
            IReadOnlyList<RecordRow> design = RebarXSettings.Sections.Single(s => s.Title == RebarXSettings.DesignTitle).Rows;
            int reference = design.ToList().FindIndex(r => r.Header == RebarXTables.HeaderOf(PileTables.Settings, PileTables.BarShapeReference));

            Assert.True(reference >= 0, "Design and code holds no Bar shape reference row.");
            Assert.Equal(RebarXTables.HeaderOf(PileTables.Settings, PileTables.RoundAsCode), design[reference + 1].Header);
            Assert.Equal(RebarXTables.HeaderOf(PileTables.Settings, PileTables.DetailingReference), design[reference + 2].Header);     // #1522
            Assert.Equal(Header, design[reference + 3].Header);
        }

        /// <summary>
        /// The example's Settings read with the Bar sizes cell holding <paramref name="cell"/>. Every other cell is as the
        /// example types it, so a problem the read holds is the Bar sizes cell's own.
        /// </summary>
        private static TableSnapshot SettingsWith(object cell)
        {
            object[] row = new object[RebarXTables.Settings.Columns.Count];
            Array.Copy(Example.SettingsRow(), row, Example.SettingsRow().Length);
            row[RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(RebarXTables.BarSizes)] = cell;
            return Example.Settings(Sheet.Row(row));
        }

        /// <summary>A list of sizes as its cell holds them: whole numbers without a point, separated by commas.</summary>
        private static string Show(IReadOnlyList<double> sizes)
            => string.Join(", ", sizes.Select(size => size.ToString(CultureInfo.InvariantCulture)));
    }
}
