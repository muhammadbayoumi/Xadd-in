using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.rebarx.ui;
using mbi.window.core;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// RebarX's first open, Choose element › Pile (plan #310, part R4 step 2e-2; #1221): the choice the first open offers
    /// beside Recognize this workbook, what its press asks of the host's <see cref="IWorkbookTableCreation"/> (the seven
    /// tables, and the Settings row alone: the owner's answer of 2026-12-20), and what the window shows and tells the user
    /// after each ending of the creation. The creation is a fake that records each call and answers what the test sets.
    /// </summary>
    public class CreateTablesTests
    {
        private static readonly WorkbookRef Workbook = new WorkbookRef("wb-1", "Towers.xlsx");

        [Fact]
        public void The_first_open_offers_Choose_element_with_Pile_alone()
        {
            using (var content = new RebarXContent(null, new Reader(), workbook: Workbook, creation: new Creation()))
            {
                PageChoice choice = FirstPage(content).EmptyChoice;
                Assert.NotNull(choice);
                Assert.Equal(RebarXContent.ChooseElementChoice, choice.Id);
                Assert.Equal(RebarXContent.ChooseElementText, choice.Label);
                PageAction item = Assert.Single(choice.Items);
                Assert.Equal(RebarXContent.PileElementAction, item.Id);
                Assert.Equal(RebarXContent.PileElementText, item.Label);
                Assert.Equal(ButtonEmphasis.Primary, choice.Emphasis);
                // What the four hold: the window core's ids (RebarXFirstVersionTests) and the concept's words (v26, line 169).
                Assert.Equal(("rebarx.choose-element", "Choose element", "rebarx.element.pile", "Pile"),
                             (RebarXContent.ChooseElementChoice, RebarXContent.ChooseElementText,
                              RebarXContent.PileElementAction, RebarXContent.PileElementText));
            }
        }

        [Fact]
        public void Recognize_this_workbook_stays_the_empty_action_beside_the_choice()
        {
            using (var content = new RebarXContent(null, new Reader(), workbook: Workbook, creation: new Creation()))
            {
                WindowPage page = FirstPage(content);
                Assert.Equal(RebarXContent.RecognizeAction, page.EmptyAction.Id);
                Assert.Equal(RebarXContent.NoElementText, page.EmptyText);
                Assert.Equal(RebarXContent.NoElementDetail, page.EmptyDetail);
                // The concept's words (v5.html line 289).
                Assert.Equal("Choose an element to create its tables, or recognize a workbook that RebarX made before.",
                             RebarXContent.NoElementDetail);
            }
        }

        [Fact]
        public void The_tree_offers_no_choice()
        {
            using (var content = new RebarXContent(null, Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId))),
                                                   workbook: Workbook, creation: new Creation()))
            {
                WindowPage[] pages = Pages(content).ToArray();
                Assert.Equal(7, pages.Length);
                Assert.All(pages, p => Assert.Null(p.EmptyChoice));
            }
        }

        [Fact]
        public void Pile_cannot_run_without_the_service()
        {
            using (var content = new RebarXContent(null, new Reader(), workbook: Workbook, creation: null))
                Assert.False(Press(Pile(content)));
        }

        [Fact]
        public void Pile_cannot_run_without_a_workbook()
        {
            var creation = new Creation();
            using (var content = new RebarXContent(null, new Reader(), workbook: null, creation: creation))
                Assert.False(Press(Pile(content)));
            Assert.Empty(creation.Calls);
        }

        [Fact]
        public void Choosing_Pile_creates_the_seven_tables_in_the_presss_workbook()
        {
            var creation = new Creation();
            using (var content = new RebarXContent(null, new Reader(), workbook: Workbook, creation: creation))
            {
                Assert.True(Press(Pile(content)));
                var call = Assert.Single(creation.Calls);
                Assert.Same(Workbook, call.Workbook);
                Assert.Equal(RebarXTables.All.Count, call.Schemas.Count);
                for (int i = 0; i < RebarXTables.All.Count; i++) Assert.Same(RebarXTables.All[i], call.Schemas[i]);
            }
        }

        [Fact]
        public void Choosing_Pile_writes_the_Settings_row_alone()
        {
            var creation = new Creation();
            using (var content = new RebarXContent(null, new Reader(), workbook: Workbook, creation: creation))
            {
                Assert.True(Press(Pile(content)));
                var rows = Assert.Single(creation.Calls).StartingRows;
                Assert.Equal(new[] { RebarXTables.Settings.TableId }, rows.Keys);
                IReadOnlyDictionary<string, CellValue> row = Assert.Single(rows[RebarXTables.Settings.TableId]);
                // Compared with the table's own starting row, never a literal: Settings' columns may grow.
                IReadOnlyDictionary<string, CellValue> expected = RebarXTables.StartingSettingsRow();
                Assert.Equal(expected.OrderBy(e => e.Key, StringComparer.Ordinal), row.OrderBy(e => e.Key, StringComparer.Ordinal));
            }
        }

        [Fact]
        public void After_creation_the_window_shows_RebarXs_tree()
        {
            var context = new Context();
            var reader = new Reader();
            var creation = new Creation { Into = reader };
            using (var content = new RebarXContent(context, reader, workbook: Workbook, creation: creation))
            {
                Assert.True(Press(Pile(content)));
                PageElement element = content.Content.Groups.Single().Elements.Single();
                Assert.Equal("Piles", element.Title);
                Assert.Equal(new[] { RebarXContent.PileTypesPage, RebarXContent.CagePage, RebarXContent.PilesPage,
                                     RebarXContent.PileCapsPage, "title-block", RebarXContent.SchedulePage, RebarXContent.SettingsPage },
                             element.Pages.Select(p => p.Id));
                Assert.Equal(1, context.Redraws);
                Assert.Empty(context.Warnings);
                Assert.Empty(context.Warned);
            }
        }

        [Fact]
        public void Choice_lists_left_out_are_logged_without_a_dialog()
        {
            var context = new Context();
            var reader = new Reader();
            var creation = new Creation
            {
                Into = reader,
                Answer = TableCreationResult.Created(AllNames(), new[] { RebarXTables.Settings.DefaultName }, null, null,
                                                     new[] { "RebarX_Piles[Type]", "RebarX_Settings[Grade]" }),
            };
            using (var content = new RebarXContent(context, reader, workbook: Workbook, creation: creation))
            {
                Assert.True(Press(Pile(content)));
                string warning = Assert.Single(context.Warnings);
                Assert.Equal("RebarX created its tables without the in-cell lists of RebarX_Piles[Type], RebarX_Settings[Grade].", warning);
                Assert.Empty(context.Warned);
                Assert.Equal(RebarXContent.PileTypesPage, Pages(content).First().Id);
            }
        }

        [Fact]
        public void A_single_choice_list_left_out_is_logged_too()
        {
            var context = new Context();
            var reader = new Reader();
            var creation = new Creation
            {
                Into = reader,
                Answer = TableCreationResult.Created(AllNames(), new[] { RebarXTables.Settings.DefaultName }, null, null,
                                                     new[] { "RebarX_Piles[Type]" }),
            };
            using (var content = new RebarXContent(context, reader, workbook: Workbook, creation: creation))
            {
                Assert.True(Press(Pile(content)));
                Assert.Equal("RebarX created its tables without the in-cell lists of RebarX_Piles[Type].", Assert.Single(context.Warnings));
                Assert.Empty(context.Warned);
            }
        }

        [Fact]
        public void Run_refuses_when_it_cannot_run()
        {
            var creation = new Creation();
            Assert.Throws<InvalidOperationException>(() => new RebarXCreate(null, Workbook).Run());
            Assert.Throws<InvalidOperationException>(() => new RebarXCreate(creation, null).Run());
            Assert.Empty(creation.Calls);
        }

        // ---- The press gives the window what Choose element needs ----

        [Fact]
        public async Task A_press_gives_its_window_the_hosts_table_creation()
        {
            var creation = new Creation();
            var shell = new Shell();
            var module = new RebarXModule();
            module.Initialize(new Host(shell, creation, new Reader()));
            var workbook = new WorkbookRef("wb-2", "Bridges.xlsx");

            await module.RunEntryAsync(new EntryContext(RebarXModule.OpenCommand, workbook, IntPtr.Zero), CancellationToken.None);

            // The window's content, as the shell makes it for the press.
            using (IShellContent content = Assert.Single(shell.Opens).Factory.Create(null))
            {
                PageAction pile = Assert.Single(Assert.Single(content.Content.Groups.Single().Elements.Single().Pages).EmptyChoice.Items);
                Assert.True(Press(pile));

                // The creation goes to the press's workbook, by the host's service.
                Assert.Same(workbook, Assert.Single(creation.Calls).Workbook);
            }
        }

        [Fact]
        public async Task A_host_without_table_creation_opens_the_window_with_Pile_inactive()
        {
            var shell = new Shell();
            var module = new RebarXModule();
            module.Initialize(new Host(shell, null, new Reader()));

            await module.RunEntryAsync(new EntryContext(RebarXModule.OpenCommand, Workbook, IntPtr.Zero), CancellationToken.None);

            using (IShellContent content = Assert.Single(shell.Opens).Factory.Create(null))
            {
                PageAction pile = Assert.Single(Assert.Single(content.Content.Groups.Single().Elements.Single().Pages).EmptyChoice.Items);
                Assert.False(Press(pile));
            }
        }

        [Fact]
        public void Tables_left_without_starting_rows_are_logged_without_a_dialog()
        {
            var context = new Context();
            var reader = new Reader();
            string settings = RebarXTables.Settings.DefaultName;
            var creation = new Creation
            {
                Into = reader,
                Answer = TableCreationResult.Created(AllNames().Where(n => n != settings), null, new[] { settings }, new[] { settings }, null),
            };
            using (var content = new RebarXContent(context, reader, workbook: Workbook, creation: creation))
            {
                Assert.True(Press(Pile(content)));
                string warning = Assert.Single(context.Warnings);
                Assert.Equal("RebarX left the tables already in the workbook as they are, without starting rows: " + settings + ".", warning);
                Assert.Empty(context.Warned);
                Assert.Equal(1, context.Redraws);
            }
        }

        [Theory]
        [InlineData(TableCreationBlock.NamesTaken)]
        [InlineData(TableCreationBlock.ProtectedView)]
        [InlineData(TableCreationBlock.SharedWorkbook)]
        [InlineData(TableCreationBlock.StructureProtected)]
        [InlineData(TableCreationBlock.WorkbookClosed)]
        public void A_blocked_creation_logs_why_warns_once_and_keeps_the_first_open(TableCreationBlock block)
        {
            var context = new Context();
            var reader = new Reader();
            var creation = new Creation
            {
                Into = reader,
                Answer = block == TableCreationBlock.NamesTaken
                    ? TableCreationResult.Blocked(block, sheetsTaken: new[] { "Settings" })
                    : TableCreationResult.Blocked(block),
            };
            using (var content = new RebarXContent(context, reader, workbook: Workbook, creation: creation))
            {
                int reads = reader.Reads;
                Assert.True(Press(Pile(content)));

                string warning = Assert.Single(context.Warnings);
                Assert.Contains("Blocked", warning);
                Assert.Contains(block.ToString(), warning);
                if (block == TableCreationBlock.NamesTaken) Assert.Contains("Settings", warning);
                var dialog = Assert.Single(context.Warned);
                Assert.Equal((RebarXCreate.CreateFailedTitle(RebarXModule.Name), RebarXCreate.CreateFailedBody), dialog);

                Assert.Equal(RebarXContent.NoElementPage, Assert.Single(Pages(content)).Id);
                Assert.Equal(reads, reader.Reads);
                Assert.Equal(0, context.Redraws);
            }
        }

        [Fact]
        public void A_failed_creation_logs_the_errors_type_and_the_sheets_left_warns_once_and_recognizes()
        {
            string message = "Could not save C:" + '\\' + "x";
            var context = new Context();
            var reader = new Reader();
            var creation = new Creation
            {
                Answer = TableCreationResult.Failed(new InvalidCastException(message), new[] { "Pile types" }, null, null),
            };
            using (var content = new RebarXContent(context, reader, workbook: Workbook, creation: creation))
            {
                int reads = reader.Reads;
                Assert.True(Press(Pile(content)));

                string warning = Assert.Single(context.Warnings);
                Assert.Contains("Failed", warning);
                Assert.Contains(nameof(InvalidCastException), warning);
                Assert.Contains("'Pile types'", warning);
                Assert.DoesNotContain(message, warning);
                Assert.DoesNotContain("C:" + '\\', warning);
                var dialog = Assert.Single(context.Warned);
                Assert.Equal((RebarXCreate.CreateFailedTitle(RebarXModule.Name), RebarXCreate.CreateFailedBody), dialog);
                // Recognized: the tables were read again with the bar schedule (#1097), and the window asked to redraw.
                Assert.Equal(reads + RebarXTables.All.Count + 1, reader.Reads);
                Assert.Equal(1, context.Redraws);
            }
        }

        [Fact]
        public void A_creation_that_throws_logs_its_type_and_warns_once()
        {
            var context = new Context();
            var reader = new Reader();
            var creation = new Creation { Throw = new TimeoutException("C:" + '\\' + "x") };
            using (var content = new RebarXContent(context, reader, workbook: Workbook, creation: creation))
            {
                WindowContent before = content.Content;
                int reads = reader.Reads;
                Assert.True(Press(Pile(content)));

                string warning = Assert.Single(context.Warnings);
                Assert.Equal("RebarX could not create its tables (the creation threw " + nameof(TimeoutException) + ").", warning);
                var dialog = Assert.Single(context.Warned);
                Assert.Equal((RebarXCreate.CreateFailedTitle(RebarXModule.Name), RebarXCreate.CreateFailedBody), dialog);
                Assert.Same(before, content.Content);
                Assert.Equal(reads, reader.Reads);
                Assert.Equal(0, context.Redraws);
            }
        }

        [Fact]
        public void WhyNotCreated_names_each_list_and_never_the_message()
        {
            Assert.Equal("Blocked, NamesTaken, names taken 'RebarX_Piles', 'Zones'",
                         RebarXCreate.WhyNotCreated(TableCreationResult.Blocked(TableCreationBlock.NamesTaken, namesTaken: new[] { "RebarX_Piles", "Zones" })));
            Assert.Equal("Blocked, NamesTaken, sheets taken 'Settings'",
                         RebarXCreate.WhyNotCreated(TableCreationResult.Blocked(TableCreationBlock.NamesTaken, sheetsTaken: new[] { "Settings" })));
            Assert.Equal("Failed, InvalidOperationException, sheets left 'Piles', 'Cage'",
                         RebarXCreate.WhyNotCreated(TableCreationResult.Failed(new InvalidOperationException("x"), new[] { "Piles", "Cage" }, null, null)));

            string path = "D:" + '\\' + "jobs" + '\\' + "Towers.xlsx";
            string why = RebarXCreate.WhyNotCreated(TableCreationResult.Failed(new System.IO.IOException("Could not open " + path), null, null, null));
            Assert.Equal("Failed, IOException", why);
            Assert.DoesNotContain(path, why);
        }

        [Fact]
        public void The_dialogs_words_name_the_module()
        {
            Assert.Equal("RebarX couldn't create its tables", RebarXCreate.CreateFailedTitle("RebarX"));
            Assert.Equal("RebarX's tables were not created. The reason is in the Log Viewer.", RebarXCreate.CreateFailedBody);
        }

        private static IEnumerable<string> AllNames() => RebarXTables.All.Select(t => t.DefaultName);

        private static WindowPage FirstPage(RebarXContent content) => Assert.Single(Pages(content));

        private static IEnumerable<WindowPage> Pages(RebarXContent content) => content.Content.Groups.Single().Elements.Single().Pages;

        private static PageAction Pile(RebarXContent content) => Assert.Single(FirstPage(content).EmptyChoice.Items);

        // Presses an item as the window does: the place holds the action, and a press runs its job when it can.
        private static bool Press(PageAction action) => new ButtonSlot(ButtonScope.Fixed, action.Id, null, action.Action).Press();

        /// <summary>A workbook's tables by id, which may gain tables after it is made; it counts its reads.</summary>
        private sealed class Reader : ITableReader
        {
            private readonly Dictionary<string, TableSnapshot> _tables = new Dictionary<string, TableSnapshot>(StringComparer.Ordinal);

            public int Reads { get; private set; }

            public static Reader Of(IEnumerable<TableSnapshot> tables)
            {
                var reader = new Reader();
                reader.Add(tables);
                return reader;
            }

            public void Add(IEnumerable<TableSnapshot> tables)
            {
                foreach (TableSnapshot table in tables) _tables[table.TableId] = table;
            }

            public ReadResult Read(TableSchema schema)
            {
                Reads++;
                TableSnapshot found;
                return _tables.TryGetValue(schema.TableId, out found) ? ReadResult.Of(found) : ReadResult.Fail(WriteOutcome.Missing, null);
            }
        }

        /// <summary>
        /// The host's table creation: records each call, answers <see cref="Answer"/> (every table created, the Settings row
        /// written, by default) or throws <see cref="Throw"/>, and, when <see cref="Into"/> is set and it answers Created,
        /// puts the example's table of each schema into that reader, as a workbook that gained them.
        /// </summary>
        private sealed class Creation : IWorkbookTableCreation
        {
            public List<(WorkbookRef Workbook, IReadOnlyList<TableSchema> Schemas,
                         IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> StartingRows)> Calls { get; }
                = new List<(WorkbookRef, IReadOnlyList<TableSchema>, IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>>)>();

            public TableCreationResult Answer { get; set; } =
                TableCreationResult.Created(AllNames(), new[] { RebarXTables.Settings.DefaultName }, null, null, null);

            public Exception Throw { get; set; }

            public Reader Into { get; set; }

            public TableCreationResult Create(WorkbookRef workbook, IReadOnlyList<TableSchema> schemas,
                                              IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> startingRows)
            {
                Calls.Add((workbook, schemas, startingRows));
                if (Throw != null) throw Throw;
                if (Into != null && Answer.Status == TableCreationStatus.Created) Into.Add(schemas.Select(t => Example.Table(t.TableId)));
                return Answer;
            }
        }

        /// <summary>The shell as RebarX's entry reaches it: it records each window it is asked to open.</summary>
        private sealed class Shell : IShell
        {
            public List<(IShellContentFactory Factory, WorkbookRef Workbook)> Opens { get; } = new List<(IShellContentFactory, WorkbookRef)>();

            public void OpenOrActivate(IShellContentFactory factory, WorkbookRef workbook) => Opens.Add((factory, workbook));
        }

        /// <summary>
        /// The host as RebarX's entry asks it: its shell, the reader of its workbooks' tables, and the table creation the test
        /// gives. A service it has none of answers false.
        /// </summary>
        private sealed class Host : IModuleHost
        {
            private readonly IWorkbookTableCreation _creation;
            private readonly Reader _reader;

            public Host(IShell shell, IWorkbookTableCreation creation, Reader reader)
            {
                Shell = shell;
                _creation = creation;
                _reader = reader;
            }

            public IModuleLog Log => null;
            public IDialogs Dialogs => null;
            public IUiDispatcher Ui => null;
            public CancellationToken ShutdownToken => CancellationToken.None;
            public Version HostVersion { get; } = new Version(1, 0, 1, 0);
            public IShell Shell { get; }

            public bool TryGetService<T>(out T service) where T : class
            {
                if (typeof(T) == typeof(IWorkbookTables)) service = (T)(object)new Tables(_reader);
                else if (typeof(T) == typeof(IWorkbookTableCreation)) service = _creation as T;
                else service = null;
                return service != null;
            }
        }

        /// <summary>The host's read of a workbook's tables: the one reader the test gave, whichever workbook is asked for.</summary>
        private sealed class Tables : IWorkbookTables
        {
            private readonly ITableReader _reader;

            public Tables(ITableReader reader)
            {
                _reader = reader;
            }

            public ITableReader ReaderFor(WorkbookRef workbook) => _reader;
        }

        /// <summary>The window's side as far as the press reaches it: its log's warnings, its Warn dialogs and its redraws.</summary>
        private sealed class Context : IShellContext, IModuleLog, IDialogs
        {
            public List<string> Warnings { get; } = new List<string>();
            public List<(string Title, string Message)> Warned { get; } = new List<(string Title, string Message)>();
            public int Redraws { get; private set; }

            public IWorkbookInfo Workbook => null;
            public IShellDispatcher Dispatcher => null;
            public IDialogs Dialogs => this;
            public IModuleLog Log => this;
            public void Redraw() => Redraws++;
            public TableView CreateTable(TableSchema schema) => throw new InvalidOperationException("No window here.");
            public mbi.platform.drawing.DrawingCanvas CreateCanvas(string caption) => throw new InvalidOperationException("No window here.");
            public ChoiceRow CreateChoiceRow(string label) => throw new InvalidOperationException("No window here.");

            public void Info(string message) { }
            public void Warning(string message) => Warnings.Add(message);
            public void Error(string message, Exception exception) { }

            public void Inform(string title, string message) { }
            public void Warn(string title, string message) => Warned.Add((title, message));
            public bool Confirm(string title, string message, string confirmLabel) => false;
            public void Success(string title, string message) { }
            public bool Confirm(string title, string message, string confirmLabel, ButtonEmphasis emphasis) => false;
            public string ChooseFolder(string title) => null;
            public string SaveFile(string title, string fileName, string filter) => null;
            // Named as its interface's, since the log's Error of two other arguments stands in the way.
            void IDialogs.Error(string title, string message) { }
        }
    }
}
