using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui.results;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// What one press read from RebarX's ten tables, as the core takes it, and where each row it read sits (plan #310,
    /// part R1). The core cites a row by its 0-based place in its table's read, so every row the platform read becomes a
    /// core row in the same place, in the same order: the platform skips a fully blank row, and keeps a row with findings,
    /// a row without a key and a row whose key another shares (#310 issuecomment-7645429423, after #303
    /// issuecomment-7575940330, item 4). A cell then reaches the core as the core reads its inputs (<see cref="PileProject"/>):
    /// - a number that is blank or not a number (text, TRUE or FALSE, an error) as NaN, which V-01 refuses;
    /// - a pile's coordinate or level left blank as null, and one that is not a number as NaN;
    /// - a mark as Excel shows it, a number in it as the platform writes its key, and an error as "";
    /// - an option left blank as its choice numbered 0, the recommended one (#278 item 11), and an option that holds none
    ///   of its choices as a number outside them, which V-01 refuses, so a mistyped option never becomes the default.
    /// - a TRUE or FALSE box left blank as the one a new project is made with, and a box that holds neither as null, which
    ///   V-01 refuses as it does an option outside its choices (#1556);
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
    /// The sheet's blocks' three tables, the parties, the revisions and the references (#1264), are read apart from the
    /// project, into lists in the sheet's order (<see cref="Parties"/>, <see cref="Revisions"/>, <see cref="References"/>).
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

        private PileInput(PileProject project, IReadOnlyList<string> projectNotes, IReadOnlyList<Party> parties,
                          PartyRole? legalOwner, WarningChoices warnings, ChoiceCell noteChoices, IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references, ScheduleIssues issues,
                          IReadOnlyDictionary<string, TableSnapshot> tables, IReadOnlyDictionary<string, int[]> before)
        {
            Project = project;
            ProjectNotes = projectNotes;
            Parties = parties;
            LegalOwner = legalOwner;
            Warnings = warnings;
            NoteChoices = noteChoices;
            Revisions = revisions;
            References = references;
            Issues = issues;
            _tables = tables;
            _before = before;
        }

        /// <summary>The piles' seven tables as the core takes them.</summary>
        public PileProject Project { get; }

        /// <summary>
        /// The project's notes typed in Settings, one per line of the cell (#681, <see cref="mbi.rebarx.core.ProjectNotes.Lines"/>),
        /// the cell read as a mark is: a number as its text, an error as blank. None without a Settings row.
        /// </summary>
        public IReadOnlyList<string> ProjectNotes { get; }

        /// <summary>
        /// The parties the sheet prints a block for (#1264), in the order of their roles, bottom block first
        /// (<see cref="PartyRole"/>). A row whose Role is blank or none of the six, or whose Name is blank, is left out.
        /// None without the table.
        /// </summary>
        public IReadOnlyList<Party> Parties { get; }

        /// <summary>
        /// The role of the party the title block names as the drawing's legal owner (#1557): the one chosen in Settings, the
        /// contractor when the cell is blank, and null when it holds none of the six (<see cref="LegalOwnerOf"/>). The role is
        /// kept when <see cref="Parties"/> has no row of it: the sheet then prints no name and says nothing, as an empty party
        /// block does. Always the contractor until Settings holds the column (#1557 part c).
        /// </summary>
        public PartyRole? LegalOwner { get; }

        /// <summary>Which issues the project shows after calculation.</summary>
        internal WarningChoices Warnings { get; }
        internal ChoiceCell NoteChoices { get; }

        /// <summary>The first party in the legal owner's role, or a blank title-block cell when absent.</summary>
        public string LegalOwnerName => Parties.FirstOrDefault(p => p.Role == LegalOwner)?.Name ?? "";

        /// <summary>
        /// The revisions (#1264), the oldest first (<see cref="Revision.CompareRevs"/>). A row whose Rev or Description is
        /// blank is left out. None without the table.
        /// </summary>
        public IReadOnlyList<Revision> Revisions { get; }

        /// <summary>
        /// The references (#1264), in the order of their document numbers, ordinal, ignoring case. A row whose Type or
        /// Document no. is blank is left out. None without the table.
        /// </summary>
        public IReadOnlyList<Reference> References { get; }

        /// <summary>The issues of the bar schedule the workbook keeps (<see cref="IssuedLinesTable"/>, #1652). None without the table.</summary>
        internal ScheduleIssues Issues { get; }

        /// <summary>
        /// A text column of the Settings row, such as the project's name or who drew the sheet (<see cref="RebarXTables.ProjectName"/>,
        /// <see cref="RebarXTables.DrawnBy"/>), read as the sheet's blocks' text cells are (<see cref="Text"/>): a number as its
        /// text, an error as blank, trimmed. Blank without a Settings row.
        /// </summary>
        internal string SettingText(string column)
        {
            RowSnapshot row = RowsOf(_tables, PileTables.Settings).FirstOrDefault();
            return row == null ? string.Empty : Text(Cell(row, PileTables.Settings, column));
        }

        /// <summary>
        /// The project's bar sizes, mm, from the first Settings row's Bar sizes cell (<see cref="RebarXTables.BarSizes"/>; #1301
        /// part a). Without a snapshot or a Settings row, or with a cell that is blank, as a workbook made before the column
        /// reads, or holds an error, which the platform reports, it is the default list (<see cref="RebarXTables.DefaultBarSizes"/>).
        /// Otherwise the cell is read as its check reads it (<see cref="RebarXTables.CheckBarSizes"/>): a number cell holds one
        /// size, and a text cell is split at U+002C (comma) alone, each entry trimmed. The sizes come in the order typed, a size
        /// repeated kept once at its first place, and an entry the check refuses is left out, so a cell with none accepted gives
        /// an empty list: the check, not the reading, tells the user. Nothing else reads the list yet: a zone's Bar is still
        /// checked by V-01 against the core's range (#1301 rule 5).
        /// </summary>
        /// <param name="settings">The Settings table as the platform read it; <c>null</c> when there is no snapshot.</param>
        public static IReadOnlyList<double> BarSizes(TableSnapshot settings)
        {
            RowSnapshot row = settings == null ? null : settings.Rows.FirstOrDefault();
            CellValue cell = row == null ? CellValue.Empty : row[RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.BarSizes)];
            return cell.IsBlank || cell.Kind == CellKind.Error ? Sizes(CellValue.FromText(RebarXTables.DefaultBarSizes)) : Sizes(cell);
        }

        /// <summary>
        /// The bar sizes a Bar sizes cell holds: each entry its check accepts (<see cref="RebarXTables.CheckBarSizes"/>), in the
        /// order typed, a size repeated kept once at its first place.
        /// </summary>
        private static IReadOnlyList<double> Sizes(CellValue cell)
        {
            var sizes = new List<double>();
            foreach (string entry in RebarXTables.BarSizeEntries(cell))
            {
                double size;
                if (RebarXTables.IsBarSize(entry, out size) && !sizes.Contains(size)) sizes.Add(size);
            }
            return new ReadOnlyCollection<double>(sizes);
        }

        /// <summary>The tables the read held, by table id, with the platform's own findings on each.</summary>
        internal IReadOnlyDictionary<string, TableSnapshot> Tables => _tables;

        /// <summary>
        /// Whether a platform finding is a Warning, as the platform decides it (<see cref="TableFindings.SeverityOf"/>, #853):
        /// includes a missing optional column and an invalid projection with a defined fallback.
        /// </summary>
        public static bool IsWarning(TableProblem problem) => TableFindings.SeverityOf(problem) == Severity.Warning;

        /// <summary>Whether any of the platform's findings in the tables read is an Error (<see cref="IsWarning"/>).</summary>
        internal bool HasError => _tables.Values.SelectMany(t => t.Problems).Any(p => !IsWarning(p));

        /// <summary>
        /// Maps a read of the ten tables, each found by its table id (<see cref="RebarXTables"/>). A table the read lacks is
        /// an empty table. The Settings table is read from its first row; without one, its numbers are blank and its
        /// options take their recommended choices. The platform's own findings say what is wrong with either.
        /// </summary>
        public static PileInput Read(WorkbookSnapshot read)
        {
            if (read == null) throw new ArgumentNullException(nameof(read));
            IReadOnlyDictionary<string, TableSnapshot> tables = read.Tables;

            RowSnapshot settingsRow = RowsOf(tables, PileTables.Settings).FirstOrDefault();
            Func<string, CellValue> setting = column => settingsRow == null ? CellValue.Empty : Cell(settingsRow, PileTables.Settings, column);

            // A workbook without the optional column reads the same as a blank cell.
            WarningChoices warnings = WarningChoices.Of(setting(RebarXTables.WarningChoices));
            var noteChoices = ChoiceCell.Of(setting(RebarXTables.NoteChoices), SheetNotes.Names);
            var before = new Dictionary<string, int[]>(StringComparer.Ordinal);
            // The sheet's blocks' tables (#1264). A row with a blank required cell is left out, and the core raises nothing of
            // its own on it: the platform's own Error on the cell (table.missing-key, value.missing, value.not-a-choice) is the
            // report (the task owner's answer 2 on #1264). A workbook made before them lacks them, which reads as none.
            IReadOnlyList<Party> parties = SheetRows(tables, PileTables.Parties, (i, cell) =>
            {
                int? role = RoleOf(cell(PileTables.Role));
                string name = Text(cell(PileTables.Name));
                return role == null || name.Length == 0
                    ? null
                    : new Party(i, (PartyRole)role.Value, name, Text(cell(PileTables.ArabicName)), Text(cell(PileTables.Address)));
            }, (a, b) => a.Role.CompareTo(b.Role));
            PartyRole? legalOwner = LegalOwnerOf(setting(RebarXTables.LegalOwner));
            var types = Map(tables, PileTables.Types, (i, cell) => new PileTypeRow(i, Mark(cell(PileTables.Type)), Number(cell(PileTables.Diameter)),
                    Optional(cell(PileTables.Cover)), Number(cell(PileTables.CageLength)), Optional(cell(PileTables.PileCount)),
                    Optional(cell(PileTables.BottomCover)), Optional(cell(PileTables.CslTubes)),
                    Option<TestPile>(PileTables.Types, PileTables.TestPile, cell))).ToArray();
            double columnWidth = TryTitleWidth(Text(setting(RebarXTables.TitleColumnWidth)), out double typedWidth)
                ? typedWidth : RebarXSheets.DefaultSize.DefaultTitleColumnWidth;
            var title = RebarXSheets.TitleOf(parties.FirstOrDefault(p => p.Role == legalOwner)?.Name, column => Text(setting(column)));
            var project = new PileProject(
                new PilePreferences(
                    Number(setting(PileTables.StockLength)),
                    Number(setting(PileTables.LapLongitudinal)),
                    Number(setting(PileTables.LapSpiral)),
                    Number(setting(PileTables.LapRing)),
                    Number(setting(PileTables.MinClearSpacing)),
                    Option<BarPastSizeChange>(PileTables.BarPastSizeChange, setting),
                    Option<AddedBarsStart>(PileTables.AddedBarsStart, setting),
                    Option<LapClearSpacing>(PileTables.LapClearSpacing, setting),
                    Option<RingDistribution>(PileTables.RingDistribution, setting),
                    Option<SpiralEndTurns>(PileTables.SpiralEndTurns, setting),
                    Flag(PileTables.RoundAsCode, setting, blank: PilePreferences.DefaultRoundAsCode),
                    Option<BarShapeReference>(PileTables.BarShapeReference, setting),
                    Option<KeyPlanPiles>(PileTables.KeyPlanPiles, setting),
                    Number(setting(PileTables.Cover)),
                    Projection(setting(PileTables.Projection)),
                    Number(setting(PileTables.Embedment)),
                    Number(setting(PileTables.BottomCover)),
                    barsPastZoneChange: Option<BarsPastZoneChange>(PileTables.BarsPastZoneChange, setting),
                    barsPastZoneChangeLength: Number(setting(PileTables.BarsPastZoneChangeLength)),
                    bundleLapStagger: Option<BundleLapStagger>(PileTables.BundleLapStagger, setting),
                    // #1132's inputs; a blank number takes the core's own default.
                    cslTubeDiameter: Number(setting(PileTables.CslTubeDiameter)),
                    cslAboveCutOff: Number(setting(PileTables.CslAboveCutOff)),
                    spacerFewest: Number(setting(PileTables.SpacerFewest)),
                    spacerSpacing: Number(setting(PileTables.SpacerSpacing)),
                    overCasting: Number(setting(PileTables.OverCasting)),
                    positionTolerance: Number(setting(PileTables.PositionTolerance)),
                    verticalityTolerance: Number(setting(PileTables.VerticalityTolerance)),
                    concreteGrade: Text(setting(PileTables.ConcreteGrade)),
                    slump: Text(setting(PileTables.Slump)),
                    concreteMethod: Text(setting(PileTables.ConcreteMethod)),
                    concreteTests: Text(setting(PileTables.ConcreteTests)),
                    steelGrade: Text(setting(PileTables.SteelGrade)),
                    testPileTitle: Option<TestPileTitle>(PileTables.TestPileTitle, setting),
                    settingOutPiles: Option<SettingOutPiles>(PileTables.SettingOutPiles, setting),
                    coordinateGrid: Option<CoordinateGrid>(PileTables.CoordinateGrid, setting),
                    projectionUnit: Option<ProjectionUnit>(PileTables.ProjectionUnit, setting),
                    maxAggregateSize: Number(setting(PileTables.MaxAggregateSize)),
                    cageSections: Option<CageSections>(PileTables.CageSections, setting),
                    lapSections: Option<LapSections>(PileTables.LapSections, setting),
                    transverseBelowHead: Flag(PileTables.TransverseBelowHead, setting, blank: PilePreferences.DefaultTransverseBelowHead),
                    spiralIntoCap: Flag(PileTables.SpiralIntoCap, setting, blank: false) ?? false,
                    spiralIntoCapLength: Number(setting(PileTables.SpiralIntoCapLength)),
                    // The cages a long pile is made in (#1222): a blank length is the stock length.
                    maxLiftedCageLength: Number(setting(PileTables.MaxLiftedCageLength)),
                    spiralAtCageJoint: Option<SpiralAtCageJoint>(PileTables.SpiralAtCageJoint, setting),
                    fullStockBars: Option<FullStockBars>(PileTables.FullStockBars, setting),
                    detailingReference: Option<DetailingReference>(PileTables.DetailingReference, setting),
                    zoneLengths: Option<ZoneLengths>(PileTables.ZoneLengths, setting),
                    varyingLevels: Option<VaryingLevels>(PileTables.VaryingLevels, setting),
                    everyRingGap: warnings.IsOn(PileRules.RingGapsDiffer) && warnings.IsOn(PileRules.LastRingGapDiffers)),
                types,
                Zones(tables, PileTables.Longitudinal, before, (i, from, to, cell) => new LongitudinalZoneRow(i, Mark(cell(PileTables.Type)),
                    from, to, Number(cell(PileTables.Count)), Number(cell(PileTables.Bar)), Bundle(cell(PileTables.BarsPerBundle)),
                    Optional(cell(PileTables.RaiseLapBy)))),
                Zones(tables, PileTables.Spiral, before, (i, from, to, cell) => new SpiralZoneRow(i, Mark(cell(PileTables.Type)),
                    from, to, Number(cell(PileTables.Bar)), Number(cell(PileTables.Pitch)))),
                Zones(tables, PileTables.Rings, before, (i, from, to, cell) => new RingZoneRow(i, Mark(cell(PileTables.Type)),
                    from, to, Number(cell(PileTables.Bar)), Number(cell(PileTables.Spacing)))),
                Map(tables, PileTables.Piles, (i, cell) => new PileRow(i, Mark(cell(PileTables.Pile)), Mark(cell(PileTables.Type)),
                    Optional(cell(PileTables.X)), Optional(cell(PileTables.Y)), Optional(cell(PileTables.CutOff)), Optional(cell(PileTables.Toe)),
                    Option<OnKeyPlan>(PileTables.Piles, PileTables.OnKeyPlan, cell), Mark(cell(PileTables.Cap)),
                    Optional(cell(PileTables.Platform)))),
                Map(tables, PileTables.Caps, (i, cell) => new PileCapRow(i, Mark(cell(PileTables.Cap)), Number(cell(PileTables.Thickness)))),
                projectNameFits: drawing.SheetFont.ProjectNameFits(title.Project, columnWidth),
                titleOverflows: drawing.SheetFont.TitleOverflows(title, types, parties, legalOwner, columnWidth));

            // Without a Settings row the cell is blank, which gives no notes.
            IReadOnlyList<string> notes = mbi.rebarx.core.ProjectNotes.Lines(Mark(setting(RebarXTables.Notes)));

            IReadOnlyList<Revision> revisions = SheetRows(tables, PileTables.Revisions, (i, cell) =>
            {
                string rev = Text(cell(PileTables.Rev)), description = Text(cell(PileTables.Description));
                return rev.Length == 0 || description.Length == 0
                    ? null
                    : new Revision(i, rev, DateOf(cell(PileTables.Date)), description, Text(cell(PileTables.By)),
                                   Text(cell(PileTables.Checked)), Text(cell(PileTables.Approved)));
            }, (a, b) => Revision.CompareRevs(a.Rev, b.Rev));
            IReadOnlyList<Reference> references = SheetRows(tables, PileTables.References, (i, cell) =>
            {
                string type = Text(cell(PileTables.Type)), document = Text(cell(PileTables.Document));
                return type.Length == 0 || document.Length == 0 ? null : new Reference(i, type, document);
            }, (a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Document, b.Document));

            return new PileInput(project, notes, parties, legalOwner, warnings, noteChoices, revisions, references,
                                 IssuedLinesTable.Read(RowsOf(tables, IssuedLinesTable.Schema.TableId)), tables, before);
        }

        /// <summary>
        /// The rows of one of the sheet's blocks' tables in the sheet's order: each row built with its place in the read, a
        /// row built as null left out, and the rest sorted by <paramref name="order"/>. The rows are first put in the order
        /// of their cells (<see cref="ByCells"/>), never the table's, since the platform's fingerprint sorts a table's rows
        /// (design 3.6.6) and so their order in the table must change nothing; the sort keeps that order between rows
        /// <paramref name="order"/> calls equal, such as two that share a key, which the platform reports.
        /// </summary>
        private static IReadOnlyList<T> SheetRows<T>(IReadOnlyDictionary<string, TableSnapshot> tables, string table,
                                                     Func<int, Func<string, CellValue>, T> build, Comparison<T> order) where T : class
        {
            IReadOnlyList<RowSnapshot> rows = RowsOf(tables, table);
            Func<string, CellValue>[] cells = rows.Select(row => (Func<string, CellValue>)(column => Cell(row, table, column))).ToArray();
            List<T> built = Enumerable.Range(0, cells.Length).OrderBy(i => i, new ByCells(cells, RebarXTables.CoreColumns(table)))
                                      .Select(i => build(i, cells[i])).Where(row => row != null)
                                      .OrderBy(row => row, Comparer<T>.Create(order)).ToList();
            return new ReadOnlyCollection<T>(built);
        }

        /// <summary>A party's role in its Role cell, or null when the cell is blank or holds none of the six.</summary>
        private static int? RoleOf(CellValue cell)
            => cell.IsBlank ? null : RebarXTables.ChoiceNumber(PileTables.Parties, PileTables.Role, cell);

        /// <summary>
        /// The legal owner a cell of its Settings column chooses (#1557): the contractor when blank, and null when it holds none
        /// of the six, so a mistyped party never prints as the contractor; the platform reports the cell.
        /// </summary>
        internal static PartyRole? LegalOwnerOf(CellValue cell)
            => cell.IsBlank ? PartyRole.Contractor : RebarXTables.LegalOwnerChoice(cell);

        // The cell is text, so a wrong entry keeps this row's own warning and no window reads it as a number first.
        // Between 100 and 170 a comma can only be the decimal sign.
        internal static bool TryTitleWidth(string text, out double width)
            => double.TryParse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out width)
                && width >= 100 && width <= 170;

        // Pagination and section plans use paper identity as their cache key.
        private readonly ConditionalWeakTable<SheetSize, SheetSize> _paper = new ConditionalWeakTable<SheetSize, SheetSize>();

        internal SheetSize Paper(SheetSize size)
            => _paper.GetValue(size, paper => TryTitleWidth(SettingText(RebarXTables.TitleColumnWidth), out double width)
                ? paper.WithTitleColumnWidth(width) : paper);

        /// <summary>
        /// A text cell of the sheet's blocks' tables, as Settings' text columns are read (<see cref="Mark"/>): a number as its
        /// text, an error as blank; then trimmed.
        /// </summary>
        internal static string Text(CellValue cell) => Mark(cell).Trim();

        /// <summary>
        /// A revision's Date as the sheet prints it: a number is an OLE Automation date, as Excel keeps a date, printed
        /// yyyy-MM-dd, its time of day dropped; text is kept as typed, trimmed. A number that is no OLE date (NaN, or outside
        /// the range DateTime.FromOADate takes) reads as its text, as any other number in a text cell does, and raises no
        /// issue: the cell is the engineer's to fix, and the sheet prints what was typed.
        /// </summary>
        internal static string DateOf(CellValue cell)
        {
            if (cell.Kind != CellKind.Number) return Text(cell);
            // FromOADate refuses NaN and a number outside -657435 to 2958466, and also one just under 2958466, from
            // 2958465.9999999942 on, that rounds to the millisecond past 9999-12-31: each throws ArgumentException, so any
            // number it refuses reads as its text.
            try
            {
                return DateTime.FromOADate(cell.Number).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            catch (ArgumentException)
            {
                return Text(cell);
            }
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
            // A column this build leaves out has no cell to name: its row stands for it.
            string header = source.Column == null || RebarXTables.IsLeftOut(source.Table, source.Column)
                ? null : RebarXTables.HeaderOf(source.Table, source.Column);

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

        // A column this build leaves out reads as blank, whatever a workbook made by a Developer build holds in it.
        private static CellValue Cell(RowSnapshot row, string table, string column) =>
            RebarXTables.IsLeftOut(table, column) ? CellValue.Empty : row[RebarXTables.HeaderOf(table, column)];

        private static double Number(CellValue cell) => cell.Kind == CellKind.Number ? cell.Number : double.NaN;

        // A real blank requests Ld. A rejected text entry has its own warning and a zero fallback (#1900).
        private static double Projection(CellValue cell) => cell.IsBlank ? double.NaN : cell.Kind == CellKind.Number ? cell.Number : 0;

        // Bars per bundle: a blank is single bars, which the core reads as NaN; a cell that is no number is 0, which V-01 refuses.
        private static double Bundle(CellValue cell) => cell.IsBlank ? double.NaN : cell.Kind == CellKind.Number ? cell.Number : 0;

        private static double? Optional(CellValue cell) => cell.IsBlank ? (double?)null : Number(cell);

        // A name as Excel shows it. A number, from a table made before the names were Text or pasted into one, reads in Excel's
        // 15 digits where they are that number exactly, so the type 1.1 is the "1.1" the window writes (#1768). The platform's
        // key of it stays in 17 digits (the owner's answer on #314), and nothing here compares the two.
        internal static string Mark(CellValue cell)
        {
            if (cell.Kind == CellKind.Error) return string.Empty;
            if (cell.Kind != CellKind.Number) return cell.ToString();
            string shown = cell.Number.ToString("G15", CultureInfo.InvariantCulture);
            double read;
            return double.TryParse(shown, NumberStyles.Float, CultureInfo.InvariantCulture, out read) && read == cell.Number ? shown : cell.ToString();
        }

        /// <summary>
        /// The names a table's column holds, such as Pile caps' Cap: in the table's order, a blank left out, and one that repeats,
        /// letter case ignored, at its first row. None for a table that was not read.
        /// </summary>
        /// <param name="table">The table as it was read, or null.</param>
        /// <param name="column">The core's name of the column, such as <see cref="PileTables.Cap"/>.</param>
        internal static IReadOnlyList<string> Marks(TableSnapshot table, string column)
        {
            var marks = new List<string>();
            if (table == null) return marks;
            string header = RebarXTables.HeaderOf(table.TableId, column);
            foreach (RowSnapshot row in table.Rows)
            {
                string mark = MarkOf(row[header]);
                if (mark.Length > 0 && !marks.Contains(mark, PileMarks.Comparer)) marks.Add(mark);
            }
            return marks;
        }

        /// <summary>A type's mark in a cell as the core matches it (<see cref="PileMarks.Normalize"/>); "" for an error.</summary>
        internal static string MarkOf(CellValue cell) => PileMarks.Normalize(Mark(cell));

        private static T Option<T>(string column, Func<string, CellValue> setting) where T : struct, Enum
            => Option<T>(PileTables.Settings, column, setting);

        /// <summary>
        /// A TRUE or FALSE cell of Settings (#1556): as typed, and a blank as <paramref name="blank"/>, what creation writes.
        /// Any other value, a text "FALSE" too, is null: the platform names it as wrong ("needs TRUE or FALSE"), the page draws
        /// the box as neither, and the core refuses it (V-01) and stops every bar, so no guess becomes a schedule.
        /// </summary>
        private static bool? Flag(string column, Func<string, CellValue> setting, bool blank)
        {
            CellValue cell = setting(column);
            if (cell.IsBlank) return blank;
            return cell.Kind == CellKind.Boolean ? cell.Boolean : (bool?)null;
        }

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
