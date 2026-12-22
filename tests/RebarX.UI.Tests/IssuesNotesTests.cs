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
