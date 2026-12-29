using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.stationx.core;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.stationx.ui
{
    /// <summary>Page data for the shared window. Edits go straight to the open project.</summary>
    internal sealed class StationPages : IProductPages
    {
        internal const string Alignment = "alignment";
        internal const string Project = "project";
        private const string Plan = "plan";
        private const string Report = "report";
        private const string Issues = "issues", Details = "details", Help = "help";
        private static readonly ChoiceRowItem[] Views =
        {
            new ChoiceRowItem(AlignmentTable.Inputs), new ChoiceRowItem(AlignmentTable.Results),
            new ChoiceRowItem(AlignmentTable.Curves)
        };
        private const string T1 = StationXLayout.ProjectTable;
        private const string T2 = StationXLayout.AlignmentTable;

        private readonly IProject _project;
        private readonly StationProject _work;
        private readonly WindowPage _alignment;
        private readonly WindowPage _report = new WindowPage(Report, "Report");
        private readonly StatusItem _status = new StatusItem("stationx.issues", "Issues", opensTab: Issues);
        private readonly StationIssues _issues;
        private readonly StationDrawing _drawing;
        private string _page = Alignment;
        private string _view = AlignmentTable.Inputs;
        private readonly WindowPage _settings = new WindowPage(Project, "Project");
        private readonly TablePart _numbers = SettingsPart(false);
        private readonly TablePart _names = SettingsPart(true);
        private readonly AlignmentTable _elements;

        internal StationPages(IProject project, StationProject work, byte[] font = null, IStationExport export = null)
        {
            _project = project;
            _work = work;
            var add = new PageAction("stationx.next", "Add numbered row", "plus",
                new ButtonAction(AddNumbered, () => _work.Read.CanEdit && _project.ReadOnlyReason == null,
                    emphasis: ButtonEmphasis.Primary));
            _alignment = new WindowPage(Alignment, "Alignment", new[] { add }, opensWithTab: Plan);
            if (font != null) _drawing = new StationDrawing(project, work, font, export, Saved);
            var element = new PageElement("geometry", "Geometry", new[] { _alignment, _settings });
            var output = new PageElement("output", "Output", _drawing == null ? new[] { _report } : new[] { _drawing.Page, _report });
            var group = new PageGroup("stationx", "StationX", PageGroupKind.Module, new[] { element, output }, StationProduct.Icon);
            Content = new WindowContent(new[] { group }, new[]
            {
                new SideTab(Plan, "Plan"), new SideTab(Details, "Details"),
                new SideTab(Issues, "Issues"), new SideTab(Help, "Help")
            }, new[] { _status });
            _elements = new AlignmentTable(project, work);
            _issues = new StationIssues(project, work, PlaceOf, Offer);
            Refresh();
            _project.Edits.ModelChanged += Changed;
            _project.Findings.Changed += Checked;
            _alignment.Selection.Changed += Selected;
            _settings.Selection.Changed += Selected;
        }

        internal static bool TextSetting(string key) => StationProduct.Settings.Settings.Any(s =>
            s.Type == LayoutColumnType.Text && string.Equals(s.Name, key?.Trim(), StringComparison.OrdinalIgnoreCase));

        private static TablePart SettingsPart(bool text)
        {
            var known = new HashSet<string>(StationProduct.Settings.Settings
                .Where(s => !s.WrittenByStationX && (s.Type == LayoutColumnType.Text) == text)
                .Select(s => s.Name), StringComparer.OrdinalIgnoreCase);
            return new TablePart(StationProduct.Schema(StationProduct.Settings, text ? ColumnType.Text : ColumnType.Number))
                .WithCaption(text ? "Project details" : "Alignment start · Azimuth clockwise from north")
                .WithNewRow(null, "Setting", "Unit")
                .Showing(row => known.Contains(row["Setting"].ToString().Trim()))
                .WithFaultsInFindings();
        }

        private void Choose(string name)
        {
            if (name == _view || !Views.Any(item => item.Text == name)) return;
            _view = name;
            if (_alignment.Close("correction"))
            {
                CalculationNotice(_work.Read);
                StatusChanged?.Invoke();
            }
            BodyChanged?.Invoke(Alignment);
            UpdateFacts();
        }

        // An explicit command keeps the normal Add and paste paths free to accept hand-picked
        // numbers. Never fill over a user's No. or renumber existing rows after a delete.
        internal void AddNumbered()
        {
            if (!_work.Read.CanEdit || _project.ReadOnlyReason != null) return;
            Choose(AlignmentTable.Inputs);
            var table = _project.Edits.Current.Tables[T2];
            double largest = table.Rows.Select(r => r["No."]).Where(v => v.Kind == CellKind.Number)
                .Select(v => v.Number).DefaultIfEmpty(0).Max();
            double next = Math.Max(1, Math.Floor(largest) + 1);
            if (!(next > largest) || double.IsInfinity(next))
            {
                Notice("Enter a unique No. using Add element. The largest number cannot be incremented.");
                return;
            }
            var ticket = _project.Edits.Submit(new EditBatch("Add numbered element")
                .InsertRow(T2, table.BodyRowCount, new Dictionary<string, CellValue> { ["No."] = CellValue.FromNumber(next) }));
            var row = ticket.Inserted.FirstOrDefault();
            if (ticket.Status == EditStatus.Written && row != null)
                Going?.Invoke(PagePlace.Of(Alignment, TableEntities.Cell(T2, row.Key, "Type")));
            else if (ticket.Status == EditStatus.Refused)
                Notice(ticket.Detail ?? "Could not add an element. Check the table and try again.");
        }

        private void Notice(string text)
        {
            _alignment.Show(new PageBanner("add", text, BannerKind.Warning));
            StatusChanged?.Invoke();
        }

        private void Saved(string message)
        {
            var items = new List<StatusItem> { _status };
            if (message != null) items.Add(new StatusItem("stationx.exported", message, StatusTone.Success));
            Content = new WindowContent(Content.Groups, Content.Tabs, items);
            ContentChanged?.Invoke();
        }

        public WindowContent Content { get; private set; }
        public event Action ContentChanged;
        public event Action<PagePlace> Going;
        public event Action StatusChanged;
        public event Action<string> BodyChanged;

        // Opened precedes both bodies. Reading a page for navigation must not move the
        // cursor of Help or Details away from the page that the user is viewing.
        public void Opened(string pageId)
        {
            if (_page == pageId) return;
            _page = pageId;
            UpdateFacts();
        }

        public PageData Body(string pageOrTabId)
        {
            ProjectRead read = _work.Read;
            if (pageOrTabId == Plan) return Drawing(read);
            if (pageOrTabId == Issues) return _issues.Body;
            if (pageOrTabId == Details) return _page == StationDrawing.Id
                ? StationDetails.ForSheet(read) : StationDetails.Body(read, _project.Edits.Current, CurrentSelection);
            if (pageOrTabId == Help)
            {
                var focus = CurrentSelection;
                return StationHelp.Body(focus?.TableId, focus?.Column, focus?.TableId == T1 ? focus.Key : null,
                    _page == Alignment ? _view : _page);
            }
            if (pageOrTabId != Project && pageOrTabId != Alignment && pageOrTabId != Report &&
                (pageOrTabId != StationDrawing.Id || _drawing == null))
                throw new ArgumentException("Unknown StationX page or tab.", nameof(pageOrTabId));
            if (pageOrTabId == Report) return StationReport.Body(_project, read);
            if (pageOrTabId == StationDrawing.Id) return _drawing.Body(read);
            if (!read.CanEdit)
                return new StartBody("Check the table layout", "This project cannot be edited in this version of StationX.");
            if (pageOrTabId == Project) return new TablesBody(_names);
            var choice = new RowChoice("View", Views, _view, Choose, AlignmentTable.Summary(read));
            var elements = _elements.Part(_view);
            return _view == AlignmentTable.Inputs ? new TablesBody(choice, _numbers, elements) : new TablesBody(choice, elements);
        }

        private PageSelection CurrentSelection
        {
            get
            {
                if (_page == Project) return _settings.Selection.Current;
                if (_page != Alignment) return null;
                var selected = _alignment.Selection.Current;
                return _view != AlignmentTable.Inputs && selected?.TableId == T1 ? null : selected;
            }
        }

        private void UpdateFacts()
        {
            BodyChanged?.Invoke(Details);
            BodyChanged?.Invoke(Help);
        }

        private DrawingBody Drawing(ProjectRead read)
        {
            if (read.Alignment == null) return AlignmentPlan.Build(null, -1);
            WorkbookSnapshot snapshot = _project.Edits.Current;
            var elements = snapshot.Tables[T2].Rows;
            var selection = _alignment.Selection.Current;
            int selected = -1;
            var links = new EntityRef[read.ElementRows.Count];
            for (int i = 0; i < links.Length; i++)
            {
                RowSnapshot row = elements[read.ElementRows[i]];
                links[i] = TableEntities.Row(T2, row.Key);
                if (selection?.TableId == T2 && selection.SheetRow == row.SheetRow &&
                    TableReading.KeyComparer.Equals(selection.Key, row.Key)) selected = i;
            }
            RowSnapshot active = selected < 0 ? null : elements[read.ElementRows[selected]];
            string label = active == null ? null : "No. " + active["No."] + " · " + active["Type"].ToString().Trim();
            return AlignmentPlan.Build(read.Alignment, selected, snapshot.Fingerprint, links, Alignment, label);
        }

        public PagePlace PlaceOf(string tableId, RowSnapshot row)
        {
            if (tableId == T1 && TextSetting(row?.Key)) return PagePlace.Of(Project);
            if (tableId == T1 || tableId == T2) Choose(AlignmentTable.Inputs);
            if (tableId == T1) return PagePlace.Of(Alignment);
            return tableId == T2 ? PagePlace.Of(Alignment) : null;
        }

        public void Typing(TypedRow row)
        {
            _work.Typing = row;
            _project.Check();
        }

        private void Checked(object sender, FindingsChanged change)
        {
            var read = _work.Read;
            RefreshStatus(read);
            if (!_alignment.Banners.Any(b => b.Id == "correction")) CalculationNotice(read);
            StatusChanged?.Invoke();
        }

        private void RefreshStatus(ProjectRead read)
        {
            var set = _project.Findings.Current;
            bool current = set.InputFingerprint == _project.Edits.Current.Fingerprint;
            if (current && set.ChecksFailed)
            {
                _status.Tone = StatusTone.Warning;
                _status.Text = "Checks incomplete · Issues";
                return;
            }
            int errors = current ? set.Count(Severity.Error) : read.Issues.Count(i => i.Severity == IssueSeverity.Error);
            int warnings = current ? set.Count(Severity.Warning) : read.Issues.Count(i => i.Severity == IssueSeverity.Warning);
            _status.Tone = errors > 0 ? StatusTone.Error : warnings > 0 ? StatusTone.Warning : StatusTone.Success;
            _status.Text = errors + (errors == 1 ? " error" : " errors") + " · " + warnings +
                (warnings == 1 ? " warning" : " warnings") + " · Issues";
        }

        // Choosing a finding only navigates. A separate button can apply a single
        // suggested value for that very cell through the project's undo stack.
        private void Offer(string page, Finding finding)
        {
            var target = page == Project ? _settings : _alignment;
            var snapshot = _project.Edits.Current;
            _settings.Close("correction");
            _alignment.Close("correction");
            CalculationNotice(_work.Read);
            if (_project.ReadOnlyReason == null)
            {
                var actions = new List<PageAction>();
                foreach (var fix in finding.Fixes)
                {
                    if (Correction(snapshot, finding, fix) == null) continue;
                    actions.Add(new PageAction("stationx.fix." + actions.Count, fix.Label, null,
                        new ButtonAction(() => ApplyCorrection(snapshot, finding, fix))));
                    if (actions.Count == 2) break;
                }
                if (actions.Count != 0)
                {
                    if (target == _alignment) target.Close("calculation");
                    target.Show(new PageBanner("correction", finding.Title, BannerKind.Warning, actions, stays: true));
                }
            }
            StatusChanged?.Invoke();
        }

        private static EditBatch Correction(WorkbookSnapshot snapshot, Finding finding, FixCommand fix)
        {
            if (fix.Kind != FixKind.Edit) return null;
            var batch = fix.Build(snapshot);
            if (batch == null || batch.Sets.Count != 1 || batch.Inserts.Count != 0 || batch.Deletes.Count != 0) return null;
            var set = batch.Sets[0];
            if (set.TableId == T2 && set.Header == "No.") return null;
            var cell = TableEntities.Cell(set.TableId, set.Row.Key, set.Header);
            return finding.Subjects.Count > 0 && finding.Subjects[0].Equals(cell) ? batch : null;
        }

        private void ApplyCorrection(WorkbookSnapshot snapshot, Finding finding, FixCommand fix)
        {
            if (!ReferenceEquals(snapshot, _project.Edits.Current) || !_work.Read.CanEdit ||
                _project.ReadOnlyReason != null || !finding.Fixes.Contains(fix)) return;
            var batch = Correction(snapshot, finding, fix);
            if (batch == null || (batch.Sets[0].TableId == T2 && _view != AlignmentTable.Inputs)) return;
            var result = _project.Edits.Submit(batch);
            if (result.Status == EditStatus.Refused) Notice(result.Detail ?? "Check the current input and try again.");
        }

        private void Refresh()
        {
            var read = _work.Read;
            _alignment.Count = _project.Edits.Current.Tables.TryGetValue(T2, out var table) ? table.Rows.Count : 0;
            RefreshStatus(read);
            _settings.Close("correction");
            _alignment.Close("correction");
            _alignment.Close("add");
            CalculationNotice(read);
            if (read.CanEdit)
            {
                _alignment.Close("layout");
                _settings.Close("layout");
            }
            else
            {
                var notice = new PageBanner("layout", "Check the StationX table layout. Editing is unavailable.", BannerKind.StopsWork, stays: true);
                _alignment.Show(notice);
                _settings.Show(notice);
            }
        }

        private void CalculationNotice(ProjectRead read)
        {
            _alignment.Close("calculation");
            if (!read.CanEdit) return;
            var checks = _project.Findings.Current;
            if (!checks.ChecksFailed && checks.InputFingerprint == _project.Edits.Current.Fingerprint)
            {
                var error = checks.Findings.FirstOrDefault(f => f.Severity == Severity.Error);
                var guidance = error ?? checks.Findings.FirstOrDefault(f => f.Severity == Severity.Info);
                if (guidance != null)
                    _alignment.Show(new PageBanner("calculation", guidance.Title,
                        error == null ? BannerKind.Info : BannerKind.Warning, stays: error != null));
                return;
            }
            var issue = read.Issues.FirstOrDefault(i => i.Severity == IssueSeverity.Error);
            if (issue == null) return;
            var source = issue.Cells.FirstOrDefault();
            issue.Data.TryGetValue("setting", out string setting);
            var message = StationFindings.Title(issue, source, setting);
            _alignment.Show(new PageBanner("calculation", message, BannerKind.Warning, stays: true));
        }

        private void Changed(object sender, ModelChange change)
        {
            Refresh();
            StatusChanged?.Invoke();
            BodyChanged?.Invoke(Alignment);
            BodyChanged?.Invoke(Plan);
            BodyChanged?.Invoke(Project);
            BodyChanged?.Invoke(Report);
            if (_drawing != null) BodyChanged?.Invoke(StationDrawing.Id);
            UpdateFacts();
        }

        private void Selected(object sender, SelectionChangedEventArgs args)
        {
            if (sender == _alignment.Selection) BodyChanged?.Invoke(Plan);
            UpdateFacts();
        }

        public void Dispose()
        {
            _drawing?.Dispose();
            _project.Edits.ModelChanged -= Changed;
            _project.Findings.Changed -= Checked;
            _alignment.Selection.Changed -= Selected;
            _settings.Selection.Changed -= Selected;
        }
    }
}
