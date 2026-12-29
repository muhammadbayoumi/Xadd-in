using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.core;
using RebarX.UI.Tests;
using Xunit;

namespace RebarX.Pages.Tests
{
    public class RebarXIssuesTests
    {
        private static readonly string Rings = RebarXTables.RingZones.TableId;
        private const string Zone = "P1\u001F2";

        private static Finding Found(string rule, Severity severity, params EntityRef[] subjects) =>
            new Finding(rule, severity, "Title", null, null, subjects, null, null);

        private static FindingSet Checked(params Finding[] findings) => new FindingSet(findings, 0, "run", false);

        [Fact]
        public void The_first_read_starts_the_wait_for_checks_and_a_failed_check_never_reports_success()
        {
            var issues = new RebarXIssues();
            Assert.Equal(("Waiting to read the tables…", StatusTone.Neutral), issues.Count(FindingSet.Empty, false));
            Assert.Equal(("Checking for issues…", StatusTone.Neutral), issues.Count(FindingSet.Empty, true));
            var failed = new FindingSet(new Finding[0], 0, "run", true);
            Assert.Equal(("Issue checks failed", StatusTone.Error), issues.Count(failed, true));
            Assert.Equal(("No errors or warnings", StatusTone.Success), issues.Count(Checked(), true));
        }

        [Fact]
        public void The_status_counts_both_kinds_and_takes_the_tone_of_the_worse()
        {
            var issues = new RebarXIssues();
            Finding error = Found(TableRuleIds.WrongType, Severity.Error);
            Finding a = Found(PileRules.BarsContinue, Severity.Warning);
            Finding b = Found(PileRules.TypeWithoutPiles, Severity.Warning);
            Assert.Equal(("1 error · 2 warnings", StatusTone.Error), issues.Count(Checked(error, a, b), true));
            Assert.Equal(("2 warnings", StatusTone.Warning), issues.Count(Checked(a, b), true));
        }

        [Fact]
        public void The_list_and_count_ask_again_which_tables_were_skipped_and_which_page_can_say_why()
        {
            var missing = new[] { Rings };
            bool noType = false;
            var issues = new RebarXIssues(() => missing, () => noType);
            FindingsListOptions list = issues.Options(null, null, null);

            Assert.Equal(("Rings not checked", StatusTone.Neutral), issues.Count(Checked(), true));
            Assert.Equal("Rings not checked. The Cage page says why.", list.EmptyText());
            noType = true;
            Assert.Equal("Rings not checked.", list.EmptyText());

            noType = false;
            missing = new[] { Rings, RebarXTables.Piles.TableId };
            Assert.Equal(("2 tables not checked", StatusTone.Neutral), issues.Count(Checked(), true));
            Assert.Equal("Not checked: Rings, Piles. Each table's page says why.", list.EmptyText());
            missing = new string[0];
            Assert.Null(list.EmptyText());
            Assert.Equal(("No errors or warnings", StatusTone.Success), issues.Count(Checked(), true));
        }

        [Fact]
        public void The_list_keeps_the_live_read_state_and_the_action_for_another_check()
        {
            bool read = false;
            int started = 0;
            FindingsListOptions list = new RebarXIssues().Options(() => started++, null, () => read);
            Assert.False(list.TablesRead());
            read = true;
            Assert.True(list.TablesRead());
            list.CheckAgain();
            Assert.Equal(1, started);
            Assert.Equal(RebarXIssues.ListFailedText, list.ChecksFailedText);
            Assert.Equal(RebarXIssues.ListFailedNoneText, list.ChecksFailedNoneText);
        }

        [Fact]
        public void A_row_says_what_stands_only_where_its_own_words_do_not()
        {
            FindingsListOptions list = new RebarXIssues().Options(null, null, null);
            Assert.Null(Assert.Single(list.LastLines(Found(PileRules.BarsContinue, Severity.Warning))));
            Assert.Equal("Reported; the outputs are still made", Assert.Single(list.LastLines(Found(PileRules.TypeWithoutPiles, Severity.Warning))));
            Assert.Null(Assert.Single(list.LastLines(Found(TableRuleIds.MissingKey, Severity.Error))));
            Assert.Equal("Stops the type's drawings", Assert.Single(list.LastLines(Collision())));
        }

        [Fact]
        public void The_place_names_the_zone_the_column_if_known_and_the_rule_only_once()
        {
            Finding row = Found("Z-02", Severity.Error, TableEntities.Row(Rings, Zone));
            Assert.Equal("Z-02 · Cage · Rings · P1 / 2", RebarXIssues.Place(row));
            var cell = new Finding("Z-02", Severity.Error, "Z-02 Error", null, null,
                                   new[] { TableEntities.Cell(Rings, Zone, "Type") }, null, null);
            Assert.Equal("Cage · Rings · P1 / 2 · Type", RebarXIssues.Place(cell));
            Assert.Equal("Cage · Rings · P1 / 2", RebarXIssues.Place(Found(TableRuleIds.WrongType, Severity.Error, TableEntities.Row(Rings, Zone))));
        }

