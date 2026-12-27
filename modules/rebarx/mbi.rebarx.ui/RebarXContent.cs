using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using mbi.window.core;
using mbi.window.pages;
using TypedRow = mbi.rebarx.ui.results.TypedRow;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// RebarX's window content, R4 steps 1 to 2d of plan #310: the tree, a read view of each input table and of the bar
    /// schedule, and Calculate, which writes the BBS sheet from the status line. The ten tables are read when the window
    /// opens (UI thread) and again at each Recognize, since pressing RebarX again only brings the window forward (#992):
    /// "Recognize this workbook" on the first open's page, and "Recognize again" in each
    /// page's ⋯ More (A2.5). With none of them in the workbook the window shows the concept's first open, "No RebarX
    /// element in this workbook" (v26): Choose element › Pile creates the ten tables and the Settings row, then recognizes
    /// the workbook (step 2e, <see cref="RebarXCreate"/>).
    /// With any of them it shows RebarX › Piles › Pile types · Cage · Piles · Pile caps · Bar schedule · Settings (the
    /// concept's order, Pile caps after #788, Settings last as v22 has it). In the tree the four input pages sit under the
    /// heading Input, Bar schedule under Output, and Settings is last under none, after a line (R4 step 2c; the Bar
    /// schedule page, part 2d). Cage holds the three zone tables of one pile type, one under the other: the first type's zones at
    /// the open, and those of the type chosen since (<see cref="ChooseCageType"/>; the owner's choice over v26's per-type switch,
    /// #310 -7881533718, #1299 part b), each table showing that type's rows alone, and a row added in one taking that type and its
    /// next No. While Pile types holds no type, Cage's body is the Pile types table itself. A page's
    /// tables are made when the shell asks for its body, never at <see cref="IShellContentFactory.Create"/>, when the window
    /// has no view yet (#975), in a container the content keeps and fills again at a Recognize. The window disposes the
    /// bodies it made, and the content the tables it replaces in them, so the content holds nothing more to dispose.
    /// <para>
    /// Calculate is the tree's one item in the status line, where the owner chose it (#310 -7749859719); the first open has
    /// none. Its press writes the "RebarX BBS" sheet of the tables read (<see cref="RebarXCalculate"/>) and tells the user
    /// how that ended.
    /// </para>
    /// <para>
    /// Bar schedule shows the table Calculate wrote on that sheet (<see cref="BbsTable"/>, part 2d, #1097): read with the ten
    /// tables at the open and at each Recognize, and again after each press that writes the sheet. It is Calculate's output
    /// and none of RebarX's tables: it takes no data, even where the host gives its store, as a value typed there would be
    /// lost at the next Calculate; a workbook that holds it alone has no RebarX element; and neither Calculate nor the
    /// Drawing tab takes it, so its read is kept apart from the ten tables' reads.
    /// </para>
    /// <para>
    /// The side pane's Drawing tab shows a pile type's elevation and sections, drawn from the tables read
    /// (<see cref="RebarXDrawingTab"/>, T6b of #1167): Pile types, Cage and Piles open with it; the first open has no tab.
    /// A Calculate that writes the BBS opens it, so the user sees that the pane has content (#1287).
    /// </para>
    /// <para>
    /// The window takes data (#1277 part 3, #1285) where the host gives its table store (<see cref="IWorkbookTableStore"/>)
    /// and the press a workbook: one <see cref="EditService"/> over the ten tables writes what is typed in each table found
    /// (<see cref="TableEdits"/>), each keyed table has its Add button, its «*» row and its empty state's words
    /// (<see cref="RebarXWords"/>), Settings takes its values as Sets, and the store's change signal (150 ms, #139) brings
    /// the sheet's changes into the tables, the counts and the Drawing tab with no Recognize. The wiring is per table view,
    /// whatever page holds it and whatever rows it shows (#1285's comments). Without a store the window only reads, as before.
    /// </para>
    /// </summary>
    internal sealed class RebarXContent : IShellContent
    {
        internal const string GroupId = RebarXPages.GroupId;
        internal const string Glyph = RebarXPages.Glyph;
        internal const string ElementId = RebarXPages.ElementId;
        internal const string NoElementPage = "no-element";
        // The page tree is RebarXPages' (#2066). These names stand for it until this class goes (#1956 task 12).
        internal const string PileTypesPage = RebarXPages.PileTypesPage;
        internal const string CagePage = RebarXPages.CagePage;
        internal const string PilesPage = RebarXPages.PilesPage;
        internal const string PileCapsPage = RebarXPages.PileCapsPage;
        internal const string SchedulePage = RebarXPages.SchedulePage;
        internal const string SettingsPage = RebarXPages.SettingsPage;
        internal const string InputSection = RebarXPages.InputSection;
        internal const string OutputSection = RebarXPages.OutputSection;

        // Recognize reads the ten tables again (#992): the first open's action, "Recognize this workbook", whose id is the
        // window core's tests' (RebarXFirstVersionTests), and each page's action in ⋯ More, "Recognize again" (concept v26,
        // review-v26.html line 133).
        internal const string RecognizeAction = "rebarx.recognize";
        internal const string RecognizeText = "Recognize this workbook";
        internal const string RecognizeAgainAction = "rebarx.recognize-again";
        internal const string RecognizeAgainText = "Recognize again";

        // Calculate, the one item of the tree's status line: the owner's place for it (#310 -7749859719). The id is its
        // button's too, since the item runs a press.
        internal const string CalculateAction = "rebarx.calculate";

        // The first open's drop-down, Choose element ▾, with its one item, Pile (step 2e, #1221). The ids are the window core's
        // tests' and the gallery's (RebarXFirstVersionTests, WindowScenarios); the words are the concept's (v26,
        // review-v26.html line 169), and the sentence under the heading is the concept's too (v5.html line 289).
        internal const string ChooseElementChoice = "rebarx.choose-element";
        internal const string ChooseElementText = "Choose element";
        internal const string PileElementAction = "rebarx.element.pile";
        internal const string PileElementText = "Pile";
        internal const string NoElementDetail = "Choose an element to create its tables, or recognize a workbook that RebarX made before.";

        /// <summary>The first open's words, the concept's (v26).</summary>
        internal const string NoElementText = "No RebarX element in this workbook";

        /// <summary>
        /// The first open's tree, RebarX › This workbook › Start: the owner's words (#310 -7881554240), until #296 writes the
        /// window's words.
        /// </summary>
        internal const string NoElementTitle = "This workbook";

        internal const string NoElementPageTitle = "Start";

        private readonly IShellContext _context;
        private readonly ITableReader _reader;
        // Calculate: writes the BBS sheet of the tables read, through the host's result sheets.
        private readonly RebarXCalculate _calculate;
        // Choose element › Pile: creates the ten tables and the Settings row, through the host's table creation.
        private readonly RebarXCreate _create;
        // The first open's choice, built once: a page's actions are kept while their work may run (WindowPage).
        private readonly PageChoice _chooseElement;
        // The ten tables as they were read last: at the open, then at each Recognize.
        private IReadOnlyDictionary<TableSchema, ReadResult> _reads;
        // The bar schedule Calculate wrote, as read last (#1097): at the open, at each Recognize, and after each press that
        // writes it. Not one of _reads, which Calculate and the Drawing tab take whole as their inputs (RebarXInputs.Usable,
        // SnapshotOf): a schedule refused would stop the drawing, and each write would change the drawing's fingerprint.
        private ReadResult _bbs;
        // Calculate's item in the status line, one for the content's life: its words are set again at each read and after each
        // press, and the window reads them when it redraws, as the core gives no signal (StatusItem).
        private readonly StatusItem _calculateItem;
        // Each body the window asked for, by page id: the container the window keeps, whose tables a Recognize fills again.
        private readonly Dictionary<string, Panel> _bodies = new Dictionary<string, Panel>(StringComparer.Ordinal);
        // The Drawing tab's body: made when the window asks for it, and filled again at each Recognize.
        private readonly RebarXDrawingTab _drawing;
        // The core's results the input pages show beside their inputs (#1378 part 2), from the reads now.
        private readonly RebarXResults _results;
        private readonly RebarXReads _core;
        // What the window writes through (#1285): null where the host has no table store, or the press no workbook, and the
        // window then only reads.
        private readonly EditService _edits;
        private readonly UndoSteps _undo;
        // The page a step's key was pressed on; null once the key is answered.
        private string _stepPage;
        private string _answerPage;
        private PageBanner _undoAnswer;
        // The grid and the cell that had the keys last (FocusTable).
        private DataGridView _lastGrid;
        private DataGridViewCell _lastCell;
        // The store's change signal, disposed with the content; null where there is none.
        private readonly IDisposable _watch;
        // The findings of the tables the service holds (#870 part 3): stage 1, the tables' own checks, and stage 2, RebarX's
        // (ValidateAsync), run after each change once the host's debounce ends. Null where there is no service, or the context
        // gives no scheduler (tests, the gallery), and then nothing is checked.
        private readonly Validator _validator;
        // The same findings on the window's thread, which every view reads (#1956 task 1); null where there is no validator.
        private readonly WindowFindings _findings;
        // The Issues tab and its status item (#1438), where the tables are checked; null where they are not.
        private readonly RebarXIssuesTab _issues;
        // Each table view's connection to the service, disposed with its view or with the content.
        private readonly List<IDisposable> _attached = new List<IDisposable>();
        // Asks the module whether this workbook has had its undo notice in this Excel session (#1285 rule 9): true once.
        private readonly Func<bool> _claimUndoNotice;
        // Whether the window has written in this content: the notice is asked for at the first write only.
        private bool _wrote;
        // The page that shows the undo notice, or null while none does.
        private string _noticePage;
        // Whether Cage's page shows the Warning that Pile types was not read, as the content showed it (#1299 part c, ruling
        // 6); and whether the window's × closed it while Pile types was not read: it stays closed until Pile types is read.
        private bool _typesWarned;
        private bool _typesWarningClosed;
        // The type Pile types' banner leads on to the cage of, null while it shows none; and whether the window's x closed it.
        private string _leadsToCage;
        private bool _leadClosed;
        // What the service's store last gave for each table, kept by KeptReads: a table it could not read keeps its outcome
        // here, as Current does not hold it. Null where there is no service.
        private readonly KeptReads _kept;
        // Pile types' views now shown: their italic Cover and Pile count follow Settings and Piles (#1318's gate, quality S2).
        private readonly List<TableView> _typeViews = new List<TableView>();
        // The pile type Cage shows the zones of (#1299 part b): Pile types' first mark by the open's rule (KeepCageType), or the
        // one chosen since (ChooseCageType). Null where there is no type to choose.
        private string _cageType;
        // The last type chosen, kept while there is none to choose: Excel refuses Pile types while a cell in it is being edited,
        // and once it is read again Cage is back on the type the user was on, not on the first (KeepCageType, #1299 part c).
        private string _lastCageType;
        // The zone views now shown, each with its table and its empty state's Add: their rows are the chosen type's, and follow a
        // change of it, and so do the words they say while they show none.
        private readonly List<(TableView View, TableSchema Zones)> _zoneViews = new List<(TableView, TableSchema)>();

        // Views whose results wait for their page to show again: it was out of the window at a change (RecomputeResults).
        private readonly HashSet<TableView> _waiting = new HashSet<TableView>();
        // The views now shown with a list column, each with its table: their lists follow the tables they come from.
        private readonly List<(TableView View, TableSchema Schema)> _listViews = new List<(TableView, TableSchema)>();
        // Every view now shown, each with its table: an Issues row goes to its cell through it (GoTo, #1438).
        private readonly List<(TableView View, TableSchema Schema)> _views = new List<(TableView, TableSchema)>();
        // Cage's row of pile types now shown, above its three tables (#1299 part c); null while no Cage body holds one.
        private ChoiceRow _typeRow;
        private NumberFormatInfo _cageNumbers;
        // The types the drawings of the content's read leave out, and the read they are of (LeftOut): worked out once for each
        // read, with no scene drawn.
        private RebarXRead _leftOutOf;
        private IReadOnlyList<PileLeftOut> _leftOut;
        // A Recognize is reading the tables again: the service's reload is the Recognize's one read of each table, and its
        // ModelChanged is not the content's to follow, since the Recognize makes the reads from it.
        private bool _recognizing;
        private bool _disposed;

        /// <summary>
        /// Reads RebarX's ten tables through <paramref name="reader"/>, as each Recognize does again; a null reader (a host
        /// without one) finds none. <paramref name="context"/> makes the pages' tables, and is null only where no window is
        /// (tests). <paramref name="sheets"/>, <paramref name="hasher"/> and <paramref name="workbook"/> are what Calculate
        /// needs of the host and of the press (<see cref="RebarXCalculate"/>): each is null where there is none, and its item
        /// is then inactive. <paramref name="clock"/> gives the moment of a write; where none is given, it is the wall clock's.
        /// <paramref name="creation"/> is what Choose element creates through, null where the host has none; its item is then
        /// inactive. <paramref name="store"/> is what the window writes through (#1285): with it, a workbook and a hasher, the
        /// tables take data; without one of them they only show. <paramref name="claimUndoNotice"/> answers true the first time
        /// the window writes in this workbook in this Excel session (the module keeps it); null shows no notice.
        /// </summary>
        internal RebarXContent(IShellContext context, ITableReader reader, IResultSheets sheets = null, IContentHasher hasher = null,
                               WorkbookRef workbook = null, Func<DateTimeOffset> clock = null, IWorkbookTableCreation creation = null,
                               IWorkbookTableStore store = null, Func<bool> claimUndoNotice = null)
        {
            // Before the core first reads a table: whether the project's name fits its block is measured with it (#2486).
            SheetFont.From(SheetFontFile.Read);
            _context = context;
            _reader = reader;
            _calculate = new RebarXCalculate(sheets, hasher, workbook, clock ?? (() => DateTimeOffset.Now));
            // At an open the item always says the inputs changed: the stamp of a sheet written before is not read back.
            _calculateItem = new StatusItem(CalculateAction, RebarXCalculate.InputsChangedText, StatusTone.Neutral,
                action: new ButtonAction(Calculate, () => _calculate.CanRun(_reads)));
            _create = new RebarXCreate(creation, workbook);
            _core = new RebarXReads(hasher, context?.Log, () => _reads) { Typed = () => _typed };
            _results = new RebarXResults(_core);
            // The tab's export writes the sheet of the tables read now, and its "Saved" item joins the status line (#1315).
            // It draws from the results' own read of the tables: one schedule for each change (#1377 task 5, -7961871097).
            _drawing = new RebarXDrawingTab(context, _core.ReadOf, () => _reads, () =>
            {
                // The pages are made again, so a banner closed by the window's × stays closed (rule 9), as at Recognize.
                ForgetClosedNotice();
                ForgetClosedWarning();
                BuildContent();
                _context?.Redraw();
            });
            _drawing.NameOfTable = id => string.Join(" · ", new[] { SectionOf(id) == null ? null : TitleOf(SectionOf(id)), RebarXPages.CaptionOf(id) }.Where(n => n != null));
            // Primary, as the concept draws Choose element ▾ (v5.html line 290); its item, as Calculate's, has no whyNot.
            _chooseElement = new PageChoice(ChooseElementChoice, ChooseElementText, null,
                new[] { new PageAction(PileElementAction, PileElementText, null, new ButtonAction(CreatePile, () => _create.CanRun)) },
                ButtonEmphasis.Primary);
            _claimUndoNotice = claimUndoNotice;
            // One service per window (#1285 rule 2); none where the host cannot write. Its reload is the open's one read of
            // each table, and the reads are made from it (#1318's gate, performance S1); without it the reader reads them.
            if (store != null && workbook != null && hasher != null)
            {
                _kept = new KeptReads(store.StoreFor(workbook));
                _edits = new EditService(RebarXTables.All, _kept, hasher);
                _edits.Reload();
                _reads = ReadsOfService();
                _edits.ModelChanged += OnModelChanged;
                _undo = new UndoSteps(_edits, null, null, null, _context?.Dispatcher == null ? null : (Action<Action>)_context.Dispatcher.Post);
                _undo.Answered += OnUndoAnswered;
                // Live follow (rule 10): the store's own debounce (150 ms); the reads are posted through the window's
                // dispatcher, never run inside the store's signal (#1282's gate, SHOULD-2). No dispatcher, no window to follow.
                if (_context?.Dispatcher != null) _watch = store.WatchChanges(workbook, RebarXTables.All, TablesChanged);
                // The findings reach the views through the window's dispatcher, and the validator records a failed run in the
                // module's log, so a context without either has none.
                IValidationScheduler scheduler = _context.ValidationScheduler();
                if (scheduler != null && _context.Dispatcher != null && _context.Log != null)
                {
                    _validator = new Validator(_edits, ValidateAsync, SectionOf, scheduler, _context.Log, ShellContextValidation.Debounce);
                    _findings = new WindowFindings(_validator, _edits, _context.Dispatcher);
                }
                _typedWait = scheduler;
                if (_validator != null)
                    _issues = new RebarXIssuesTab(_context, _findings, SectionOf, TitleOf, RebarXPages.CaptionOf, GoTo, _validator.Start, CageHasNoType, _edits, NotRead);
                if (_issues != null) _drawing.ShowWhatStops = _issues.ShowWhatStops;
                _drawing.Exporting = EndTypedRow;
            }
            else _reads = ReadAll();
            _bbs = ReadBbs();
            KeepCageType();
            BuildContent();
            // The first run, with no debounce, once the open's read has landed above (design-shell 6.4 step 2), never before.
            _validator?.Start();
        }

        /// <summary>
        /// The findings every view of RebarX reads (#870 parts 4-6; design-shell 6.2): the validator's; null where nothing is
        /// checked (<see cref="_validator"/>).
        /// </summary>
        internal IFindingsView Findings => _findings;

        /// <summary>
        /// Goes to the cell an entity names, for an Issues row (#1438): Cage first shows the type of a zone row of a type it
        /// does not show (#1299 part b), then the page that shows the table opens and its view puts the cursor on the cell
        /// (<see cref="TableView.GoTo"/>). <see cref="TableGoTo.NotThisTable"/> where the entity names no table a page shows.
        /// </summary>
        internal TableGoTo GoTo(EntityRef entity) => GoToRow(entity, null);

        // With "at", the very row an undo names, which tells rows with no name apart.
        private TableGoTo GoToRow(EntityRef entity, RowRef at)
        {
            string tableId, key, header;
            if (_context == null || !TableEntities.TryRead(entity, out tableId, out key, out header)) return TableGoTo.NotThisTable;
            string page = SectionOf(tableId);
            if (page == null) return TableGoTo.NotThisTable;
            TableSchema zones = RebarXPages.Of(CagePage).Tables.Select(t => t.Schema).FirstOrDefault(z => z.TableId == tableId);
            if (zones != null && key != null) ShowTypeOf(zones, key, header, at);
            _context.ShowPage(page);
            // With no pile type Cage shows its empty state, and its zone tables wait unseen (CageHasNoType).
            if (zones != null && CageHasNoType()) return TableGoTo.NotThisTable;
            TableView view = _views.FirstOrDefault(v => string.Equals(v.Schema.TableId, tableId, StringComparison.Ordinal)).View;
            return view == null ? TableGoTo.NotThisTable : view.GoTo(entity, at);
        }

        /// <summary>Whether an Issues row can go to an entity: it names a table a page shows (<see cref="GoTo"/>).</summary>
        internal static bool CanGoTo(EntityRef entity)
        {
            string tableId, key, header;
            return TableEntities.TryRead(entity, out tableId, out key, out header) && SectionOf(tableId) != null;
        }

        // A zone row of a type Cage does not show: Cage shows that type, as a choice of it does (ChooseCageType), so its zones
        // hold the row. The row's type is the last read's; a type Pile types no longer holds leaves the choice as it is.
        private void ShowTypeOf(TableSchema zones, string key, string header, RowRef at)
        {
            ReadResult read = ReadOf(zones);
            if (!read.Found) return;
            RowSnapshot row = at == null ? read.Snapshot.RowNamed(key, header) : read.Snapshot.Rows.FirstOrDefault(r => r.SheetRow == at.SheetRow);
            if (row == null) return;
            CellValue type = row[RebarXTables.HeaderOf(zones.TableId, PileTables.Type)];
            if (IsChosenType(type)) return;
            string mark = PileInput.MarkOf(type);
            if (mark.Length > 0 && CageTypes().Contains(mark, PileMarks.Comparer)) ChooseCageType(mark);
        }

        // The tables the checks ran without (#1805): one of the piles' seven that the service holds no read of, and one of the
        // sheet's blocks' three where Excel refused it. A workbook made before those three lacks them rightly.
        private IReadOnlyList<string> NotRead() =>
            RebarXTables.All.Where(schema => !_edits.Current.Tables.ContainsKey(schema.TableId)
                                             && (RebarXTables.BbsTables.Contains(schema)
                                                 || _kept.Last(schema.TableId) is ReadResult last && last.Outcome != WriteOutcome.Missing))
                            .Select(schema => schema.TableId).ToList();

        /// <summary>The page that shows a table (<see cref="RebarXPages.SectionOf"/>).</summary>
        internal static string SectionOf(string tableId) => RebarXPages.SectionOf(tableId);

        // The ten tables as the workbook holds them now.
        private IReadOnlyDictionary<TableSchema, ReadResult> ReadAll()
        {
            var reads = new Dictionary<TableSchema, ReadResult>();
            // Synchronous COM on the press's path (profile §2, #56): bounded at ten tables, each one header, one body and one
            // formula read of its ListObject (ITableReader); Excel in edit mode answers Busy at once instead of waiting (#963).
            foreach (TableSchema schema in RebarXTables.All)
            {
                ReadResult read = _reader?.Read(schema) ?? ReadResult.Fail(WriteOutcome.Missing, null);
                Note(schema, read);
                reads[schema] = read;
            }
            return reads;
        }

        // The ten tables as the service's reload just read them, one read each: a table it holds is its Current, and one it
        // could not read says why, as ReadAll's read would.
        private IReadOnlyDictionary<TableSchema, ReadResult> ReadsOfService()
        {
            var reads = new Dictionary<TableSchema, ReadResult>();
            foreach (TableSchema schema in RebarXTables.All)
            {
                ReadResult last = _kept.Last(schema.TableId);
                TableSnapshot table;
                ReadResult read = last != null && !last.Found ? last
                    : _edits.Current.Tables.TryGetValue(schema.TableId, out table) ? ReadResult.Of(table)
                    : ReadResult.Fail(WriteOutcome.Missing, null);
                Note(schema, read);
                reads[schema] = read;
            }
            return reads;
        }

        // The bar schedule as the workbook holds it now, through the reader, with or without a store: the store writes
        // RebarX's input tables alone. One read more on the press's path, of the one table Calculate writes.
        private ReadResult ReadBbs()
        {
            ReadResult read = _reader?.Read(BbsTable.Schema) ?? ReadResult.Fail(WriteOutcome.Missing, null);
            Note(BbsTable.Schema, read);
            return read;
        }

        // Why a table was not read goes to the log: the page says only that it was not (#987's gate, SHOULD-1).
        private void Note(TableSchema schema, ReadResult read)
        {
            if (!read.Found && read.Outcome != WriteOutcome.Missing)
                _context?.Log?.Warning("RebarX could not read " + schema.DefaultName + " (" + read.Outcome + "): " + (read.Detail ?? "no detail"));
        }

        // The content the reads give: only a workbook that holds none of the tables is without a RebarX element: a table Excel
        // would not give now (a cell being edited, say) still opens the tree, whose page says so.
        private void BuildContent()
        {
            // Pile types read forgets a × on Cage's Warning (WarnOfTypes); the pages made now say whether the Warning shows.
            if (_reads[RebarXTables.PileTypes].Found) _typesWarningClosed = false;
            _typesWarned = false;
            Content = _reads.Values.All(r => r.Outcome == WriteOutcome.Missing) ? NoElement() : Tree();
        }

        public WindowContent Content { get; private set; }

        /// <summary>The ten tables as they were read last, for tests: at the open, at each Recognize, and as the service follows them.</summary>
        internal IReadOnlyDictionary<TableSchema, ReadResult> Reads => _reads;

        /// <summary>
        /// The page's tables, read: one fills the page; Cage's three share it, each under its heading. A table the workbook
        /// does not hold, or that could not be read, shows its headers and says so under them. They sit in a container the
        /// content keeps, to fill it again at a Recognize; the window owns the container. Null for a page with no tables.
        /// </summary>
        public Control CreatePageBody(string pageId)
        {
            if (RebarXPages.Of(pageId) == null) return null;
            // Made first: outside a window it throws, and no container is kept.
            Control[] made = MakeBody(pageId);
            // The container is the window's body, which stays while a Recognize gives it other tables.
            var container = new PageBody { CommandKey = _undo == null ? (Func<Control, Keys, bool>)null : (target, key) => TakeStep(pageId, target, key) };
            container.Controls.AddRange(made);
            // A page that shows again takes the results that changed while it was out of the window (RecomputeResults).
            container.ParentChanged += (s, e) =>
            {
                if (container.Parent != null) RecomputeWaiting(container);
            };
            _bodies[pageId] = container;
            return container;
        }

        // What a page's body holds: its tables, then the page's legend line (#1377 Q1 A), which names the kinds of value the
        // tables show and hides while they show typed ones alone (TableView.MakeLegend). Added last, the line is docked first:
        // at the top, above the first table, where it stays while Cage's tables scroll under it. Where Pile types holds a type
        // to choose, Cage's row of pile types comes after the line (#1299 part c), so it is docked before it: at the very top,
        // the line under it. The row is made first, as the line names the kinds the row's own line shows too (#1596): a blank
        // Cover's inherited. With no type to choose, Cage draws no row (ruling 6, #1644 -7973764542): its page shows its own
        // empty state in place of the body where Pile types was read and holds none (CageHasNoType), and says why in a Warning
        // where it was not read (TypesWarning).
        private Control[] MakeBody(string pageId)
        {
            var views = new List<TableView>();
            Control made = MakeTables(RebarXPages.Of(pageId).Tables, views);
            if (pageId == PileTypesPage && _edits != null) made = new KeyPanel(made, Keys.Control | Keys.Enter, GoToCageFromRow);
            if (pageId != CagePage || CageTypes().Count == 0) return new[] { made, views[0].MakeLegend(views) };
            ChoiceRow row = CageRow(made);
            return new Control[] { made, views[0].MakeLegend(views, row), row };
        }

        // The page's tables, each also put in views: its one table, which fills the page, or Cage's three, one under the other
        // in a page that scrolls.
        private Control MakeTables(IReadOnlyList<(TableSchema Schema, string Caption)> tables, List<TableView> views)
        {
            if (tables.Count == 1)
            {
                TableView one = View(tables[0].Schema, tables[0].Caption);
                views.Add(one);
                return one;
            }

            // Each table as high as its rows (the owner's fix, #310 -7881554240), one under the other; the page scrolls when
            // they are higher than it.
            var stack = new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1, RowCount = tables.Count, Margin = Padding.Empty,
            };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < tables.Count; i++)
            {
                stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                views.Add(StackView(stack, tables[i].Schema, tables[i].Caption, i));
            }
            Panel page = PageBody.MakeScroll();
            page.Controls.Add(stack);
            return page;
        }

        // One of the tables a page stacks, made and placed in its row: when the page is made, and when the table alone is made
        // again (RemakeTable).
        private TableView StackView(TableLayoutPanel stack, TableSchema schema, string caption, int row)
        {
            TableView view = View(schema, caption);
            // Sized by its own preferred height (its rows), and as wide as the page: a docked table would keep its size.
            view.Dock = DockStyle.None;
            view.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            view.AutoSize = true;
            view.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            view.Margin = Padding.Empty;
            view.UnderAnother = row > 0;
            view.OneOfSeveral = true;
            stack.Controls.Add(view, 0, row);
            return view;
        }

        /// <summary>
        /// The Drawing tab's body (<see cref="RebarXDrawingTab"/>), and the Issues tab's (<see cref="RebarXIssuesTab"/>);
        /// null for any other tab.
        /// </summary>
        public Control CreateTabBody(string tabId) =>
            string.Equals(tabId, RebarXDrawingTab.TabId, StringComparison.Ordinal) ? _drawing.CreateBody(_reads)
            : _issues != null && string.Equals(tabId, RebarXIssuesTab.TabId, StringComparison.Ordinal) ? _issues.CreateBody()
            : null;

        // A page's title, as the tree shows it.
        private string TitleOf(string pageId) => Content?.Page(pageId)?.Title;

        /// <summary>RebarX's checks, stage 2 (#870 part 2): the core's issues as findings. Pure, so it runs off the UI thread.</summary>
        public Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation)
            => Task.FromResult(RebarXFindings.Of(snapshot, cancellation, _typed));

        // The new row the user is typing, whose blank cells are not wrong yet (#1916); read off the UI thread by the checks.
        private volatile TypedRow _typed;
        // The wait after a row was left, and the timer that makes it.
        private IDisposable _leaving;
        private IValidationScheduler _typedWait;

        // Follows the row typed in a view. A row left is judged after the checks' own wait, as its last value is still on its way
        // to Excel when the cursor goes; the next new row typed judges it at once.
        private void FollowTypedRow(TableView view, TableSchema schema)
        {
            view.TypedRowChanged += (s, e) =>
            {
                if (view.TypedRow > 0) SetTyped(new TypedRow(schema.TableId, view.TypedRow));
                else if (_typed?.TableId == schema.TableId) LeaveTyped();
            };
            view.Disposed += (s, e) =>
            {
                if (!_disposed && _typed?.TableId == schema.TableId) LeaveTyped();
            };
        }

        private void LeaveTyped()
        {
            _leaving?.Dispose();
            _leaving = null;
            if (_typedWait == null) SetTyped(null);
            else _leaving = _typedWait.After(ShellContextValidation.Debounce, () => SetTyped(null));
        }

        private void SetTyped(TypedRow typed)
        {
            _leaving?.Dispose();
            _leaving = null;
            if (_disposed || Equals(_typed, typed)) return;
            _typed = typed;
            _validator?.Start();
            // The counts follow from the next turn of the message loop: the change may come inside the grid's own move.
            if (_context?.Dispatcher == null) CountTyped();
            else _context.Dispatcher.Post(CountTyped);
        }

        private void CountTyped()
        {
            if (_disposed) return;
            foreach (TableView view in _typeViews.ToList()) Recompute(view);
        }

        // A press that needs the tables, Calculate or an export: the row being typed is judged in full, now.
        internal void EndTypedRow()
        {
            foreach (TableView view in _typedViews.ToList()) view.EndTypedRow();
            SetTyped(null);
            _core.Refresh();      // the read the sheets were made of counts it from here
        }

        private readonly List<TableView> _typedViews = new List<TableView>();


        /// <summary>Stops following the workbook and detaches every table from the service.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _leaving?.Dispose();
            // Before the service: a run in progress is cancelled, and a result that comes back later is dropped.
            _issues?.Dispose();
            _findings?.Dispose();
            _validator?.Dispose();
            _drawing.Dispose();
            _watch?.Dispose();
            _undo?.Dispose();
            foreach (IDisposable attached in _attached.ToList()) attached.Dispose();
            _attached.Clear();
            if (_edits != null) _edits.ModelChanged -= OnModelChanged;
        }

        // Recognize, and Recognize again: reads the ten tables once more and shows what the workbook holds now, by the
        // open's rule. The window's thread, from the press; the reads are synchronous there, as at the open. Where there is a
        // service, its reload (rule 11) is the one read of each table, and the reads are made from it.
        private void Recognize()
        {
            ForgetClosedNotice();
            ForgetClosedWarning();
            if (_edits != null)
            {
                _recognizing = true;
                try
                {
                    _edits.Reload();
                }
                finally
                {
                    _recognizing = false;
                }
                _reads = ReadsOfService();
            }
            else _reads = ReadAll();
            _bbs = ReadBbs();
            // The chosen type follows the new reads by the open's rule (#1299 part b): the bodies Refill makes again show its zones.
            KeepCageType();
            BuildContent();
            Refill();
            _drawing.Refill(_reads);
            // The window reads Content again: it keeps the open page while the new content holds it, and disposes the body of
            // a page the content no longer holds.
            _context?.Redraw();
        }

        // Fills each body the window still holds with the tables of the new reads. The containers are the window's: one whose
        // page the new content still holds stays where it is, and the window disposes the rest when it redraws. The tables in
        // a container are the content's to dispose, since it replaces them.
        private void Refill()
        {
            foreach (string pageId in _bodies.Keys.ToList()) Refill(pageId);
        }

        // One page's body, as Refill fills each: its tables are the content's to dispose, as it replaces them. Nothing where the
        // window never asked for the body.
        private void Refill(string pageId)
        {
            Panel container;
            if (!_bodies.TryGetValue(pageId, out container)) return;
            // The window disposed this body when its page left the content at an earlier Recognize: nothing is left to fill.
            if (container.IsDisposed)
            {
                _bodies.Remove(pageId);
                return;
            }
            if (Content.Page(pageId) == null) return;
            foreach (Control old in container.Controls.Cast<Control>().ToArray()) old.Dispose();
            container.Controls.AddRange(MakeBody(pageId));
        }

        // Whether Cage has no pile type to show the bars of: Pile types is read and holds none. The page then shows its own empty
        // state (#1885), and its zone tables wait behind it.
        private bool CageHasNoType() => _reads[RebarXTables.PileTypes].Found && CageTypes().Count == 0;

        // Cage's state in the window: its empty state, or its tables. The window reads it again as it redraws.
        private void SetCageState(WindowPage cage)
        {
            if (cage != null) cage.State = CageHasNoType() ? PageState.Empty : PageState.Content;
        }

        // Cage's empty state's one button: Pile types opens with the cursor in a new row's first cell (#1885).
        private void AddFirstType()
        {
            _context.ShowPage(PileTypesPage);
            TableView types = _views.LastOrDefault(v => v.Schema == RebarXTables.PileTypes).View;
            if (types == null) return;
            types.GoToNewRowLine();
            Grid(types).Focus();
        }

        // The first type that has every value Pile types requires, while no zone table holds a row: what is typed next is its
        // cage (#1885). Null otherwise, and where one of the tables was not read or the window only reads.
        private string TypeForItsCage()
        {
            ReadResult types = ReadOf(RebarXTables.PileTypes);
            if (_edits == null || !types.Found || RebarXPages.Of(CagePage).Tables.Any(t => !ReadOf(t.Schema).Found || ReadOf(t.Schema).Snapshot.Rows.Count > 0)) return null;
            string type = RebarXTables.HeaderOf(PileTables.Types, PileTables.Type);
            RowSnapshot row = types.Snapshot.Rows.FirstOrDefault(r => PileInput.MarkOf(r[type]).Length > 0
                                                                      && RebarXTables.PileTypes.Columns.Where(c => c.Required).All(c => !r[c.Header].IsBlank));
            return row == null ? null : PileInput.MarkOf(row[type]);
        }

        // Pile types' banner that leads on to Cage (#1885): shown while a type is ready for its first bars, closed with the first
        // zone. Once the window's x closed it, it stays closed.
        private void LeadToCage(WindowPage types)
        {
            if (types == null) return;
            bool held = types.Banners.Any(b => b.Id == RebarXWords.CageNextId);
            if (_leadsToCage != null && !held) _leadClosed = true;
            string ready = _leadClosed ? null : TypeForItsCage();
            if (ready == null)
            {
                if (held) types.Close(RebarXWords.CageNextId);
            }
            else if (!held || ready != _leadsToCage)
            {
                ForgetClosedNotice();
                if (!held && _noticePage == PileTypesPage)
                {
                    // The undo notice, there since the type's first value, goes on to Cage: two banners in a small window would
                    // leave no room for the row being typed.
                    types.Close(RebarXWords.UndoNoticeId);
                    _noticePage = CagePage;
                    Content?.Page(CagePage)?.Show(UndoNotice());
                }
                types.Show(CageNext(ready));
            }
            _leadsToCage = ready;
        }

        private PageBanner CageNext(string type) => new PageBanner(RebarXWords.CageNextId, RebarXWords.CageNext(type), BannerKind.Info,
            new[] { new PageAction(RebarXWords.CageNextActionId, RebarXWords.CageNextAction, null, new ButtonAction(() => OpenCage(_leadsToCage))) });

        // Cage on a type, with the cursor where its first zone is typed, or in its zones where it has some.
        private void OpenCage(string type)
        {
            if (type == null || !CageTypes().Contains(type, PileMarks.Comparer)) return;
            ChooseCageType(type);
            _context.ShowPage(CagePage);
            TableSchema zones = RebarXPages.Of(CagePage).Tables[0].Schema;
            TableView view = _zoneViews.FirstOrDefault(v => v.Zones == zones).View;
            if (view == null) return;
            ReadResult read = ReadOf(zones);
            string column = RebarXTables.HeaderOf(zones.TableId, PileTables.Type);
            if (!read.Found || !read.Snapshot.Rows.Any(r => IsChosenType(r[column]))) view.GoToNewRowLine();
            // The user pressed in this window, on a page now out of it: its keys go on here, not to the control that left.
            Grid(view).Focus();
        }

        // Ctrl+Enter on Pile types: Cage opens on the type of the cursor's row, as a press on a type's row does in concept v26
        // (v26.html:372); on a row with no name yet, on the type the banner names (#1885). A cell being typed in is committed
        // first, and one whose value is refused keeps the page, where the cell says why: by the cell, or by the table, as a name
        // another row has, which would open Cage on that other row's type. From the next turn of the message loop, when the
        // value just typed is written.
        private void GoToCageFromRow(Control page)
        {
            DataGridView grid = Grid(page);
            if (grid == null) return;
            DataGridViewCell cell = grid.CurrentCell;
            if (cell != null && grid.IsCurrentCellInEditMode)
            {
                object before = cell.Value;
                string typed = cell.EditedFormattedValue as string ?? "";
                bool changed = grid.IsCurrentCellDirty;
                if (!grid.EndEdit() || (changed && cell.ErrorText.Length > 0 && Equals(cell.Value, before) && typed != (cell.FormattedValue as string ?? ""))) return;
            }
            string type = RebarXTables.HeaderOf(PileTables.Types, PileTables.Type), typedIn = cell?.OwningColumn.Name;
            var row = cell?.OwningRow?.Tag as TableEditorRow;
            string mark = row == null ? "" : PileInput.MarkOf(row[type]);
            _context?.Dispatcher?.Post(() =>
            {
                if (_disposed) return;
                // A row with values and no name yet is no type to go on with, and another's Cage would take its bars.
                if (mark.Length == 0 && (row == null || row.Values.Values.All(v => v.IsBlank))) OpenCage(TypeForItsCage());
                else if (mark.Length == 0) return;
                else if (Written(row, type) && Written(row, typedIn)) OpenCage(mark);
            });
        }

        // Whether the workbook's Pile types holds a row's value as the window shows it.
        private bool Written(TableEditorRow row, string header)
        {
            ReadResult types = ReadOf(RebarXTables.PileTypes);
            RowSnapshot held = types.Found ? types.Snapshot.Rows.FirstOrDefault(r => r.SheetRow == row.SheetRow) : null;
            return held != null && (RebarXTables.PileTypes.Columns.All(c => c.Header != header)
                                    || PileInput.MarkOf(held[header]) == PileInput.MarkOf(row[header]));
        }

        private static DataGridView Grid(Control parent) => Grids(parent).FirstOrDefault();

        private static IEnumerable<DataGridView> Grids(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                if (child is DataGridView grid) yield return grid;
                else foreach (DataGridView inner in Grids(child)) yield return inner;
            }
        }

        // Ctrl+Z takes the last change back, and Ctrl+Y or Ctrl+Shift+Z brings it again, anywhere in a page's body. False leaves the
        // key to Windows: in a box that takes text, and in an open list, it takes back what was typed there.
        private bool TakeStep(string pageId, Control target, Keys key)
        {
            bool redo = key == (Keys.Control | Keys.Y) || key == (Keys.Control | Keys.Shift | Keys.Z);
            if ((!redo && key != (Keys.Control | Keys.Z)) || target is TextBoxBase) return false;
            if (target is ListControl)
            {
                // A cell's list that only chooses has no undo of its own, and what is picked in it is written at once.
                var list = target as ComboBox;
                DataGridView grid = (target as IDataGridViewEditingControl)?.EditingControlDataGridView;
                if (grid == null || list == null || list.DropDownStyle != ComboBoxStyle.DropDownList || list.DroppedDown) return false;
                if (!grid.EndEdit()) return true;
            }
            EndTypedRow();
            _stepPage = pageId;
            try
            {
                if (redo) _undo.Redo();
                else _undo.Undo();
            }
            finally
            {
                _stepPage = null;
            }
            return true;
        }

        private void OnUndoAnswered(object sender, UndoAnswer answer)
        {
            if (_disposed) return;
            if (_stepPage != null && answer.Became == CellState.Written)
                foreach (var shown in _views) shown.View.FollowInsert(_edits);
            // A late formula notice belongs beside the refusal that came after it, on the page that showed the refusal.
            bool keepWarning = _stepPage == null && _undoAnswer?.Kind == BannerKind.Warning && answer.Words != null;
            string warning = keepWarning ? _undoAnswer.Text : null;
            string warningPage = keepWarning ? _answerPage : null;
            if (_stepPage != null || answer.Words != null || _undoAnswer?.Kind != BannerKind.Warning) CloseUndoAnswer();
            string table = null;
            if (answer.Place.HasValue) TableEntities.TryRead(answer.Place.Value, out table, out _, out _);
            // Only as the key is pressed: by the time a late read tells the place, the user types elsewhere, and a cursor moved then
            // would put the number in another pile.
            if (table != null && _stepPage != null)
            {
                AfterBinds(table, () =>
                {
                    if (_disposed) return;
                    GoToRow(answer.Place.Value, answer.Row);
                    // Where rows were only taken out there is no cell to go to, and the page the keys were on has left the window.
                    string page = SectionOf(table);
                    if (page != null && _bodies.TryGetValue(page, out Panel body) && !body.ContainsFocus) FocusTable(page, table);
                });
            }
            foreach (RowDelete gone in answer.Gone)
                AfterBinds(gone.TableId, () => _views.FirstOrDefault(v => v.Schema.TableId == gone.TableId).View?.TakeOff(gone.Row));
            if (answer.Words == null) return;
            _answerPage = warningPage ?? (table != null ? SectionOf(table) : _stepPage);
            _undoAnswer = new PageBanner(RebarXWords.UndoSaidId, keepWarning ? warning + " " + answer.Words : answer.Words,
                keepWarning || answer.Became == CellState.Refused ? BannerKind.Warning : BannerKind.Info,
                new[] { new PageAction(RebarXWords.UndoSaidCloseId, RebarXWords.UndoNoticeCloseText, null, new ButtonAction(() =>
                {
                    string page = _answerPage;
                    CloseUndoAnswer();
                    FocusTable(page);
                })) })
            {
                TakeKeys = () => FocusTable(_answerPage),
            };
            Content.Page(_answerPage)?.Show(_undoAnswer);
            _context.Redraw();
        }

        // Runs once the tables' posted binds are done, for a row that has just come back or is still in the last read. A post of the
        // window itself can run with an earlier one of its own, before the table's: the page's body posts nothing else.
        private void AfterBinds(string tableId, Action run)
        {
            string page = SectionOf(tableId);
            if (page != null && _bodies.TryGetValue(page, out Panel body) && body.IsHandleCreated) body.BeginInvoke(run);
            else _context.Dispatcher.Post(run);
        }

        private void CloseUndoAnswer()
        {
            if (_undoAnswer == null) return;
            bool closed = Content.Page(_answerPage)?.Close(_undoAnswer.Id) == true;
            _undoAnswer = null;
            _answerPage = null;
            if (closed) _context.Redraw();
        }

        // Keeps the grid and the cell of a view that has the keys.
        private void FollowKeys(TableView view)
        {
            foreach (DataGridView grid in Grids(view))
            {
                grid.CellEnter += (s, e) =>
                {
                    if (!grid.ContainsFocus) return;
                    _lastGrid = grid;
                    _lastCell = grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
                };
            }
        }

        // Gives the keys to a page's table, or to the one named: a banner's button and a page that left the window take the focus
        // with them, and Ctrl+Z would be lost. It is the grid that had them last, where the page holds it, else the first one.
        private void FocusTable(string pageId, string tableId = null)
        {
            if (pageId == null || !_bodies.TryGetValue(pageId, out Panel body)) return;
            List<DataGridView> grids = _views.Where(v => body.Contains(v.View) && (tableId == null || v.Schema.TableId == tableId))
                .SelectMany(v => Grids(v.View)).Where(g => g.CanFocus).ToList();
            DataGridView grid = grids.Contains(_lastGrid) ? _lastGrid : grids.FirstOrDefault();
            if (grid == null) return;
            // Settings' record forgets its cell as the keys leave it.
            if (grid.CurrentCell == null && _lastCell?.DataGridView == grid) grid.CurrentCell = _lastCell;
            bool none = grid.CurrentCell == null;
            grid.Focus();
            // Windows chooses the first cell of a grid that has none, and what is typed next would go there unasked.
            if (!none) return;
            grid.CurrentCell = null;
            _lastCell = null;
        }

        // Holds a part of a page and takes one key while the focus is in it, before the part's own use of the key.
        private sealed class KeyPanel : Panel
        {
            private readonly Keys _key;
            private readonly Action<Control> _pressed;

            internal KeyPanel(Control part, Keys key, Action<Control> pressed)
            {
                _key = key;
                _pressed = pressed;
                Dock = DockStyle.Fill;
                Controls.Add(part);
            }

            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                if (keyData != _key) return base.ProcessCmdKey(ref msg, keyData);
                _pressed(this);
                return true;
            }
        }

        // Calculate, from the press of its item: writes the BBS sheet of the tables read, shows what the press ended in, and
        // tells the user when it went wrong. The window's thread, as the write must be (IResultSheets); the tables are those
        // of the open or of the last Recognize.
        private void Calculate()
        {
            EndTypedRow();
            ResultSheetsWrite write;
            try
            {
                write = _calculate.Run(_reads);
            }
            catch (Exception ex)
            {
                // A failure while the host planned the write, before any sheet was touched, reaches here as it is (IResultSheets).
                WarnNotWritten("the write threw " + ex.GetType().Name + ", sheet '" + RebarXBbs.SheetName + "'");
                return;
            }
            SetCalculateText();
            // The sheet holds the schedule just written: Bar schedule shows it, before the press's one redraw (#1097).
            if (write.Status == ResultSheetsWriteStatus.Written) ReadScheduleAgain();
            // The window reads the item's words again when it redraws.
            _context?.Redraw();

            if (write.Status == ResultSheetsWriteStatus.Written)
            {
                // The side pane opens on the drawing of the tables just calculated, so the user sees it has content (#1287).
                _context?.ShowTab(RebarXDrawingTab.TabId);
                return;
            }
            if (write.CutOffSheet != null)
            {
                // The sheet is left as far as the write got, and the next press may refuse it: the owner's words say what to do
                // (#533 item 1).
                _context?.Dialogs?.Warn(ResultSheetsCopy.CutOffTitle(RebarXModule.Name),
                                        ResultSheetsCopy.CutOffBody(RebarXModule.Name, write.CutOffSheet));
                return;
            }
            WarnNotWritten(WhyNotWritten(write));
        }

        // Bar schedule after a press that wrote the sheet (#1097): the table read again, the page's body made again where the
        // window keeps it, and the tree's counts set from the new read. The caller redraws.
        private void ReadScheduleAgain()
        {
            _bbs = ReadBbs();
            Refill(SchedulePage);
            CountRows();
        }

        // What Calculate's item says: that the BBS is written while the tables read still give the fingerprint of the write
        // that was written last, and otherwise that the inputs changed. Nothing is asked of the fingerprint before a write, so
        // a host without a hasher, which has none to give, is no trouble here.
        private void SetCalculateText() =>
            _calculateItem.Text = _calculate.LastWritten != null && _calculate.LastWritten == _calculate.FingerprintOf(_reads)
                ? RebarXCalculate.WrittenText
                : RebarXCalculate.InputsChangedText;

        // Why a write wrote nothing, for the log: its status; its block or its refusal's kind, or, of a write that failed, its
        // exception's type, since its message may hold a path; and its sheet, where it names one.
        private static string WhyNotWritten(ResultSheetsWrite write)
        {
            string kind = write.Status == ResultSheetsWriteStatus.Refused ? write.Refusal.Kind.ToString()
                : write.Status == ResultSheetsWriteStatus.Blocked ? write.Block.ToString()
                : write.Error.GetType().Name;
            return write.Status + ", " + kind + (write.SheetName == null ? "" : ", sheet '" + write.SheetName + "'");
        }

        // A press that wrote nothing: its reason goes to the log first, since the dialog sends the user there, and then one
        // dialog says so. One dialog for every such ending is the owner's choice ("One dialog (Recommended)", 2026-12-20,
        // #1095); a reason of its own for each waits for #296.
        private void WarnNotWritten(string reason)
        {
            _context?.Log?.Warning("RebarX could not write the BBS sheet (" + reason + ").");
            _context?.Dialogs?.Warn(RebarXCalculate.WriteFailedTitle(RebarXModule.Name), RebarXCalculate.WriteFailedBody);
        }

        // Choose element › Pile, from the press of its item: creates the ten tables and the Settings row, logs what the
        // creation left out, and recognizes the workbook. The window's thread, as the creation must be (IWorkbookTableCreation).
        private void CreatePile()
        {
            TableCreationResult result;
            try
            {
                result = _create.Run();
            }
            catch (Exception ex)
            {
                // A failure before any sheet was touched reaches here as it is (IWorkbookTableCreation): the workbook is unchanged.
                WarnNotCreated("the creation threw " + ex.GetType().Name);
                return;
            }
            switch (result.Status)
            {
                case TableCreationStatus.Created:
                    if (result.ChoiceListsLeftOut.Count > 0)
                        _context?.Log?.Warning("RebarX created its tables without the in-cell lists of " + string.Join(", ", result.ChoiceListsLeftOut) + ".");
                    if (result.RowsNotWritten.Count > 0)
                        _context?.Log?.Warning("RebarX left the tables already in the workbook as they are, without starting rows: "
                                               + string.Join(", ", result.RowsNotWritten) + ".");
                    Recognize();
                    break;
                case TableCreationStatus.Blocked:
                    // Nothing was written, so the first open stays as it is.
                    WarnNotCreated(RebarXCreate.WhyNotCreated(result));
                    break;
                default:
                    // A sheet left may hold a table: the window shows what the workbook holds now.
                    WarnNotCreated(RebarXCreate.WhyNotCreated(result));
                    Recognize();
                    break;
            }
        }

        // A press that created nothing: its reason goes to the log first, since the dialog sends the user there, and then one
        // dialog says so, as WarnNotWritten does for Calculate (the owner's one dialog, #1095).
        private void WarnNotCreated(string reason)
        {
            _context?.Log?.Warning("RebarX could not create its tables (" + reason + ").");
            _context?.Dialogs?.Warn(RebarXCreate.CreateFailedTitle(RebarXModule.Name), RebarXCreate.CreateFailedBody);
        }

        /// <summary>Why a table shows no rows (<see cref="RebarXWords.Unread"/>).</summary>
        internal static string Unread(TableSchema schema, ReadResult read) => RebarXWords.Unread(schema, read);

        // A table's read as the pages show it: the bar schedule's from its own field (#1097), each of the ten tables' from the
        // reads.
        private ReadResult ReadOf(TableSchema schema) => schema == BbsTable.Schema ? _bbs : _reads[schema];

        private TableView View(TableSchema schema, string caption)
        {
            if (_context == null) throw new InvalidOperationException("RebarX makes its tables only in a window.");
            TableView view = _context.CreateTable(schema);
            view.Dock = DockStyle.Fill;
            if (caption != null) view.Caption = caption;
            _views.Add((view, schema));
            view.Disposed += (s, e) => _views.RemoveAll(kept => ReferenceEquals(kept.View, view));
            ReadResult read = ReadOf(schema);
            // Piles comes whole from its page as data (#2067); the other tables until their pages do.
            TablePart part = PartOf(schema);
            TablePartWords words = part == null ? RebarXWords.Of(schema.TableId) : part.Words;
            // Only a table the service writes takes data: Bar schedule, Calculate's output, never does, even with a store, as a
            // value typed there would be lost at the next Calculate (#1097).
            bool takesData = read.Found && _edits != null && RebarXTables.All.Contains(schema);
            // The values the reading derives or takes from another table, in italics (#986, #1377 Q1 A): a zone's From–to; a
            // type's blank Cover, Bottom cover and Pile count.
            if (IsZoneTable(schema))
            {
                _cageNumbers = view.NumberFormat;
                foreach (DerivedColumn derived in RebarXDerived.ZoneSpans(schema, () => view.NumberFormat)) view.AddDerived(derived);
                view.NumberFormatChanged += (s, e) =>
                {
                    SetLists(view, schema);
                    view.RecomputeDerived();
                    if (ReferenceEquals(_cageNumbers, view.NumberFormat)) return;
                    _cageNumbers = view.NumberFormat;
                    ShowTypeRow();
                };
                // Each zone's results from the core, after the table's last column (#1378 part 2).
                foreach (DerivedColumn result in _results.ZoneColumns(schema)) view.AddDerived(result);
                // The chosen type's zones alone (#1299 part b), before the first read is bound. Kept with its table while shown,
                // so a change of type filters it again (ShowChosenType).
                view.ShowOnly(ZonesOf(schema));
                _zoneViews.Add((view, schema));
                view.Disposed += (s, e) => _zoneViews.RemoveAll(kept => ReferenceEquals(kept.View, view));
            }
            else if (schema == RebarXTables.PileTypes)
            {
                SetTypeFallbacks(view);
                // Each type's Mass per pile, Mass and Checks, right after Pile count (#1378 part 2, the study's row 11; #1377
                // task 5's rows 16-17, #1377 -7961871097).
                foreach (DerivedColumn result in _results.TypeColumns(schema)) view.AddDerived(result);
                // Kept while shown, so live follow sets them again (OnModelChanged).
                _typeViews.Add(view);
                view.Disposed += (s, e) => _typeViews.Remove(view);
            }
            // Settings, one row, as its record in v26's three sections, a blank option in italics as the choice it takes (#1022).
            else if (schema == RebarXTables.Settings)
            {
                foreach (BlankFallback fallback in RebarXDerived.SettingsFallbacks()) view.SetFallback(fallback);
                view.ShowAsRecord(RebarXSettings.Sections);
            }
            // Piles' Type and Cap and the zones' Bar pick from the workbook's lists (#1301 part c), set before the first Bind.
            if (HasLists(schema))
            {
                SetLists(view, schema);
                _listViews.Add((view, schema));
                view.Disposed += (s, e) => _listViews.RemoveAll(kept => ReferenceEquals(kept.View, view));
            }
            // The validator's findings on the table's cells, rows and columns (#870 part 4), set before the first Bind.
            // A row's own faults come with them, one note to a cell (#334); Settings' record lists the read's own (#1022).
            if (_validator != null)
            {
                view.LeavesRowsToFindings = part == null ? schema != RebarXTables.Settings : part.FaultsInFindings;
                view.Follow(_findings);
            }
            if (read.Found)
            {
                view.Bind(read.Snapshot);
                // A found table with no row says so in the owner's words (rule 5). Its Add is the one over it (Attach), as #1887
                // asked for one button to one purpose, and its «*» row takes a first value at once.
                if (words != null) view.SetEmpty(EmptyWords(schema, words), null, null);
            }
            else view.SetEmpty(part == null ? Unread(schema, read) : part.WhyNoRows, null, null);
            if (part != null) view.AddedRow = part.AddedRow;
            FollowKeys(view);
            if (takesData) Attach(view, schema, words, part == null ? KeyFaults.Refused : part.RefusalWords);
            return view;
        }

        // A table's part of its page as data, as it is read now; null for a table whose page is not data yet.
        private TablePart PartOf(TableSchema schema) => schema == RebarXTables.Piles ? PilesBody.Of(ReadOf).Tables[0] : null;

        // The view takes data (rules 3, 4, 6 and 8): what is typed goes through the service, and the service's reads come back
        // into it. A keyed table has its Add and its «*» row; Settings has neither. A zone table's added row is the page's to
        // place and to fill (ZoneFillOf, #1299 part b). The connection goes with the view, which a Recognize replaces, or with
        // the content.
        private void Attach(TableView view, TableSchema schema, TablePartWords words, Func<EditTicket, TableSnapshot, string> refusalWords)
        {
            if (words != null)
            {
                view.SetAdd(words.Add);
                view.ShowRowMarks = words.RowMarks;
                view.NewRowText = words.NewRow;
                view.ShowNewRowLine = true;
            }
            IDisposable attached = TableEdits.Attach(view, _edits, schema.TableId, ZoneFillOf(view, schema), ZoneNumbersOf(schema), refusalWords);
            _attached.Add(attached);
            view.Disposed += (s, e) =>
            {
                attached.Dispose();
                _attached.Remove(attached);
            };
            _typedViews.Add(view);
            view.Disposed += (s, e) => _typedViews.Remove(view);
            FollowTypedRow(view, schema);
        }

        // The store's signal, on Excel's thread: the service reads the changed tables from the window's own message handling
        // (rule 10, as #1282's gate amends it). Null names no table: every table is read again.
        private void TablesChanged(string tableId)
        {
            _context.Dispatcher.Post(() =>
            {
                if (_disposed) return;
                if (tableId == null) _edits.MarkChanged(ChangeOrigin.Manual);
                else _edits.MarkChanged(ChangeOrigin.Manual, tableId);
                _edits.ReadChanged();
            });
        }

        // The service read tables anew, after a write of the window's or a change in the sheet: the reads Calculate, the counts
        // and the Drawing tab go by follow it, with no Recognize (rule 10); the views follow through their TableEdits. The
        // window's first write in the workbook shows the undo notice (rule 9).
        private void OnModelChanged(object sender, ModelChange change)
        {
            if (_disposed || _recognizing) return;
            // Not as an earlier change is only read back: the user may not have read a refusal that came since.
            if (change.IsWritten) CloseUndoAnswer();
            // Cage as it was, where Pile types is among the tables about to change (#1299 part b): whether no type was chosen.
            bool typesChanged = change.Tables.Contains(RebarXTables.PileTypes.TableId, StringComparer.Ordinal);
            bool choseNone = typesChanged && _cageType == null;
            Dictionary<TableSchema, ReadResult> reads = _reads.ToDictionary(p => p.Key, p => p.Value);
            foreach (string tableId in change.Tables)
            {
                TableSchema schema = RebarXTables.All.FirstOrDefault(s => string.Equals(s.TableId, tableId, StringComparison.Ordinal));
                if (schema == null) continue;
                TableSnapshot table;
                reads[schema] = _edits.Current.Tables.TryGetValue(tableId, out table) ? ReadResult.Of(table) : ReadResult.Fail(WriteOutcome.Missing, null);
            }
            // A table that went, or is there again (#1831): its page shows it so, as at the open.
            List<TableSchema> turned = reads.Where(p => p.Value.Found != _reads[p.Key].Found).Select(p => p.Key).ToList();
            _reads = reads;
            if (turned.Count > 0) RemakeTablesSoon(turned);
            // Pile types changed (#1299 part b): the chosen type follows by the open's rule, and the zone views now shown
            // follow it. Where there was no type and there is one, or the last one went, Cage's body is made again (#1364 rule 5):
            // its row of types, and what its zone tables fill in by themselves, come and go with it.
            if (typesChanged)
            {
                if (KeepCageType(change.Rekeyed)) ShowChosenType();
                if ((_cageType == null) != choseNone) RefillCageSoon();
                SetCageState(Content?.Page(CagePage));
                WarnOfTypes();
            }
            LeadToCage(Content?.Page(PileTypesPage));
            // Pile types' italic Cover and Pile count come from Settings and Piles: set again when either changed.
            if (change.Tables.Any(id => id == RebarXTables.Settings.TableId || id == RebarXTables.Piles.TableId))
            {
                foreach (TableView view in _typeViews.ToList()) SetTypeFallbacks(view);
            }
            // The lists follow the tables they come from: Pile types, Pile caps and Settings (#1301 part c).
            if (change.Tables.Any(id => id == RebarXTables.PileTypes.TableId || id == RebarXTables.PileCaps.TableId
                                        || id == RebarXTables.Settings.TableId))
            {
                foreach ((TableView view, TableSchema schema) in _listViews.ToList()) SetLists(view, schema);
            }
            if (change.Origin == ChangeOrigin.Window && !_wrote)
            {
                _wrote = true;
                ShowUndoNotice(change.Tables);
            }
            CountRows();
            SetCalculateText();
            _drawing.Refill(_reads);
            RecomputeResults(change.Tables);
            // Cage's row follows every change in place (#1299 part c): its types come from Pile types, its line from Settings
            // and Piles too, and its error glyphs from the drawings of all the tables.
            ShowTypeRow();
            _context?.Redraw();
        }

        // The result columns follow every change (the study's row 18; #1285 rule 10), from the reads now: a view whose own
        // table changed is bound again by its TableEdits, which computes them; every other view computes them again here, or,
        // while its page is out of the window, when the page shows again (RecomputeWaiting): a large project's hidden pages
        // are then neither read nor fitted at each change (#1607's gate).
        private void RecomputeResults(IEnumerable<string> changed)
        {
            var tables = new HashSet<string>(changed, StringComparer.Ordinal);
            _waiting.RemoveWhere(view => view.IsDisposed);
            foreach (TableView view in _typeViews.ToList())
            {
                if (!tables.Contains(RebarXTables.PileTypes.TableId)) Recompute(view);
            }
            foreach ((TableView view, TableSchema zones) in _zoneViews.ToList())
            {
                if (!tables.Contains(zones.TableId)) Recompute(view);
            }
        }

        private void Recompute(TableView view)
        {
            if (OutOfWindow(view)) _waiting.Add(view);
            else view.RecomputeDerived();
        }

        // Whether the view's page is out of the window: PageArea takes a page's body out while another page shows, and keeps
        // it, so the body is then the top of the view's controls.
        private bool OutOfWindow(Control view)
        {
            Control top = view;
            while (top.Parent != null) top = top.Parent;
            return top is Panel body && _bodies.ContainsValue(body);
        }

        // The results of a page that shows again, for each of its views that waited (RecomputeResults).
        private void RecomputeWaiting(Control body)
        {
            foreach (TableView view in _waiting.Where(v => body.Contains(v)).ToList())
            {
                _waiting.Remove(view);
                if (!view.IsDisposed) view.RecomputeDerived();
            }
        }

        // The tree's counts of rows, from the reads now: a page of one table counts its rows, as Page sets them.
        private void CountRows()
        {
            foreach (RebarXPage page in RebarXPages.All.Where(p => p.CountsRows))
            {
                WindowPage shown = Content.Page(page.Id);
                if (shown == null) continue;
                ReadResult read = ReadOf(page.Tables[0].Schema);
                shown.Count = read.Found ? read.Snapshot.Rows.Count : (int?)null;
            }
        }

        // The notice once per workbook in this Excel session, the module's to keep (Q3): on the page of the table written.
        private void ShowUndoNotice(IReadOnlyList<string> tables)
        {
            string pageId = RebarXPages.All.FirstOrDefault(p => p.Tables.Any(t => tables.Contains(t.Schema.TableId, StringComparer.Ordinal)))?.Id;
            WindowPage page = pageId == null ? null : Content.Page(pageId);
            // Asked only where a page can show it, so a write the tree does not show keeps the workbook's notice.
            if (page == null || _claimUndoNotice == null || !_claimUndoNotice()) return;
            _noticePage = pageId;
            if (pageId == PileTypesPage && page.Close(RebarXWords.CageNextId))
            {
                // One banner at a time: the way on to Cage comes back with the next change, when the notice goes on to Cage.
                _leadsToCage = null;
            }
            page.Show(UndoNotice());
        }

        private PageBanner UndoNotice() =>
            new PageBanner(RebarXWords.UndoNoticeId, RebarXWords.UndoNoticeText, BannerKind.Info,
                new[] { new PageAction(RebarXWords.UndoNoticeCloseId, RebarXWords.UndoNoticeCloseText, null, new ButtonAction(CloseUndoNotice)) }) { TakeKeys = () => FocusTable(_noticePage) };

        // The window's × closes the notice without the content (PageArea.CloseBanner): a notice no longer on its page counts as
        // seen, as Got it does, so the pages a Recognize makes do not show it again (rule 9, #1318's gate, requirements S1).
        private void ForgetClosedNotice()
        {
            if (_undoAnswer != null && Content?.Page(_answerPage)?.Banners.Contains(_undoAnswer) != true)
                CloseUndoAnswer();
            if (_noticePage == null) return;
            WindowPage page = Content?.Page(_noticePage);
            if (page == null || !page.Banners.Any(b => b.Id == RebarXWords.UndoNoticeId)) _noticePage = null;
        }

        // Where Pile types was not read, Cage draws no row of pile types (MakeBody), and its page says why in a Warning, in the
        // words Pile types' own page says it with under its headers (Unread): ruling 6 gives a table never read to the shell's
        // shared components (#1644 -7973764542), as the coordinator ruled it for Cage's row (#1299 part c, stage 4 round 9).
        // It has no action: Recognize again, in the page's ⋯ More, reads again (#992). Where Pile types holds no type, Cage's
        // own empty state says so (CageHasNoType): no banner repeats it.
        private PageBanner TypesWarning() =>
            new PageBanner(RebarXWords.TypesUnreadId, Unread(RebarXTables.PileTypes, ReadOf(RebarXTables.PileTypes)), BannerKind.Warning);

        // Cage's Warning follows Pile types as the service reads it: shown where it is not read, unless the window's × closed
        // it since it was last read; closed, and a × forgotten, once it is read. Shown again, it takes the read's words in its
        // place (WindowPage.Show); shown anew, it comes after the banners already there.
        private void WarnOfTypes()
        {
            ForgetClosedWarning();
            WindowPage page = Content?.Page(CagePage);
            if (ReadOf(RebarXTables.PileTypes).Found)
            {
                _typesWarningClosed = false;
                if (_typesWarned) page?.Close(RebarXWords.TypesUnreadId);
                _typesWarned = false;
            }
            else if (page != null && !_typesWarningClosed)
            {
                page.Show(TypesWarning());
                _typesWarned = true;
            }
        }

        // The window's × closes the Warning without the content (PageArea.CloseBanner): one no longer on Cage's page counts as
        // seen, as the undo notice does (rule 9), and stays closed until Pile types is read again.
        private void ForgetClosedWarning()
        {
            if (!_typesWarned) return;
            WindowPage page = Content?.Page(CagePage);
            _typesWarned = page != null && page.Banners.Any(b => b.Id == RebarXWords.TypesUnreadId);
            if (!_typesWarned && page != null) _typesWarningClosed = true;
        }

        // A banner's place on a page as it was made before, or past the last where that page did not hold it.
        private static int PlaceOn(WindowPage page, string id)
        {
            int place = page == null ? -1 : page.Banners.Select(b => b.Id).ToList().IndexOf(id);
            return place < 0 ? int.MaxValue : place;
        }

        // Pile types' italic values from Settings and Piles as read now.
        private void SetTypeFallbacks(TableView view)
        {
            foreach (BlankFallback fallback in RebarXDerived.TypeFallbacks(SnapshotOf(RebarXTables.Settings), SnapshotOf(RebarXTables.Piles)))
                view.SetFallback(fallback);
        }

        // Got it: the notice goes, and does not come back in this workbook.
        private void CloseUndoNotice()
        {
            string pageId = _noticePage;
            _noticePage = null;
            if (pageId != null) Content.Page(pageId)?.Close(RebarXWords.UndoNoticeId);
            // The way on to Cage, whose place the notice took, comes back at once.
            if (pageId == PileTypesPage) LeadToCage(Content.Page(pageId));
            _context?.Redraw();
            FocusTable(pageId);
        }

        private TableSnapshot SnapshotOf(TableSchema schema)
        {
            ReadResult read = _reads[schema];
            return read.Found ? read.Snapshot : null;
        }

        // ---- Cage's one pile type (#1299 part b) ----

        /// <summary>
        /// The pile type whose zones Cage shows: Pile types' first type by the open's rule, the one chosen since
        /// (<see cref="ChooseCageType"/>), or null where there is no type to choose.
        /// </summary>
        internal string CageType => _cageType;

        /// <summary>
        /// Chooses the pile type whose zones Cage shows (#1299 part b: its type chooser, part c, and tests): the zone views now
        /// shown take the rows of that type alone, and a row the window adds to one of their tables takes that type and its next
        /// No. The type is one Pile types holds, matched trimmed and ignoring case as the reading matches marks
        /// (<see cref="PileInput.MarkOf"/>, <see cref="PileMarks.Comparer"/>), and is kept as the table spells it. Edits waiting for
        /// Excel are left as they are: the service owns them.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <exception cref="ArgumentException">Pile types holds no such type.</exception>
        internal void ChooseCageType(string type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            string mark = PileMarks.Normalize(type);
            _cageType = CageTypes().FirstOrDefault(t => PileMarks.Comparer.Equals(t, mark))
                        ?? throw new ArgumentException("Pile types holds no type '" + type + "'.", nameof(type));
            _lastCageType = _cageType;
            ShowChosenType();
            ShowTypeRow();
        }

        // The pile types Cage chooses among: Pile types' Type marks as read last, in table order, a blank one left out and one
        // repeated kept once at its first row, each as the reading gives the core a mark (PileInput.MarkOf). None where the table
        // was not read.
        private IReadOnlyList<string> CageTypes()
        {
            ReadResult read = _reads[RebarXTables.PileTypes];
            return PileInput.Marks(read.Found ? read.Snapshot : null, PileTables.Type);
        }

        // Whether a table has a list column (#1301 part c): Piles, for its Type and Cap, and each zone table, for its Bar. A zone
        // table's Type is Cage's to fill where there is a type (#1299 part b), so it has no list.
        private static bool HasLists(TableSchema schema) => schema == RebarXTables.Piles || IsZoneTable(schema);

        // The lists of a table's list columns, from the reads now (#1301 part c): Piles' Type offers the pile types, as Cage
        // chooses among them; its Cap the pile caps; a zone's Bar the project's bar sizes from Settings, a blank Bar sizes
        // giving the default list. A source not read gives an empty list, which marks nothing.
        private void SetLists(TableView view, TableSchema schema)
        {
            if (schema == RebarXTables.Piles)
            {
                foreach (PickList list in PartOf(schema).Lists) view.SetList(list.Header, list.Items, list.OffList);
            }
            else
            {
                SetBarSizes(view, schema, _reads[RebarXTables.Settings].Found
                    ? PileInput.BarSizes(_reads[RebarXTables.Settings].Snapshot) : new double[0]);
            }
        }

        internal static void SetBarSizes(TableView view, TableSchema schema, IReadOnlyList<double> sizes)
        {
            var items = sizes.Select(size => size.ToString(TableEditor.GeneralNumberFormat, view.NumberFormat)).ToList();
            view.SetList(RebarXTables.HeaderOf(schema.TableId, PileTables.Bar), items, v => v + " is not one of Settings' Bar sizes.");
        }

        // The open's rule for the chosen type: it stays while Pile types still holds it, matched as the reading matches marks,
        // and is kept as the table spells it now, as ChooseCageType keeps it: Cage's row shows the table's spellings and takes
        // the chosen one among them, so an old spelling kept would throw there at each change (#1299 stage 5 round 2, must fix
        // 1); one the table no longer holds, or none, takes the table's first; with no type there is none, and the last
        // one is remembered for when there are types again. Whether it changed.
        private bool KeepCageType(IReadOnlyList<KeyChange> renamed = null)
        {
            IReadOnlyList<string> types = CageTypes();
            string was = _cageType ?? _lastCageType;
            // A type renamed while it is chosen stays the one chosen: Cage went to the table's first, and the next zone with it (#1754).
            was = renamed?.FirstOrDefault(r => r.TableId == RebarXTables.PileTypes.TableId && PileMarks.Comparer.Equals(r.OldKey, was))?.NewKey ?? was;
            string kept = (was == null ? null : types.FirstOrDefault(t => PileMarks.Comparer.Equals(t, was))) ?? types.FirstOrDefault();
            bool changed = !string.Equals(kept, _cageType, StringComparison.Ordinal);
            _cageType = kept;
            if (kept != null) _lastCageType = kept;
            return changed;
        }

        // The zone views now shown show the chosen type's zones alone: the filter of each again, which binds the read it holds,
        // and the words a found one says while it shows none, which name the type (#1299 stage 5, filtered to nothing).
        private void ShowChosenType()
        {
            foreach ((TableView view, TableSchema zones) in _zoneViews.ToList())
            {
                view.ShowOnly(ZonesOf(zones));
                TablePartWords words = RebarXWords.Of(zones.TableId);
                if (words != null && ReadOf(zones).Found) view.SetEmpty(EmptyWords(zones, words), null, null);
            }
        }

        // What a found table says while it shows no row: a zone table that shows the chosen type's zones alone names the type,
        // as the table may hold other types' zones (#1299 stage 5); any other table, or with no type chosen, its own words.
        private string EmptyWords(TableSchema schema, TablePartWords words) =>
            (_cageType != null && IsZoneTable(schema) ? RebarXWords.ZonesEmpty(schema.TableId, _cageType) : null) ?? words.Empty;

        // Which rows of a zone table its view shows: those of the chosen type, their Type matched as the reading matches marks;
        // with no type to choose, every row, as before #1299. The chosen type is read as each read is bound, so a change of it
        // is one more ShowOnly with this same filter (ChooseCageType, OnModelChanged).
        private Func<IReadOnlyDictionary<string, CellValue>, bool> ZonesOf(TableSchema zones)
        {
            string column = RebarXTables.HeaderOf(zones.TableId, PileTables.Type);
            return values => _cageType == null || IsChosenType(values[column]);
        }

        // Whether a Type cell holds the chosen pile type, each as the reading matches marks. False with no type chosen.
        private bool IsChosenType(CellValue mark) => _cageType != null && PileMarks.Comparer.Equals(PileInput.MarkOf(mark), _cageType);

        // A zone table's fill for TableEdits.Attach, where a type is chosen (#1299 part b): with it, Type and No. are the page's
        // own to fill as a row is sent, read-only and closed to a paste (TableView.SetFilled). Null for any other table, and for
        // a zone table with no type to fill from, whose Type and No. stay the user's to type.
        private Func<NewRowRead, NewRowFill> ZoneFillOf(TableView view, TableSchema schema)
        {
            if (_cageType == null || !IsZoneTable(schema)) return null;
            view.SetFilled(RebarXTables.HeaderOf(schema.TableId, PileTables.Type));
            view.SetFilled(RebarXTables.HeaderOf(schema.TableId, RebarXTables.Zone));
            return read => ZoneFill(schema, read);
        }

        // What a row the window adds to a zone table takes (NewRowFill): the chosen type in Type; in No., one after the type's
        // largest in the sheet table as the service last read it and in the rows already sent that the read does not hold yet
        // (NewRowRead), a paste's earlier rows and a row still waiting for Excel, so the second of a paste is numbered after the
        // first; and its place right after the type's last row in the sheet table. Only a cell that holds a number counts, and the
        // first zone of a type is No. 1. The rows already sent are not counted in the place: one at or above it is written first
        // and goes above, as NewRowFill.Position says, so the rows of one type follow one another.
        private NewRowFill ZoneFill(TableSchema zones, NewRowRead read)
        {
            string type = RebarXTables.HeaderOf(zones.TableId, PileTables.Type);
            string number = RebarXTables.HeaderOf(zones.TableId, RebarXTables.Zone);
            double? largest = null;
            int position = 0;
            if (read.Table != null)
            {
                // The body position after the type's last row: its sheet row less the header row's, which is its place in the
                // body plus one, counted as the sheet holds the rows, a fully blank one the read leaves out included. The table's
                // end where the type has no row.
                position = read.Table.BodyRowCount;
                foreach (RowSnapshot row in read.Table.Rows)
                {
                    if (!IsChosenType(row[type])) continue;
                    largest = Largest(largest, row[number]);
                    position = row.SheetRow - read.Table.HeaderRow;
                }
            }
            foreach (NewRowPlaced placed in read.Placed)
            {
                CellValue mark, zone;
                if (placed.Values.TryGetValue(type, out mark) && IsChosenType(mark) && placed.Values.TryGetValue(number, out zone))
                    largest = Largest(largest, zone);
            }
            // By header as a row's values are matched, trimmed and ignoring case (the headers are the schema's, already trimmed).
            var values = new Dictionary<string, CellValue>(StringComparer.OrdinalIgnoreCase)
            {
                [type] = CellValue.FromText(_cageType),
                [number] = CellValue.FromNumber((largest ?? 0) + 1),
            };
            return new NewRowFill(values, position);
        }

        // A zone table's numbers as a zone is deleted (#1769), where the page fills No. (ZoneFillOf): null anywhere else.
        private Func<RowsDeleted, IReadOnlyList<RowSet>> ZoneNumbersOf(TableSchema schema) =>
            _cageType == null || !IsZoneTable(schema) ? null : (Func<RowsDeleted, IReadOnlyList<RowSet>>)(deleted => ZoneNumbers(schema, deleted));

        // A zone's No. is its place down the cage, as concept v26 numbers it (v26.html:319): the zones left of each type that lost
        // one count from 1 again, in the order their numbers give. A type whose numbers give no order, one missing or repeated, is
        // left as it is, as a number given there would choose one; and so is a table that holds a formula, which a number set
        // over it would lose.
        private static IReadOnlyList<RowSet> ZoneNumbers(TableSchema zones, RowsDeleted deleted)
        {
            var sets = new List<RowSet>();
            if (deleted.Table.HasFormulas) return sets;
            string type = RebarXTables.HeaderOf(zones.TableId, PileTables.Type);
            string number = RebarXTables.HeaderOf(zones.TableId, RebarXTables.Zone);
            foreach (string mark in deleted.Deleted.Select(row => PileInput.MarkOf(row[type])).Distinct(PileMarks.Comparer))
            {
                List<RowSnapshot> left = deleted.Left.Where(row => PileMarks.Comparer.Equals(PileInput.MarkOf(row[type]), mark)).ToList();
                if (left.Any(row => row[number].Kind != CellKind.Number) || left.Select(row => row[number].Number).Distinct().Count() < left.Count) continue;
                int no = 0;
                foreach (RowSnapshot row in left.OrderBy(row => row[number].Number)) sets.Add(new RowSet(row, number, CellValue.FromNumber(++no)));
            }
            return sets;
        }

        // The larger of a No. so far and a cell's, where the cell holds a number: only a number counts.
        private static double? Largest(double? largest, CellValue cell) =>
            cell.Kind != CellKind.Number ? largest : largest == null || cell.Number > largest ? cell.Number : largest;

        private static bool IsZoneTable(TableSchema schema) => RebarXPages.Of(CagePage).Tables.Any(t => t.Schema == schema);

        // Cage's body is made again from the next turn of the message loop, as a read is bound into a table (#979): the change
        // may be the window's own write, whose gesture is still running. With no
        // dispatcher there is nothing to post to: a Recognize makes the body again.
        private void RefillCageSoon() => _context?.Dispatcher?.Post(() => { if (!_disposed) Refill(CagePage); });

        // The tables that went from the workbook, or are there again (#1831), each made again on its page as at the open: one that
        // went takes its rows with it and says so under its headers (Unread), one that is back shows its rows and takes data.
        // From the next turn of the message loop, as RefillCageSoon. Nothing where no page the window asked for holds one.
        private void RemakeTablesSoon(IReadOnlyList<TableSchema> tables)
        {
            List<(string PageId, TableSchema Schema)> shown = tables
                .SelectMany(schema => _bodies.Keys.Where(id => RebarXPages.Of(id).Tables.Any(t => t.Schema == schema)).Select(id => (id, schema))).ToList();
            if (shown.Count == 0) return;
            _context?.Dispatcher?.Post(() =>
            {
                if (_disposed) return;
                foreach ((string pageId, TableSchema schema) in shown)
                {
                    if (RebarXPages.Of(pageId).Tables.Count == 1) Refill(pageId);
                    else RemakeTable(pageId, schema);
                }
            });
        }

        // One of the tables a page stacks, made again in its place. The page's other tables stay as they are, with a value being
        // typed in one of them. The page's legend line is made again too, as it names the kinds of the tables now shown.
        private void RemakeTable(string pageId, TableSchema schema)
        {
            Panel container;
            if (!_bodies.TryGetValue(pageId, out container) || container.IsDisposed) return;
            TableView old = _views.FirstOrDefault(v => v.Schema == schema && container.Contains(v.View)).View;
            var stack = old?.Parent as TableLayoutPanel;
            if (stack == null) return;
            int row = stack.GetRow(old), tab = old.TabIndex;
            // The body's second control, as MakeBody puts it.
            const int LegendPlace = 1;
            Control legend = container.Controls[LegendPlace];
            container.SuspendLayout();
            stack.SuspendLayout();
            try
            {
                string caption = old.Caption;
                old.Dispose();
                StackView(stack, schema, caption, row).TabIndex = tab;
                legend.Dispose();
                List<TableView> views = stack.Controls.OfType<TableView>().OrderBy(stack.GetRow).ToList();
                Control made = views[0].MakeLegend(views, _typeRow);
                container.Controls.Add(made);
                container.Controls.SetChildIndex(made, LegendPlace);
            }
            finally
            {
                stack.ResumeLayout();
                container.ResumeLayout();
            }
        }

        // ---- Cage's row of pile types (#1299 part c) ----

        /// <summary>The row's label: the concept's (v26, review-v26.html line 405), and the Drawing tab's list's name.</summary>
        internal const string TypeRowLabel = "Pile type";

        /// <summary>Cage's row of pile types now shown, for tests and the gallery; null while no Cage body holds one.</summary>
        internal ChoiceRow TypeRow => _typeRow;

        // Cage's row of pile types where Cage shows zones (MakeBody): docked at the top of the body, outside the part that
        // scrolls, so the chosen type stays in view while a table is edited (stage 3, point 3). Tab reaches the row first, then
        // the tables; the legend line between them takes no focus.
        private ChoiceRow CageRow(Control tables)
        {
            ChoiceRow row = _context.CreateChoiceRow(TypeRowLabel);
            row.Dock = DockStyle.Top;
            row.TabIndex = 0;
            tables.TabIndex = 1;
            row.Chose += (sender, e) => ChooseCageType(row.Chosen);
            row.Disposed += (sender, e) =>
            {
                if (ReferenceEquals(_typeRow, row)) _typeRow = null;
            };
            _typeRow = row;
            ShowTypeRow();
            return row;
        }

        // The row shows Pile types' types, the chosen one chosen, each the drawings leave out marked with why, and the chosen
        // one's line under it (reference map rows 15 to 21). Choices already shown take their new words in place. A change that
        // leaves no type to choose, the last one gone or Pile types no longer read, makes Cage's body again with no row
        // (RefillCageSoon, MakeBody) from the next turn of the message loop: until then the row is hidden, so it is never drawn
        // with no choice in it, and a press on a type Pile types no longer holds never reaches it.
        private void ShowTypeRow()
        {
            if (_typeRow == null || _typeRow.IsDisposed) return;
            IReadOnlyList<string> types = CageTypes();
            if (types.Count == 0)
            {
                _typeRow.Visible = false;
                return;
            }
            _typeRow.Visible = true;
            // The bound: one read of the schedule for each change of the tables, the content's one read, which the result
            // columns and the Drawing tab share (RebarXReads.ReadOf), and its left-out list worked out once for each read,
            // with no scene drawn (LeftOut, PileDrawings.LeftOutOf); a choice reads nothing again, as the read is the same
            // (#1299 stage 5, cost).
            IReadOnlyList<PileLeftOut> leftOut = LeftOut();
            // Where nothing can be drawn (leftOut null) the cause is in no type: no type carries the error glyph, and the line
            // says the cause once (#1299 stage 5 round 2, should fix 3). The row marks the types the Drawing tab's list leaves
            // out, worked out as Draw works it out, from the same read (PileDrawings.LeftOutOf; stage 5, no silent failure).
            // A drawing that throws is a fault the Drawing tab says where it fails, and logs (RebarXDrawingTab.Current).
            _typeRow.SetChoices(types.Select(t => new ChoiceRowItem(t, leftOut == null ? null : NotDrawn(t, leftOut))).ToList(), _cageType);
            _typeRow.SetLine(LineOf(_cageType, leftOut == null ? NothingDrawn() : NotDrawn(_cageType, leftOut)));
        }

        // The pile types the drawings of the tables as read now leave out, with why (#310 -7736065657): Cage's type row marks
        // each (#1299 part c, reference map row 18). Worked out from the content's one read of the tables (RebarXReads.ReadOf)
        // with no scene drawn (PileDrawings.LeftOutOf), so a change made while the Drawing tab is shut costs no drawing (#1299
        // stage 5, cost), once for each read. Null where the Drawing tab draws nothing: a table was refused, Parties, Revisions
        // or References among them (RebarXRead.Complete, #1598), the host gives no hasher, or the read failed.
        private IReadOnlyList<PileLeftOut> LeftOut()
        {
            RebarXRead read = _core.ReadOf(_reads);
            if (read == null || !read.Complete) return null;
            if (ReferenceEquals(read, _leftOutOf)) return _leftOut;
            _leftOutOf = read;
            _leftOut = null;
            try
            {
                _leftOut = PileDrawings.LeftOutOf(read.Schedule);
            }
            catch (Exception ex)
            {
                // None, as the tab then draws nothing. The type alone: a message may hold a cell's text or a path.
                _context?.Log?.Warning("RebarX could not read which pile types it draws (" + ex.GetType().Name + ").");
            }
            return _leftOut;
        }

        // What the row says of a type the drawings leave out. The reason after it is PileLeftOut.Why's (#1464).
        private const string NotDrawnWords = "Not drawn";

        // Why the drawings leave a type out, as the Drawing tab says it without the mark («Not drawn (Error)»); null where they
        // draw it.
        private static string NotDrawn(string type, IReadOnlyList<PileLeftOut> leftOut)
        {
            if (type == null) return null;
            PileLeftOut left = leftOut.FirstOrDefault(l => PileMarks.Comparer.Equals(l.Mark, type));
            return left == null ? null : NotDrawnWords + " (" + left.Why + ")";
        }

        // Why the drawings draw no type, said once at the line's end: the first table Excel would not give now, in the words
        // its own page says that with (Unread), «Not drawn: the table RebarX_PileCaps could not be read (Busy)», where
        // Recognize again reads it again (#992); else that RebarX could not read which types it draws. That is where working
        // out the types the drawings leave out failed, which LeftOut logs in those words with the cause's type; where the core
        // failed on the tables, which RebarXReads.ReadOf logs («RebarX could not work out the results»); and where the host
        // gives no hasher, which nothing logs, as Calculate cannot run there either (RebarXModule) (#1299 stage 5 round 7,
        // reviewer 1's O2).
        private string NothingDrawn()
        {
            TableSchema refused = RebarXTables.All.FirstOrDefault(s =>
                _reads.TryGetValue(s, out ReadResult r) && !r.Found && r.Outcome != WriteOutcome.Missing);
            if (refused == null) return NotDrawnWords + ": RebarX could not read which pile types it draws";
            string why = Unread(refused, _reads[refused]).TrimEnd('.');
            return NotDrawnWords + ": " + char.ToLowerInvariant(why[0]) + why.Substring(1);
        }

        // The chosen type's line (reference map rows 15 to 18): its mark, then Diameter, Cover, Cage length and Pile count from
        // its row in Pile types, in the approved mock's words, «P1 · Ø1200 · cover 75 mm · cage 18000 mm» (#1644 CG-09; #1299 stage 5
        // round 7): the diameter after Ø alone, as a drawing writes one, and the other lengths with their headers' unit, mm,
        // in the separators the cells show numbers in (#1395). Each value takes its kind's look, as the table draws the same
        // value (#1377 Q1 A, -7954919905):
        // - a typed value is upright;
        // - a blank Cover shows the table's fallback for it, Settings' cover taken as it is, inherited;
        // - a blank Pile count shows the piles Piles names the type with, worked out, derived.
        // A typed count stays as typed where Piles counts otherwise: the masses go by the counted piles, and only P-06 says so
        // (Q1 A's own words). A blank value with no fallback is left out, as is a blank Diameter or Cage length. Then the
        // type's Mass per pile (MassPerPile), and why the type is not drawn, where it is not. Each value nobody typed says
        // what its cell says of it, so a screen reader hears where it comes from on the line as in the table (#1299 stage 5
        // round 6, reviewer 2's S1): Cover's and Pile count's words are read where their fallbacks read them
        // (RebarXDerived), and the mass's as RebarXColumnWords.MassPerPile says. A typed one says nothing more, as a typed cell.
        private IReadOnlyList<ChoiceRowRun> LineOf(string type, string notDrawn)
        {
            if (type == null) return null;
            var runs = new List<ChoiceRowRun> { new ChoiceRowRun(type) };
            RowSnapshot row = PileTypeRow(type);
            if (row != null)
            {
                AddLength(runs, "\u00d8", row, PileTables.Diameter, string.Empty);
                AddLength(runs, "cover ", row, PileTables.Cover, Millimetres,
                          RebarXDerived.SettingsCover(SnapshotOf(RebarXTables.Settings)),
                          FallbackKind.Inherited, RebarXColumnWords.Cover);
                AddLength(runs, "cage ", row, PileTables.CageLength, Millimetres);
                CellValue typed = row[TypeHeader(PileTables.PileCount)];
                bool counted = IsBlank(typed);
                CellValue count = counted ? RebarXDerived.TypeCount(SnapshotOf(RebarXTables.Piles))(row[TypeHeader(PileTables.Type)]) : typed;
                if (!IsBlank(count))
                    runs.Add(new ChoiceRowRun(string.Empty, Piles(count), counted ? FallbackKind.Derived : (FallbackKind?)null,
                                              counted ? RebarXColumnWords.PileCount : null));
                runs.Add(MassPerPile(type));
            }
            if (notDrawn != null) runs.Add(new ChoiceRowRun(notDrawn));
            return runs;
        }

        // The words of the sheet's by-type column the line's last value is (BbsMasses.ByTypeColumns), Pile types' column's.
        private const string MassPerPileHeader = RebarXResults.MassPerPile;

        // The type's Mass per pile (#1378 study row 4, moved here by the coordinator, #1378 -7960577236). It is what Calculate
        // prints for the type for the tables as they stand, read where every place that shows it reads it (BbsMasses.KgPerPile,
        // #1449). It is drawn in the column's format, after its words lowercased as the line takes a header, with kg (#1378
        // Q2), and derived (#1377 Q1 A). The dash stands where Calculate prints none (#1449 A; the study's row 15). It is no
        // value, so it is words, in the line's colour (#1299 stage 5 round 5, reviewer 1's O3; round 6, reviewer 1's N1):
        // - a type of no pile, as the pile count before it shows;
        // - a type the sheet leaves out, whose Errors Pile types' Checks column counts;
        // - a type the core builds none of;
        // - and where no schedule could be read, as the line's end says.
        private ChoiceRowRun MassPerPile(string type)
        {
            ResultColumn column = BbsMasses.ByTypeColumns.Single(c => c.Header == MassPerPileHeader);
            string words = column.Header.ToLowerInvariant() + " ";
            double? kg = KgPerPileOf(type);
            return kg.HasValue
                ? new ChoiceRowRun(words, kg.Value.ToString(column.NumberFormat, _cageNumbers) + " kg", FallbackKind.Derived,
                                   RebarXColumnWords.MassPerPile)
                : new ChoiceRowRun(words + "\u2013");
        }

        // The Mass per pile Calculate prints for the type, for the tables as they stand, or null where it prints none: read as
        // Pile types' Mass per pile column reads it (RebarXResults.TypeColumns), from the content's one read of the tables
        // (RebarXReads.ReadOf), which stands wherever Calculate prints, with a block table refused too (#1598), and whose
        // split of the sheet is made once (RebarXRead.IsWritten).
        private double? KgPerPileOf(string type)
        {
            RebarXRead read = _core.ReadOf(_reads);
            PileTypeSchedule scheduled = read?.Schedule.Types.FirstOrDefault(t => PileMarks.Comparer.Equals(t.Mark, type));
            return scheduled != null && read.IsWritten(scheduled) ? BbsMasses.KgPerPile(scheduled) : null;
        }

        // One length of the line with no fallback: the typed value, else nothing.
        private void AddLength(List<ChoiceRowRun> runs, string words, RowSnapshot row, string column, string unit) =>
            AddLength(runs, words, row, column, unit, CellValue.Empty, FallbackKind.Inherited, null);

        // The unit after a length on the line, its header's.
        private const string Millimetres = " mm";

        // One length of the line: the typed value, upright; else the fallback, in its kind's look (#1377 Q1 A), saying what its
        // cell says of it; else nothing. A number takes the unit given after it; a value that is not one, none.
        private void AddLength(List<ChoiceRowRun> runs, string words, RowSnapshot row, string column, string unit,
                                      CellValue fallback, FallbackKind fallbackKind, string fallbackDescription)
        {
            CellValue typed = row[TypeHeader(column)];
            bool blank = IsBlank(typed);
            CellValue shown = blank ? fallback : typed;
            if (IsBlank(shown)) return;
            runs.Add(new ChoiceRowRun(words, shown.Kind == CellKind.Number ? Number(shown.Number) + unit : shown.ToString(),
                                      blank ? fallbackKind : (FallbackKind?)null, blank ? fallbackDescription : null));
        }

        // «1 pile», «24 piles»; a value that is not a number as the table shows it.
        private string Piles(CellValue count) =>
            count.Kind != CellKind.Number ? count.ToString() : Number(count.Number) + (count.Number == 1 ? " pile" : " piles");

        private string Number(double value) => value.ToString(TableEditor.GeneralNumberFormat, _cageNumbers);

        private static bool IsBlank(CellValue value) =>
            value.Kind == CellKind.Empty || (value.Kind == CellKind.Text && string.IsNullOrWhiteSpace(value.Text));

        private static string TypeHeader(string column) => RebarXTables.HeaderOf(PileTables.Types, column);

        // The chosen type's row in Pile types: the first whose Type is the type, as CageTypes keeps the first.
        private RowSnapshot PileTypeRow(string type)
        {
            TableSnapshot types = SnapshotOf(RebarXTables.PileTypes);
            return types?.Rows.FirstOrDefault(r => PileMarks.Comparer.Equals(PileInput.MarkOf(r[TypeHeader(PileTables.Type)]), type));
        }

        private WindowContent Tree()
        {
            WindowPage[] pages = RebarXPages.All.Select(Page).ToArray();
            // Calculate is the tree's one item in the status line. Its words are set as the tree is made, at the open and at
            // each Recognize, and again after each of its presses.
            SetCalculateText();
            return new WindowContent(
                new[]
                {
                    new PageGroup(GroupId, "RebarX", PageGroupKind.Module, new[] { new PageElement(ElementId, "Piles", pages) }, Glyph),
                },
                // Issues after Drawing, in the side pane as the owner placed it («Issues tab, side pane», #870 -7918982260),
                // where RebarX's tables are checked. The pane and its tabs are the shell's (IS-02, #1644).
                tabs: new[] { new SideTab(RebarXDrawingTab.TabId, RebarXDrawingTab.TabTitle), _issues?.Tab }.Where(t => t != null).ToArray(),
                statusItems: new[] { _calculateItem, _issues?.Item, _drawing.Saved }.Where(i => i != null).ToArray());
        }

        // A page of the tree (RebarXPages), with what is live in it: its presses, its banners and its count.
        private WindowPage Page(RebarXPage of)
        {
            string id = of.Id;
            // Each page makes its own Recognize again. Secondary, so the window puts it in ⋯ More (A2.5) and A2.2 stays empty.
            bool cage = id == CagePage;
            var page = new WindowPage(id, of.Title,
                actions: new[] { new PageAction(RecognizeAgainAction, RecognizeAgainText, null, new ButtonAction(Recognize)) },
                opensWithTab: of.ShowsDrawing ? RebarXDrawingTab.TabId : null, section: of.Section,
                // A page that opens with the Drawing tab exports the sheet of the type it shows (#1315).
                export: of.ShowsDrawing ? _drawing.Export : null,
                // With no pile type Cage has nothing of its own to show, and says what comes first (#1885).
                emptyText: cage ? RebarXWords.Of(PileTables.Types).Empty : null, emptyDetail: cage ? RebarXWords.CageEmptyDetail : null,
                emptyAction: cage && _edits != null
                    ? new PageAction(RebarXWords.CageEmptyActionId, RebarXWords.Of(PileTables.Types).Add, null, new ButtonAction(AddFirstType)) : null);
            if (cage) SetCageState(page);
            // The page's banners, in the order they were first shown, which PageArea draws them in, kept when a Recognize makes
            // the pages again: Cage's Warning that Pile types was not read is shown as the page is made, before the undo notice,
            // which stays on its page until Got it. A banner the page did not hold before comes after those it held.
            WindowPage before = Content?.Page(id);
            var banners = new List<PageBanner>();
            if (id == CagePage && !ReadOf(RebarXTables.PileTypes).Found && !_typesWarningClosed) banners.Add(TypesWarning());
            if (id == PileTypesPage)
            {
                LeadToCage(before);
                if (_leadsToCage != null) banners.Add(CageNext(_leadsToCage));
            }
            if (_noticePage == id) banners.Add(UndoNotice());
            if (_answerPage == id) banners.Add(_undoAnswer);
            foreach (PageBanner banner in banners.OrderBy(b => PlaceOn(before, b.Id))) page.Show(banner);
            if (id == PileTypesPage && before == null) LeadToCage(page);
            if (id == CagePage) _typesWarned = banners.Any(b => b.Id == RebarXWords.TypesUnreadId);
            if (of.CountsRows)
            {
                ReadResult read = ReadOf(of.Tables[0].Schema);
                if (read.Found) page.Count = read.Snapshot.Rows.Count;
            }
            return page;
        }

        private WindowContent NoElement()
        {
            // Recognize this workbook is Secondary, the emphasis a button takes by default: not a main action, so A2.2 stays
            // empty. Choose element › Pile creates the ten tables and the Settings row, then recognizes the workbook (step 2e).
            var page = new WindowPage(NoElementPage, NoElementPageTitle, emptyText: NoElementText,
                emptyAction: new PageAction(RecognizeAction, RecognizeText, null, new ButtonAction(Recognize)),
                emptyChoice: _chooseElement, emptyDetail: NoElementDetail);
            return new WindowContent(new[]
            {
                new PageGroup(GroupId, "RebarX", PageGroupKind.Module, new[] { new PageElement(ElementId, NoElementTitle, new[] { page }) }, Glyph),
            });
        }

        /// <summary>
        /// The host's store as the service sees it, keeping what each read gave, so a table the store could not read still
        /// says why without a second read. Writes pass through.
        /// </summary>
        private sealed class KeptReads : ITableStore
        {
            private readonly ITableStore _store;
            private readonly Dictionary<string, ReadResult> _last = new Dictionary<string, ReadResult>(StringComparer.Ordinal);

            public KeptReads(ITableStore store)
            {
                _store = store;
            }

            /// <summary>What the last read of the table gave, or null where none was made.</summary>
            public ReadResult Last(string tableId)
            {
                ReadResult read;
                return _last.TryGetValue(tableId, out read) ? read : null;
            }

            public ReadResult Read(TableSchema schema)
            {
                ReadResult read = _store.Read(schema);
                _last[schema.TableId] = read;
                return read;
            }

            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes) => _store.Write(schema, writes);

            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows) =>
                _store.InsertRows(schema, position, rows);

            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows) => _store.DeleteRows(schema, rows);
        }
    }
}
