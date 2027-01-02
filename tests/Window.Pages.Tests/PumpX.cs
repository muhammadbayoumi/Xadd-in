using System;
using System.Collections.Generic;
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
    /// <summary>A second product whose only table shares its id with DuctX's second table.</summary>
    internal sealed class PumpX : IPagedProduct, IProduct
    {
        private static readonly TableSchema Sizes = new TableSchema("sizes", "PumpX_Sizes", new[] { "Pump" }, new[]
        {
            new ColumnSpec("Pump", ColumnType.Text, required: true),
            new ColumnSpec("Flow", ColumnType.Number, required: false, unit: "l/s", numberFormat: "0.0"),
            new ColumnSpec("Drive", ColumnType.Choice, required: false, choices: new[] { "Electric", "Diesel" }),
        }, new TableSheetLayout("Pumps"));

        public string Id => "pumpx";
        public string Name => "PumpX";
        public string Glyph => "gauge";
        public string ResultsName => null;
        public IProduct Product => this;
        public ProjectFormat Format { get; } = new ProjectFormat("PumpX", 1, new[] { Sizes });
        public string SectionOf(string tableId) => "pumps";
        public IProductProject Open(IProject project, IModuleLog log) => new Opened();
        public IProductPages CreatePages(IProject project, IProductProject open) => new Pages(project);

        internal static SampleProject Sample(IValidationScheduler scheduler) => new SampleProject(new PumpX(), "West station", scheduler,
            new[] { Sizes }, new[] { new[]
            {
                new[] { CellValue.FromText("P-1"), CellValue.FromNumber(12.5), CellValue.FromText("Electric") },
                new[] { CellValue.FromText("P-2"), CellValue.Empty, CellValue.FromText("Diesel") },
                new[] { CellValue.FromText("P-3"), CellValue.FromNumber(8), CellValue.Empty },
            } });

        private sealed class Opened : IProductProject
        {
            public Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation)
            {
                var faults = snapshot.Tables[Sizes.TableId].Rows.Where(row => row["Flow"].IsBlank)
                    .Select(row => new Finding("P-01", Severity.Error, "Pump " + row.Key + " has no flow.", null, "pumps",
                        new[] { TableEntities.Cell(Sizes.TableId, row.Key, "Flow") }, null, null)).ToList();
                return Task.FromResult(new FindingSet(faults, faults.Count == 0 ? 1 : 0, null));
            }

            public string Calculate() => null;
            public void Dispose() { }
        }

        private sealed class Pages : IProductPages
        {
            private readonly IProject project;
            private readonly WindowPage pumps = new WindowPage("pumps", "Pumps", opensWithTab: "layout");
            private IReadOnlyList<RowSnapshot> Rows => project.Edits.Current.Tables[Sizes.TableId].Rows;
            private DrawingView layout;
            private DrawingView[] sheets;
            private string view = "plan", pump;

            internal Pages(IProject project)
            {
                this.project = project;
                pumps.Count = Rows.Count;
                Content = new WindowContent(new[]
                {
                    new PageGroup("stations", "Stations", PageGroupKind.Module, new[] { new PageElement("station", "Pumping station", new[] { pumps }) }),
                    new PageGroup("reports", "Reports", PageGroupKind.Module, new[] { new PageElement("station", "Lists", new[] { new WindowPage("list", "Pumps by flow"), new WindowPage("sheet", "Sheet") }) }),
                }, new[] { new SideTab("layout", "Layout"), new SideTab("faults", "Faults") });
                project.Edits.ModelChanged += Changed;
            }

            public WindowContent Content { get; }
            public event Action ContentChanged;
            public event Action StatusChanged { add { } remove { } }
            public event Action<string> BodyChanged;
            public event Action<PagePlace> Going { add { } remove { } }

            public PageData Body(string id)
            {
                switch (id)
                {
                    case "pumps":
                        return new TablesBody(new TablePart(Sizes).WithCaption("Pumps").WithFaultsInFindings());
                    case "list":
                        return new TablesBody(new TablePart(Sizes).Showing(row => !row["Flow"].IsBlank));
                    case "sheet":
                        return PumpSheet();
                    case "layout":
                        return new DrawingBody(new[] { layout ?? (layout = Layout()) }, "layout");
                    case "faults":
                        return new FindingsBody(f => "Pumps", f => PagePlace.Of("pumps", f.Subjects[0]), (f, ended) => "This pump is no longer here.",
                            new FindingsListOptions(f => f.Subjects.Count > 0, "PumpX's checks failed.",
                                "PumpX's checks failed. Reading the table found nothing wrong.", project.Check));
                    default:
                        throw new ArgumentException("Unknown PumpX page or tab.", nameof(id));
                }
            }

            private DrawingBody PumpSheet()
            {
                var keys = Rows.Select(row => row.Key).Where(key => key.Length > 0).Distinct().ToArray();
                if (keys.Length == 0)
                    return new DrawingBody(new[] { DrawingView.None("plan", "Plan", "No pumps yet.") }, "plan");
                if (!keys.Contains(pump)) pump = keys[0];
                if (sheets == null)
                {
                    var entity = TableEntities.Row(Sizes.TableId, pump);
                    var stroke = new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Paper);
                    DrawingView SheetOf(string id, string title, Primitive shape)
                    {
                        var scene = new Scene(default, new[] { new Layer("pump", "drawing.structure", new[] { shape }, 0) },
                            1, project.Edits.Current.Fingerprint);
                        return DrawingView.Of(id, title, new Sheet(SheetSize.A4, new[]
                        {
                            new Viewport(id, scene, PaperTransform.AtRatio(new Bounds(20, 20, 190, 200), 20, 1, default))
                        }, PrintPalette.Default));
                    }
                    sheets = new[]
                    {
                        SheetOf("plan", "Plan", new Arc(entity, default, 1, 0, 2 * Math.PI, stroke)),
                        SheetOf("section", "Section", new Polyline(entity, new[] { new Point2(-1, -1), new Point2(1, -1),
                            new Point2(1, 1), new Point2(-1, 1) }, true, stroke))
                    };
                }
                return new DrawingBody(sheets, view, id => { view = id; BodyChanged?.Invoke("sheet"); },
                    new RowChoice("Pump", keys.Select(key => new ChoiceRowItem(key)), pump,
                        key => { pump = key; sheets = null; BodyChanged?.Invoke("sheet"); }),
                    picked: shape => PagePlace.Of("pumps", shape));
            }

            private DrawingView Layout()
            {
                if (Rows.Count == 0) return DrawingView.None("layout", "Layout", "No pumps yet.");
                var stroke = new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device);
                var rings = Rows.Select((row, i) => new Arc(TableEntities.Row(Sizes.TableId, row.Key),
                    new Point2(0, i * 3), 1, 0, 2 * Math.PI, stroke)).ToArray();
                return DrawingView.Of("layout", "Layout", new Scene(default, new[] { new Layer("pumps", "drawing.structure", rings, 0) },
                    1, project.Edits.Current.Fingerprint), PrintPalette.Default);
            }

            private void Changed(object sender, ModelChange change)
            {
                layout = null;
                sheets = null;
                if (pumps.Count != Rows.Count)
                {
                    pumps.Count = Rows.Count;
                    ContentChanged?.Invoke();
                }
                BodyChanged?.Invoke("list");
                BodyChanged?.Invoke("sheet");
                BodyChanged?.Invoke("layout");
            }

            public PagePlace PlaceOf(string tableId, RowSnapshot row) => tableId == Sizes.TableId ? PagePlace.Of("pumps") : null;
            public void Opened(string pageId) { }
            public void Typing(TypedRow row) { }
            public void Dispose() => project.Edits.ModelChanged -= Changed;
        }
    }
}
