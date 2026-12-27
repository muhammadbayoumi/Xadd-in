using System;
using System.Linq;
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

        internal RebarXPaged(IModuleLog log) => _log = log;

        /// <inheritdoc/>
        public IProduct Product { get; } = new RebarXProduct(() => DateTimeOffset.Now);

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
        private string _mark, _view;

        internal RebarXProductPages(IProject project, RebarXProject work, IModuleLog log)
        {
            _project = project;
            _work = work;
            _log = log;
            var piles = RebarXPages.Of(RebarXPages.PilesPage);
            _page = new WindowPage(piles.Id, piles.Title, opensWithTab: RebarXTabs.OpensWith(piles.Id), section: piles.Section);
            Count();
            var element = new PageElement(RebarXContent.ElementId, "Piles", new[] { _page });
            var group = new PageGroup(RebarXContent.GroupId, RebarXModule.Name, PageGroupKind.Module, new[] { element }, RebarXContent.Glyph);
            Content = new WindowContent(new[] { group }, RebarXTabs.All.Select(tab => new SideTab(tab.Id, tab.Title)));
            project.Edits.ModelChanged += Changed;
        }

        /// <inheritdoc/>
        public WindowContent Content { get; }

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
            if (_drawn != read)
            {
                _sheets = RebarXSheets.Of(read, _log);
                _drawn = read;
            }
            return RebarXTabs.Drawing(_sheets, _mark, _view,
                mark => { _mark = mark; BodyChanged?.Invoke(RebarXTabs.DrawingId); },
                view => { _view = view; BodyChanged?.Invoke(RebarXTabs.DrawingId); });
        }

        private void Count() => _page.Count = _work.ReadOf(RebarXTables.Piles).Snapshot?.Rows.Count;

        private void Changed(object sender, ModelChange change)
        {
            Count();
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
        public void Dispose() => _project.Edits.ModelChanged -= Changed;
    }
}