        [Theory]
        [InlineData("Stock length", "Settings · Stock & cutting · Stock length")]
        [InlineData("Spiral at a cage joint", "Settings · Cage joints · Spiral at a cage joint")]
        [InlineData("Warning choices", "Settings · Warnings")]
        [InlineData("Missing column", "Settings")]
        [InlineData(null, "Settings")]
        public void Settings_name_the_topic_and_go_to_the_column_when_present(string header, string place)
        {
            string table = RebarXTables.Settings.TableId;
            var subject = header == null ? TableEntities.Table(table) : TableEntities.Cell(table, "", header);
            var finding = Found(TableRuleIds.WrongType, Severity.Error, subject);
            Assert.Equal(place, RebarXIssues.Place(finding));
            var target = RebarXIssues.SettingDestination(finding);
            Assert.Equal(RebarXPages.SettingsPage, target.PageOrTabId);
            if (place == "Settings") Assert.True(target.Entity.IsEmpty);
            else Assert.Equal(TableEntities.Column(table, header), target.Entity);
        }

        [Fact]
        public void A_unit_keeps_its_own_destination_and_only_the_first_subject_counts()
        {
            var unit = TableEntities.Column(RebarXTables.Settings.TableId,
                RebarXTables.HeaderOf(PileTables.Settings, PileTables.ProjectionUnit));
            var finding = Found("V-01", Severity.Warning, unit);
            Assert.Equal(unit, RebarXIssues.SettingDestination(finding).Entity);
            Assert.StartsWith("Settings · Pile head · ", RebarXIssues.Place(finding));
            Assert.Null(RebarXIssues.SettingDestination(Found("V-01", Severity.Warning, TableEntities.Row(Rings, Zone), unit)));
        }

        [Theory]
        [InlineData("P-06 off", "1 warning is turned off in Settings.")]
        [InlineData("P-06 off, S-01 off", "2 warnings are turned off in Settings.")]
        [InlineData("P-08 off", null)]
        public void The_note_counts_hidden_warning_rules_once_and_leaves_out_information(string choices, string expected)
        {
            var settings = RebarXTables.Settings;
            var cells = new object[settings.Columns.Count];
            cells[settings.Columns.ToList().IndexOf(settings.FindColumn("Warning choices"))] = choices;
            var piles = Example.Rows()[PileTables.Piles];
            piles[0][1] = "P2";
            var book = Example.Workbook(Sheet.Read(settings, cells), Sheet.Read(RebarXTables.Piles, piles),
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 3),
                    Sheet.Row("P2", 1200, 75, 18000, 3), Sheet.Row("P3", 1200, 75, 18000, 3)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 18000, 32, 25)));
            var read = RebarXRead.Of(RebarXTables.All.ToDictionary(t => t, t => ReadResult.Of(book.Tables[t.TableId])), TextHasher.Instance);
            Assert.Equal(2, read.Schedule.Issues.Count(i => i.RuleId == "P-06"));
            Assert.Contains(read.Schedule.Issues, i => i.RuleId == "P-08");
            Assert.Equal(expected, RebarXIssues.WarningNote(read));
        }

        [Fact]
        public void Only_the_first_subject_can_give_the_row_a_destination()
        {
            var options = new RebarXIssues().Options(null, null, null);
            EntityRef row = TableEntities.Row(Rings, Zone);
            EntityRef hidden = TableEntities.Table(RebarXTables.Parties.TableId);
            Assert.True(options.CanGoTo(Found("Z-02", Severity.Error, row, hidden)));
            Assert.False(options.CanGoTo(Found("Z-02", Severity.Error, hidden, row)));
            Assert.False(options.CanGoTo(Found("Z-02", Severity.Error)));
            var settings = Found("V-01", Severity.Warning, TableEntities.Table(RebarXTables.Settings.TableId));
            Assert.True(options.CanGoTo(settings));
            var limited = new RebarXIssues(hasPage: id => id == RebarXPages.CagePage).Options(null, null, null);
            Assert.False(limited.CanGoTo(settings));
            Assert.True(limited.CanGoTo(Found("Z-02", Severity.Error, row)));
        }

        [Fact]
        public void A_hidden_zone_and_a_cage_with_no_types_give_different_next_steps()
        {
            var issues = new RebarXIssues(cageHasNoType: () => true);
            Finding row = Found("Z-02", Severity.Error, TableEntities.Row(Rings, Zone));
            Assert.Equal("Row P1 / 2 isn't shown: its type is blank or not in Pile types. Give it a type from Pile types, then choose the issue again.",
                         issues.WordsOf(TableGoTo.Hidden, row));
            Assert.Equal("Cage shows its zones once Pile types holds a type. Add one, then choose the issue again.",
                         issues.WordsOf(TableGoTo.NotThisTable, row));
        }

        private static Finding Collision() =>
            new Finding(PileRules.ValueImpossible, Severity.Error, "Collision", null, null, null, null, new[] { "Drawing/P1" });

        [Fact]
        public void A_missing_drawing_points_to_a_blocking_error_then_a_size_then_the_cover_of_that_type()
        {
            Finding On(string column) => Found(PileRules.ValueImpossible, Severity.Warning,
                                                TableEntities.Cell(RebarXTables.PileTypes.TableId, "P1", column));
            Finding[] rows = { On("Cover"), On("Diameter"), Collision() };
            var questions = RebarXIssues.WhatStops("P1").ToArray();
            Assert.Equal(new[] { rows[2], rows[1], rows[0] }, questions.Select(which => rows.First(which)));
            Assert.All(RebarXIssues.WhatStops("P2"), which => Assert.DoesNotContain(rows, row => which(row)));
        }
    }
}
