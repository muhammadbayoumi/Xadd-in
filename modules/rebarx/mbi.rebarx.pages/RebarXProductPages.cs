using System;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.rebarx.core;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    internal sealed class RebarXPaged : IPagedProduct
    {
        private readonly IModuleLog _log;

        /// <param name="log">Where a failure is recorded.</param>
        /// <param name="font">Reads the file of the sheets' font (<see cref="RebarXProduct"/>).</param>
        internal RebarXPaged(IModuleLog log, Func<byte[]> font)
        {
            _log = log;
            Product = new RebarXProduct(() => DateTimeOffset.Now, font);
        }

        /// <inheritdoc/>
        public IProduct Product { get; }

        /// <inheritdoc/>
        public IProductPages CreatePages(IProject project, IProductProject open) =>
            new RebarXProductPages(project, (RebarXProject)open, _log);
    }

    internal sealed class RebarXProductPages : IProductPages
    {
        private readonly IProject _project;
        private readonly RebarXProject _work;
        private readonly IModuleLog _log;
        private readonly WindowPage _page;
        private readonly PileDrawingBodies _bodies = new PileDrawingBodies();
        private RebarXRead _drawn;
        private RebarXSheets _sheets;
        private string _mark, _view, _rowType;

        internal RebarXProductPages(IProject project, RebarXProject work, IModuleLog log)
        {
            _project = project;
            _work = work;
            _log = log;
            var piles = RebarXPages.Of(RebarXPages.PilesPage);
            _page = new WindowPage(piles.Id, piles.Title, opensWithTab: RebarXTabs.OpensWith(piles.Id), section: piles.Section);
            Count();
            var element = new PageElement(RebarXPages.ElementId, "Piles", new[] { _page });
            var group = new PageGroup(RebarXPages.GroupId, RebarXProduct.ProductName, PageGroupKind.Module, new[] { element }, RebarXPages.Glyph);
            Content = new WindowContent(new[] { group }, RebarXTabs.All.Select(tab => new SideTab(tab.Id, tab.Title)));
            project.Edits.ModelChanged += Changed;
            _page.Selection.Changed += Selected;
        }

        /// <inheritdoc/>
        public WindowContent Content { get; }

        /// <summary>The table's section when this window has its page.</summary>
        public PagePlace PlaceOf(string tableId, RowSnapshot row)
        {
            string id = RebarXPages.SectionOf(tableId);
            return id == null || Content.Page(id) == null ? null : PagePlace.Of(id);
        }

        /// <inheritdoc/>
        public event Action ContentChanged { add { } remove { } }

        /// <inheritdoc/>
        public event Action<PagePlace> Going { add { } remove { } }

        /// <inheritdoc/>
        public event Action StatusChanged;

        /// <inheritdoc/>
        public event Action<string> BodyChanged;

        /// <inheritdoc/>
        public PageData Body(string pageOrTabId)
        {
            if (pageOrTabId == _page.Id) return PilesBody.Of(_work.ReadOf);
            if (pageOrTabId != RebarXTabs.PlanId && pageOrTabId != RebarXTabs.DrawingId)
                throw new ArgumentException("Unknown RebarX page or tab.", nameof(pageOrTabId));

            var read = _work.Read;
            if (read == null) return RebarXTabs.Drawing(null, null, null, null, null);
            if (pageOrTabId == RebarXTabs.PlanId) return RebarXTabs.Plan(_bodies, read.Input, read.Snapshot.Fingerprint);
            Prepare(read);
            return RebarXTabs.Drawing(_sheets, _mark, _view,
                mark => { _mark = mark; BodyChanged?.Invoke(RebarXTabs.DrawingId); },
                view => { _view = view; BodyChanged?.Invoke(RebarXTabs.DrawingId); });
        }

        private void Selected(object sender, SelectionChangedEventArgs args)
        {
            var before = _bodies.Selected;
            string choice = _mark;
            Follow(args.Selection);
            if (!before.Equals(_bodies.Selected)) BodyChanged?.Invoke(RebarXTabs.PlanId);
            if (_mark != choice) BodyChanged?.Invoke(RebarXTabs.DrawingId);
        }

        private void Follow(PageSelection cell)
        {
            _bodies.Selected = default(EntityRef);
            if (cell == null || !_project.Edits.Current.Tables.TryGetValue(cell.TableId, out var table)) return;
            var row = table.Rows.FirstOrDefault(r => r.SheetRow == cell.SheetRow);
            if (row == null) return;

            switch (cell.TableId)
            {
                case PileTables.Piles:
                    if (!string.IsNullOrWhiteSpace(row.Key)) _bodies.Selected = TableEntities.Row(cell.TableId, row.Key);
                    break;
                case PileTables.Types:
                case PileTables.Longitudinal:
                case PileTables.Spiral:
                case PileTables.Rings:
                    break;
                default:
                    return;
            }

            if (_page.Selection.Source == SelectionSource.Opened) return;
            var type = row[RebarXTables.HeaderOf(cell.TableId, PileTables.Type)].ToString().Trim();
            if (type.Length == 0 || string.Equals(type, _rowType, StringComparison.OrdinalIgnoreCase)) return;
            var read = _work.Read;
            if (read == null) return;
            Prepare(read);
            var drawn = _sheets?.Drawings?.Types.FirstOrDefault(t => string.Equals(t.Mark, type, StringComparison.OrdinalIgnoreCase));
            if (drawn != null) _mark = _rowType = drawn.Mark;
        }

        private void Prepare(RebarXRead read)
        {
            if (_drawn == read) return;
            _sheets = RebarXSheets.Of(read, _log);
            _drawn = read;
        }
        private void Count() => _page.Count = _work.ReadOf(RebarXTables.Piles).Snapshot?.Rows.Count;

        private void Changed(object sender, ModelChange change)
        {
            Count();
            Follow(_page.Selection.Current);
            StatusChanged?.Invoke();
            BodyChanged?.Invoke(RebarXTabs.PlanId);
            BodyChanged?.Invoke(RebarXTabs.DrawingId);
            if (change.Tables.Contains(PileTables.Types) || change.Tables.Contains(PileTables.Caps))
                BodyChanged?.Invoke(_page.Id);
        }

        /// <inheritdoc/>
        public void Typing(TypedRow row)
        {
            _work.Typed = row == null ? null : new ui.results.TypedRow(row.TableId, row.SheetRow);
            _project.Check();
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _page.Selection.Changed -= Selected;
            _project.Edits.ModelChanged -= Changed;
        }
    }
}
