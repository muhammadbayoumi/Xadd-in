using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.drawing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.platform.window;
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
        private readonly ISheetExport _export;

        private readonly IPictureDecoder _decoder;

        /// <param name="log">Where a failure is recorded.</param>
        /// <param name="decoder">Optional host picture decoder.</param>
        /// <param name="font">Reads the file of the sheets' font (<see cref="RebarXProduct"/>).</param>
        /// <param name="export">Writes the sheets of the chosen type.</param>
        internal RebarXPaged(IModuleLog log, Func<byte[]> font, ISheetExport export, IPictureDecoder decoder = null)
        {
            _decoder = decoder;
            _log = log;
            _export = export;
            Product = new RebarXProduct(() => DateTimeOffset.Now, font);
        }

        /// <inheritdoc/>
        public IProduct Product { get; }

        /// <inheritdoc/>
        public IProductPages CreatePages(IProject project, IProductProject open) =>
            new RebarXProductPages(project, (RebarXProject)open, _log, _export, _decoder);
    }

    internal sealed class RebarXProductPages : IProductPages
    {
        private readonly IProject _project;
        private readonly RebarXProject _work;
        private readonly IModuleLog _log;
        private readonly ISheetExport _export;
        private readonly WindowPage[] _pages;
        private readonly ProductPage[] _inputs;
        private readonly SchedulePage _schedule;
        private readonly SettingsPage _settings;
        private SelectionChannel _followed;
        private readonly PileDrawingBodies _bodies = new PileDrawingBodies();
        private readonly PileTypesBody.CopyBanner _copyBanner = new PileTypesBody.CopyBanner();
        private readonly PileTypesBody.RemovalBanner _removalBanner = new PileTypesBody.RemovalBanner();
        private RebarXRead _drawn;
        internal RebarXSheets Sheets { get; private set; }
        private readonly CageZones _cage;
        private readonly RebarXParts _parts;
        private readonly RebarXIssues _issues;
        private readonly StatusItem _issueCount = new StatusItem(RebarXTabs.IssuesId, RebarXIssues.CheckingText,
            StatusTone.Neutral, opensTab: RebarXTabs.IssuesId);
        private string _view, _rowType;
        private string _lead;
        private bool _leadClosed;
        private bool _followNextSelection;
        private const int SavedShownMs = 4000;
        private IDisposable _savedTimer;
        private bool _disposed, _exporting, _canExport;
        private string _whyNot;
        private readonly SheetExport _folder = new SheetExport();
        private string _exportMark;
        private bool _multiple, _canExportAll;

        internal byte[] PrepareLogo(byte[] bytes, out string reason)
        {
            reason = "Logos can be added only in Excel. Open the project there.";
            return _decoder == null ? null : PicturePreparation.Prepare(_decoder, bytes, PartyLogos.MaxWidthPx, PartyLogos.MaxHeightPx, out reason);
        }

        private readonly IPictureDecoder _decoder;

        internal RebarXProductPages(IProject project, RebarXProject work, IModuleLog log, ISheetExport export, IPictureDecoder decoder = null)
        {
            _decoder = decoder;
            _project = project;
            _work = work;
            _log = log;
            _export = export;
            var cage = new CagePage(work, log, type => Choose(type, fromCage: true));
            _cage = cage.Zones;
            _parts = new RebarXParts(work.ReadOf, new RebarXResults(work.Core), _cage);
            _schedule = new SchedulePage(work, log, place => Going?.Invoke(place), () => StatusChanged?.Invoke());
            _settings = new SettingsPage(work);
            _inputs = new ProductPage[] { new PileTypesPage(work), cage, new PilesPage(work), new PileCapsPage(), new TitleBlockPage(), _schedule, _settings }
                .Where(page => page.Offered).ToArray();
            _pages = _inputs.Select(page => RebarXPages.Of(page.Id))
                .Select(page => new WindowPage(page.Id, page.Title, opensWithTab: RebarXTabs.OpensWith(page.Id), section: page.Section,
                    actions: page.Id == RebarXPages.PileTypesPage ? new[] { CageAction() } : null,
                    emptyAction: page.Id == cage.Id ? new PageAction(RebarXWords.CageEmptyActionId, RebarXWords.Of(PileTables.Types).Add,
                        null, new ButtonAction(() => Going?.Invoke(PagePlace.NewRow(RebarXPages.PileTypesPage, PileTables.Types)))) : null,
                    emptyText: page.Id == cage.Id ? RebarXWords.Of(PileTables.Types).Empty : null,
                    emptyDetail: page.Id == cage.Id ? RebarXWords.CageEmptyDetail : null))
                .Concat(new[] { new WindowPage(RebarXPages.DrawingPage, RebarXTabs.DrawingTitle, section: RebarXPages.OutputSection, export: Export()) })
                .OrderBy(page => page.Id == _settings.Id)
                .ToArray();
            Count();
            var element = new PageElement(RebarXPages.ElementId, "Piles", _pages);
            var group = new PageGroup(RebarXPages.GroupId, RebarXProduct.ProductName, PageGroupKind.Module, new[] { element }, RebarXPages.Glyph);
            Content = new WindowContent(new[] { group }, RebarXTabs.All.Select(tab => new SideTab(tab.Id, tab.Title)), Items(null));
            work.Calculated += Calculated;
            _issues = new RebarXIssues(() => RebarXTables.BbsTables.Select(t => t.TableId)
                .Where(id => !project.Edits.Current.Tables.ContainsKey(id)).ToArray(), _cage.CageHasNoType, id => Content.Page(id) != null);
            CountIssues();
            project.Findings.Changed += FindingsChanged;
            project.Edits.ModelChanged += Changed;
            if (project is IProjectData data) data.DataChanged += LogosChanged;
            foreach (var page in _pages) page.Selection.Changed += Selected;
        }

        /// <inheritdoc/>
        public WindowContent Content { get; private set; }

        /// <summary>The table's section when this window has its page.</summary>
        public PagePlace PlaceOf(string tableId, RowSnapshot row)
        {
            string id = RebarXPages.SectionOf(tableId);
            if (id == RebarXPages.CagePage && row != null)
                Choose(PileInput.MarkOf(row[RebarXTables.HeaderOf(tableId, PileTables.Type)]));
            return id == null || Content.Page(id) == null ? null : PagePlace.Of(id);
        }

        /// <inheritdoc/>
        public event Action ContentChanged;

        /// <inheritdoc/>
        public event Action<PagePlace> Going;

        /// <inheritdoc/>
        public event Action StatusChanged;

        /// <inheritdoc/>
        public event Action<string> BodyChanged;

        /// <inheritdoc/>
        public PageData Body(string pageOrTabId)
        {
            if (pageOrTabId == RebarXTabs.DetailsId)
                return RebarXProperties.Of(_work.Read, _open?.Id, _open?.Selection.Current, NumberFormatInfo.CurrentInfo);
            if (pageOrTabId == RebarXTabs.HelpId)
            {
                var selection = _open?.Selection.Current;
                if (_open?.Id == _settings.Id) return _settings.Help(selection?.Column);
                var schema = selection == null ? RebarXPages.Of(_open?.Id)?.Tables[0].Schema : RebarXTables.Find(selection.TableId);
                if (schema == null) return RebarXHelp.Of(null, null);
                var table = selection == null ? null : _work.ReadOf(schema).Snapshot;
                var row = HelpRow(table, selection);
                if (row != null && CageZones.IsZoneTable(schema) && !_cage.IsChosenType(row["Type"])) row = null;
                return RebarXHelp.Of(_parts.Of(schema, () => NumberFormatInfo.CurrentInfo), selection?.Column, table, row);
            }
            if (pageOrTabId == RebarXTabs.IssuesId)
            {
                return new FindingsBody(RebarXIssues.Place, finding =>
                {
                    var setting = RebarXIssues.SettingDestination(finding);
                    if (setting != null) return setting;
                    var subject = RebarXIssues.Destination(finding);
                    if (!TableEntities.TryRead(subject, out var table, out var key, out _)) return null;
                    _project.Edits.Current.Tables.TryGetValue(table, out var snapshot);
                    var place = PlaceOf(table, snapshot?.Rows.FirstOrDefault(row => TableReading.KeyComparer.Equals(row.Key, key)));
                    return place == null ? null : PagePlace.Of(place.PageOrTabId, subject);
                }, (finding, result) => _issues.WordsOf(result, finding), _issues.Options(_project.Check, _log),
                    () => RebarXIssues.WarningNote(_work.Read), RebarXIssues.SettingAction);
            }
            var input = _inputs.FirstOrDefault(page => page.Id == pageOrTabId);
            if (input is PileTypesPage)
            {
                var part = ((TablesBody)input.Body()).Tables[0];
                return new TablesBody(part.WithRowsBeside(_copyBanner.Announcing(part,
                    () => Content.Page(pageOrTabId), () => StatusChanged?.Invoke())));
            }
            if (input != null) return input.Body();
            if (pageOrTabId != RebarXPages.DrawingPage && pageOrTabId != RebarXTabs.DrawingId)
                throw new ArgumentException("Unknown RebarX page or tab.", nameof(pageOrTabId));

            var read = _work.Read;
            Prepare(read);
            string why = Sheets == null ? RebarXWords.Unread(_work.ReadOf) : null;
            var cell = OnCage ? Content.Page(RebarXPages.CagePage).Selection.Current : null;
            if (pageOrTabId != RebarXPages.DrawingPage)
                return RebarXTabs.Drawing(Sheets, _cage.CageType, type => Choose(type), cell, _bodies, why, IssuesOf,
                    OnCage, OnPiles, read);

            // Availability is queried even with Drawing closed. Only ask the writer when displaying the sheets.
            // A type that the drawings leave out has no sheets: the page says why, and so does the button.
            var omitted = Sheets?.Drawings.LeftOut.FirstOrDefault(type => PileMarks.Comparer.Equals(type.Mark, _cage.CageType));
            _canExport = omitted == null && _export.Can(Sheets, _cage.CageType);
            var body = _bodies.Sheets(Sheets, _cage.CageType, _view, type => Choose(type),
                view => { _view = view; BodyChanged?.Invoke(RebarXPages.DrawingPage); }, why, cell, OnCage, _canExport);
            _whyNot = _canExport ? null : omitted != null ? body.Shown.WhyNone : _export.WhyNot(Sheets, _cage.CageType) ?? why;
            _canExportAll = _canExport || SheetExport.Any(Sheets, _export.Can);
            bool multiple = Sheets?.Schedule.Types.Count > 1;
            if (_exportMark != _cage.CageType || _multiple != multiple)
            {
                _exportMark = _cage.CageType;
                _multiple = multiple;
                Content.Page(RebarXPages.DrawingPage).SetExport(Export());
            }
            _view = body.Shown.Id;
            return body;
        }

        private PageAction Export() => _folder.Menu(_exportMark, _multiple, () => !_disposed && !_exporting,
            () => _canExport, () => _canExportAll, () => _whyNot, Run, (all, token) =>
            {
                Prepare(_work.Read);
                string mark = _cage.CageType;
                if (!all && mark == null) return System.Threading.Tasks.Task.CompletedTask;
                _savedTimer?.Dispose();
                return _folder.Write(_export, Sheets, all ? null : mark, _project.Name, token, text =>
                    {
                        if (_disposed) return;
                        var page = Content.Page(RebarXPages.DrawingPage);
                        if (_folder.Details != null) page.Show(_folder.Details);
                        else page.Close(SheetExport.DetailsId);
                        if (_folder.Progress == null) page.SetExport(Export());
                        Saved(text);
                    }, () => StatusChanged?.Invoke());
            });

        private void Run(bool cad)
        {
            // Ending the typed row can change the read before the frame asks for the body again.
            Prepare(_work.Read);
            string mark = _cage.CageType;
            if (!_export.Can(Sheets, mark)) return;
            _exporting = true;
            string saved;
            try { saved = _export.Run(cad, Sheets, mark, _project.Name, () => !_disposed); }
            finally { _exporting = false; }
            if (saved == null || _disposed) return;
            _savedTimer?.Dispose();
            _savedTimer = _export.After(SavedShownMs, () => Saved(null));
            Saved(saved);
        }

        private IEnumerable<StatusItem> Items(string saved)
        {
            yield return _schedule.Item;
            if (_folder.Progress != null)
            {
                yield return _folder.Progress;
                yield return _folder.Stop;
            }
            if (ShowIssues) yield return _issueCount;
            if (saved != null) yield return new StatusItem("rebarx.saved", saved);
        }

        private void Saved(string text)
        {
            if (_disposed) return;
            Content = new WindowContent(Content.Groups, Content.Tabs, Items(text));
            ContentChanged?.Invoke();
        }

        private PagePlace IssuesOf(string mark)
        {
            var ordered = FindingRows.Ordered(_project.Findings.Current);
            foreach (var matches in RebarXIssues.WhatStops(mark))
            {
                var finding = ordered.FirstOrDefault(matches);
                if (finding != null) return PagePlace.Of(RebarXTabs.IssuesId, finding);
            }
            return PagePlace.Of(RebarXTabs.IssuesId);
        }

        private PageAction CageAction() =>
            new PageAction(RebarXWords.OpenCageId, RebarXWords.OpenCage, null,
                new ButtonAction(() => OpenCage(TypeAtCursor()), () => TypeAtCursor() != null, () => RebarXWords.NoTypeName,
                    shortcut: new ButtonShortcut(ConsoleKey.Enter, ConsoleModifiers.Control)));

        private string TypeAtCursor()
        {
            var row = RowOf(Content.Page(RebarXPages.PileTypesPage).Selection.Current);
            if (row == null || RebarXTables.PileTypes.Columns.All(c => row[c.Header].IsBlank)) return _cage.TypeForItsCage();
            string mark = PileInput.MarkOf(row[RebarXTables.HeaderOf(PileTables.Types, PileTables.Type)]);
            return mark.Length == 0 ? null : mark;
        }

        private void OpenCage(string type)
        {
            if (!_cage.CanChoose(type)) return;
            Choose(type, fromCage: true);
            Going?.Invoke(_cage.FirstZone());
        }

        private void LeadToCage(WindowPage page)
        {
            bool held = page.Banners.Any(b => b.Id == RebarXWords.CageNextId);
            if (_lead != null && !held) _leadClosed = true;
            string ready = _leadClosed || _project.Edits.ReadOnly || _project.ReadOnlyReason != null ? null : _cage.TypeForItsCage();
            if (ready == _lead) return;
            _lead = ready;
            if (ready == null) page.Close(RebarXWords.CageNextId);
            else page.Show(new PageBanner(RebarXWords.CageNextId, RebarXWords.CageNext(ready), BannerKind.Info,
                new[] { new PageAction(RebarXWords.CageNextActionId, RebarXWords.CageNextAction, null, new ButtonAction(() => OpenCage(_lead))) }));
        }

        private void Choose(string type, bool fromCage = false)
        {
            if (PileMarks.Comparer.Equals(type, _cage.CageType) || !_cage.CanChoose(type)) return;
            _cage.ChooseCageType(type);
            _followNextSelection |= fromCage;
            ChoiceChanged();
            if (fromCage && _open?.Id == RebarXPages.CagePage) BodyChanged?.Invoke(RebarXTabs.HelpId);
        }

        private void ChoiceChanged()
        {
            BodyChanged?.Invoke(RebarXPages.CagePage);
            BodyChanged?.Invoke(RebarXTabs.DrawingId);
            if (_view != null) BodyChanged?.Invoke(RebarXPages.DrawingPage);
        }

        private string _opened;
        private bool OnPiles => _opened == RebarXPages.PilesPage;
        private bool OnCage => _opened == RebarXPages.CagePage;
        // The page in front, the page Drawing too: Properties and Help are about it.
        private WindowPage _open;

        public void Opened(string pageId)
        {
            var page = Content.Page(pageId);
            bool isOther = page != _open;
            _open = page;
            if (isOther) UpdateIssuesStatus();
            if (isOther) RefreshFacts();
            // The page Drawing has no cells: its sheet marks what was chosen on the page before it.
            if (pageId == RebarXPages.DrawingPage) return;
            bool wasOnCage = OnCage;
            bool wasOnPiles = OnPiles;
            _opened = pageId;
            if (wasOnCage != OnCage || wasOnPiles != OnPiles) BodyChanged?.Invoke(RebarXTabs.DrawingId);
        }

        private void Selected(object sender, SelectionChangedEventArgs args)
        {
            var before = _bodies.Selected;
            string choice = _cage.CageType;
            _followed = (SelectionChannel)sender;
            if (_followed == Content.Page(RebarXPages.PileTypesPage).Selection) StatusChanged?.Invoke();
            Follow(selected: true);
            if (_cage.CageType != choice) ChoiceChanged();
            else if (!before.Equals(_bodies.Selected) || (OnCage && sender == Content.Page(RebarXPages.CagePage).Selection))
                BodyChanged?.Invoke(RebarXTabs.DrawingId);
            if (sender == _open?.Selection) RefreshFacts();
        }

        private void RefreshFacts()
        {
            BodyChanged?.Invoke(RebarXTabs.DetailsId);
            BodyChanged?.Invoke(RebarXTabs.HelpId);
        }

        private void FindingsChanged(object sender, FindingsChanged change)
        {
            CountIssues();
            UpdateIssuesStatus();
        }

        private bool ShowIssues => _open?.Id != _settings.Id || RecordBody.ShowFindings(_project.Findings.Current);

        private void UpdateIssuesStatus()
        {
            if (ShowIssues != (Content.Status(RebarXTabs.IssuesId) != null))
                Saved(Content.Status("rebarx.saved")?.Text);
        }

        private void CountIssues()
        {
            var count = _issues.Count(_project.Findings.Current, true);
            if (_issueCount.Text == count.Text && _issueCount.Tone == count.Tone) return;
            _issueCount.Text = count.Text;
            _issueCount.Tone = count.Tone;
            StatusChanged?.Invoke();
        }

        private void Follow(bool selected = false)
        {
            // The plan marks the pile that Piles' cursor is on, whichever page moved last: Piles opened again at the same cell tells nothing.
            string pile = RowOf(Content.Page(RebarXPages.PilesPage).Selection.Current)?.Key;
            _bodies.Selected = string.IsNullOrWhiteSpace(pile) ? default(EntityRef) : TableEntities.Row(PileTables.Piles, pile);

            var cell = _followed?.Current;
            var row = RowOf(cell);
            if (row == null || !WithType.Contains(cell.TableId)) return;
            // After an edit the row at the kept place can be another one. The window tells the right place, or the new name, right after (#2627).
            if (_followed.Source == SelectionSource.Opened || !string.Equals(row.Key ?? "", cell.Key ?? "", StringComparison.Ordinal)) return;
            var type = PileInput.MarkOf(row[RebarXTables.HeaderOf(cell.TableId, PileTables.Type)]);
            if (!_cage.CanChoose(type)) return;
            // Model changes repeat the old selection. Only a fresh press can override a choice made on Cage.
            if (PileMarks.Comparer.Equals(type, _rowType) && !(selected && _followNextSelection)) return;
            _followNextSelection = false;
            _cage.ChooseCageType(type);
            _rowType = _cage.CageType;
        }

        // A unique key follows a moved row. A missing or repeated key also needs the sheet row.
        private static RowSnapshot HelpRow(TableSnapshot table, PageSelection selection)
        {
            if (table == null) return null;
            var matches = table.Rows.Where(r => r.Key == selection.Key).ToList();
            if (matches.Count == 1 && selection.Key != null) return matches[0];
            return matches.FirstOrDefault(r => r.SheetRow == selection.SheetRow);
        }

        // The tables whose rows name a pile type.
        private static readonly string[] WithType = { PileTables.Piles, PileTables.Types, PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings };

        private RowSnapshot RowOf(PageSelection cell) =>
            cell != null && _project.Edits.Current.Tables.TryGetValue(cell.TableId, out var table) ? table.Rows.FirstOrDefault(r => r.SheetRow == cell.SheetRow) : null;

        private void LogosChanged()
        {
            _drawn = null;
            Prepare(_work.Read);
            BodyChanged?.Invoke(RebarXTabs.DrawingId);
            BodyChanged?.Invoke(RebarXPages.DrawingPage);
        }

        private void Prepare(RebarXRead read)
        {
            if (_drawn == read) return;
            _drawn = read;
            Sheets = null;
            try
            {
                Sheets = RebarXSheets.Of(read, _log, data: (_project as IProjectData)?.ProjectData);
            }
            catch (Exception ex)
            {
                _log?.Warning("RebarX could not draw the pile types (" + ex.GetType().Name + ").");
            }
        }

        private void Count(bool written = false)
        {
            foreach (var page in _pages)
            {
                if (page.Id == _schedule.Id) { _schedule.Update(page); continue; }
                if (page.Id == RebarXPages.CagePage) page.State = _cage.CageHasNoType() ? PageState.Empty : PageState.Content;
                if (page.Id == RebarXPages.PileTypesPage) LeadToCage(page);
                var definition = RebarXPages.Of(page.Id);
                if (definition?.CountsRows != true) continue;
                var table = _work.ReadOf(definition.Tables[0].Schema).Snapshot;
                if (page.Id == RebarXPages.PileTypesPage)
                {
                    _copyBanner.Check(page, _work.ReadOf, page.Count != table?.Rows.Count);
                    _removalBanner.Check(page, table, written, _work.Core, place => Going?.Invoke(place));
                }
                page.Count = table?.Rows.Count;
            }
        }

        private void Calculated()
        {
            _schedule.Update(Content.Page(_schedule.Id), calculated: true);
            StatusChanged?.Invoke();
            if (!_disposed && _schedule.Follows(null)) BodyChanged?.Invoke(_schedule.Id);
        }

        private void Changed(object sender, ModelChange change)
        {
            if (_cage.KeepCageType(change.Rekeyed)) _followNextSelection = true;
            Count(change.IsWritten);
            if (change.Tables.Contains(RebarXTables.Settings.TableId)) BodyChanged?.Invoke(RebarXTabs.IssuesId);
            Follow();
            StatusChanged?.Invoke();
            if (_disposed) return;
            BodyChanged?.Invoke(RebarXTabs.DrawingId);
            BodyChanged?.Invoke(RebarXPages.DrawingPage);
            RefreshFacts();
            foreach (var page in _inputs)
                // Any table can affect the examples or sheet numbers in the open list of notes.
                if (page.Follows(change) || (page == _settings && _opened == page.Id)) BodyChanged?.Invoke(page.Id);
        }

        /// <inheritdoc/>
        public void Typing(TypedRow row)
        {
            _work.Typed = row == null ? null : new ui.results.TypedRow(row.TableId, row.SheetRow);
            _project.Check();
            // A type's Checks leaves out the blank cells of a row that is still being typed.
            BodyChanged?.Invoke(RebarXTabs.DetailsId);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _disposed = true;
            _folder.Cancel();
            _work.Calculated -= Calculated;
            _schedule.Dispose();
            _savedTimer?.Dispose();
            foreach (var page in _pages) page.Selection.Changed -= Selected;
            _project.Edits.ModelChanged -= Changed;
            if (_project is IProjectData data) data.DataChanged -= LogosChanged;
            _project.Findings.Changed -= FindingsChanged;
        }
    }
}
