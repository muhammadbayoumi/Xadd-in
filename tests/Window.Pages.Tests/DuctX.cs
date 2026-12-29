using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.samples
{
    /// <summary>
    /// A made-up product, for a window to draw before any real one is ready (#1956, section 5's proof on paper): ducts in a
    /// building, with one page of each kind of body, and each thing a real product's page asks of a window. It has no test in it,
    /// so a gallery or another window's tests link this file alone. Its numbers mean nothing.
    /// </summary>
    public sealed class DuctX : IPagedProduct, IProduct
    {
        public static GuideSketch SizeGuide()
        {
            const string role = "drawing.structure";
            var edge = new StrokeStyle(role, LineKind.Solid, 1.5, SizeUnit.World);
            var shapes = new Primitive[]
            {
                new Polyline(default, new[] { new Point2(33, 22), new Point2(177, 22), new Point2(177, 92), new Point2(33, 92) }, true, edge),
                new Label(default, new Point2(105, 106), "Width", 13 * Label.CapHeightPerEm, SizeUnit.Device, LabelAlignment.Centre, 0, role),
                new Label(default, new Point2(207, 57), "Height", 13 * Label.CapHeightPerEm, SizeUnit.Device, LabelAlignment.Centre, 0, role)
            };
            var scene = new Scene(default, new[] { new Layer("size", role, shapes, 0) }, 1, "size");
            return new GuideSketch("Duct section", "Width across the top, Height along the right side.", scene, 240, 128, PrintPalette.Default);
        }

        public const string DuctsPage = "ducts", FittingsPage = "fittings", SettingsPage = "settings", LossesPage = "losses", StartPage = "start";
        public const string DrawingTab = "drawing", IssuesTab = "issues", LossesItem = "losses-state";

        public static readonly TableSchema Sizes = new TableSchema("sizes", "DuctX_Sizes", new[] { "Size" }, new[]
        {
            new ColumnSpec("Size", ColumnType.Text, required: true),
            new ColumnSpec("Width", ColumnType.Number, required: true, unit: "mm", numberFormat: "0"),
            new ColumnSpec("Height", ColumnType.Number, required: true, unit: "mm", numberFormat: "0"),
        }, new TableSheetLayout("Duct sizes"));

        public static readonly TableSchema Ducts = new TableSchema("ducts", "DuctX_Ducts", new[] { "Mark" }, new[]
        {
            new ColumnSpec("Mark", ColumnType.Text, required: true),
            new ColumnSpec("Size", ColumnType.Text, required: false),
            new ColumnSpec("Length", ColumnType.Number, required: false, unit: "mm", numberFormat: "0"),
        }, new TableSheetLayout("Ducts"));

        /// <summary>The fittings of every duct, numbered from 1 in each; its page shows one duct's.</summary>
        public static readonly TableSchema Fittings = new TableSchema("fittings", "DuctX_Fittings", new[] { "Duct", "No." }, new[]
        {
            new ColumnSpec("Duct", ColumnType.Text, required: true),
            new ColumnSpec("No.", ColumnType.Integer, required: true, numberFormat: "0"),
            new ColumnSpec("Kind", ColumnType.Choice, required: true, choices: new[] { "Bend", "Damper", "Tee" }),
        }, new TableSheetLayout("Fittings"));

        public static readonly TableSchema Settings = new TableSchema("settings", "DuctX_Settings", new string[0], new[]
        {
            new ColumnSpec("Project name", ColumnType.Text, required: false),
            new ColumnSpec("Air density", ColumnType.Number, required: false, unit: "kg/m³", numberFormat: "0.00"),
        }, new TableSheetLayout("Settings"));

        public static readonly TableSchema Losses = new TableSchema("losses", "DuctX_Losses", new[] { "Mark" }, new[]
        {
            new ColumnSpec("Mark", ColumnType.Text, required: true),
            new ColumnSpec("Loss", ColumnType.Number, required: true, unit: "Pa", numberFormat: "0.0"),
        }, new TableSheetLayout("Pressure loss"));

        public string Id => "ductx";
        public string Name => "DuctX";
        public string Glyph => "layers-2";
        public string ResultsName => "the fittings list";
        public IProduct Product => this;

        public ProjectFormat Format { get; } = new ProjectFormat("DuctX", 1, new[] { Sizes, Ducts, Fittings, Settings },
            new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> { [Settings.TableId] = new[] { new Dictionary<string, CellValue>() } });

        public string SectionOf(string tableId) => tableId == Fittings.TableId ? FittingsPage : tableId == Settings.TableId ? SettingsPage : DuctsPage;

        public IProductProject Open(IProject project, IModuleLog log) => new Opened(project);

        public IProductPages CreatePages(IProject project, IProductProject open) => new Pages(project, (Opened)open);

        /// <summary>A project of two sizes and two ducts, the second with no size yet, and two fittings on the first.</summary>
        /// <param name="scheduler">When its checks run; a window gives its host's.</param>
        public static SampleProject Sample(IValidationScheduler scheduler) => new SampleProject(new DuctX(), "Level 3 ducts", scheduler,
            new[] { Sizes, Ducts, Fittings, Settings },
            new[]
            {
                new[] { Row("A", 600.0, 300.0), Row("B", 400.0, 250.0) },
                new[] { Row("D-01", "A", 4200.0), Row("D-02", null, 3100.0) },
                new[] { Row("D-01", 1.0, "Bend"), Row("D-01", 2.0, "Damper") },
                new[] { Row("Level 3 ducts", null) },
            });

        private static CellValue[] Row(params object[] values) => values.Select(v => v == null ? CellValue.Empty
            : v is double number ? CellValue.FromNumber(number) : CellValue.FromText((string)v)).ToArray();

        /// <summary>What DuctX makes of a project: one check, and one result a duct.</summary>
        private sealed class Opened : IProductProject
        {
            private readonly IProject _project;

            public Opened(IProject project) => _project = project;

            public volatile TypedRow Typed;

            public Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation)
            {
                TypedRow typed = Typed;
                List<Finding> found = snapshot.Tables[Ducts.TableId].Rows
                    .Where(row => row["Size"].IsBlank && !(typed != null && typed.TableId == Ducts.TableId && typed.SheetRow == row.SheetRow))
                    .Select(row => new Finding("D-01", Severity.Warning, "Duct " + row.Key + " has no size.", null, DuctsPage,
                                               new[] { TableEntities.Row(Ducts.TableId, row.Key) }, null, null)).ToList();
                return Task.FromResult(new FindingSet(found, 1, null));
            }

            public IEnumerable<(string Mark, double Loss)> Results()
            {
                Dictionary<string, RowSnapshot> sizes = _project.Edits.Current.Tables[Sizes.TableId].Rows.ToDictionary(r => r.Key, StringComparer.OrdinalIgnoreCase);
                foreach (RowSnapshot duct in _project.Edits.Current.Tables[Ducts.TableId].Rows)
                {
                    if (duct["Size"].IsBlank || duct["Length"].IsBlank || !sizes.TryGetValue(duct["Size"].Text, out RowSnapshot size)
                        || size["Height"].Kind != CellKind.Number || size["Height"].Number <= 0) continue;
                    yield return (duct.Key, Math.Round(duct["Length"].Number / size["Height"].Number, 1));
                }
            }

            public string Calculate() => Results().Any() ? null : "No duct has a size and a length yet.";

            public void Dispose()
            {
            }
        }

        private sealed class Pages : IProductPages
        {
            private readonly IProject _project;
            private readonly Opened _open;
            // A page is one object for as long as the window shows the project, so its channel and its count stay with it.
            private readonly WindowPage _ducts, _fittings, _losses, _settings, _start;
            private readonly StatusItem _state;
            private string _duct;                 // the duct whose fittings show
            private string _view = "plan";
            private DrawingView _plan, _sheet;
            private bool _calculated;

            public Pages(IProject project, Opened open)
            {
                _project = project;
                _open = open;
                _ducts = new WindowPage(DuctsPage, "Ducts", new[]
                {
                    new PageAction("calculate", "Calculate", "calculator", new ButtonAction(Calculate, emphasis: ButtonEmphasis.Primary)),
                    new PageAction("add-fitting", "Add fitting", "plus", new ButtonAction(AddFitting, () => Marks().Any(), () => "No ducts yet.")),
                }, opensWithTab: DrawingTab);
                _fittings = new WindowPage(FittingsPage, "Fittings", emptyText: "No ducts yet.",
                    emptyAction: new PageAction("add-duct", "Add duct", "plus", new ButtonAction(() => Going?.Invoke(PagePlace.NewRow(DuctsPage, Ducts.TableId)))));
                _losses = new WindowPage(LossesPage, "Pressure loss");
                _settings = new WindowPage(SettingsPage, "Settings");
                _start = new WindowPage(StartPage, "Start");
                _state = new StatusItem(LossesItem, "Calculate · inputs changed");
                Tell();
                Content = Made();
                _project.Edits.ModelChanged += OnModelChanged;
                _ducts.Selection.Changed += OnSelected;
            }

            public WindowContent Content { get; private set; }

            public event Action ContentChanged;
            public event Action StatusChanged;
            public event Action<string> BodyChanged;
            public event Action<PagePlace> Going;

            // Pressure loss is there only once a duct has one, so a page comes and goes.
            private bool HasLosses => _open.Results().Any();

            private WindowContent Made()
            {
                var pages = new List<WindowPage> { _ducts, _fittings, _settings, _start };
                if (HasLosses) pages.Insert(2, _losses);
                return new WindowContent(new[] { new PageGroup("ductx", "DuctX", PageGroupKind.Module, new[] { new PageElement("duct", "Ducts", pages) }) },
                                         new[] { new SideTab(DrawingTab, "Drawing"), new SideTab(IssuesTab, "Issues") }, new[] { _state });
            }

            // The counts, the empty state and the status line, as the tables are now.
            private void Tell()
            {
                IReadOnlyList<string> marks = Marks();
                // As its row writes it now: a rename may change the letter case alone.
                _duct = marks.FirstOrDefault(m => string.Equals(m, _duct, StringComparison.OrdinalIgnoreCase)) ?? marks.FirstOrDefault();
                _ducts.Count = marks.Count;
                _fittings.State = marks.Count == 0 ? PageState.Empty : PageState.Content;
                _state.Text = _calculated ? "Pressure loss calculated" : "Calculate · inputs changed";
            }

            private IReadOnlyList<string> Marks() => RowsOf(Ducts).Select(d => d.Key).Where(k => k.Length > 0).ToList();

            private void Calculate()
            {
                if (_open.Calculate() != null) return;
                _calculated = true;
                Tell();
                StatusChanged?.Invoke();
                Going?.Invoke(PagePlace.Of(DrawingTab));
            }

            // The selected duct's fittings, ready for one more.
            private void AddFitting()
            {
                Choose(_ducts.Selection.Current?.Key ?? _duct);
                Going?.Invoke(PagePlace.NewRow(FittingsPage, Fittings.TableId));
            }

            public PagePlace PlaceOf(string tableId, RowSnapshot row)
            {
                if (tableId == Fittings.TableId)
                {
                    if (row != null) Choose(Marks().FirstOrDefault(mark => IsOf(row["Duct"], mark)));
                    return PagePlace.Of(FittingsPage);
                }
                if (tableId == Ducts.TableId || tableId == Sizes.TableId) return PagePlace.Of(DuctsPage);
                if (tableId == Settings.TableId) return PagePlace.Of(SettingsPage);
                return tableId == Losses.TableId ? PagePlace.Of(LossesPage) : null;
            }

            private void Choose(string duct)
            {
                if (duct == _duct || !Marks().Contains(duct)) return;
                _duct = duct;
                BodyChanged?.Invoke(FittingsPage);
            }

            private void Show(string view)
            {
                _view = view;
                BodyChanged?.Invoke(DrawingTab);
            }

            private void OnSelected(object sender, SelectionChangedEventArgs e) => BodyChanged?.Invoke(DrawingTab);

            private IReadOnlyList<RowSnapshot> RowsOf(TableSchema schema) => _project.Edits.Current.Tables[schema.TableId].Rows;

            public PageData Body(string pageOrTabId)
            {
                switch (pageOrTabId)
                {
                    case DuctsPage:
                        return new TablesBody(
                            new TablePart(Ducts).WithCaption("Ducts").WithWords(new TablePartWords("Add duct", "New duct", "No ducts yet."))
                                .WithLists(new PickList("Size", RowsOf(Sizes).Select(r => r.Key), v => v + " is not a size in Duct sizes."))
                                .WithDerived(new[] { new DerivedColumn("Volume", "Length", Volumes, TableNumbers.General, unit: "m³", numeric: true,
                                                                       description: "The size's area by the length.") })
                                .WithFaultsInFindings(),
                            new TablePart(Sizes).WithCaption("Duct sizes").WithWords(new TablePartWords("Add size", "New size", "No sizes yet.")));
                    case FittingsPage:
                        string duct = _duct;
                        if (duct == null) return new StartBody("No ducts yet.", "A duct's fittings are typed here.");
                        return new TablesBody(
                            new RowChoice("Duct", RowsOf(Ducts).Where(d => d.Key.Length > 0).Select(d => new ChoiceRowItem(d.Key, d["Size"].IsBlank ? "Duct " + d.Key + " has no size." : null)),
                                          _duct, Choose, About(_duct)),
                            FittingsOf(duct));
                    case SettingsPage:
                        var density = CellValue.FromNumber(1.2);
                        var topic = new RecordTopic("project", "Project", "Project", new[] { "rect 4 3 16 18 2" }, new[]
                        {
                            new RecordSetting(RecordRow.Column("Project name", null)),
                            new RecordSetting(RecordRow.Column("Air density", "Typed or usual"), _ => new RecordBlank(density))
                        });
                        return new RecordBody(
                            new TablePart(Settings).WithFallbacks(new[] { new BlankFallback("Air density", row => density, "The usual density.") }),
                            new[] { topic }, topic.Id);
                    case LossesPage:
                        return LossBody();
                    case StartPage:
                        return new StartBody("What are we sizing?", "Type the ducts, or read them from the model.",
                            new[] { new PageAction("read", "Read from the model", "download", new ButtonAction(() => { }, () => false, () => "No model is open.")) },
                            "The numbers here mean nothing.");
                    case DrawingTab:
                        return new DrawingBody(new[] { _view == "plan" ? Plan() : DrawingView.NotMade("plan", "Plan"), _view == "sheet" ? SheetView() : DrawingView.NotMade("sheet", "Sheet") },
                            _view, Show, null, Notes(), Marked(), picked => PagePlace.Of(DuctsPage, picked));
                    case IssuesTab:
                        return new FindingsBody(f => "Ducts", f => PagePlace.Of(DuctsPage, f.Subjects[0]), (f, ended) => "This duct can't be shown now.",
                                                new FindingsListOptions(f => f.Subjects.Count > 0, "DuctX's checks failed.",
                                                                        "DuctX's checks failed. Reading the tables found nothing wrong.", _project.Check));
                    default:
                        throw new ArgumentException("DuctX has no page and no tab " + pageOrTabId + ".", nameof(pageOrTabId));
                }
            }

            public void Opened(string pageId) { }
            public void Typing(TypedRow row)
            {
                _open.Typed = row;
                _project.Check();
            }

            private static bool IsOf(CellValue value, string duct) => string.Equals(value.ToString().Trim(), duct, StringComparison.OrdinalIgnoreCase);

            // «D-01 · size A · 4200 mm · 2 fittings», the last worked out.
            private IEnumerable<ChoiceRowRun> About(string duct)
            {
                RowSnapshot row = RowsOf(Ducts).First(d => IsOf(CellValue.FromText(d.Key), duct));
                yield return new ChoiceRowRun(duct);
                if (!row["Size"].IsBlank) yield return new ChoiceRowRun("size ", row["Size"].ToString());
                if (!row["Length"].IsBlank) yield return new ChoiceRowRun(string.Empty, row["Length"].Number.ToString(TableNumbers.Whole, CultureInfo.CurrentCulture) + " mm");
                yield return new ChoiceRowRun(string.Empty, RowsOf(Fittings).Count(f => IsOf(f["Duct"], duct)) + " fittings", FallbackKind.Derived, "The rows of Fittings that name the duct.");
            }

            private TablePart FittingsOf(string duct) =>
                new TablePart(Fittings).WithWords(new TablePartWords("Add fitting", "New fitting", "No fittings on this duct."))
                    .Showing(row => IsOf(row["Duct"], duct), duct)
                    .FollowingChoices(Ducts.TableId, FittingsOf, row => Marks().Any(mark => IsOf(row["Duct"], mark)))
                    .WithNewRow(read => NextFitting(read, duct), "Duct", "No.").WithAfterDelete(Renumbered);

            // A new fitting is the chosen duct's, numbered after its last, those on their way to Excel counted too.
            private static NewRowFill NextFitting(NewRowRead read, string duct)
            {
                int held = read.Table?.Rows.Count(f => IsOf(f["Duct"], duct)) ?? 0, sent = read.Placed.Count(p => IsOf(p.Values["Duct"], duct));
                return new NewRowFill(new Dictionary<string, CellValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Duct"] = CellValue.FromText(duct), ["No."] = CellValue.FromNumber(held + sent + 1),
                }, read.Table?.BodyRowCount ?? 0);
            }

            private IReadOnlyList<RowSet> Renumbered(RowsDeleted deleted) => deleted.Left.GroupBy(f => f["Duct"].ToString(), StringComparer.OrdinalIgnoreCase)
                .SelectMany(duct => duct.Select((f, i) => (Row: f, No: i + 1.0))).Where(f => f.Row["No."].Kind != CellKind.Number || f.Row["No."].Number != f.No)
                .Select(f => new RowSet(f.Row, "No.", CellValue.FromNumber(f.No))).ToList();

            private IEnumerable<BodyNote> Notes() => RowsOf(Ducts).Where(d => d["Length"].IsBlank)
                .Select(d => new BodyNote("Not drawn: " + d.Key + " (no length)", () => PagePlace.Of(DuctsPage, TableEntities.Cell(Ducts.TableId, d.Key, "Length"))));

            private IReadOnlyList<CellValue> Volumes(IReadOnlyList<TableEditorRow> rows)
            {
                Dictionary<string, double> areas = RowsOf(Sizes).Where(s => !s["Width"].IsBlank && !s["Height"].IsBlank)
                    .ToDictionary(s => s.Key, s => s["Width"].Number * s["Height"].Number / 1e6, StringComparer.OrdinalIgnoreCase);
                return rows.Select(row => !row["Size"].IsBlank && !row["Length"].IsBlank && areas.TryGetValue(row["Size"].Text, out double area)
                    ? CellValue.FromNumber(Math.Round(area * row["Length"].Number / 1000, 3)) : CellValue.Empty).ToList();
            }

            private PageData LossBody()
            {
                List<(string Mark, double Loss)> results = _open.Results().ToList();
                if (results.Count == 0) return new StartBody("Give a duct a size and a length to see its pressure loss.");

                string summary = $"Ducts with a loss: {results.Count} of {RowsOf(Ducts).Count}.";
                var columns = new[] { new ResultColumn("Mark", ResultColumnKind.Text), new ResultColumn("Loss", ResultColumnKind.Number, "0.0") };
                var table = new ResultTable(Losses.DefaultName, columns, results.Select(r => Row(r.Mark, r.Loss)).ToArray(),
                                            Row("Total", results.Sum(r => r.Loss)));
                return new ResultsBody(new[]
                {
                    new ResultBlock("Summary", new[] { summary }),
                    new ResultBlock("Pressure loss", new[] { "Losses in Pa." }, table),
                });
            }

            // Every duct with a length, one over the other. Kept until a table it draws changes, so a mark alone is no new drawing.
            private DrawingView Plan()
            {
                if (_plan != null) return _plan;
                Primitive[] outlines = RowsOf(Ducts).Where(d => !d["Length"].IsBlank).Select((duct, i) =>
                {
                    double length = duct["Length"].Number / 1000;
                    return (Primitive)new Polygon(TableEntities.Row(Ducts.TableId, duct.Key),
                        new[] { new Point2(0, i), new Point2(length, i), new Point2(length, i + 0.6), new Point2(0, i + 0.6) }, null, DrawingRoles.ConcreteArea,
                        new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device));
                }).ToArray();
                return _plan = outlines.Length == 0 ? DrawingView.None("plan", "Plan", "No duct has a length yet.")
                    : DrawingView.Of("plan", "Plan", new Scene(new Point2(0, 0), new[] { new Layer("ducts", "drawing.structure", outlines, 0) }, 1, _project.Edits.Current.Fingerprint), PrintPalette.Default);
            }

            private DrawingView SheetView()
            {
                if (_sheet != null) return _sheet;
                Scene plan = Plan().Parts.SingleOrDefault()?.Scene;
                return _sheet = plan == null ? DrawingView.None("sheet", "Sheet", "No duct has a length yet.") : DrawingView.Of("sheet", "Sheet", new Sheet(SheetSize.A4, new[]
                {
                    Viewport.PaperSpace("paper", new Scene(new Point2(0, 0), new[] { SheetFrame.Build(SheetSize.A4, SheetFrame.DefaultMarginMm) }, 1, "paper"), SheetSize.A4),
                    new Viewport("plan", plan, PaperTransform.AtRatio(new Bounds(20, 20, 190, 200), 50, 1, new Point2(2, 1))),
                }, PrintPalette.Default));
            }

            private IEnumerable<EntityRef> Marked()
            {
                PageSelection selected = _ducts.Selection.Current;
                return selected?.Key == null || selected.TableId != Ducts.TableId ? new EntityRef[0] : new[] { TableEntities.Row(Ducts.TableId, selected.Key) };
            }

            // What a change reaches: the status line and the counts always; the drawing and the losses from either table; the ducts'
            // list and volumes from the sizes; the fittings' choices from the ducts; and the pages themselves, where one came or went.
            private void OnModelChanged(object sender, ModelChange change)
            {
                bool ducts = change.Tables.Contains(Ducts.TableId), sizes = change.Tables.Contains(Sizes.TableId);
                _calculated = false;
                Tell();
                bool had = Content.Page(LossesPage) != null;
                if (had != HasLosses)
                {
                    Content = Made();
                    ContentChanged?.Invoke();
                }
                else StatusChanged?.Invoke();
                if (sizes) BodyChanged?.Invoke(DuctsPage);
                if (ducts || change.Tables.Contains(Fittings.TableId)) BodyChanged?.Invoke(FittingsPage);
                if (!ducts && !sizes) return;
                _plan = null;
                _sheet = null;
                BodyChanged?.Invoke(DrawingTab);
                if (HasLosses) BodyChanged?.Invoke(LossesPage);
            }

            public void Dispose()
            {
                _project.Edits.ModelChanged -= OnModelChanged;
                _ducts.Selection.Changed -= OnSelected;
            }
        }
    }

    /// <summary>An open project held in memory alone, for a sample: no file, no workbook, no window.</summary>
    public sealed class SampleProject : IProject, IContentHasher, IModuleLog, IDisposable
    {
        private readonly Validator _checks;

        public SampleProject(IProduct product, string name, IValidationScheduler scheduler, IReadOnlyList<TableSchema> tables, IReadOnlyList<CellValue[][]> rows)
        {
            Name = name;
            var store = new ProjectTables(this);
            for (int i = 0; i < tables.Count; i++)
                store.Put(new TableContent(tables[i].TableId, tables[i].DefaultName, TableSheetLayout.HeaderRow, tables[i].Columns.Select(c => c.Header).ToArray(), rows[i]));
            Edits = new EditService(tables, store, this);
            Edits.Reload();
            Open = product.Open(this, this);
            _checks = new Validator(Edits, Open.ValidateAsync, product.SectionOf, scheduler, this, TimeSpan.FromMilliseconds(300));
        }

        /// <summary>What the product made of it.</summary>
        public IProductProject Open { get; }

        public string Key { get; } = Guid.NewGuid().ToString("N");
        public string Name { get; }
        public EditService Edits { get; }
        public IContentHasher Hasher => this;
        public IFindingsView Findings => _checks;
        public string ReadOnlyReason => null;

        public void Check() => _checks.Start();

        /// <summary>None, unless a test gives some.</summary>
        public ProjectFileResults Results { get; set; }

        public ReadResult ReadResults(TableSchema schema) => ReadResult.Fail(WriteOutcome.Missing, "A sample keeps no results.");

        public ResultSheetsWrite WriteResults(ResultSheetSet results, string inputFingerprint) => throw new NotSupportedException("A sample keeps no results.");

        // A sample's fingerprint is its text's own hash code: it only has to change when the tables do.
        string IContentHasher.Sha256Hex(string text)
        {
            unchecked
            {
                ulong hash = 14695981039346656037;
                foreach (char c in text) hash = (hash ^ c) * 1099511628211;
                return hash.ToString("x16", CultureInfo.InvariantCulture).PadLeft(64, '0');
            }
        }

        void IModuleLog.Info(string message) { }
        void IModuleLog.Warning(string message) { }
        void IModuleLog.Error(string message, Exception exception) { }

        public void Dispose()
        {
            _checks.Dispose();
            Open.Dispose();
        }
    }
}
