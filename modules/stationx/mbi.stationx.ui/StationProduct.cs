using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.stationx.core;
using mbi.window.pages;

namespace mbi.stationx.ui
{
    /// <summary>StationX projects use the shared open, edit, undo and .xlsx save path. They never take an active workbook.</summary>
    internal sealed class StationProduct : IProduct, IPagedProduct
    {
        internal static readonly LayoutTable Settings = StationXLayout.Tables(StationXLayout.CurrentVersion)
            .Single(table => table.Name == StationXLayout.ProjectTable);

        internal static readonly LayoutTable Elements = StationXLayout.Tables(StationXLayout.CurrentVersion)
            .Single(table => table.Name == StationXLayout.AlignmentTable);

        public IProduct Product => this;
        public string Id => "stationx";
        public string Name => "StationX";
        internal const string Icon = "layers-2";
        public string Glyph => Icon;
        public string ResultsName => "the alignment report";
        public ProjectFormat Format { get; } = new ProjectFormat("StationX", StationXLayout.CurrentVersion,
            new[] { Schema(Settings), Schema(Elements, raw: true) },
            new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>>
            {
                [Settings.Name] = Settings.Settings.Select(StartingRow).ToArray(),
            });

        public string SectionOf(string tableId) => tableId == Settings.Name || tableId == Elements.Name ? StationPages.Alignment : null;

        public IProductProject Open(IProject project, IModuleLog log) => new StationProject(project);

        public IProductPages CreatePages(IProject project, IProductProject open) => new StationPages(project, (StationProject)open);

        // The workbook has one mixed Value column. Its two views each have one kind of value. Only
        // the project store owns the Setting key: a fixed list in the window takes no insert or delete.
        // Store raw cell kinds for the reader. An invalid choice or numeric text in a file must
        // reach ValueRules with its repair, even if the typed view would have refused that paste.
        internal static TableSchema Schema(LayoutTable table, ColumnType? settingsView = null, bool raw = false)
        {
            var columns = table.Columns.Select(c => new ColumnSpec(c.Header,
                raw ? ColumnType.Text : c.Type == LayoutColumnType.BySetting ? settingsView ?? ColumnType.Text :
                c.Type == LayoutColumnType.Number ? ColumnType.Number :
                c.Type == LayoutColumnType.Integer ? ColumnType.Integer :
                c.Type == LayoutColumnType.Choice ? ColumnType.Choice : ColumnType.Text,
                !raw && c.Required, c.Unit, raw ? null : c.Choices, c.Format)).ToArray();
            return new TableSchema(table.Name, table.Name, settingsView.HasValue ? Array.Empty<string>() : table.Key,
                columns, new TableSheetLayout(table.Title, table.Title, table.Description));
        }

        private static IReadOnlyDictionary<string, CellValue> StartingRow(LayoutSetting setting)
        {
            double? number = setting.WrittenByStationX ? StationXLayout.CurrentVersion : setting.DefaultValue;
            return new Dictionary<string, CellValue>
            {
                ["Setting"] = CellValue.FromText(setting.Name),
                ["Value"] = number.HasValue ? CellValue.FromNumber(number.Value) : CellValue.Empty,
                ["Unit"] = setting.Unit == null ? CellValue.Empty : CellValue.FromText(setting.Unit),
            };
        }
    }

    /// <summary>One immutable read per snapshot for the tables, findings and plan. No copy of editable rows.</summary>
    internal sealed class StationProject : IProductProject
    {
        private readonly IProject _project;
        private readonly object _gate = new object();
        private WorkbookSnapshot _snapshot;
        private ProjectRead _read;
        internal volatile TypedRow Typing;

        internal StationProject(IProject project) => _project = project ?? throw new ArgumentNullException(nameof(project));

        internal ProjectRead Read => ReadOf(_project.Edits.Current);

        private ProjectRead ReadOf(WorkbookSnapshot snapshot)
        {
            lock (_gate)
            {
                if (_snapshot != snapshot)
                {
                    _read = ProjectReader.Read(snapshot.Tables.Values.Select(Input).ToArray());
                    _snapshot = snapshot;
                }
                return _read;
            }
        }

        private static InputTable Input(TableSnapshot table)
        {
            var values = new object[table.Rows.Count, table.Headers.Count];
            for (int r = 0; r < table.Rows.Count; r++)
                for (int c = 0; c < table.Headers.Count; c++)
                {
                    CellValue cell = table.Rows[r][table.Headers[c]];
                    switch (cell.Kind)
                    {
                        case CellKind.Number: values[r, c] = cell.Number; break;
                        case CellKind.Text: values[r, c] = cell.Text; break;
                        case CellKind.Boolean: values[r, c] = cell.Boolean; break;
                        case CellKind.Error: values[r, c] = cell.ErrorCode; break;
                    }
                }
            return new InputTable(table.ExcelName, table.Headers, values, table.HasFormulas);
        }

        public Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            ProjectRead read = ReadOf(snapshot);
            cancellation.ThrowIfCancellationRequested();
            bool first = _project is mbi.platform.projects.OpenProject open && open.Path == null && open.CameBackFrom == null;
            return Task.FromResult(StationFindings.Of(snapshot, read, Typing, first));
        }

        public string Calculate() => StationReport.Calculate(_project, Read, DateTimeOffset.Now);
        public void Dispose() { }
    }
}
