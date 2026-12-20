using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.rebarx.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// What one press read from RebarX's seven tables, as the core takes it, and where each row it read sits (plan #310,
    /// part R1). The core cites a row by its 0-based place in its table's read, so every row the platform read becomes a
    /// core row in the same place, in the same order: the platform skips a fully blank row, and keeps a row with findings,
    /// a row without a key and a row whose key another shares (#310 issuecomment-7645429423, after #303
    /// issuecomment-7575940330, item 4). A cell then reaches the core as the core reads its inputs (<see cref="PileProject"/>):
    /// - a number that is blank or not a number (text, TRUE or FALSE, an error) as NaN, which V-01 refuses;
    /// - a pile's coordinate or level left blank as null, and one that is not a number as NaN;
    /// - a mark as Excel shows it, a number in it as the platform writes its key, and an error as "";
    /// - an option left blank as its choice numbered 0, the recommended one (#278 item 11), and an option that holds none
    ///   of its choices as a number outside them, which V-01 refuses, so a mistyped option never becomes the default.
    /// - a type's cover or pile count left blank as null: the core then takes the cover in Settings, and counts the
    ///   type's rows in Piles (R1b, #310 issuecomment-7747486697);
    /// - a zone's From and To, which no table holds, from the lengths of its type's zones in the order of their No.: each
    ///   zone starts where the one before it ended, the first at the top of the cage, and ends its Length lower; a Length
    ///   that is not a positive number, or that ends its zone past the core's cage limit (<see cref="PileTables.MaxCageLength"/>),
    ///   ends no zone, so the zone after it starts where the last one before it ended, and only the zone it gave is refused
    ///   (R1b, #310 issuecomment-7747731959, #508 issuecomment-7748971714, #512). A No. that is not a number, which the
    ///   platform reports, puts its zone after the type's numbered ones; zones of one No., or of none, are ordered by their
    ///   cells, never their rows, since the platform's fingerprint ignores the rows' order (design 3.6.6).
    /// The platform reports some of the same cells in its own words, such as a blank lap. The owner chose one finding per
    /// cell, the platform's with the core's folded under it, repeated keys included; R3 builds it, where findings are
    /// first shown (#335 issuecomment-7671650049, #334).
    /// </summary>
    public sealed class PileInput
    {
        /// <summary>The number an option that holds none of its choices reaches the core as: no option's.</summary>
        private const int NotAChoice = -1;

        private readonly IReadOnlyDictionary<string, TableSnapshot> _tables;

        /// <summary>
        /// For each zone table, by each row's place in the read: the place of the zone whose end is that zone's From, or -1
        /// for a zone that starts at the top of the cage.
        /// </summary>
        private readonly IReadOnlyDictionary<string, int[]> _before;

        private PileInput(PileProject project, TitleBlock titleBlock, IReadOnlyList<string> projectNotes,
                          IReadOnlyDictionary<string, TableSnapshot> tables, IReadOnlyDictionary<string, int[]> before)
        {
            Project = project;
            TitleBlock = titleBlock;
            ProjectNotes = projectNotes;
            _tables = tables;
            _before = before;
        }

        /// <summary>The seven tables as the core takes them.</summary>
        public PileProject Project { get; }

        /// <summary>
        /// The drawing sheets' title block (#755): the eight values typed in Settings, each read as a mark is (a number as
        /// its text, an error or a blank as ""), and each Pile types row's type with the drawing number typed for it, in
        /// the read's order. Without a Settings row, each value is "".
        /// </summary>
        public TitleBlock TitleBlock { get; }

        /// <summary>
        /// The project's notes typed in Settings, one per line of the cell (#681, <see cref="mbi.rebarx.core.ProjectNotes.Lines"/>);
        /// none without a Settings row.
        /// </summary>
        public IReadOnlyList<string> ProjectNotes { get; }

        /// <summary>The tables the read held, by table id, with the platform's own findings on each.</summary>
        internal IReadOnlyDictionary<string, TableSnapshot> Tables => _tables;

        /// <summary>
        /// Whether a platform finding is a Warning, as the platform decides it (<see cref="TableFindings.SeverityOf"/>, #853):
        /// only a missing optional column is; every other finding is an Error.
        /// </summary>
        public static bool IsWarning(TableProblem problem) => TableFindings.SeverityOf(problem) == Severity.Warning;

        /// <summary>Whether any of the platform's findings in the tables read is an Error (<see cref="IsWarning"/>).</summary>
        internal bool HasError => _tables.Values.SelectMany(t => t.Problems).Any(p => !IsWarning(p));

        /// <summary>
        /// Maps a read of the seven tables, each found by its table id (<see cref="RebarXTables"/>). A table the read lacks is
        /// an empty table. The Settings table is read from its first row; without one, its numbers are blank and its
        /// options take their recommended choices. The platform's own findings say what is wrong with either.
        /// </summary>
        public static PileInput Read(WorkbookSnapshot read)
        {
            if (read == null) throw new ArgumentNullException(nameof(read));
            IReadOnlyDictionary<string, TableSnapshot> tables = read.Tables;

            RowSnapshot settingsRow = RowsOf(tables, PileTables.Settings).FirstOrDefault();
            Func<string, CellValue> setting = column => settingsRow == null ? CellValue.Empty : Cell(settingsRow, PileTables.Settings, column);

            var before = new Dictionary<string, int[]>(StringComparer.Ordinal);
            var project = new PileProject(
                new PilePreferences(
                    Number(setting(PileTables.StockLength)),
                    Number(setting(PileTables.LapLongitudinal)),
                    Number(setting(PileTables.LapSpiral)),
                    Number(setting(PileTables.LapRing)),
                    Number(setting(PileTables.MinClearSpacing)),
                    Option<SizeChangeLapBar>(PileTables.SizeChangeLapBar, setting),
                    Option<SizeChangeLapPosition>(PileTables.SizeChangeLapPosition, setting),
                    Option<AddedBarsStart>(PileTables.AddedBarsStart, setting),
                    Option<LapClearSpacing>(PileTables.LapClearSpacing, setting),
                    Option<RingDistribution>(PileTables.RingDistribution, setting),
                    Option<SpiralEndTurns>(PileTables.SpiralEndTurns, setting),
                    Option<CutLengthRounding>(PileTables.CutLengthRounding, setting),
                    Option<BarShapeReference>(PileTables.BarShapeReference, setting),
                    Option<KeyPlanPiles>(PileTables.KeyPlanPiles, setting),
                    Number(setting(PileTables.Cover)),
                    Number(setting(PileTables.Projection)),
                    Number(setting(PileTables.Embedment))),
                Map(tables, PileTables.Types, (i, cell) => new PileTypeRow(i, Mark(cell(PileTables.Type)), Number(cell(PileTables.Diameter)),
                    Optional(cell(PileTables.Cover)), Number(cell(PileTables.CageLength)), Optional(cell(PileTables.PileCount)))),
                Zones(tables, PileTables.Longitudinal, before, (i, from, to, cell) => new LongitudinalZoneRow(i, Mark(cell(PileTables.Type)),
                    from, to, Number(cell(PileTables.Count)), Number(cell(PileTables.Bar)))),
                Zones(tables, PileTables.Spiral, before, (i, from, to, cell) => new SpiralZoneRow(i, Mark(cell(PileTables.Type)),
                    from, to, Number(cell(PileTables.Bar)), Number(cell(PileTables.Pitch)))),
                Zones(tables, PileTables.Rings, before, (i, from, to, cell) => new RingZoneRow(i, Mark(cell(PileTables.Type)),
                    from, to, Number(cell(PileTables.Bar)), Number(cell(PileTables.Spacing)))),
                Map(tables, PileTables.Piles, (i, cell) => new PileRow(i, Mark(cell(PileTables.Pile)), Mark(cell(PileTables.Type)),
                    Optional(cell(PileTables.X)), Optional(cell(PileTables.Y)), Optional(cell(PileTables.CutOff)), Optional(cell(PileTables.Toe)),
                    Option<OnKeyPlan>(PileTables.Piles, PileTables.OnKeyPlan, cell), Mark(cell(PileTables.Cap)))),
                Map(tables, PileTables.Caps, (i, cell) => new PileCapRow(i, Mark(cell(PileTables.Cap)), Number(cell(PileTables.Thickness)))));

            var typedNumbers = new List<KeyValuePair<string, string>>();
            foreach (RowSnapshot row in RowsOf(tables, PileTables.Types))
                typedNumbers.Add(new KeyValuePair<string, string>(Mark(Cell(row, PileTables.Types, PileTables.Type)),
                                                                  Mark(Cell(row, PileTables.Types, RebarXTables.DrawingNumber))));
            var titleBlock = new TitleBlock(Mark(setting(RebarXTables.LegalOwner)), Mark(setting(RebarXTables.ProjectName)),
                                            Mark(setting(RebarXTables.Client)), Mark(setting(RebarXTables.DrawnBy)),
                                            Mark(setting(RebarXTables.CheckedBy)), Mark(setting(RebarXTables.ApprovedBy)),
                                            Mark(setting(RebarXTables.Status)), Mark(setting(RebarXTables.DrawingNumberPrefix)), typedNumbers);
            // Without a Settings row the cell is blank, which gives no notes.
            IReadOnlyList<string> notes = mbi.rebarx.core.ProjectNotes.Lines(Mark(setting(RebarXTables.Notes)));

            return new PileInput(project, titleBlock, notes, tables, before);
        }

        /// <summary>
        /// The cell an issue cites (<see cref="Issue.Cells"/>), or <c>null</c> for <see cref="SourceRef.None"/>. A table
        /// and a column are the core's names; one the tables do not hold is the core's mistake, and throws
        /// <see cref="KeyNotFoundException"/>. A row the read does not hold, such as the Settings row of a table without
        /// one, names its table and, when the issue names one, its column, with <see cref="InputCell.SheetRow"/> 0 and no key.
        /// A zone's From and To, which no table holds, are the Length they came from: a To its own zone's, and a From the
        /// Length of the zone before it, or, for a zone that starts at the top of the cage, its own row.
        /// </summary>
        public InputCell Find(SourceRef source)
        {
            if (source.Table == null) return null;

            int[] before;
            if (_before.TryGetValue(source.Table, out before))
            {
                if (source.Column == PileTables.To) return Find(new SourceRef(source.Table, source.Row, RebarXTables.Length));
                if (source.Column == PileTables.From)
                {
                    if (source.Row < 0 || source.Row >= before.Length || before[source.Row] < 0)
                        return Find(new SourceRef(source.Table, source.Row, null));
                    return Find(new SourceRef(source.Table, before[source.Row], RebarXTables.Length));
                }
            }

            TableSchema schema = RebarXTables.Find(source.Table);
            if (schema == null) throw new KeyNotFoundException("RebarX has no table '" + source.Table + "'.");
            string header = source.Column == null ? null : RebarXTables.HeaderOf(source.Table, source.Column);

            TableSnapshot table;
            _tables.TryGetValue(schema.TableId, out table);
            string excelName = table != null ? table.ExcelName : schema.DefaultName;
            if (table == null || source.Row < 0 || source.Row >= table.Rows.Count)
                return new InputCell(schema.TableId, excelName, 0, null, header);

            RowSnapshot row = table.Rows[source.Row];
            return new InputCell(schema.TableId, excelName, row.SheetRow, row.Key, header);
        }

        private static IReadOnlyList<RowSnapshot> RowsOf(IReadOnlyDictionary<string, TableSnapshot> tables, string table)
        {
            TableSnapshot read;
            return tables.TryGetValue(table, out read) ? read.Rows : (IReadOnlyList<RowSnapshot>)new RowSnapshot[0];
        }

        /// <summary>Each row of a table in the read's order, built with its place in the read and its cells by the core's names.</summary>
        private static IEnumerable<T> Map<T>(IReadOnlyDictionary<string, TableSnapshot> tables, string table,
                                             Func<int, Func<string, CellValue>, T> build)
        {
            IReadOnlyList<RowSnapshot> rows = RowsOf(tables, table);
            var built = new List<T>(rows.Count);
            for (int i = 0; i < rows.Count; i++)
            {
                RowSnapshot row = rows[i];
                built.Add(build(i, column => Cell(row, table, column)));
            }
            return built;
        }

        /// <summary>
        /// Each zone of a zone table, in the read's order, with its From and To (<see cref="ZoneSpans"/>). Where each From
        /// came from is kept in <paramref name="before"/>.
        /// </summary>
        private static IEnumerable<T> Zones<T>(IReadOnlyDictionary<string, TableSnapshot> tables, string table,
                                               Dictionary<string, int[]> before, Func<int, double, double, Func<string, CellValue>, T> build)
        {
            IReadOnlyList<RowSnapshot> rows = RowsOf(tables, table);
            Func<string, CellValue>[] cells = rows.Select(row => (Func<string, CellValue>)(column => Cell(row, table, column))).ToArray();
            ZoneSpan[] spans = ZoneSpans(table, cells);
            before[table] = spans.Select(s => s.Above).ToArray();
            return Enumerable.Range(0, cells.Length).Select(i => build(i, spans[i].From, spans[i].To, cells[i])).ToList();
        }

        /// <summary>
        /// Each zone's From and To, mm down from the top of the cage, in the rows' order: a type's zones taken in the order of
        /// their No., then of their cells, each starting where the last zone before it that ended within the cage limit ended.
        /// A type is known by its mark as the core knows it (<see cref="PileMarks"/>). The one reckoning of them: the reading
        /// and the window's italic From and To (#986) both call it.
        /// </summary>
        /// <param name="table">The zone table, as the core names it (<see cref="PileTables.Longitudinal"/>, ...).</param>
        /// <param name="rows">Each row's cells, by the core's column names (<see cref="RebarXTables.Zone"/> and
        /// <see cref="RebarXTables.Length"/> included).</param>
        internal static ZoneSpan[] ZoneSpans(string table, IReadOnlyList<Func<string, CellValue>> rows)
        {
            int count = rows.Count;
            var numbers = new double[count];
            for (int i = 0; i < count; i++)
                numbers[i] = Number(rows[i](RebarXTables.Zone));

            // Ties of No., and the zones without one, are broken by the rows' cells, so the rows' order changes nothing.
            IReadOnlyList<string> columns = RebarXTables.CoreColumns(table);
            IEnumerable<int> order = Enumerable.Range(0, count).OrderBy(i => double.IsNaN(numbers[i]))
                                               .ThenBy(i => double.IsNaN(numbers[i]) ? 0 : numbers[i])
                                               .ThenBy(i => i, new ByCells(rows, columns));
            var spans = new ZoneSpan[count];
            var last = new Dictionary<string, int>(PileMarks.Comparer);
            foreach (int i in order)
            {
                string type = PileMarks.Normalize(Mark(rows[i](PileTables.Type)));
                int previous;
                int above = last.TryGetValue(type, out previous) ? previous : -1;
                double from = above < 0 ? 0 : spans[above].To;
                double length = Number(rows[i](RebarXTables.Length));
                spans[i] = new ZoneSpan(from, from + length, above);
                // Only a zone the core can place ends the chain: one refused (V-01) would blame the correct zones after it.
                if (length > 0 && spans[i].To <= PileTables.MaxCageLength) last[type] = i;
            }
            return spans;
        }

        /// <summary>A zone's From and To, mm, and the row whose To its From is (-1 for the top of the cage).</summary>
        internal struct ZoneSpan
        {
            internal ZoneSpan(double from, double to, int above)
            {
                From = from;
                To = to;
                Above = above;
            }

            internal double From { get; }

            internal double To { get; }

            internal int Above { get; }
        }

        /// <summary>
        /// Orders two rows by their cells, column by column: by the cell's kind, then a number by its value and anything else
        /// by its text, ordinal. Two rows that compare equal hold the same cells, so their order changes no From or To.
        /// </summary>
        private sealed class ByCells : IComparer<int>
        {
            private readonly IReadOnlyList<Func<string, CellValue>> _cells;
            private readonly IReadOnlyList<string> _columns;

            internal ByCells(IReadOnlyList<Func<string, CellValue>> cells, IReadOnlyList<string> columns)
            {
                _cells = cells;
                _columns = columns;
            }

            public int Compare(int x, int y)
            {
                foreach (string column in _columns)
                {
                    CellValue a = _cells[x](column), b = _cells[y](column);
                    int c = a.Kind.CompareTo(b.Kind);
                    if (c == 0) c = a.Kind == CellKind.Number ? a.Number.CompareTo(b.Number) : string.CompareOrdinal(a.ToString(), b.ToString());
                    if (c != 0) return c;
                }
                return 0;
            }
        }

        private static CellValue Cell(RowSnapshot row, string table, string column) => row[RebarXTables.HeaderOf(table, column)];

        private static double Number(CellValue cell) => cell.Kind == CellKind.Number ? cell.Number : double.NaN;

        private static double? Optional(CellValue cell) => cell.IsBlank ? (double?)null : Number(cell);

        private static string Mark(CellValue cell) => cell.Kind == CellKind.Error ? string.Empty : cell.ToString();

        /// <summary>A type's mark in a cell as the core matches it (<see cref="PileMarks.Normalize"/>); "" for an error.</summary>
        internal static string MarkOf(CellValue cell) => PileMarks.Normalize(Mark(cell));

        private static T Option<T>(string column, Func<string, CellValue> setting) where T : struct, Enum
            => Option<T>(PileTables.Settings, column, setting);

        /// <summary>An option cell of a row: blank takes the choice numbered 0, and a text none of its choices is refused by the core (V-01).</summary>
        private static T Option<T>(string table, string column, Func<string, CellValue> cells) where T : struct, Enum
        {
            CellValue cell = cells(column);
            if (cell.IsBlank) return default(T);
            int? number = RebarXTables.ChoiceNumber(table, column, cell);
            return (T)Enum.ToObject(typeof(T), number ?? NotAChoice);
        }
    }

    /// <summary>
    /// Where a cell sits in the workbook: its table, its row and its column. A cell the core cites is one column of one
    /// row, a whole row (no header), a whole table (sheet row 0, no header), or one column of a whole table (sheet row 0
    /// with a header), as for the Settings row of a table without one. A cell the platform reports may also sit on the
    /// header row, with no key, as a repeated header does (<see cref="TableProblem"/>).
    /// </summary>
    public sealed class InputCell
    {
        internal InputCell(string tableId, string excelName, int sheetRow, string key, string header)
        {
            TableId = tableId;
            ExcelName = excelName;
            SheetRow = sheetRow;
            Key = key;
            Header = header;
        }

        /// <summary>The table's id, the core's name of it, such as "PileTypes".</summary>
        public string TableId { get; }

        /// <summary>The Excel table's name as the read found it, or the name it is created with when the read lacks it.</summary>
        public string ExcelName { get; }

        /// <summary>
        /// The row on the sheet, counted from 1, the header row included; 0 when the cell names its whole table, or a row
        /// the read does not hold.
        /// </summary>
        public int SheetRow { get; }

        /// <summary>
        /// The row's key, as the platform built it (<see cref="RowSnapshot.Key"/>): "" for a row whose key cell is blank or
        /// holds an error, and for the Settings row; <c>null</c> when the cell is in no body row: <see cref="SheetRow"/>
        /// 0, or the header row. A row is found again by its key and its sheet row together, since a key can be blank or
        /// shared.
        /// </summary>
        public string Key { get; }

        /// <summary>The column's header; <c>null</c> when the cell is in no one column, as for a whole row or table.</summary>
        public string Header { get; }
    }
}
