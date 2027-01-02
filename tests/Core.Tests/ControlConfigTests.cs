using System;
using System.Linq;
using mbiXaddin.Core.Configuration;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Validation;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// The CONTROL_CONFIG cell of a ribbon-controls row (#707): one JSON cell where #939 had three fixed
    /// columns. A Codes Library menu reads its Source from it. An empty cell is nothing, a typo is reported
    /// and never fatal, and a broken cell reads as empty.
    /// </summary>
    public class ControlConfigTests
    {
        private const string Cell = "CONTROL_CONFIG";

        /// <summary>A Codes Library menu's row, with the given cell.</summary>
        private static RibbonControlEntity Row(string cell) => new RibbonControlEntity
        {
            ITEM_KEY = "btn_Eurocode",
            ACTION_CLASS = "Library",
            ACTION_TAG = "T_CODE_LIBRARY|EC",
            CONTROL_CONFIG_RAW = cell
        };

        /// <summary>
        /// The findings Validate() reports against the cell. ConfigValidator names the whole cell when the
        /// JSON does not parse ("CONTROL_CONFIG") and the key when one is unknown ("CONTROL_CONFIG.Sorce").
        /// </summary>
        private static ValidationResult[] CellFindings(RibbonControlEntity row) =>
            row.Validate()
               .Where(r => r.FieldName == Cell || r.FieldName.StartsWith(Cell + ".", StringComparison.Ordinal))
               .ToArray();

        [Fact]
        public void Source_is_read_from_the_cell()
        {
            var row = Row("{\"Source\":\"European Committee for Standardization (CEN)\"}");

            Assert.Equal("European Committee for Standardization (CEN)", row.CONTROL_CONFIG.Source);
            Assert.Empty(CellFindings(row));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void An_empty_cell_gives_an_empty_config(string cell)
        {
            var row = Row(cell);

            // Most rows fill nothing: the cell must still give a bag every reader can use.
            Assert.NotNull(row.CONTROL_CONFIG);
            Assert.Null(row.CONTROL_CONFIG.Source);
            Assert.Null(row.CONTROL_CONFIG.ItemIcon);
            Assert.Null(row.CONTROL_CONFIG.AllIcon);
            Assert.Empty(CellFindings(row));
        }

        // ── An export tree's item images (#1480) ──

        [Fact]
        public void ItemIcon_and_AllIcon_are_read_from_the_cell()
        {
            var row = Row("{\"ItemIcon\":\"TableExcelSpreadsheetInsert\",\"AllIcon\":\"MicrosoftExcel\"}");

            Assert.Equal("TableExcelSpreadsheetInsert", row.CONTROL_CONFIG.ItemIcon);
            Assert.Equal("MicrosoftExcel", row.CONTROL_CONFIG.AllIcon);
            // No finding: the unknown-key check accepts both keys.
            Assert.Empty(CellFindings(row));
        }

        [Fact]
        public void ItemIcon_alone_leaves_AllIcon_null()
        {
            var row = Row("{\"ItemIcon\":\"Mso:TableExcelSpreadsheetInsert\"}");

            Assert.Equal("Mso:TableExcelSpreadsheetInsert", row.CONTROL_CONFIG.ItemIcon);
            Assert.Null(row.CONTROL_CONFIG.AllIcon);
            Assert.Empty(CellFindings(row));
        }

        [Fact]
        public void Icon_keys_beside_Source_all_read()
        {
            var row = Row("{\"Source\":\"CEN\",\"ItemIcon\":\"a.png\",\"AllIcon\":\"b.png\"}");

            Assert.Equal("CEN", row.CONTROL_CONFIG.Source);
            Assert.Equal("a.png", row.CONTROL_CONFIG.ItemIcon);
            Assert.Equal("b.png", row.CONTROL_CONFIG.AllIcon);
            Assert.Empty(CellFindings(row));
        }

        [Theory]
        [InlineData(true, "MicrosoftExcel")]
        [InlineData(false, "TableExcelSpreadsheetInsert")]
        public void ExportTreeImage_gives_AllIcon_to_an_export_all_item_and_ItemIcon_to_a_value(bool exportsAll, string expected)
        {
            var row = Row("{\"ItemIcon\":\"TableExcelSpreadsheetInsert\",\"AllIcon\":\"MicrosoftExcel\"}");

            Assert.Equal(expected, row.CONTROL_CONFIG.ExportTreeImage(exportsAll));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("{\"ItemIcon\":\"\",\"AllIcon\":\"   \"}")]
        public void ExportTreeImage_is_null_when_the_key_is_empty(string cell)
        {
            var config = Row(cell).CONTROL_CONFIG;

            // No image, as before #1480: the builder skips IconRef.Apply.
            Assert.Null(config.ExportTreeImage(exportsAll: true));
            Assert.Null(config.ExportTreeImage(exportsAll: false));
        }

        [Fact]
        public void ExportTreeImage_trims_the_value()
        {
            var config = Row("{\"ItemIcon\":\"  Mso:Folder \"}").CONTROL_CONFIG;

            Assert.Equal("Mso:Folder", config.ExportTreeImage(exportsAll: false));
        }

        [Fact]
        public void A_misspelt_icon_key_is_reported()
        {
            var row = Row("{\"ItemIcons\":\"x\"}");

            Assert.Null(row.CONTROL_CONFIG.ItemIcon);

            var finding = Assert.Single(CellFindings(row));
            Assert.Equal(ConfigValidator.CodeUnknownKey, finding.ErrorCode);
            Assert.Equal(Cell + ".ItemIcons", finding.FieldName);
        }

        [Fact]
        public void An_unknown_key_is_reported_not_fatal()
        {
            var row = Row("{\"Sorce\":\"CEN\"}");

            // Reading the bag throws nothing (a throw would fail this test) and guesses nothing.
            Assert.Null(row.CONTROL_CONFIG.Source);

            var finding = Assert.Single(CellFindings(row));
            Assert.Equal(ConfigValidator.CodeUnknownKey, finding.ErrorCode);
            Assert.Equal(Cell + ".Sorce", finding.FieldName);
        }

        [Fact]
        public void A_known_key_beside_an_unknown_one_still_reads()
        {
            var row = Row("{\"Source\":\"CEN\",\"Extra\":1}");

            Assert.Equal("CEN", row.CONTROL_CONFIG.Source);

            var finding = Assert.Single(CellFindings(row));
            Assert.Equal(ConfigValidator.CodeUnknownKey, finding.ErrorCode);
            Assert.Equal(Cell + ".Extra", finding.FieldName);
        }

        [Fact]
        public void Broken_json_is_reported_and_reads_as_empty()
        {
            var row = Row("{\"Source\":");

            // Reading the bag throws nothing (a throw would fail this test).
            ControlConfig config = row.CONTROL_CONFIG;

            Assert.NotNull(config);
            Assert.Null(config.Source);

            var finding = Assert.Single(CellFindings(row));
            Assert.Equal(ConfigValidator.CodeInvalidJson, finding.ErrorCode);
            Assert.Equal(Cell, finding.FieldName);
        }

        // ── A split button's views (#973) ──

        [Fact]
        public void Views_are_read_in_order()
        {
            var row = Row("{\"Views\":[\"V_B\",\"V_A\"]}");

            Assert.Equal(new[] { "V_B", "V_A" }, row.CONTROL_CONFIG.Views);
            Assert.Empty(CellFindings(row));
        }

        [Fact]
        public void No_Views_key_reads_as_null()
        {
            var row = Row("{\"Source\":\"CEN\"}");

            Assert.Null(row.CONTROL_CONFIG.Views);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        public void An_empty_cell_names_no_views_and_means_every_view(string cell)
            => Assert.Null(Row(cell).SplitViewNames());

        [Theory]
        [InlineData("{\"Views\":\"V_G95\"}")]
        [InlineData("{\"View\":[\"V_G95\"]}")]
        [InlineData("{\"Views\":[\"V_G95\"}")]
        [InlineData("{\"Views\":[\" \"]}")]
        [InlineData("{\"Views\":[]}")]
        public void A_filled_cell_without_a_readable_name_never_means_every_view(string cell)
        {
            var names = Row(cell).SplitViewNames();

            Assert.NotNull(names);
            Assert.DoesNotContain(names, n => !string.IsNullOrWhiteSpace(n));
        }

        [Fact]
        public void The_named_views_reach_the_split_button_in_order()
            => Assert.Equal(new[] { "V_B", "V_A" }, Row("{\"Views\":[\"V_B\",\"V_A\"]}").SplitViewNames());
    }
}
