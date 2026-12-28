using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.modules;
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
        private readonly StatusItem _status = new StatusItem("stationx.report", "Report", opensPage: Report);
        private string _view = AlignmentTable.Inputs;
        private readonly WindowPage _settings = new WindowPage(Project, "Project");
        private readonly TablePart _numbers = SettingsPart(false);
        private readonly TablePart _names = SettingsPart(true);
        private readonly AlignmentTable _elements;

        internal StationPages(IProject project, StationProject work)
        {
            _project = project;
            _work = work;
            var add = new PageAction("stationx.next", "Add numbered row", "plus",
                new ButtonAction(AddNumbered, () => _work.Read.CanEdit && _project.ReadOnlyReason == null,
                    emphasis: ButtonEmphasis.Primary));
            _alignment = new WindowPage(Alignment, "Alignment", new[] { add }, opensWithTab: Plan);
            var element = new PageElement("geometry", "Geometry", new[] { _alignment, _settings, _report });
            var group = new PageGroup("stationx", "StationX", PageGroupKind.Module, new[] { element }, StationProduct.Icon);
            Content = new WindowContent(new[] { group }, new[] { new SideTab(Plan, "Plan") }, new[] { _status });
            _elements = new AlignmentTable(project, work);
            Refresh();
            _project.Edits.ModelChanged += Changed;
            _alignment.Selection.Changed += Selected;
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
            BodyChanged?.Invoke(Alignment);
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

        public WindowContent Content { get; }
        public event Action ContentChanged { add { } remove { } }
        public event Action<PagePlace> Going;
        public event Action StatusChanged;
        public event Action<string> BodyChanged;

        public PageData Body(string pageOrTabId)
        {
            ProjectRead read = _work.Read;
            if (pageOrTabId == Plan) return Drawing(read);
            if (pageOrTabId == Report) return StationReport.Body(_project, read);
            if (pageOrTabId != Project && pageOrTabId != Alignment)
                throw new ArgumentException("Unknown StationX page or tab.", nameof(pageOrTabId));
            if (!read.CanEdit)
                return new StartBody("Check the table layout", "This project cannot be edited in this version of StationX.");
            if (pageOrTabId == Project) return new TablesBody(_names);
            var choice = new RowChoice("View", Views, _view, Choose, AlignmentTable.Summary(read));
            var elements = _elements.Part(_view);
            return _view == AlignmentTable.Inputs ? new TablesBody(choice, _numbers, elements) : new TablesBody(choice, elements);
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

        private void Refresh()
        {
            var read = _work.Read;
            _alignment.Count = _project.Edits.Current.Tables.TryGetValue(T2, out var table) ? table.Rows.Count : 0;
            int errors = read.Issues.Count(i => i.Severity == IssueSeverity.Error);
            int warnings = read.Issues.Count(i => i.Severity == IssueSeverity.Warning);
            _status.Tone = errors > 0 ? StatusTone.Error : warnings > 0 ? StatusTone.Warning : StatusTone.Success;
            _status.Text = errors + (errors == 1 ? " error" : " errors") + " · " + warnings +
                (warnings == 1 ? " warning" : " warnings") + " · View report";
            _alignment.Close("add");
            _alignment.Close("calculation");
            if (read.CanEdit && errors > 0)
            {
                var issue = read.Issues.First(i => i.Severity == IssueSeverity.Error);
                var source = issue.Cells.FirstOrDefault();
                issue.Data.TryGetValue("setting", out string setting);
                var message = StationFindings.Title(issue, source, setting);
                _alignment.Show(new PageBanner("calculation", message, BannerKind.Warning, stays: true));
            }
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

        private void Changed(object sender, ModelChange change)
        {
            Refresh();
            StatusChanged?.Invoke();
            BodyChanged?.Invoke(Alignment);
            BodyChanged?.Invoke(Plan);
            BodyChanged?.Invoke(Project);
            BodyChanged?.Invoke(Report);
        }

        private void Selected(object sender, SelectionChangedEventArgs args) => BodyChanged?.Invoke(Plan);

        public void Dispose()
        {
            _project.Edits.ModelChanged -= Changed;
            _alignment.Selection.Changed -= Selected;
        }
    }
}
