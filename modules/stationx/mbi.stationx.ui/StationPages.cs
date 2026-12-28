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
        private const string T1 = StationXLayout.ProjectTable;
        private const string T2 = StationXLayout.AlignmentTable;

        private readonly IProject _project;
        private readonly StationProject _work;
        private readonly WindowPage _alignment = new WindowPage(Alignment, "Alignment", opensWithTab: Plan);
        private readonly WindowPage _settings = new WindowPage(Project, "Project");
        private readonly TablePart _numbers = SettingsPart(false);
        private readonly TablePart _names = SettingsPart(true);
        private readonly TablePart _elements;

        internal StationPages(IProject project, StationProject work)
        {
            _project = project;
            _work = work;
            var element = new PageElement("geometry", "Geometry", new[] { _alignment, _settings });
            var group = new PageGroup("stationx", "StationX", PageGroupKind.Module, new[] { element }, StationProduct.Icon);
            Content = new WindowContent(new[] { group }, new[] { new SideTab(Plan, "Plan") });
            _elements = new TablePart(StationProduct.Schema(StationProduct.Elements))
                .WithCaption("Horizontal elements")
                .WithWords(new TablePartWords("Add element", "New element", "Enter a number, type and length for the first element."))
                .WithFaultsInFindings()
                .WithDerived(new[]
                {
                    Derived("Start station", s => s.Station, false),
                    Derived("End station", s => s.Station, true),
                    Derived("End E", s => s.Point.E, true),
                    Derived("End N", s => s.Point.N, true),
                    Derived("End azimuth", s => TableFrame.Default.AzimuthFromHeading(s.Heading), true, "0.000000", "°"),
                });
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
                .WithCaption(text ? "Project details" : "Alignment start and tolerance")
                .WithNewRow(null, "Setting", "Unit")
                .Showing(row => known.Contains(row["Setting"].ToString().Trim()))
                .WithFaultsInFindings();
        }

        private DerivedColumn Derived(string heading, Func<AxisState, double> value, bool end, string format = "0.000", string unit = "m")
        {
            return new DerivedColumn(heading, "Turn", rows =>
            {
                var values = new CellValue[rows.Count];
                var read = _work.Read;
                if (read.Alignment == null) return values;
                // Display order is the sheet's. Element order is by No. and changes as soon as a number changes.
                var source = _project.Edits.Current.Tables[T2].Rows;
                var byRow = new Dictionary<int, int>();
                for (int i = 0; i < read.ElementRows.Count; i++)
                    byRow.Add(source[read.ElementRows[i]].SheetRow, i);
                for (int i = 0; i < rows.Count; i++)
                    if (byRow.TryGetValue(rows[i].SheetRow, out int index))
                        values[i] = CellValue.FromNumber(value(read.Alignment.ElementEnds[index + (end ? 1 : 0)]));
                return values;
            }, format, numeric: true, unit: unit);
        }

        public WindowContent Content { get; }
        public event Action ContentChanged { add { } remove { } }
        public event Action<PagePlace> Going { add { } remove { } }
        public event Action StatusChanged;
        public event Action<string> BodyChanged;

        public PageData Body(string pageOrTabId)
        {
            ProjectRead read = _work.Read;
            if (pageOrTabId == Plan) return Drawing(read);
            if (pageOrTabId != Project && pageOrTabId != Alignment)
                throw new ArgumentException("Unknown StationX page or tab.", nameof(pageOrTabId));
            if (!read.CanEdit)
                return new StartBody("Check the table layout", "This project cannot be edited in this version of StationX.");
            return pageOrTabId == Project ? new TablesBody(_names) : new TablesBody(_numbers, _elements);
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
            if (tableId == T1) return PagePlace.Of(TextSetting(row?.Key) ? Project : Alignment);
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
        }

        private void Selected(object sender, SelectionChangedEventArgs args) => BodyChanged?.Invoke(Plan);

        public void Dispose()
        {
            _project.Edits.ModelChanged -= Changed;
            _alignment.Selection.Changed -= Selected;
        }
    }
}
