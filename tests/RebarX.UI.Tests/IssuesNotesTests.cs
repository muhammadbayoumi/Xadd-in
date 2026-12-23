using System;
using System.Collections.Generic;
using mbi.platform;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// What the Issues tab says when its checks failed, and when a row's press cannot reach its cell (#1438, round 3 of the
    /// design's review): words that claim only what ran, and a note that names its cause where the window knows it.
    /// </summary>
    public class IssuesNotesTests
    {
        private sealed class Context : mbi.platform.hosting.IShellContext
        {
            public mbi.platform.editing.IWorkbookInfo Workbook => null;
            public mbi.platform.hosting.IShellDispatcher Dispatcher => null;
            public mbi.platform.IDialogs Dialogs => null;
            public mbi.platform.modules.IModuleLog Log => null;
            public void Redraw() { }
            public TableView CreateTable(mbi.platform.editing.TableSchema schema) => throw new NotSupportedException();
            public mbi.platform.drawing.DrawingCanvas CreateCanvas(string caption) => throw new NotSupportedException();
            public ChoiceRow CreateChoiceRow(string label) => throw new NotSupportedException();
        }

        private sealed class NoFindings : IFindingsView
        {
            public FindingSet Current => FindingSet.Empty;

            public event EventHandler<FindingsChanged> Changed { add { } remove { } }
        }

        private static readonly Dictionary<string, string> Titles = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [RebarXContent.CagePage] = "Cage",
            [RebarXContent.PileTypesPage] = "Pile types",
        };

        [Fact]
        public void The_failed_words_say_what_reading_the_tables_found_and_claim_nothing_of_the_values()
        {
            // They list no checks, so none that ran is left out: Bar sizes' V-01, run as the table is read, is in what reading
            // found, and its row may be listed under them (#1438 round 4).
            foreach (string words in new[] { RebarXIssuesTab.ListFailedText, RebarXIssuesTab.ListFailedNoneText })
            {
                Assert.StartsWith("RebarX's checks failed", words);
                Assert.Contains("reading the tables", words, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("headers, keys", words);
                Assert.DoesNotContain("values have no problems", words);
                Assert.DoesNotContain("problems with the tables' values", words);
            }
        }

        // A context that keeps the options the tab gives its list, and makes none.
        private sealed class Keeps : mbi.platform.hosting.IShellContext, mbi.platform.hosting.IShellFindings
        {
            public mbi.platform.editing.IWorkbookInfo Workbook => null;
            public mbi.platform.hosting.IShellDispatcher Dispatcher => null;
            public mbi.platform.IDialogs Dialogs => null;
            public mbi.platform.modules.IModuleLog Log => null;
            public void Redraw() { }
            public TableView CreateTable(mbi.platform.editing.TableSchema schema) => throw new NotSupportedException();
            public mbi.platform.drawing.DrawingCanvas CreateCanvas(string caption) => throw new NotSupportedException();
            public ChoiceRow CreateChoiceRow(string label) => throw new NotSupportedException();

            public FindingsListOptions Options;

            public FindingsList CreateFindingsList(IFindingsView findings, Func<Finding, string> place, FindingsListOptions options)
            {
                Options = options;
                return null;
            }
        }

        [Fact]
        public void The_tab_gives_its_list_RebarX_s_words_for_the_list_s_states()
        {
            // The states' words are content (the coordinator's ruling 6, #1644 -7973764542), so RebarX gives them and the
            // window draws them (#1599's shell read, -7976526504, part 5): concept v26's "No issues." (v26.html:698), and a
            // note while the tables were never read that says where a table that couldn't be read says so.
            var context = new Keeps();
            var tab = new RebarXIssuesTab(context, new NoFindings(), RebarXContent.SectionOf, page => Titles[page], tableId => null,
                                          entity => TableGoTo.Gone, null);
            tab.CreateBody();
            FindingsListWords words = context.Options.Words;
            Assert.Same(RebarXIssuesTab.ListWords, words);
            Assert.Equal("No issues.", words.Empty);
            Assert.Equal("Check again", words.CheckAgain);
            Assert.EndsWith("a table that couldn't be read says so on its page.", words.Unread);
            Assert.Contains("10 seconds", words.NoAnswer);
            // Each row ends with what happens if its issue stands (#1438 D8).
            var warning = new Finding("P-02", Severity.Warning, "P-02 Warning", null, null, null, null, null);
            Assert.Equal(new[] { "Reported; the outputs are still made" }, context.Options.LastLines(warning));
        }

        [Fact]
        public void A_press_that_cannot_reach_its_cell_says_what_stopped_it_and_what_to_do()
        {
            string zones = RebarXTables.LongitudinalZones.TableId, types = RebarXTables.PileTypes.TableId;
            var tab = new RebarXIssuesTab(new Context(), new NoFindings(), RebarXContent.SectionOf, page => Titles[page],
                                          tableId => tableId == zones ? "Longitudinal" : null, entity => TableGoTo.Gone, null);
            Finding At(string table, string key) =>
                new Finding("V-04", Severity.Error, "T", null, "zones", new[] { TableEntities.Cell(table, key, "Type") }, null, null);

            Assert.Null(tab.WordsOf(TableGoTo.Shown, At(types, "P9")));
            Assert.Equal("Row P9 is no longer in Pile types.", tab.WordsOf(TableGoTo.Gone, At(types, "P9")));
            Assert.Equal("Pile types is still being read. Choose the issue again once its rows show.",
                         tab.WordsOf(TableGoTo.Reading, At(types, "P9")));
            Assert.Equal("The value being typed in Longitudinal isn't accepted. Correct it or press Esc, then choose the issue again.",
                         tab.WordsOf(TableGoTo.EditOpen, At(zones, "P9")));
            Assert.Equal("Row P9 isn't shown in Pile types.", tab.WordsOf(TableGoTo.Hidden, At(types, "P9")));
            Assert.Equal("Row P9 isn't shown: its type is blank or not in Pile types. Give it a type from Pile types, then choose the issue again.",
                         tab.WordsOf(TableGoTo.Hidden, At(zones, "P9")));
        }

        [Fact]
        public void A_zone_row_s_press_while_Cage_shows_Pile_types_says_why_and_what_to_do()
        {
            bool showsTypes = true;
            string zones = RebarXTables.LongitudinalZones.TableId;
            var tab = new RebarXIssuesTab(new Context(), new NoFindings(), RebarXContent.SectionOf, page => Titles[page],
                                          tableId => tableId == zones ? "Longitudinal" : null, entity => TableGoTo.NotThisTable, null,
                                          () => showsTypes);
            var zone = new Finding("V-04", Severity.Error, "Zone P9 / 1 names a type Pile types does not hold.", null, "zones",
                                   new[] { TableEntities.Cell(zones, "P9/1", "Type") }, null, null);

            // Cage shows Pile types while Pile types holds no type: the note says so, and what to do (round 3).
            Assert.Equal("Cage shows its zones once Pile types holds a type. Add one, then choose the issue again.",
                         tab.WordsOf(TableGoTo.NotThisTable, zone));

            // Cage shows its zones and still holds no view of the table: nothing here knows why.
            showsTypes = false;
            Assert.Equal("The list couldn't open Longitudinal at the issue. Open its page from the sidebar.",
                         tab.WordsOf(TableGoTo.NotThisTable, zone));
        }
    }
}
