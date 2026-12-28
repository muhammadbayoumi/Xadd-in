using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.validation;
using mbi.platform.window;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>
    /// The rules of a list of findings, which every window reads (#1969 task 3.8b): which finding comes first, what its row
    /// says, and what the list shows in each of its states.
    /// </summary>
    public class FindingRowsTests
    {
        private static Finding Found(string title, Severity severity = Severity.Warning, string key = "A-01", string detail = null) =>
            new Finding("Z-02", severity, title, detail, "piles", new[] { TableEntities.Row("piles", key) }, null, null);

        // An Error, the kind that alone blocks results.
        private static Finding Blocking(string title, params string[] blocks) =>
            new Finding("V-01", Severity.Error, title, null, "piles", new[] { TableEntities.Row("piles", "A-01") }, null, blocks);

        // A run that checked an input, or whose checks failed.
        private static FindingSet Set(bool failed = false, params Finding[] findings) => new FindingSet(findings, 0, "run", failed);

        // A module's options. What it is not asked for, it gives as null.
        private static FindingsListOptions Options(Func<bool> tablesRead = null, Func<Finding, IReadOnlyList<string>> lastLines = null,
                                                   Func<string> emptyText = null, Func<Finding, bool> canGoTo = null,
                                                   FindingsListWords words = null) =>
            new FindingsListOptions(canGoTo, "Failed, rows under it.", "Failed, no rows.", null, null, tablesRead, words, lastLines, emptyText);

        // What a list shows, as one line: how many rows, whether it is unread and whether it checks, then the failed banner's
        // words and the empty state's, each "-" where there are none.
        private static string Said(FindingsShown shown) =>
            string.Join("|", shown.Rows.Count, shown.IsUnread, shown.IsChecking, shown.Failed ?? "-", shown.Empty ?? "-");

        // One finding's row: what a screen reader hears of its detail, its place and its last line.
        private static string Spoken(string detail, string place, string lastLine) =>
            Assert.Single(FindingRows.Of(Set(false, Found("T", detail: detail)), f => place, Options(lastLines: f => new[] { lastLine }))).Spoken;

        [Fact]
        public void The_rows_go_Errors_first_then_Warnings_then_Info_each_by_its_title()
        {
            FindingSet set = Set(false, Found("A", Severity.Info, "1"), Found("b", Severity.Warning, "2"),
                                 Found("z", Severity.Error, "3"), Found("a", Severity.Warning, "4"));

            IReadOnlyList<FindingRow> rows = FindingRows.Of(set, null, null);

            Assert.Equal(new[] { "z", "a", "b", "A" }, rows.Select(r => r.Finding.Title));
            // The findings alone, in the order the rows stand in.
            Assert.Equal(new[] { "z", "a", "b", "A" }, FindingRows.Ordered(set).Select(f => f.Title));
            Assert.Equal(FindingRows.Ordered(set), rows.Select(r => r.Finding));
        }

        [Theory]
        [InlineData(Severity.Error, "Z-02 Error (type P4, role longitudinal)", "Z-02 Error (type P4, role longitudinal)")]
        [InlineData(Severity.Info, "Bar P1-04 adds only 500 mm.", "Info: Bar P1-04 adds only 500 mm.")]
        [InlineData(Severity.Warning, "Warnings were found.", "Warning: Warnings were found.")]
        public void A_row_says_its_kind_once(Severity severity, string title, string name)
        {
            // The checks' own titles name their kind: the title alone, so a screen reader does not say it twice (#1438 round 1).
            // Words of their own do not: the kind first, as the sign is seen first. A longer word that holds the kind's is not
            // the kind.
            Finding finding = Found(title, severity);

            Assert.Equal(name, FindingRows.NameOf(finding));
            Assert.Equal(name, Assert.Single(FindingRows.Of(Set(false, finding), null, null)).Name);
        }

        [Fact]
        public void What_a_screen_reader_hears_is_the_lines_then_the_last_line_as_a_sentence_of_its_own()
        {
            FindingRow row = Assert.Single(FindingRows.Of(Set(false, Found("T", detail: "No full stop")), f => "Piles · P1",
                                                          Options(lastLines: f => new[] { "For information" })));
            Assert.Equal(new[] { "No full stop", "Piles · P1" }, row.Lines);
            Assert.Equal(new[] { "For information" }, row.LastLines);
            Assert.Equal("No full stop Piles · P1. For information", row.Spoken);

            // The lines' own full stop stands, and a line that stands alone is heard as it is, with none added.
            Assert.Equal("Stops the outputs. For information", Spoken("Stops the outputs.", null, "For information"));
            Assert.Equal("For information", Spoken(null, null, "For information"));
            Assert.Equal("No full stop P1", Spoken("No full stop", "P1", null));
        }

        [Fact]
        public void A_blank_detail_a_blank_place_and_a_null_last_line_make_no_line()
        {
            // No list of last lines, and one null line in it, are both none.
            foreach (IReadOnlyList<string> last in new IReadOnlyList<string>[] { null, new[] { (string)null, " " } })
            {
                FindingRow row = Assert.Single(FindingRows.Of(Set(false, Found("T")), f => " ", Options(lastLines: f => last)));
                Assert.Null(row.Place);
                Assert.Empty(row.Lines);
                Assert.Empty(row.LastLines);
                Assert.Equal(string.Empty, row.Spoken);
            }
            // No place given at all.
            Assert.Null(Assert.Single(FindingRows.Of(Set(false, Found("T")), null, null)).Place);
        }

        [Fact]
        public void Every_row_goes_somewhere_where_the_module_says_not_which()
        {
            FindingSet set = Set(false, Found("A", key: "1"), Found("B", key: "2"));

            Assert.All(FindingRows.Of(set, null, null), row => Assert.True(row.GoesTo));
            Assert.Equal(new[] { false, true }, FindingRows.Of(set, null, Options(canGoTo: f => f.Title == "B")).Select(row => row.GoesTo));
        }

        [Fact]
        public void Before_a_check_ends_the_list_waits_for_the_tables_it_never_read_and_otherwise_for_the_checks()
        {
            // The tables were never read: no check has started, and the list says so at once (#1438 round 4). Else the checks
            // are under way: nothing is listed, and nothing is said yet.
            Assert.Equal("0|True|False|-|" + FindingsListWords.Default.Unread,
                         Said(FindingsShown.Of(FindingSet.Empty, null, Options(tablesRead: () => false))));
            Assert.Equal("0|False|True|-|-", Said(FindingsShown.Of(FindingSet.Empty, null, Options(tablesRead: () => true))));
            Assert.Equal("0|False|True|-|-", Said(FindingsShown.Of(FindingSet.Empty, null, null)));
        }

        [Fact]
        public void Checks_that_failed_are_said_over_their_rows_or_over_no_row_and_never_as_an_empty_state()
        {
            FindingsShown none = FindingsShown.Of(Set(true), null, Options()), one = FindingsShown.Of(Set(true, Found("T")), null, Options());

            Assert.Equal("0|False|False|Failed, no rows.|-", Said(none));
            Assert.Equal("1|False|False|Failed, rows under it.|-", Said(one));
            Assert.Equal("T", Assert.Single(one.Rows).Finding.Title);
        }

        [Fact]
        public void Where_nothing_was_found_the_empty_state_says_what_the_module_gives_for_the_set_else_its_usual_words()
        {
            // The module's own words for the set, such as which table the checks ran without (#1823).
            Assert.Equal("Rings not checked.", FindingsShown.Of(Set(false), null, Options(emptyText: () => "Rings not checked.")).Empty);
            // None, or a blank answer: the words its list always has. Options that name no module give their own.
            var words = new FindingsListWords("Nothing here.", "Run again", "Running again.", "Still running.", "Not read yet.");
            Assert.Equal("Nothing here.", FindingsShown.Of(Set(false), null, Options(words: words)).Empty);
            Assert.Equal("Nothing here.", FindingsShown.Of(Set(false), null, Options(words: words, emptyText: () => " ")).Empty);
            Assert.Equal("0|False|False|-|" + FindingsListWords.Default.Empty, Said(FindingsShown.Of(Set(false), null, null)));
            // Rows stand: no empty state.
            Assert.Null(FindingsShown.Of(Set(false, Found("T")), null, Options(emptyText: () => "Rings not checked.")).Empty);
        }

        [Fact]
        public void A_run_that_changes_only_what_a_finding_blocks_is_not_the_same()
        {
            // What it blocks is none of a row's words, but a module words a row's last lines by it (FindingsListOptions.LastLines).
            FindingSet before = Set(false, Blocking("V-01 Error", "outputs/SEC01"));

            Assert.True(FindingRows.Same(FindingsDiff.Compare(before, Set(false, Blocking("V-01 Error", "outputs/SEC01")), null)));
            Assert.False(FindingRows.Same(FindingsDiff.Compare(before, Set(false, Blocking("V-01 Error", "outputs/SEC01", "drawings/P1")), null)));
            Assert.False(FindingRows.Same(null));
        }

        [Fact]
        public void The_list_waits_ten_seconds_for_the_checks_answer_and_names_its_skeleton_for_the_run()
        {
            // Nielsen's limit for keeping a user's attention on a wait ("Response Times: The 3 Important Limits", 1993), and
            // the status item's words without their dots.
            Assert.Equal(10000, FindingsShown.AnswerWaitMs);
            Assert.Equal("Checking for issues", FindingsShown.CheckingName);
        }

        [Fact]
        public void A_kind_is_said_by_its_word_and_a_null_set_or_finding_is_refused_by_name()
        {
            Assert.Equal(new[] { "Error", "Warning", "Info" }, new[] { Severity.Error, Severity.Warning, Severity.Info }.Select(FindingRows.KindOf));
            Assert.Equal("set", Assert.Throws<ArgumentNullException>(() => FindingRows.Ordered(null)).ParamName);
            Assert.Equal("set", Assert.Throws<ArgumentNullException>(() => FindingRows.Of(null, null, null)).ParamName);
            Assert.Equal("set", Assert.Throws<ArgumentNullException>(() => FindingsShown.Of(null, null, null)).ParamName);
            Assert.Equal("finding", Assert.Throws<ArgumentNullException>(() => FindingRows.NameOf(null)).ParamName);
        }
    }
}
