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
    /// RebarX's window content, R4 step 1 (#310): the first open of a workbook without RebarX's tables, and the tree of a
    /// workbook with them. The page bodies are the window's tables, which only a window makes: PageBodyTests make them in a
    /// window never shown, and the gallery's RebarX scenarios draw them (tools/gallery/RebarXScenarios.cs).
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
                Assert.Same(mbi.platform.validation.FindingSet.Empty, content.ValidateAsync(null, CancellationToken.None).Result);
            }
        }

        [Fact]
        public void A_table_not_read_says_whether_it_is_missing_or_was_refused()
        {
            Assert.Equal("The table RebarX_Piles is not in this workbook.",
                         RebarXContent.Unread(RebarXTables.Piles, ReadResult.Fail(WriteOutcome.Missing, null)));
            Assert.Equal("The table RebarX_Piles could not be read (Busy). Close RebarX's window and open it again to read it again.",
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

        private static IEnumerable<WindowPage> Pages(RebarXContent content) => content.Content.Groups.Single().Elements.Single().Pages;

        /// <summary>A workbook's tables by id; a table it does not hold is read as <see cref="Outcome"/>.</summary>
        private sealed class Reader : ITableReader
        {
            private readonly Dictionary<string, TableSnapshot> _tables = new Dictionary<string, TableSnapshot>(StringComparer.Ordinal);

            public WriteOutcome Outcome { get; set; } = WriteOutcome.Missing;

            public string Detail { get; set; }

            public static Reader Of(IEnumerable<TableSnapshot> tables)
            {
                var reader = new Reader();
                foreach (TableSnapshot table in tables) reader._tables[table.TableId] = table;
                return reader;
            }

            public ReadResult Read(TableSchema schema)
            {
                TableSnapshot found;
                return _tables.TryGetValue(schema.TableId, out found) ? ReadResult.Of(found) : ReadResult.Fail(Outcome, Detail);
            }
        }

        /// <summary>A window's side that keeps the log's warnings; it makes no table.</summary>
        private sealed class LoggingContext : mbi.platform.hosting.IShellContext, mbi.platform.modules.IModuleLog
        {
            public List<string> Warnings { get; } = new List<string>();

            public mbi.platform.editing.IWorkbookInfo Workbook => null;
            public mbi.platform.hosting.IShellDispatcher Dispatcher => null;
            public mbi.platform.IDialogs Dialogs => null;
            public mbi.platform.modules.IModuleLog Log => this;
            public void Redraw() { }
            public mbi.platform.window.TableView CreateTable(TableSchema schema) => throw new InvalidOperationException("No window.");

            public void Info(string message) { }
            public void Warning(string message) => Warnings.Add(message);
            public void Error(string message, Exception exception) { }
        }
    }
}
