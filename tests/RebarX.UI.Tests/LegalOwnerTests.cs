using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The title block's legal owner (#1557, the owner's answer D, -7971087046): one of the parties' roles, chosen in Settings,
    /// the contractor when blank. The workbook offers it before the new Settings page (#1948).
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
            var input = Read(SettingsWith(null));
            Assert.Equal(PartyRole.Contractor, input.LegalOwner);
            Assert.Equal("Builder", input.LegalOwnerName);
            Assert.Empty(input.Tables[PileTables.Settings].Problems);
        }

        [Theory]
        [InlineData("Contractor", PartyRole.Contractor)]
        [InlineData("Contractor's designer", PartyRole.ContractorDesigner)]
        [InlineData("Owner's consultant", PartyRole.OwnerConsultant)]
        [InlineData("Owner's designer", PartyRole.OwnerDesigner)]
        [InlineData("PMO", PartyRole.Pmo)]
        [InlineData("Owner", PartyRole.Owner)]
        [InlineData(" owner ", PartyRole.Owner)]
        public void Each_role_is_that_role(string typed, PartyRole expected)
        {
            var parties = RebarXTables.LegalOwnerSpec.Choices.Select(role => Sheet.Row(role, role + " team")).ToArray();
            var input = PileInput.Read(Example.Workbook(SettingsWith(typed), Sheet.Read(RebarXTables.Parties, parties)));
            Assert.Equal(expected, input.LegalOwner);
            Assert.Equal(typed.Trim() + " team", input.LegalOwnerName, ignoreCase: true);
            Assert.Empty(input.Tables[PileTables.Settings].Problems);
        }

        /// <summary>A bad choice warns on its cell and changes no scheduled bar.</summary>
        [Theory]
        [InlineData("Client")]
        [InlineData(2.0)]
        [InlineData(true)]
        [InlineData(-2146826246)]
        public void A_party_that_is_none_of_the_six_is_nobody(object value)
        {
            var input = Read(SettingsWith(value));
            Assert.Null(input.LegalOwner);
            Assert.Empty(input.LegalOwnerName);
            var problem = Assert.Single(input.Tables[PileTables.Settings].Problems);
            Assert.True(problem.IsWarning);
            Assert.Equal((Header, 5), (problem.Header, problem.SheetRow));
            var schedule = BbsSchedule.Of(input);
            Assert.False(schedule.IsPartial);
            Assert.Equal(BbsSchedule.Of(Read(SettingsWith(null))).Table.Rows.SelectMany(r => r),
                         schedule.Table.Rows.SelectMany(r => r));
            Assert.Single(BbsSummary.Lines(schedule), line => line.Contains("RebarX_Settings row 5, Legal owner"));
        }

        /// <summary>Only the absent header warns. The following fields and contractor still print.</summary>
        [Fact]
        public void A_workbook_without_the_column_reads_the_contractor()
        {
            var headers = RebarXTables.Settings.Columns.Select(c => c.Header).Where(h => h != Header).ToArray();
            var cells = new object[headers.Length];
            Example.SettingsRow().CopyTo(cells, 0);
            cells[Array.IndexOf(headers, "Bottom cover")] = 0;
            cells[Array.IndexOf(headers, "Drawn by")] = "Drafting team";
            var settings = Sheet.ReadUnder(RebarXTables.Settings, headers, cells);
            var input = Read(settings);
            Assert.Equal(PartyRole.Contractor, input.LegalOwner);
            Assert.Equal("Builder", input.LegalOwnerName);
            var problem = Assert.Single(settings.Problems);
            Assert.True(problem.IsWarning);
            Assert.Equal((TableRuleIds.MissingOptionalHeader, Header), (problem.RuleId, problem.Header));
            var title = Drawing.RebarXScheduleSheetTests.Title(Sheets(settings).SheetOf("P1", out _));
            Assert.Contains("Drafting team", title);
            AssertOwner(title, "Builder");
        }

        /// <summary>A missing party leaves the owner empty without a warning.</summary>
        [Fact]
        public void A_role_with_no_party_is_kept_and_says_nothing()
        {
            var input = Read(SettingsWith("PMO"));
            Assert.Equal(PartyRole.Pmo, input.LegalOwner);
            Assert.Empty(input.LegalOwnerName);
            Assert.DoesNotContain(input.Parties, p => p.Role == input.LegalOwner);
            Assert.DoesNotContain(input.Tables.Values, t => t.Problems.Count > 0);
        }

        /// <summary>A fourth cut adds the sections sheet to the example.</summary>
        [Fact]
        public void The_chosen_party_prints_under_legal_owner_on_all_three_sheets()
        {
            var sheets = Sheets(SettingsWith("PMO"));
            foreach (var sheet in new[] { sheets.SheetOf("P1", out _), sheets.SectionsSheetOf("P1", out _),
                                          sheets.ScheduleSheetOf("P1", out _) })
                AssertOwner(Drawing.RebarXScheduleSheetTests.Title(sheet), "Project office");
        }

        private static void AssertOwner(string[] title, string expected)
        {
            Assert.Contains("LEGAL OWNER", title);
            Assert.Equal(expected, title[Array.IndexOf(title, "LEGAL OWNER") + 1]);
        }

        private static RebarXSheets Sheets(TableSnapshot settings)
        {
            var book = Example.Workbook(settings, Sheet.Read(RebarXTables.Parties,
                Sheet.Row("Contractor", "Builder"), Sheet.Row("PMO", "Project office")),
                Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 3000, 12, 100),
                    Sheet.Row("P1", 2, 12000, 12, 150), Sheet.Row("P1", 3, 3000, 12, 100)));
            return RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(s => s,
                s => ReadResult.Of(book.Tables[s.TableId])), TextHasher.Instance));
        }

        private static PileInput Read(TableSnapshot settings) => PileInput.Read(Example.Workbook(settings,
            Sheet.Read(RebarXTables.Parties, Sheet.Row("Contractor", "Builder"))));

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

        /// <summary>The workbook choice follows Project. The page control belongs to #1948.</summary>
        [Fact]
        public void It_follows_project_in_the_table_only()
        {
            var columns = RebarXTables.Settings.Columns.ToList();
            Assert.Same(RebarXTables.LegalOwnerSpec, columns[columns.FindIndex(c => c.Header == "Project") + 1]);
            Assert.Equal(CellValue.FromText("Contractor"), RebarXTables.StartingSettingsRow()[Header]);
            Assert.DoesNotContain(RebarXSettings.Sections.SelectMany(s => s.Rows), r => r.Header == Header);
            Assert.Contains("prints Project, Legal owner, Drawn by, Checked by and Approved by.", RebarXTables.Settings.Layout.Description);
        }

        private static TableSnapshot SettingsWith(object cell) =>
            Example.Settings(Example.SettingsRow().Concat(new object[] { "Bridge", cell }).ToArray());
    }
}
