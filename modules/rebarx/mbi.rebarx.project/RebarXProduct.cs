using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;

namespace mbi.rebarx.project
{
    /// <summary>
    /// RebarX as a product that keeps projects (#2337; #1956, section 5): its ten tables, its checks and its bar schedule, of a file or of a
    /// new project, with no window and no Excel.
    /// </summary>
    internal sealed class RebarXProduct : IProduct
    {
        /// <summary>RebarX's id, which the module and the host's list repeat.</summary>
        internal const string ProductId = "rebarx";

        /// <summary>RebarX's name, as users read it.</summary>
        internal const string ProductName = "RebarX";

        /// <summary>The version that works its results out, the add-in's; the stamp of a schedule writes it.</summary>
        internal static Version Version => typeof(RebarXProduct).Assembly.GetName().Version;

        private readonly Func<DateTimeOffset> _clock;

        /// <param name="clock">When it is: the schedule's stamp says when it was worked out.</param>
        /// <param name="font">Reads the file of the sheets' font, Windows' Segoe UI: only the host opens files (<see cref="SheetFont"/>).</param>
        internal RebarXProduct(Func<DateTimeOffset> clock, Func<byte[]> font)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            SheetFont.From(font);
        }

        /// <inheritdoc/>
        public string Id => ProductId;

        /// <inheritdoc/>
        public string Name => ProductName;

        /// <inheritdoc/>
        public string Glyph => "rebarx";

        /// <inheritdoc/>
        public string ResultsName => "the bar schedule";

        // One for the product's life: the files keep a store for each format.
        /// <inheritdoc/>
        public ProjectFormat Format { get; } = new ProjectFormat("RebarX", 1, RebarXTables.All, new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>>(StringComparer.Ordinal)
        {
            [RebarXTables.Settings.TableId] = new[] { RebarXTables.StartingSettingsRow() },
        }, links: new[]
        {
            TypeLink(PileTables.Longitudinal),
            TypeLink(PileTables.Spiral),
            TypeLink(PileTables.Rings),
            TypeLink(PileTables.Piles),
            new KeyLink(PileTables.Piles, RebarXTables.HeaderOf(PileTables.Piles, PileTables.Cap), PileTables.Caps),
        });

        private static KeyLink TypeLink(string table) => new KeyLink(table, RebarXTables.HeaderOf(table, PileTables.Type), PileTables.Types);

        /// <inheritdoc/>
        public string SectionOf(string tableId) => RebarXSections.SectionOf(tableId);

        /// <inheritdoc/>
        public IProductProject Open(IProject project, IModuleLog log) => new RebarXProject(project, log, _clock);
    }

    /// <summary>
    /// What RebarX makes of one open project: one read of the core for each state of its tables, which its pages, its drawings and its
    /// results share, its checks, and its bar schedule. Used on the project's own thread, but for <see cref="ValidateAsync"/>.
    /// </summary>
    internal sealed class RebarXProject : IProductProject
    {
        private readonly IProject _project;
        private readonly Func<DateTimeOffset> _clock;

        // The tables as last read, and the snapshot they are of. The results know a read by its object, so it is made anew only with another
        // snapshot: made for each question, the core would run for each.
        private WorkbookSnapshot _snapshot;
        private IReadOnlyDictionary<TableSchema, ReadResult> _reads;
        // Built on the first request for a schedule or its fingerprint, shared until Reads sees another snapshot.
        private WorkbookSnapshot _piles;

        // Set on the project's thread and read by the checks on another.
        private volatile TypedRow _typed;

        internal RebarXProject(IProject project, IModuleLog log, Func<DateTimeOffset> clock)
        {
            _project = project ?? throw new ArgumentNullException(nameof(project));
            _clock = clock;
            Core = new RebarXReads(project.Hasher, log, Reads) { Typed = () => _typed };
        }

        /// <summary>The one read of the core for each state of the tables.</summary>
        internal RebarXReads Core { get; }

        /// <summary>What the core makes of the tables as they are now; null where it failed on them, which the log says.</summary>
        internal RebarXRead Read => Core.Current;

        /// <summary>The new row the user is typing, whose blank cells are not wrong yet; null for none.</summary>
        internal TypedRow Typed
        {
            get => _typed;
            set => _typed = value;
        }

        /// <summary>A table as it stands now, or <see cref="WriteOutcome.Missing"/>.</summary>
        internal ReadResult ReadOf(TableSchema schema)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            ReadResult read;
            return Reads().TryGetValue(schema, out read) ? read : Of(schema, _snapshot);
        }

        /// <inheritdoc/>
        public Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation) => Task.FromResult(RebarXFindings.Of(snapshot, cancellation, _typed));

        /// <summary>The project's last results, including those brought in by a joined save.</summary>
        internal ProjectFileResults Results => _project.Results;

        /// <summary>Ask again on model changes too. A joined save calculates in a separate project.</summary>
        internal bool IsUpToDate => Results is ProjectFileResults results && results.InputFingerprint == Piles().Fingerprint;

        /// <summary>Raised on the caller's thread after this project writes its results.</summary>
        internal event Action Calculated;

        /// <inheritdoc/>
        public string Calculate()
        {
            WorkbookSnapshot piles = Piles();
            var sheets = RebarXInputs.SheetsOf(RebarXSheets.DefaultSize, piles, _clock(), _project.Name, _reads, _project.Hasher, Core.ReadOf(_reads));
            _project.WriteResults(sheets, piles.Fingerprint);
            Calculated?.Invoke();
            return null;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
        }

        private WorkbookSnapshot Piles()
        {
            Reads();
            if (_piles == null) _piles = RebarXInputs.SnapshotOf(RebarXInputs.BbsReads(_reads), 0, _project.Hasher);
            return _piles;
        }

        private IReadOnlyDictionary<TableSchema, ReadResult> Reads()
        {
            WorkbookSnapshot now = _project.Edits.Current;
            if (ReferenceEquals(now, _snapshot)) return _reads;
            _reads = RebarXTables.All.ToDictionary(schema => schema, schema => Of(schema, now));
            _piles = null;
            _snapshot = now;
            return _reads;
        }

        private static ReadResult Of(TableSchema schema, WorkbookSnapshot snapshot)
        {
            TableSnapshot table;
            return snapshot.Tables.TryGetValue(schema.TableId, out table) ? ReadResult.Of(table)
                : ReadResult.Fail(WriteOutcome.Missing, "The project has no table '" + schema.DefaultName + "'.");
        }
    }
}
