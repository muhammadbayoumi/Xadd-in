using System;
using System.Collections.Generic;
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
        private readonly WindowPage[] _pages;
        private readonly Dictionary<string, Func<PageData>> _inputs;
        private SelectionChannel _followed;
        private readonly PileDrawingBodies _bodies = new PileDrawingBodies();
        private RebarXRead _drawn;
        private RebarXSheets _sheets;
        private string _mark, _view, _rowType;

        internal RebarXProductPages(IProject project, RebarXProject work, IModuleLog log)
        {
            _project = project;
            _work = work;
            _log = log;
            var results = new RebarXResults(work.Core);
            _inputs = new Dictionary<string, Func<PageData>>
            {
                [RebarXPages.PileTypesPage] = () => PileTypesBody.Of(work.ReadOf, results),
                [RebarXPages.PilesPage] = () => PilesBody.Of(work.ReadOf),
            };
            _pages = RebarXPages.All
                .Where(page => _inputs.ContainsKey(page.Id))
                .Select(page => new WindowPage(page.Id, page.Title, opensWithTab: RebarXTabs.OpensWith(page.Id), section: page.Section))
                .ToArray();
            Count();
            var element = new PageElement(RebarXPages.ElementId, "Piles", _pages);
            var group = new PageGroup(RebarXPages.GroupId, RebarXProduct.ProductName, PageGroupKind.Module, new[] { element }, RebarXPages.Glyph);
            Content = new WindowContent(new[] { group }, RebarXTabs.All.Select(tab => new SideTab(tab.Id, tab.Title)));
            project.Edits.ModelChanged += Changed;
            foreach (var page in _pages) page.Selection.Changed += Selected;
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
            if (pageOrTabId != null && _inputs.TryGetValue(pageOrTabId, out var body)) return body();
            if (pageOrTabId != RebarXTabs.PlanId && pageOrTabId != RebarXTabs.DrawingId)
                throw new ArgumentException("Unknown RebarX page or tab.", nameof(pageOrTabId));

            var read = _work.Read;
            if (read == null) return RebarXTabs.Drawing(null, null, null, null, null, whyNone: RebarXWords.Unread(_work.ReadOf));
            if (pageOrTabId == RebarXTabs.PlanId) return RebarXTabs.Plan(_bodies, read.Input, read.Snapshot.Fingerprint);
            Prepare(read);
            return RebarXTabs.Drawing(_sheets, _mark, _view,
                mark => { _mark = mark; BodyChanged?.Invoke(RebarXTabs.DrawingId); },
                view => { _view = view; BodyChanged?.Invoke(RebarXTabs.DrawingId); },
                whyNone: _sheets == null ? RebarXWords.Unread(_work.ReadOf) : null);
        }

        private void Selected(object sender, SelectionChangedEventArgs args)
        {
            var before = _bodies.Selected;
            string choice = _mark;
            _followed = (SelectionChannel)sender;
            Follow();
            if (!before.Equals(_bodies.Selected)) BodyChanged?.Invoke(RebarXTabs.PlanId);
            if (_mark != choice) BodyChanged?.Invoke(RebarXTabs.DrawingId);
        }

        private void Follow()
        {
            // The plan marks the pile that Piles' cursor is on, whichever page moved last: Piles opened again at the same cell tells nothing.
            string pile = RowOf(Content.Page(RebarXPages.PilesPage).Selection.Current)?.Key;
            _bodies.Selected = string.IsNullOrWhiteSpace(pile) ? default(EntityRef) : TableEntities.Row(PileTables.Piles, pile);

            var cell = _followed?.Current;
            var row = RowOf(cell);
            if (row == null || !WithType.Contains(cell.TableId)) return;
            // After an edit the row at the kept place can be another one. The window tells the right place, or the new name, right after (#2627).
            if (_followed.Source == SelectionSource.Opened || !string.Equals(row.Key ?? "", cell.Key ?? "", StringComparison.Ordinal)) return;
            var type = row[RebarXTables.HeaderOf(cell.TableId, PileTables.Type)].ToString().Trim();
            if (type.Length == 0 || string.Equals(type, _rowType, StringComparison.OrdinalIgnoreCase)) return;
            var read = _work.Read;
            if (read == null) return;
            Prepare(read);
            var drawn = _sheets?.Drawings?.Types.FirstOrDefault(t => string.Equals(t.Mark, type, StringComparison.OrdinalIgnoreCase));
            if (drawn != null) _mark = _rowType = drawn.Mark;
        }

        // The tables whose rows name a pile type.
        private static readonly string[] WithType = { PileTables.Piles, PileTables.Types, PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings };

        private RowSnapshot RowOf(PageSelection cell) =>
            cell != null && _project.Edits.Current.Tables.TryGetValue(cell.TableId, out var table) ? table.Rows.FirstOrDefault(r => r.SheetRow == cell.SheetRow) : null;

        private void Prepare(RebarXRead read)
        {
            if (_drawn == read) return;
            _drawn = read;
            _sheets = null;
            try
            {
                _sheets = RebarXSheets.Of(read, _log);
            }
            catch (Exception ex)
            {
                _log?.Warning("RebarX could not draw the pile types (" + ex.GetType().Name + ").");
            }
        }

        private void Count()
        {
            foreach (var page in _pages)
            {
                var definition = RebarXPages.Of(page.Id);
                if (definition.CountsRows) page.Count = _work.ReadOf(definition.Tables[0].Schema).Snapshot?.Rows.Count;
            }
        }

        private void Changed(object sender, ModelChange change)
        {
            Count();
            Follow();
            StatusChanged?.Invoke();
            BodyChanged?.Invoke(RebarXTabs.PlanId);
            BodyChanged?.Invoke(RebarXTabs.DrawingId);
            if (change.Tables.Contains(PileTables.Types) || change.Tables.Contains(PileTables.Caps))
                BodyChanged?.Invoke(RebarXPages.PilesPage);
            if (RebarXTables.BbsTables.Any(table => change.Tables.Contains(table.TableId)))
                BodyChanged?.Invoke(RebarXPages.PileTypesPage);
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
            foreach (var page in _pages) page.Selection.Changed -= Selected;
            _project.Edits.ModelChanged -= Changed;
        }
    }
}
