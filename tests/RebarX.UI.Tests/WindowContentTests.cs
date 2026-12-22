using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.core;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// RebarX's window content, R4 steps 1 to 2c (#310): the first open of a workbook without RebarX's tables, the tree of
    /// a workbook with them and the headings its pages sit under, Recognize, which reads the workbook again and shows
    /// what it holds now, and the tree's one item in the status line, Calculate (whose press CalculateTests cover). The
    /// side pane's Drawing tab, whose body only a window's canvases fill, is DrawingTabTests'.
    /// The page bodies are the window's tables, which only a window makes: PageBodyTests make them in a window never
    /// shown, and the gallery's RebarX scenarios draw them (tools/gallery/RebarXScenarios.cs).
    /// </summary>
    public class WindowContentTests
    {
        private static readonly string[] Order = { "Pile types", "Cage", "Piles", "Pile caps", "Settings" };

        [Fact]
        public void A_workbook_without_RebarXs_tables_opens_on_the_concepts_first_page()
        {
            using (var content = new RebarXContent(null, new Reader()))
            {
                PageGroup group = Assert.Single(content.Content.Groups);
                PageElement element = Assert.Single(group.Elements);
                WindowPage page = Assert.Single(element.Pages);
                // The owner's words for the tree, until #296 (#310 -7881554240).
                Assert.Equal(("RebarX", "This workbook", "Start"), (group.Title, element.Title, page.Title));
                // RebarX's mark in the tree's icon column: the owner's choice (#1027 -7883642283).
                Assert.Equal("rebarx", group.Glyph);
                Assert.Equal(RebarXContent.NoElementPage, page.Id);
                Assert.Equal("No RebarX element in this workbook", page.EmptyText);
                Assert.Null(content.CreatePageBody(page.Id));
                Assert.Empty(content.Content.Tabs);
                Assert.Empty(content.Content.StatusItems);
            }
        }

        [Fact]
        public void A_host_without_a_reader_finds_no_table()
        {
            using (var content = new RebarXContent(null, null))
                Assert.Equal(RebarXContent.NoElementPage, Pages(content).Single().Id);
        }

        [Fact]
        public void A_workbook_with_the_tables_shows_RebarX_Piles_and_its_pages_in_the_concepts_order()
        {
            using (var content = new RebarXContent(null, Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)))))
            {
                PageGroup group = Assert.Single(content.Content.Groups);
                Assert.Equal(("RebarX", PageGroupKind.Module, "rebarx"), (group.Title, group.Kind, group.Glyph));
                PageElement element = Assert.Single(group.Elements);
                Assert.Equal("Piles", element.Title);
                Assert.Equal(Order, element.Pages.Select(p => p.Title));

                // A page of one table counts its rows; Cage's three tables and Settings' one row are not counted.
                Assert.Equal(new int?[] { 1, null, Example.Rows()[PileTables.Piles].Length, 1, null }, element.Pages.Select(p => p.Count));
            }
        }

        [Fact]
        public void RebarXs_input_pages_are_under_Input_and_Settings_under_none()
        {
            // The concept's headings, its own words (v26, review-v26.html lines 187-188 and 594-597): RebarX's
            // pages under Input and Output, and Settings last, under neither, after a line.
            Assert.Equal(("Input", "Output"), (RebarXContent.InputSection, RebarXContent.OutputSection));

            using (var content = new RebarXContent(null, Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)))))
            {
                WindowPage[] pages = Pages(content).ToArray();
                Assert.Equal(Order, pages.Select(p => p.Title));
                // The four input pages, and only they, sit under Input.
                Assert.Equal(new[] { RebarXContent.PileTypesPage, RebarXContent.CagePage, RebarXContent.PilesPage,
                                 RebarXContent.PileCapsPage },
                    pages.Where(p => p.Section == RebarXContent.InputSection).Select(p => p.Id));
                Assert.Equal(new string[] { "Input", "Input", "Input", "Input", null }, pages.Select(p => p.Section));
                Assert.Equal(RebarXContent.SettingsPage, pages.Single(p => p.Section == null).Id);
                // No page sits under Output until the Bar schedule page comes (part 2d).
                Assert.DoesNotContain(pages, p => p.Section == RebarXContent.OutputSection);
            }

            // The first open's page is under none.
            using (var content = new RebarXContent(null, new Reader()))
                Assert.Null(Assert.Single(Pages(content)).Section);
        }

        [Fact]
        public void The_tree_has_Calculate_as_its_one_status_item_and_the_first_open_has_none()
        {
            using (var content = new RebarXContent(null, Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)))))
            {
                // Calculate sits in the status bar, the owner's place for it (#310 -7749859719): an item that runs its press and
                // opens no tab and no page.
                StatusItem item = Assert.Single(content.Content.StatusItems);
                Assert.Equal("rebarx.calculate", item.Id);
                // At an open it always says the inputs changed: a middle dot (U+00B7) between two spaces.
                Assert.Equal("Calculate " + (char)0xB7 + " inputs changed", item.Text);
                Assert.Equal(StatusTone.Neutral, item.Tone);
                Assert.False(item.Opens);
                Assert.NotNull(item.Action);
                Assert.Same(item.Action, item.Place.Action);
                Assert.Equal(ButtonScope.Fixed, item.Place.Scope);
                Assert.Same(item, content.Content.Status("rebarx.calculate"));
                // The press is a job on the window's thread, not background work: the write must run there (IResultSheets).
                Assert.False(item.Action.RunsInBackground);
                // With none of what Calculate needs, as here where no host gives its services, the item is there and cannot act.
                Assert.Equal((ButtonState.Inactive, InactiveReason.CannotActNow), (item.Place.State, item.Place.Reason));
                Assert.False(item.Place.Press());
            }

            // The first open has no item: it comes with the tree.
            using (var content = new RebarXContent(null, new Reader()))
                Assert.Empty(content.Content.StatusItems);
        }

        [Fact]
        public void One_table_found_is_enough_for_the_tree_and_the_others_have_no_count()
        {
            using (var content = new RebarXContent(null, Reader.Of(new[] { Example.Table(PileTables.Piles) })))
            {
                Assert.Equal(Order, Pages(content).Select(p => p.Title));
                Assert.Equal(new int?[] { null, null, Example.Rows()[PileTables.Piles].Length, null, null }, Pages(content).Select(p => p.Count));
            }
        }

        [Fact]
        public void Tables_Excel_would_not_give_still_open_the_tree()
        {
            // A cell being edited makes every read Busy: that is not a workbook without RebarX.
            using (var content = new RebarXContent(null, new Reader { Outcome = WriteOutcome.Busy }))
                Assert.Equal(Order, Pages(content).Select(p => p.Title));
        }

        [Fact]
        public void A_pages_tables_are_made_only_in_a_window_and_an_unknown_page_has_no_body()
        {
            using (var content = new RebarXContent(null, Reader.Of(new[] { Example.Table(PileTables.Piles) })))
            {
                Assert.Throws<InvalidOperationException>(() => content.CreatePageBody(RebarXContent.PilesPage));
                Assert.Null(content.CreatePageBody("any"));
                Assert.Null(content.CreatePageBody(null));
                Assert.Null(content.CreateTabBody("any"));
                // The Drawing tab's canvases are made only in a window too.
                Assert.Throws<InvalidOperationException>(() => content.CreateTabBody("rebarx.drawing"));
                // Its checks (#870 part 2) read the snapshot they are handed, never the window: RebarXFindingsTests holds them.
                Assert.IsType<ArgumentNullException>(Record.Exception(() => { content.ValidateAsync(null, CancellationToken.None); }));
            }
        }

        [Fact]
        public void A_table_not_read_says_whether_it_is_missing_or_was_refused()
        {
            Assert.Equal("The table RebarX_Piles is not in this workbook.",
                         RebarXContent.Unread(RebarXTables.Piles, ReadResult.Fail(WriteOutcome.Missing, null)));
            Assert.Equal("The table RebarX_Piles could not be read (Busy).",
                         RebarXContent.Unread(RebarXTables.Piles, ReadResult.Fail(WriteOutcome.Busy, "editing")));
        }

        [Fact]
        public void Why_a_table_was_refused_goes_to_the_log_and_a_missing_one_logs_nothing()
        {
            var context = new LoggingContext();
            using (new RebarXContent(context, new Reader { Outcome = WriteOutcome.Locked, Detail = "sheet protected" }))
            {
                Assert.Equal(RebarXTables.All.Count, context.Warnings.Count);
                Assert.Contains("RebarX could not read RebarX_Piles (Locked): sheet protected", context.Warnings);
            }
            var quiet = new LoggingContext();
            using (new RebarXContent(quiet, new Reader()))
                Assert.Empty(quiet.Warnings);
        }

        [Fact]
        public void The_first_open_offers_Recognize_this_workbook_as_its_empty_action()
        {
            using (var content = new RebarXContent(null, new Reader()))
            {
                PageAction action = Pages(content).Single().EmptyAction;
                Assert.Equal(RebarXContent.RecognizeAction, action.Id);
                Assert.Equal(RebarXContent.RecognizeText, action.Label);
                Assert.NotNull(action.Action);
                // Secondary, so not a main action: the empty state's button, and A2.2 stays empty.
                Assert.False(action.IsMain);
                // What the two hold: the window core's tests' id (RebarXFirstVersionTests) and the concept's words (v26, line 133).
                Assert.Equal(("rebarx.recognize", "Recognize this workbook"), (RebarXContent.RecognizeAction, RebarXContent.RecognizeText));
            }
        }

        [Fact]
        public void Every_page_of_the_tree_offers_Recognize_again_in_More()
        {
            using (var content = new RebarXContent(null, Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)))))
            {
                WindowPage[] pages = Pages(content).ToArray();
                Assert.Equal(Order, pages.Select(p => p.Title));
                foreach (WindowPage page in pages)
                {
                    // No main action, so A2.2 stays empty: the page's one other action is in ⋯ More (A2.5).
                    Assert.Null(page.MainAction);
                    PageAction action = Assert.Single(page.OtherActions);
                    Assert.Equal(RebarXContent.RecognizeAgainAction, action.Id);
                    Assert.Equal(RebarXContent.RecognizeAgainText, action.Label);
                }
                // What the two hold: the concept's words (v26, line 133), under an id of Recognize's own.
                Assert.Equal(("rebarx.recognize-again", "Recognize again"),
                             (RebarXContent.RecognizeAgainAction, RebarXContent.RecognizeAgainText));
            }
        }

        [Fact]
        public void Recognize_on_the_first_open_shows_the_tree_once_the_workbook_holds_the_tables()
        {
            var reader = new Reader();
            using (var content = new RebarXContent(null, reader))
            {
                PageAction recognize = Pages(content).Single().EmptyAction;
                // The workbook gains RebarX's seven tables while its window is open.
                reader.Add(RebarXTables.All.Select(t => Example.Table(t.TableId)));
                Press(recognize);

                WindowPage[] pages = Pages(content).ToArray();
                Assert.Equal(Order, pages.Select(p => p.Title));
                Assert.Equal((int?)Example.Rows()[PileTables.Piles].Length, pages.Single(p => p.Id == RebarXContent.PilesPage).Count);
            }
        }

        [Fact]
        public void Recognize_again_with_every_table_gone_returns_to_the_first_open()
        {
            var reader = Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)));
            using (var content = new RebarXContent(null, reader))
            {
                PageAction again = Pages(content).Single(p => p.Id == RebarXContent.PileTypesPage).OtherActions.Single();
                reader.Clear();
                Press(again);

                WindowPage page = Assert.Single(Pages(content));
                Assert.Equal((RebarXContent.NoElementPage, "Start"), (page.Id, page.Title));
            }
        }

        [Fact]
        public void Recognize_asks_the_window_to_redraw_once()
        {
            var context = new LoggingContext();
            using (var content = new RebarXContent(context, new Reader()))
            {
                Press(Pages(content).Single().EmptyAction);
                Assert.Equal(1, context.Redraws);
            }
        }

        [Fact]
        public void A_refused_read_no_longer_tells_the_user_to_close_the_window()
        {
            // Recognize reads again inside the window, so a refused read's words no longer send the user out of it (#992).
            Assert.Equal("The table " + RebarXTables.Piles.DefaultName + " could not be read (Busy).",
                         RebarXContent.Unread(RebarXTables.Piles, ReadResult.Fail(WriteOutcome.Busy, "editing")));
        }

        private static IEnumerable<WindowPage> Pages(RebarXContent content) => content.Content.Groups.Single().Elements.Single().Pages;

        // Presses a page's action as the window does: the place holds the action, and a press runs its job.
        private static void Press(PageAction action) =>
            Assert.True(new ButtonSlot(ButtonScope.Fixed, action.Id, null, action.Action).Press());

        /// <summary>A workbook's tables by id; a table it does not hold is read as <see cref="Outcome"/>.</summary>
        private sealed class Reader : ITableReader
        {
            private readonly Dictionary<string, TableSnapshot> _tables = new Dictionary<string, TableSnapshot>(StringComparer.Ordinal);

            public WriteOutcome Outcome { get; set; } = WriteOutcome.Missing;

            public string Detail { get; set; }

            public static Reader Of(IEnumerable<TableSnapshot> tables)
            {
                var reader = new Reader();
                reader.Add(tables);
                return reader;
            }

            /// <summary>
            /// The workbook as it holds its tables now: each table given takes the place of the one of its id, and the rest
            /// stay.
            /// </summary>
            public void Add(IEnumerable<TableSnapshot> tables)
            {
                foreach (TableSnapshot table in tables) _tables[table.TableId] = table;
            }

            /// <summary>The workbook without a table.</summary>
            public void Clear() => _tables.Clear();

            public ReadResult Read(TableSchema schema)
            {
                TableSnapshot found;
                return _tables.TryGetValue(schema.TableId, out found) ? ReadResult.Of(found) : ReadResult.Fail(Outcome, Detail);
            }
        }

        /// <summary>A window's side that keeps the log's warnings and counts its redraws; it makes no table.</summary>
        private sealed class LoggingContext : mbi.platform.hosting.IShellContext, mbi.platform.modules.IModuleLog
        {
            public List<string> Warnings { get; } = new List<string>();
            public int Redraws { get; private set; }

            public mbi.platform.editing.IWorkbookInfo Workbook => null;
            public mbi.platform.hosting.IShellDispatcher Dispatcher => null;
            public mbi.platform.IDialogs Dialogs => null;
            public mbi.platform.modules.IModuleLog Log => this;
            public void Redraw() => Redraws++;
            public mbi.platform.window.TableView CreateTable(TableSchema schema) => throw new InvalidOperationException("No window.");
            public mbi.platform.drawing.DrawingCanvas CreateCanvas(string caption) => throw new InvalidOperationException("No window.");

            public void Info(string message) { }
            public void Warning(string message) => Warnings.Add(message);
            public void Error(string message, Exception exception) { }
        }
    }
}
