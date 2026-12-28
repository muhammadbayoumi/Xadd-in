using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The title block's legal owner (#1557, the owner's answer D, -7971087046): one of the parties' roles, chosen in Settings,
    /// the contractor when blank. Built hidden: no table and no section holds it until the choice is enabled (#1557 part c).
    /// Pure: the cells go through the platform's own reader, as a press reads them, and no window opens.
    /// </summary>
    public class LegalOwnerTests
    {
        private const string Header = "Legal owner";

        [Fact]
        public void Its_column_offers_the_parties_own_roles_and_starts_at_the_contractor()
        {
            ColumnSpec column = RebarXTables.LegalOwnerSpec;

            Assert.Equal((Header, ColumnType.Choice, false), (column.Header, column.Type, column.Required));
            Assert.Equal(new[] { "Contractor", "Contractor's designer", "Owner's consultant", "Owner's designer", "PMO", "Owner" }, column.Choices);
            // The same words the Parties table's Role offers, so a user matches one against the other.
            Assert.Equal(RebarXTables.Parties.FindColumn("Role").Choices, column.Choices);
            Assert.Equal(CellValue.FromText("Contractor"), RebarXTables.LegalOwnerStart);
        }

        [Fact]
        public void A_blank_cell_is_the_contractor()
        {
            TableSnapshot settings = SettingsWith(null);

            Assert.Equal(PartyRole.Contractor, PileInput.LegalOwnerOf(settings.Rows[0][Header]));
            Assert.Empty(settings.Problems);
        }

        [Theory]
        [InlineData("Contractor", PartyRole.Contractor)]
        [InlineData("Contractor's designer", PartyRole.ContractorDesigner)]
        [InlineData("Owner's consultant", PartyRole.OwnerConsultant)]
        [InlineData("Owner's designer", PartyRole.OwnerDesigner)]
        [InlineData("PMO", PartyRole.Pmo)]
        [InlineData("Owner", PartyRole.Owner)]
        [InlineData(" owner ", PartyRole.Owner)]      // trimmed, ignoring case, as every option is read
        public void Each_role_is_that_role(string typed, PartyRole expected)
        {
            TableSnapshot settings = SettingsWith(typed);

            Assert.Equal(expected, PileInput.LegalOwnerOf(settings.Rows[0][Header]));
            Assert.Empty(settings.Problems);
        }

        /// <summary>A party that is none of the six is never read as the contractor, and the platform names the cell.</summary>
        [Fact]
        public void A_party_that_is_none_of_the_six_is_nobody()
        {
            TableSnapshot settings = SettingsWith("Client");

            Assert.Null(PileInput.LegalOwnerOf(settings.Rows[0][Header]));
            Assert.Equal(Header, Assert.Single(settings.Problems).Header);
        }

        /// <summary>A workbook made before the column: the contractor, and nothing said.</summary>
        [Fact]
        public void A_workbook_without_the_column_reads_the_contractor()
        {
            PileInput input = PileInput.Read(Example.Workbook());

            Assert.Equal(PartyRole.Contractor, input.LegalOwner);
            Assert.Empty(input.Tables[PileTables.Settings].Problems);
        }

        /// <summary>
        /// A chosen role with no row in Parties stays the chosen one, and the read says nothing: the sheet prints no name, as a
        /// party block with no party does.
        /// </summary>
        [Fact]
        public void A_role_with_no_party_is_kept_and_says_nothing()
        {
            PileInput input = PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.Parties, Sheet.Row("Owner", "The owner"))));

            Assert.Equal(PartyRole.Contractor, input.LegalOwner);
            Assert.Equal("", input.LegalOwnerName);
            Assert.DoesNotContain(input.Parties, p => p.Role == input.LegalOwner);
            Assert.DoesNotContain(input.Tables.Values, t => t.Problems.Count > 0);
        }

        /// <summary>The first matching party supplies the legal owner.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void FirstContractor(bool duplicate)
        {
            var rows = new List<object[]> { Sheet.Row("Owner", "Client"), Sheet.Row("Contractor", "First") };
            if (duplicate) rows.Add(Sheet.Row("Contractor", "Second"));
            Assert.Equal("First", PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.Parties, rows.ToArray()))).LegalOwnerName);
        }

        /// <summary>Hidden until part c of #1557: no column, so no new workbook gets one and no older one is warned; and no row.</summary>
        [Fact]
        public void It_is_hidden_in_settings()
        {
            Assert.Equal(Header, RebarXSettings.LegalOwnerRow.Header);
            Assert.Null(RebarXTables.Settings.FindColumn(Header));
            Assert.DoesNotContain(Header, RebarXTables.StartingSettingsRow().Keys);
            Assert.DoesNotContain(RebarXSettings.Sections.SelectMany(s => s.Rows), r => r.Header == Header);
            Assert.DoesNotContain(Header, RebarXTables.Settings.Layout.Description, StringComparison.OrdinalIgnoreCase);
        }

        // Settings as part c makes it, the column last, with the example's row and the cell given.
        private static TableSnapshot SettingsWith(object cell)
        {
            TableSchema now = RebarXTables.Settings;
            var schema = new TableSchema(now.TableId, now.DefaultName, now.KeyHeaders,
                                         now.Columns.Where(c => c.Header != Header).Concat(new[] { RebarXTables.LegalOwnerSpec }).ToArray(), now.Layout);
            var row = new List<object>(Example.SettingsRow());
            while (row.Count < schema.Columns.Count - 1) row.Add(null);
            row.Add(cell);
            return Sheet.Read(schema, row.ToArray());
        }
    }
}
