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
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.samples
{
    /// <summary>
    /// A made-up product, for a window to draw before any real one is ready (#1956, section 5's proof on paper): ducts in a
    /// building, with one page of each kind of body. It has no test in it, so a gallery or another window's tests link this
    /// file alone. Its numbers mean nothing.
    /// </summary>
    public sealed class DuctX : IPagedProduct, IProduct
    {
        public const string DuctsPage = "ducts", SettingsPage = "settings", LossesPage = "losses", StartPage = "start";
        public const string DrawingTab = "drawing", IssuesTab = "issues";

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
        public string Glyph => "wind";
        public IProduct Product => this;

        public IProductProject Open(IProject project, IModuleLog log) => new Opened(project);

        public IProductPages CreatePages(IProject project, IProductProject open) => new Pages(project, (Opened)open);

        /// <summary>A project of two sizes and two ducts, the second with no size yet.</summary>
        /// <param name="scheduler">When its checks run; a window gives its host's.</param>
        public static SampleProject Sample(IValidationScheduler scheduler) => new SampleProject(new DuctX(), "Level 3 ducts", scheduler,
            new[] { Sizes, Ducts, Settings },
            new[]
            {
                new[] { Row("A", 600.0, 300.0), Row("B", 400.0, 250.0) },
                new[] { Row("D-01", "A", 4200.0), Row("D-02", null, 3100.0) },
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
                    if (duct["Size"].IsBlank || duct["Length"].IsBlank || !sizes.TryGetValue(duct["Size"].Text, out RowSnapshot size)) continue;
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
            private readonly WindowPage _ducts = new WindowPage(DuctsPage, "Ducts", opensWithTab: DrawingTab);
            private DrawingView _plan;

            public Pages(IProject project, Opened open)
            {
                _project = project;
                _open = open;
                Content = new WindowContent(new[]
                {
                    new PageGroup("ductx", "DuctX", PageGroupKind.Module, new[]
                    {
                        new PageElement("duct", "Ducts", new[]
                        {
                            _ducts, new WindowPage(LossesPage, "Pressure loss"),
                            new WindowPage(SettingsPage, "Settings"), new WindowPage(StartPage, "Start"),
                        }),
                    }),
                }, new[] { new SideTab(DrawingTab, "Drawing"), new SideTab(IssuesTab, "Issues") });
                _project.Edits.ModelChanged += OnModelChanged;
                _ducts.Selection.Changed += (s, e) => BodyChanged?.Invoke(DrawingTab);
            }

            public WindowContent Content { get; }

            // DuctX's pages never come or go, so its content is one for good.
            public event Action ContentChanged { add { } remove { } }

            public event Action<string> BodyChanged;

            private IReadOnlyList<RowSnapshot> RowsOf(TableSchema schema) => _project.Edits.Current.Tables[schema.TableId].Rows;

            public PageBody Body(string pageOrTabId)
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
                    case SettingsPage:
                        return new RecordBody(
                            new TablePart(Settings).WithFallbacks(new[] { new BlankFallback("Air density", row => CellValue.FromNumber(1.2), "The usual density.") }),
                            new[] { new RecordSection("Project", "What this project is.", new[] { RecordRow.Column("Project name", null), RecordRow.Column("Air density", "Typed or usual") }) });
                    case LossesPage:
                        return new ResultsBody(Losses, LossTable(), "Give a duct a size and a length to see its pressure loss.");
                    case StartPage:
                        return new StartBody("What are we sizing?", "Type the ducts, or read them from the model.",
                            new[] { new PageAction("read", "Read from the model", "download", new ButtonAction(() => { }, () => false, () => "No model is open.")) },
                            "The numbers here mean nothing.");
                    case DrawingTab:
                        return new DrawingBody(new[] { Plan() }, "plan", Marked(), duct => new PagePlace(DuctsPage, duct));
                    case IssuesTab:
                        return new FindingsBody(f => "Ducts", f => new PagePlace(DuctsPage, f.Subjects[0]), (f, ended) => "This duct can't be shown now.",
                                                new FindingsListOptions(f => f.Subjects.Count > 0, "DuctX's checks failed.",
                                                                        "DuctX's checks failed. Reading the tables found nothing wrong.", null));
                    default:
                        throw new ArgumentException("DuctX has no page and no tab " + pageOrTabId + ".", nameof(pageOrTabId));
                }
            }

            public void Typing(TypedRow row) => _open.Typed = row;

            private IReadOnlyList<CellValue> Volumes(IReadOnlyList<TableEditorRow> rows)
            {
                Dictionary<string, double> areas = RowsOf(Sizes).Where(s => !s["Width"].IsBlank && !s["Height"].IsBlank)
                    .ToDictionary(s => s.Key, s => s["Width"].Number * s["Height"].Number / 1e6, StringComparer.OrdinalIgnoreCase);
                return rows.Select(row => !row["Size"].IsBlank && !row["Length"].IsBlank && areas.TryGetValue(row["Size"].Text, out double area)
                    ? CellValue.FromNumber(Math.Round(area * row["Length"].Number / 1000, 3)) : CellValue.Empty).ToList();
            }

            private TableSnapshot LossTable()
            {
                List<(string Mark, double Loss)> results = _open.Results().ToList();
                if (results.Count == 0) return null;
                var table = new InMemoryTableStore(_project.Hasher);
                table.Add(Losses.TableId, Losses.DefaultName, TableSheetLayout.HeaderRow, Losses.Columns.Select(c => c.Header).ToArray(),
                          results.Select(r => new[] { CellValue.FromText(r.Mark), CellValue.FromNumber(r.Loss) }).ToArray());
                return table.Read(Losses).Snapshot;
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
                return _plan = outlines.Length == 0 ? DrawingView.None("plan", "Ducts", "No duct has a length yet.")
                    : DrawingView.Of("plan", "Ducts", new Scene(new Point2(0, 0), new[] { new Layer("ducts", "drawing.structure", outlines, 0) }, 1, _project.Edits.Current.Fingerprint));
            }

            private IEnumerable<EntityRef> Marked()
            {
                PageSelection selected = _ducts.Selection.Current;
                return selected?.Key == null || selected.TableId != Ducts.TableId ? new EntityRef[0] : new[] { TableEntities.Row(Ducts.TableId, selected.Key) };
            }

            // What a change reaches: the drawing and the losses from either table; the ducts' list and volumes from the sizes.
            private void OnModelChanged(object sender, ModelChange change)
            {
                bool ducts = change.Tables.Contains(Ducts.TableId), sizes = change.Tables.Contains(Sizes.TableId);
                if (sizes) BodyChanged?.Invoke(DuctsPage);
                if (!ducts && !sizes) return;
                _plan = null;
                BodyChanged?.Invoke(DrawingTab);
                BodyChanged?.Invoke(LossesPage);
            }

            public void Dispose() => _project.Edits.ModelChanged -= OnModelChanged;   // the page and its channel go with the content
        }
    }

    /// <summary>An open project held in memory alone, for a sample: no file, no workbook, no window.</summary>
    public sealed class SampleProject : IProject, IContentHasher, IModuleLog, IDisposable
    {
        private readonly Validator _checks;

        public SampleProject(IProduct product, string name, IValidationScheduler scheduler, IReadOnlyList<TableSchema> tables, IReadOnlyList<CellValue[][]> rows)
        {
            Name = name;
            var store = new InMemoryTableStore(this);
            for (int i = 0; i < tables.Count; i++)
                store.Add(tables[i].TableId, tables[i].DefaultName, TableSheetLayout.HeaderRow, tables[i].Columns.Select(c => c.Header).ToArray(), rows[i]);
            Edits = new EditService(tables, store, this);
            Edits.Reload();
            Open = product.Open(this, this);
            _checks = new Validator(Edits, Open.ValidateAsync, null, scheduler, this, TimeSpan.FromMilliseconds(300));
        }

        /// <summary>What the product made of it.</summary>
        public IProductProject Open { get; }

        public string Key { get; } = Guid.NewGuid().ToString("N");
        public string Name { get; }
        public EditService Edits { get; }
        public IContentHasher Hasher => this;
        public IFindingsView Findings => _checks;
        public string ReadOnlyReason => null;

        /// <summary>Runs the checks now.</summary>
        public void Check() => _checks.Start();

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
