using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbi.platform.window;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>The table editor's parts (W-S7, #147): a column's tip within Excel's limits, a derived column, a fallback and a row.</summary>
    public class TableEditorPartsTests
    {
        [Fact]
        public void A_tip_keeps_Excel_s_input_message_limits()
        {
            var tip = new ColumnTip(new string('t', 32), new string('w', 255));
            Assert.Equal(32, tip.Title.Length);
            Assert.Equal(255, tip.Text.Length);

            Assert.Throws<ArgumentException>(() => new ColumnTip(new string('t', 33), "words"));
            Assert.Throws<ArgumentException>(() => new ColumnTip("Title", new string('w', 256)));
            Assert.Throws<ArgumentException>(() => new ColumnTip(" ", "words"));
            Assert.Throws<ArgumentException>(() => new ColumnTip("Title", " "));
        }

        [Fact]
        public void A_derived_column_trims_its_header_and_needs_its_values()
        {
            var derived = new DerivedColumn(" From ", "Length", rows => new CellValue[rows.Count], "0.00");
            Assert.Equal("From", derived.Header);
            Assert.Equal("Length", derived.After);
            Assert.Equal("0.00", derived.NumberFormat);

            Assert.Throws<ArgumentException>(() => new DerivedColumn(" ", "Length", rows => new CellValue[0]));
            Assert.Throws<ArgumentException>(() => new DerivedColumn("From", " ", rows => new CellValue[0]));
            Assert.Throws<ArgumentNullException>(() => new DerivedColumn("From", "Length", null));
        }

        [Fact]
        public void A_fallback_names_its_column_and_says_its_words()
        {
            Assert.Throws<ArgumentException>(() => new BlankFallback(" ", r => CellValue.Empty, "From Preferences"));
            Assert.Throws<ArgumentException>(() => new BlankFallback("Cover", r => CellValue.Empty, " "));
            Assert.Throws<ArgumentNullException>(() => new BlankFallback("Cover", null, "From Preferences"));
        }

        [Fact]
        public void A_row_finds_a_value_by_its_header_trimmed_and_ignoring_case()
        {
            var values = new Dictionary<string, CellValue>(StringComparer.OrdinalIgnoreCase) { ["Easting"] = CellValue.FromNumber(512343.85) };
            var row = new TableEditorRow("A-02", 6, values);

            Assert.Equal(CellValue.FromNumber(512343.85), row[" easting "]);
            Assert.Equal(CellValue.Empty, row["Northing"]);
            Assert.Equal("A-02", row.Key);
            Assert.Equal(6, row.SheetRow);
            Assert.Throws<ArgumentNullException>(() => row[null]);
        }
    }
}
