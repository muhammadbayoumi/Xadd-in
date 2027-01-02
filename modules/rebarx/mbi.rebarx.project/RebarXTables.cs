using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text;
using mbi.platform.editing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// RebarX's ten input tables, as the platform creates and reads them (plan #310, part R1; the seventh, the pile caps,
    /// the owner's «جدول Pile caps (مُوصى به)», #788 issuecomment-7836615841; the last three, the parties, the revisions
    /// and the references the drawing sheet's blocks print, #1106 -7891703007, #1264). The owner chose them on the
    /// input tables' page, 2026-12-10, and the record quotes the four answers word for word (#310 issuecomment-7584260191):
    /// - each table and its key, the zone tables keyed by Type and From (answer 4);
    /// - headers in words with no unit, the units in the sheet's description line (answer 2);
    /// - the six options as a list of words, a blank option cell taking the recommended choice (answer 3);
    /// - creation writing the Settings row alone, its laps blank (answer 1).
    /// R1b moves them to the concept page's input levels (#310, "Amended 2026-12-15 by the concept page"): the project
    /// table is Settings (#310 issuecomment-7761283160) and holds the cover a type takes unless it gives its own; a
    /// type's Cover and Pile count may be left blank, the count then counted from Piles; and a zone's From and To are
    /// derived, so the zone tables hold its Length alone (#310 issuecomment-7747486697, -7747731959; the concept page,
    /// #508 issuecomment-7748971714). They are keyed by Type and No., the zone's typed number from the top of the cage,
    /// which also orders the zones: the platform's fingerprint sorts a table's rows (design 3.6.6), so the rows' order in
    /// the table must change nothing.
    /// The header words, the description lines, and the colours, fonts and print setup are the page's, which the design
    /// study settles before publishing (#310, answer 4). The number formats are set when a table is created, as the page
    /// draws them (design 4.2.7, step 2): the design sets them once, at creation (4.2.3), so a table created without them
    /// would keep none.
    ///
    /// Each table is the core's table of the same name, and each column carries the core's name of it
    /// (<see cref="PileTables"/>), so a core issue finds its cell (<see cref="PileInput.Find"/>).
    /// </summary>
    public static class RebarXTables
    {
        /// <summary>
        /// The unit of the tables' lengths and dimensions, and of the core's: the window shows it after a header's words, and a
        /// zone's results take it for their lengths (#1377 task 3).
        /// </summary>
        internal const string Millimetres = "mm";

        private const string BarDiameters = "d";
        private const string Metres = "m";

        /// <summary>
        /// The column a zone table numbers its type's zones in, from the top of the cage: with Type, the zone's key, and
        /// the zones' order. A name of the reading's own, which the core never reads.
        /// </summary>
        public const string Zone = "Zone";

        /// <summary>
        /// The column a zone table holds each zone's length in, mm: the reading turns the lengths into the core's
        /// <see cref="PileTables.From"/> and <see cref="PileTables.To"/>. A name of the reading's own, which the core never reads.
        /// </summary>
        public const string Length = "Length";

        /// <summary>The Settings column the drawing sheets take the project's name from (#755).</summary>
        public const string ProjectName = PileTables.ProjectName;

        /// <summary>The Settings column the title block takes who drew the sheet from (#755). A name of the reading's own.</summary>
        public const string DrawnBy = "DrawnBy";

        /// <summary>
        /// The Settings column the title block takes who checked the sheet from, its REVIEW (#755, #1106 -7891703007). A name
        /// of the reading's own.
        /// </summary>
        public const string CheckedBy = "CheckedBy";

        /// <summary>The Settings column the title block takes who approved the sheet from (#755). A name of the reading's own.</summary>
        public const string ApprovedBy = "ApprovedBy";

        /// <summary>
        /// The Settings column the project's notes are typed in, one note per line (#681, <see cref="ProjectNotes.Lines"/>).
        /// A name of the reading's own.
        /// </summary>
        public const string Notes = "ProjectNotes";

        /// <summary>
        /// The Settings column that chooses the title block's legal owner (ISO 7200:2004, 5.1.2; #1557, the owner's answer D,
        /// -7971087046): one of the parties' roles, the contractor when blank.
        /// </summary>
        internal const string LegalOwner = "LegalOwner";

        internal const string CageSectionsNote = "Draw a section in every cage, or one for all cages with the same steel.";
        internal const string LapSectionsNote = "Add a section at laps with short spacing or a changed bar count, or at every lap. None by default.";

        /// <summary>The rules the project turns off for reports.</summary>
        internal const string WarningChoices = "WarningChoices";

        /// <summary>Generated notes the project omits from drawing sheets.</summary>
        internal const string NoteChoices = "NoteChoices";

        internal const string PdfFiles = "PdfFiles";
        private enum PdfLayout { Joined, Separate }

        internal static bool SeparatePdfs(PileInput input) =>
            ChoiceNumber(PileTables.Settings, PdfFiles, CellValue.FromText(input.SettingText(PdfFiles))) == (int)PdfLayout.Separate;

        internal const string CadDrawings = "CadDrawings";
        private enum CadLayout { Type, Project }

        /// <summary>Whether one CAD drawing holds the whole project. A blank means one for each pile type.</summary>
        internal static bool OneDrawing(PileInput input) =>
            ChoiceNumber(PileTables.Settings, CadDrawings, CellValue.FromText(input.SettingText(CadDrawings))) == (int)CadLayout.Project;

        internal const string CadFrame = "CadFrame";
        private enum FramePlace { Apart, Inside }

        /// <summary>Whether each DWG holds its frame. A blank means a frame file that the drawings read.</summary>
        internal static bool CompleteDrawings(PileInput input) =>
            ChoiceNumber(PileTables.Settings, CadFrame, CellValue.FromText(input.SettingText(CadFrame))) == (int)FramePlace.Inside;

        /// <summary>The fixed part of the drawing number.</summary>
        public const string DrawingNumberPrefix = "DrawingNumberPrefix";

        /// <summary>The document type in the title block.</summary>
        public const string DocumentType = "DocumentType";

        /// <summary>The title words before the pile type's mark.</summary>
        public const string DrawingTitle = "DrawingTitle";

        /// <summary>The scale printed in the title block.</summary>
        public const string Scale = "Scale";

        /// <summary>
        /// The Settings column the project's bar sizes are typed in, a list separated by commas (#1301, part a): each entry
        /// checked by <see cref="CheckBarSizes"/> against the core's range (<see cref="PileTables.MinBar"/> to
        /// <see cref="PileTables.MaxBar"/>), and read by <see cref="PileInput.BarSizes"/>. A name of the reading's own.
        /// </summary>
        public const string BarSizes = "BarSizes";

        /// <summary>
        /// The bar sizes a new project's <see cref="BarSizes"/> cell starts with, mm: BS 4449's preferred sizes (#1301). The
        /// list a blank cell takes, and a workbook made before the column (<see cref="PileInput.BarSizes"/>).
        /// </summary>
        public const string DefaultBarSizes = "8, 10, 12, 16, 20, 25, 32, 40";

        /// <summary>
        /// The one switch over #1132's inputs that no output reads yet (the owner's answer of 2026-12-23, «Developer build first
        /// (Recommended)», #1132 -7983077358): a Developer build shows them, and a release leaves their columns out of the
        /// tables, the window and the reading. The first output that reads them removes the switch and <see cref="Unread"/>.
        /// Steel grade and Concrete grade are not under it: the blank laps read both (#1132 -7987883567). The build decides it;
        /// <see cref="UnreadInputsSwitch"/> set before RebarX is first used decides in its place, for the tests of both sides.
        /// </summary>
        internal static readonly bool ShowsUnreadInputs =
            AppContext.TryGetSwitch(UnreadInputsSwitch, out bool shows) ? shows : ShowsUnreadInputsByBuild;

        /// <summary>The AppContext switch that stands in for the build's answer (<see cref="ShowsUnreadInputs"/>).</summary>
        internal const string UnreadInputsSwitch = "mbi.rebarx.UnreadInputs";

        /// <summary>What the build itself says: a Developer (Debug) build shows the unread inputs, a release does not.</summary>
#if DEBUG
        internal const bool ShowsUnreadInputsByBuild = true;
#else
        internal const bool ShowsUnreadInputsByBuild = false;
#endif

        // The inputs under the switch, by table: sixteen of #1132's eighteen.
        private static readonly Dictionary<string, HashSet<string>> Unread = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal)
        {
            [PileTables.Settings] = new HashSet<string>(StringComparer.Ordinal)
            {
                PileTables.CslTubeDiameter, PileTables.CslAboveCutOff, PileTables.SpacerFewest, PileTables.SpacerSpacing,
                PileTables.OverCasting, PileTables.PositionTolerance, PileTables.VerticalityTolerance, PileTables.Slump,
                PileTables.ConcreteMethod, PileTables.ConcreteTests, PileTables.TestPileTitle, PileTables.SettingOutPiles,
                PileTables.CoordinateGrid,
            },
            [PileTables.Types] = new HashSet<string>(StringComparer.Ordinal) { PileTables.CslTubes, PileTables.TestPile },
            [PileTables.Piles] = new HashSet<string>(StringComparer.Ordinal) { PileTables.Platform },
        };

        /// <summary>
        /// Whether this build leaves the column out (<see cref="ShowsUnreadInputs"/>). Such a column has no header here
        /// (<see cref="HeaderOf"/> throws), so whatever names one asks this first; the reading takes it as blank.
        /// </summary>
        internal static bool IsLeftOut(string table, string column)
        {
            HashSet<string> unread;
            return !ShowsUnreadInputs && table != null && column != null && Unread.TryGetValue(table, out unread) && unread.Contains(column);
        }

        /// <summary>
        /// The number formats the input tables' page draws (<c>shown</c> in its template.html): a pile's coordinates in
        /// metres to three decimals, its levels to two. They have no separator between the
        /// thousands. Every other number column has one (<see cref="TableSheetDraft.GroupedFormat"/>, #1395).
        /// </summary>
        private const string Coordinate = "0.000";
        private const string Level = "0.00";

        /// <summary>
        /// Each column's header and unit by the core's name of it, one entry per name a table holds, as the input tables' page has them
        /// (its <c>COLUMNS</c>, in docs/rebarx/pages/2026-12-10-input-tables-drawn/build.py). A name two tables share, such
        /// as Type or Bar, has one header, and a description line takes the header of each column it names from here, so a
        /// header the design study renames changes everywhere at once. An option's header is its name in words
        /// (<see cref="Option{T}"/>).
        /// </summary>
        private static readonly Dictionary<string, (string Header, string Unit)> Named =
            new Dictionary<string, (string Header, string Unit)>(StringComparer.Ordinal)
            {
                [PileTables.StockLength] = ("Stock length", Millimetres),
                [PileTables.LapLongitudinal] = ("Longitudinal lap", BarDiameters),
                [PileTables.LapSpiral] = ("Spiral lap", BarDiameters),
                [PileTables.LapRing] = ("Ring lap", BarDiameters),
                [PileTables.Projection] = ("Bar projection", BarDiameters),
                [PileTables.MinClearSpacing] = ("Minimum clear spacing", Millimetres),
                [PileTables.MaxAggregateSize] = ("Maximum aggregate size", Millimetres),
                [PileTables.SpiralIntoCap] = ("Spiral into the pile cap", null),
                [PileTables.TransverseBelowHead] = ("Spiral and rings 75 mm from head", null),
                [PileTables.SpiralIntoCapLength] = ("Spiral height in the pile cap", Millimetres),
                [PileTables.Type] = ("Type", null),
                [PileTables.Diameter] = ("Diameter", Millimetres),
                [PileTables.Cover] = ("Cover", Millimetres),
                [PileTables.BottomCover] = ("Bottom cover", Millimetres),
                [PileTables.CageLength] = ("Cage length", Millimetres),
                [PileTables.PileCount] = ("Pile count", null),
                [Zone] = ("No.", null),
                [Length] = ("Length", Millimetres),
                [PileTables.Count] = ("Count", null),
                [PileTables.Bar] = ("Bar", Millimetres),
                [PileTables.BarsPerBundle] = ("Bars per bundle", null),
                [PileTables.RaiseLapBy] = ("Raise lap by", Millimetres),
                [PileTables.Pitch] = ("Pitch", Millimetres),
                [PileTables.Spacing] = ("Spacing", Millimetres),
                [PileTables.Pile] = ("Pile", null),
                [PileTables.X] = ("Easting", Metres),
                [PileTables.Y] = ("Northing", Metres),
                [PileTables.CutOff] = ("Cut-off", Metres),
                [PileTables.Toe] = ("Toe", Metres),
                [PileTables.Embedment] = ("Embedment", Millimetres),
                [PileTables.BarsPastZoneChangeLength] = ("Length past zone change", Millimetres),
                // The box beside the code (#1556, the owner's «check box يعمل round طبقا للكود», -7964274316).
                [PileTables.RoundAsCode] = ("Round as the code says", null),
                [PileTables.Cap] = ("Cap", null),
                [PileTables.Thickness] = ("Thickness", Millimetres),
                [ProjectName] = ("Project", null),
                [DrawnBy] = ("Drawn by", null),
                [CheckedBy] = ("Checked by", null),
                [ApprovedBy] = ("Approved by", null),
                [Notes] = ("Project notes", null),
                [BarSizes] = ("Bar sizes", Millimetres),
                [PileTables.Name] = ("Name", null),
                [PileTables.ArabicName] = ("Arabic name", null),
                [PileTables.Address] = ("Address", null),
                [PileTables.Rev] = ("Rev", null),
                [PileTables.Date] = ("Date", null),
                [PileTables.Description] = ("Description", null),
                [PileTables.By] = ("By", null),
                [PileTables.Checked] = ("Checked", null),
                [PileTables.Approved] = ("Approved", null),
                [PileTables.Document] = ("Document no.", null),
                // #1132's inputs, in the words the owner confirmed («As drawn (Recommended)», -7983077358).
                [PileTables.CslTubeDiameter] = ("CSL tube diameter", Millimetres),
                [PileTables.CslAboveCutOff] = ("CSL tube projection", Millimetres),
                [PileTables.SpacerFewest] = ("Minimum spacers per level", null),
                [PileTables.SpacerSpacing] = ("Maximum spacer level spacing", Millimetres),
                [PileTables.MaxLiftedCageLength] = ("Maximum lifted cage length", Millimetres),
                [PileTables.OverCasting] = ("Over-casting", Millimetres),
                [PileTables.PositionTolerance] = ("Position tolerance", Millimetres),
                [PileTables.VerticalityTolerance] = ("Verticality tolerance", OneIn),
                [PileTables.ConcreteGrade] = ("Concrete grade", null),
                [PileTables.Slump] = ("Slump", null),
                [PileTables.ConcreteMethod] = ("Piling method", null),
                [PileTables.ConcreteTests] = ("Pile tests", null),
                [PileTables.SteelGrade] = ("Steel grade", null),
                [PileTables.CslTubes] = ("CSL tube count", null),
                [PileTables.Platform] = ("Platform", Metres),
            };

        /// <summary>The verticality tolerance's unit: the N of 1:N.</summary>
        private const string OneIn = "1:N";

        private static string Whole(double value) => value.ToString("0", CultureInfo.InvariantCulture);

        /// <summary>Each unit in the description line's units sentence (the input tables' page).</summary>
        private static readonly Dictionary<string, string> UnitWords = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Millimetres] = "millimetres",
            [BarDiameters] = "laps in bar diameters (d), bar projection in d or mm",
            [Metres] = "metres",
            [OneIn] = "1:N for the verticality tolerance, typed as N: " + Whole(PilePreferences.DefaultVerticalityTolerance)
                      + " for 1:" + Whole(PilePreferences.DefaultVerticalityTolerance),
        };

        private static readonly Dictionary<string, Table> ByName = new Dictionary<string, Table>(StringComparer.Ordinal);

        // The legal owner's column (LegalOwner), its choices the words the parties' Role cell offers. After every older
        // column of Settings, so each keeps its place. A word that is none of them is a Warning, and the sheets print no legal owner.
        private static readonly Column LegalOwnerColumn = Option<PartyRole>(LegalOwner, PartyRoleName, warnOnInvalidChoice: true);

        static RebarXTables()
        {
            Settings = Add(PileTables.Settings, "The project's values, one row. A pile type takes its " + Header(PileTables.Cover)
                                                      + " and " + Header(PileTables.BottomCover) + " unless it gives its own; a blank "
                                                      + Header(PileTables.BottomCover) + " is " + PilePreferences.DefaultBottomCover.ToString(CultureInfo.InvariantCulture)
                                                      + " mm, the side cover's default. The longitudinal bars that reach the cut-off run "
                                                      + Header(PileTables.Projection) + " above it, into the pile cap. Blank uses ACI 318-25 tension development length. Enter 0 for none. Every pile's head enters its cap by the "
                                                      + Header(PileTables.Embedment) + "; a blank one by none. The drawing sheets' title block prints "
                                                      + Header(ProjectName) + ", " + Words(LegalOwner) + ", " + Header(DrawnBy) + ", " + Header(CheckedBy) + " and "
                                                      + Header(ApprovedBy) + ". Set Drawing number prefix, Document type, Drawing title and Scale here. "
                                                      + "Each line of " + Header(Notes) + " prints as one note under the sheet's own notes."
                                                      + " " + Header(PileTables.MaxLiftedCageLength) + " is the longest cage the crane lifts; a blank one takes the "
                                                      + Header(PileTables.StockLength) + "."
                                                      + " Cage sections. " + CageSectionsNote + " Lap sections. " + LapSectionsNote
                                                      + (!ShowsUnreadInputs ? string.Empty :
                                                         " The CSL tubes run " + Header(PileTables.CslAboveCutOff) + " above the cut-off, and the concrete is cast "
                                                         + Header(PileTables.OverCasting) + " above it. A blank " + Header(PileTables.CslTubeDiameter) + ", "
                                                         + Header(PileTables.CslAboveCutOff) + ", " + Header(PileTables.SpacerFewest) + ", "
                                                         + Header(PileTables.SpacerSpacing) + ", " + Header(PileTables.OverCasting) + ", "
                                                         + Header(PileTables.PositionTolerance) + " or " + Header(PileTables.VerticalityTolerance)
                                                         + " takes the value a new project starts with."),
                           new Column[]
            {
                Number(PileTables.StockLength, CellValue.FromNumber(PilePreferences.DefaultStockLength)),
                // A blank lap takes the code's (#1368, the owner's ruling of 2026-12-21; LapGrades.LapInBars), so the
                // laps are optional, as the projection and the embedment are: a blank one is no finding.
                Number(PileTables.LapLongitudinal, required: false),
                Number(PileTables.LapSpiral, required: false),
                Number(PileTables.LapRing, required: false),
                Number(PileTables.MinClearSpacing, CellValue.FromNumber(PilePreferences.DefaultMinClearSpacing)),
                Number(PileTables.Cover, CellValue.FromNumber(PilePreferences.DefaultCover), required: false),
                // One column in place of two, the lap's bar and its position (#1558, the owner's answer of 2026-12-23).
                Option<BarPastSizeChange>(PileTables.BarPastSizeChange),
                Option<AddedBarsStart>(PileTables.AddedBarsStart),
                Option<LapClearSpacing>(PileTables.LapClearSpacing),
                Option<RingDistribution>(PileTables.RingDistribution),
                Option<SpiralEndTurns>(PileTables.SpiralEndTurns),
                // Ticked in a new project (#1556, the owner's «مُعلَّمة (مُوصى به)», -7964322326): the core's one decider, which a
                // blank box reads as too (PileInput).
                Flag(PileTables.RoundAsCode, PilePreferences.DefaultRoundAsCode),
                Option<BarShapeReference>(PileTables.BarShapeReference, BarShapes.Name),
                Option<KeyPlanPiles>(PileTables.KeyPlanPiles),
                // A new project starts with 40 bar diameters, the example the owner approved (#788 item 3, «اوافق على الموصى»
                // on #660 issuecomment-7834487602); the engineer types the project's own, or clears it.
                new Column(PileTables.Projection,
                    new ColumnSpec(Header(PileTables.Projection), ColumnType.Number, required: false, unit: BarDiameters,
                        nonNumericWarning: "Enter a number only for Bar projection. Choose d or mm in Bar projection unit. Text stored in the worksheet gives no projection (0 mm)."),
                    CellValue.FromNumber(PilePreferences.DefaultProjection)),
                // A new project starts with 100 mm, the owner's answer after the CRSI pile caps guide (#1635 -7967481323).
                Number(PileTables.Embedment, CellValue.FromNumber(PilePreferences.DefaultEmbedment), required: false),
                // The drawing sheet's values (#755, #681), typed once for the project, all blank to start; the rest of the sheet's
                // values are #1106's (its blocks, -7891703007).
                Text(ProjectName, longText: true),
                Text(DrawnBy),
                Text(CheckedBy),
                Text(ApprovedBy),
                Text(Notes, longText: true, lines: true),
                // The project's bar sizes (#1301, part a): a list separated by commas, which starts with BS 4449's preferred
                // sizes, each entry checked by V-01 (CheckBarSizes). Appended last, so every column before it keeps its place.
                Text(BarSizes, CellValue.FromText(DefaultBarSizes), CheckBarSizes),
                // The clear cover from the cage's bottom to the toe (#1304, the owner's «تفصيلة + مدخل خاص للغطاء»), which P-05
                // adds to the cage; a new project starts with 75 mm (PilePreferences.DefaultBottomCover). Appended last, so every
                // column before it keeps its place.
                Number(PileTables.BottomCover, CellValue.FromNumber(PilePreferences.DefaultBottomCover), required: false),
                // How far the longitudinal bars that stop, where a zone has fewer bars than the one above, run past it (#1500,
                // the owner's «A · عند حد الـ zone (موصى به)» on #1494, -7954944071): None to start, the design drawing's zone
                // end; the length is read only when Typed length is chosen. Appended last, so every column before them keeps
                // its place.
                Option<BarsPastZoneChange>(PileTables.BarsPastZoneChange),
                Number(PileTables.BarsPastZoneChangeLength, required: false),
                // How far apart the laps of a bundle's bars are (#1501), in the words of the owner's decision (#1494
                // -7955087371). Appended last, so every column before it keeps its place.
                Option<BundleLapStagger>(PileTables.BundleLapStagger, StaggerName, header: "Stagger of the laps in a bundle"),
                // #1132's inputs, in the core's order, appended last, so every column before them keeps its place. A number
                // starts with the core's default, which a blank one takes too; the switch leaves all but the grades out of a
                // release (ShowsUnreadInputs).
                Number(PileTables.CslTubeDiameter, CellValue.FromNumber(CslTubes.DefaultTubeDiameter), required: false),
                Number(PileTables.CslAboveCutOff, CellValue.FromNumber(CslTubes.DefaultAboveCutOff), required: false),
                Number(PileTables.SpacerFewest, CellValue.FromNumber(Spacers.DefaultFewestPerLevel), required: false),
                Number(PileTables.SpacerSpacing, CellValue.FromNumber(Spacers.DefaultLevelSpacing), required: false),
                Number(PileTables.OverCasting, CellValue.FromNumber(PileLevels.DefaultOverCasting), required: false),
                Number(PileTables.PositionTolerance, CellValue.FromNumber(PilePreferences.DefaultPositionTolerance), required: false),
                Number(PileTables.VerticalityTolerance, CellValue.FromNumber(PilePreferences.DefaultVerticalityTolerance), required: false),
                Text(PileTables.ConcreteGrade),
                Text(PileTables.Slump),
                Text(PileTables.ConcreteMethod),
                Text(PileTables.ConcreteTests, longText: true),
                Text(PileTables.SteelGrade, CellValue.FromText(PilePreferences.DefaultSteelGrade)),
                Option<TestPileTitle>(PileTables.TestPileTitle, TestPileTitleName),
                Option<SettingOutPiles>(PileTables.SettingOutPiles, header: "Setting-out piles"),
                Option<CoordinateGrid>(PileTables.CoordinateGrid, CoordinateGrids.Name),
                Option<ProjectionUnit>(PileTables.ProjectionUnit, u => u == ProjectionUnit.Millimetres ? Millimetres : BarDiameters,
                                       header: "Bar projection unit"),
                Number(PileTables.MaxAggregateSize, required: false),
                Option<LapSections>(PileTables.LapSections, warnOnInvalidChoice: true),
                // Keep existing workbook columns in place. A missing joint column gives the original lap (#1222, #1936).
                Number(PileTables.MaxLiftedCageLength, required: false),
                Option<SpiralAtCageJoint>(PileTables.SpiralAtCageJoint, header: "Spiral at a cage joint", warnOnInvalidChoice: true),
                Option<FullStockBars>(PileTables.FullStockBars, header: "Full stock bars", warnOnInvalidChoice: true),
                Option<DetailingReference>(PileTables.DetailingReference, DetailingReferences.Name, header: "Detailing reference", warnOnInvalidChoice: true),
                Flag(PileTables.SpiralIntoCap, false),
                Number(PileTables.SpiralIntoCapLength, required: false),
                Flag(PileTables.TransverseBelowHead, PilePreferences.DefaultTransverseBelowHead),
                LegalOwnerColumn,
                Option<ZoneLengths>(PileTables.ZoneLengths, ZoneLengthsName, header: "Zone lengths", warnOnInvalidChoice: true),
                Option<VaryingLevels>(PileTables.VaryingLevels, VaryingLevelsName, header: "Levels where cut-offs differ", warnOnInvalidChoice: true),
                Option<CageSections>(PileTables.CageSections, warnOnInvalidChoice: true),
                OptionalText(WarningChoices),
                OptionalText(DrawingNumberPrefix, keepsTyped: true),
                OptionalText(DocumentType, keepsTyped: true),
                OptionalText(DrawingTitle, keepsTyped: true),
                OptionalText(Scale, keepsTyped: true),
                OptionalText(NoteChoices),
                Option<PdfLayout>(PdfFiles, value => value == PdfLayout.Joined ? "One file" : "One file for each sheet",
                    header: "PDF files", warnOnInvalidChoice: true, quietWhenMissing: true),
                Option<CadLayout>(CadDrawings, value => value == CadLayout.Type ? "One for each pile type" : "One for the project",
                    header: "CAD drawings", warnOnInvalidChoice: true, quietWhenMissing: true),
                Option<FramePlace>(CadFrame, value => value == FramePlace.Apart ? "In its own file" : "Inside each drawing",
                    header: "CAD frame", warnOnInvalidChoice: true, quietWhenMissing: true),
            });

            PileTypes = Add(PileTables.Types, "One row for each pile type. Its " + Header(PileTables.Type) + " starts every bar mark, such as P1-04. A blank "
                                              + Header(PileTables.Cover) + " or " + Header(PileTables.BottomCover) + " takes the one in Settings; a blank " + Header(PileTables.PileCount)
                                              + " is counted from Piles."
                                              + (!ShowsUnreadInputs ? string.Empty :
                                                 " A blank " + Header(PileTables.CslTubes) + " takes one tube per " + Whole(CslTubes.MillimetresPerTube)
                                                 + " mm of the " + Header(PileTables.Diameter) + ", at least " + Whole(CslTubes.Fewest) + " and at most "
                                                 + Whole(CslTubes.Most) + "; a typed count is 0 (none) to " + Whole(PileTables.MaxCslTubes) + ". "
                                                 + Words(PileTables.TestPile) + " Yes marks a type whose piles are test piles."), new[]
            {
                Mark(PileTables.Type),
                Number(PileTables.Diameter),
                Number(PileTables.Cover, required: false),
                Number(PileTables.CageLength),
                Number(PileTables.PileCount, required: false),
                Number(PileTables.BottomCover, required: false),     // #1304, appended last
                Number(PileTables.CslTubes, required: false),        // #1132, appended last, with Test pile
                Option<TestPile>(PileTables.TestPile),
            }, PileTables.Type);

            // How many of a zone's bars stand side by side as one bundle (#1501, the owner's «A · حزم بوصلات متخالفة (موصى به)»,
            // #1494 -7955087371): blank or 1 is single bars. Appended last, so every column before it keeps its place.
            LongitudinalZones = Add(PileTables.Longitudinal, Zones("longitudinal bars") + " Its " + Header(PileTables.Count)
                                    + " is every bar, bundled or not; " + Header(PileTables.BarsPerBundle)
                                    + " is 2 or 3 where they stand side by side in bundles, and blank for single bars. "
                                    + Header(PileTables.RaiseLapBy) + " raises the lap at the end of the zone, where the bar size changes, "
                                    + "and is blank to use Settings.",
                                    ZoneColumns(Number(PileTables.Count), Number(PileTables.Bar))
                                        .Concat(new[] { Number(PileTables.BarsPerBundle, required: false),
                                                        Number(PileTables.RaiseLapBy, required: false) }).ToArray(),      // #1628
                                    PileTables.Type, Zone);

            SpiralZones = Add(PileTables.Spiral, Zones("spiral"),
                              ZoneColumns(Number(PileTables.Bar), Number(PileTables.Pitch)), PileTables.Type, Zone);

            RingZones = Add(PileTables.Rings, Zones("rings"),
                            ZoneColumns(Number(PileTables.Bar), Number(PileTables.Spacing)), PileTables.Type, Zone);

            Piles = Add(PileTables.Piles, "One row for each pile. Each row is one pile of its type: a type with rows here is counted from them, and one with none takes its "
                                          + Header(PileTables.PileCount) + "."
                                          + (!ShowsUnreadInputs ? string.Empty :
                                             " Its " + Header(PileTables.Platform) + " is the working platform's level; a blank one, none.")
                                          + " Its " + Words(PileTables.OnKeyPlan)
                                          + " is Yes for each pile the key plan shows when Settings' " + Words(PileTables.KeyPlanPiles)
                                          + " is " + Words(nameof(KeyPlanPiles.ChosenPiles)) + ". Its " + Header(PileTables.Cap)
                                          + " names the pile cap it stands under, one of RebarX " + Words(PileTables.Caps) + "'; a blank one, none.", new[]
            {
                Mark(PileTables.Pile),
                Mark(PileTables.Type),
                Number(PileTables.X, required: false, format: Coordinate),
                Number(PileTables.Y, required: false, format: Coordinate),
                Number(PileTables.CutOff, required: false, format: Level),
                Number(PileTables.Toe, required: false, format: Level),
                // With the levels, as concept v26 keeps them (the coordinator's ruling, #1132 -7969869990).
                Number(PileTables.Platform, required: false, format: Level),
                Option<OnKeyPlan>(PileTables.OnKeyPlan),
                Mark(PileTables.Cap, required: false),
            }, PileTables.Pile);

            PileCaps = Add(PileTables.Caps, "One row for each pile cap: its " + Header(PileTables.Cap) + ", which Piles names, and its "
                                            + Header(PileTables.Thickness) + ", typed once for every pile under it.", new[]
            {
                Mark(PileTables.Cap),
                Number(PileTables.Thickness),
            }, PileTables.Cap);

            // The sheet's blocks' tables (#1106 -7891703007, #1264), which creation leaves empty. The parties' logos are no
            // column: the sheet reads them from a Logos folder beside the workbook, one image per role (#1106, 2026-12-21).
            Parties = Add(PileTables.Parties, "One row for each party the drawing sheet prints a block for, by its " + Words(PileTables.Role)
                                              + ". Its block prints its " + Header(PileTables.Name) + ", its " + Header(PileTables.ArabicName)
                                              + " and its " + Header(PileTables.Address) + "; a blank " + Header(PileTables.ArabicName)
                                              + " or " + Header(PileTables.Address) + " prints nothing.", new[]
            {
                Option<PartyRole>(PileTables.Role, PartyRoleName, required: true),
                Mark(PileTables.Name),
                Text(PileTables.ArabicName),
                Text(PileTables.Address),
            }, PileTables.Role);

            Revisions = Add(PileTables.Revisions, "One row for each revision of the drawing sheets. The sheet's revisions block prints its "
                                                  + Header(PileTables.Rev) + ", " + Header(PileTables.Date) + ", " + Header(PileTables.Description)
                                                  + ", " + Header(PileTables.By) + ", " + Header(PileTables.Checked) + " and "
                                                  + Header(PileTables.Approved) + ", the oldest " + Header(PileTables.Rev) + " first. A "
                                                  + Header(PileTables.Date) + " is an Excel date, printed as 2025-12-09, or text, printed as typed.", new[]
            {
                Mark(PileTables.Rev),
                // A text column, so the cell takes an Excel date (a number) or text; the reading prints either (PileInput).
                Text(PileTables.Date),
                Mark(PileTables.Description),
                Text(PileTables.By),
                Text(PileTables.Checked),
                Text(PileTables.Approved),
            }, PileTables.Rev);

            References = Add(PileTables.References, "One row for each drawing or document the sheet refers to. The sheet's references block prints its "
                                                    + Header(PileTables.Type) + ", such as GENERAL ARRANGEMENT, and its " + Header(PileTables.Document)
                                                    + ", in the order of the " + Header(PileTables.Document) + ".", new[]
            {
                Mark(PileTables.Type),
                Mark(PileTables.Document),
            }, PileTables.Document);

            All = new ReadOnlyCollection<TableSchema>(new[]
            {
                Settings, PileTypes, LongitudinalZones, SpiralZones, RingZones, Piles, PileCaps, Parties, Revisions, References,
            });
            BbsTables = new ReadOnlyCollection<TableSchema>(All.Take(7).ToArray());
        }

        /// <summary>The project's values and options, one row with no key: <c>RebarX_Settings</c>.</summary>
        public static TableSchema Settings { get; }

        /// <summary>The pile types, keyed by Type: <c>RebarX_PileTypes</c>.</summary>
        public static TableSchema PileTypes { get; }

        /// <summary>The longitudinal zones, keyed by Type and No.: <c>RebarX_LongitudinalZones</c>.</summary>
        public static TableSchema LongitudinalZones { get; }

        /// <summary>The spiral zones, keyed by Type and No.: <c>RebarX_SpiralZones</c>.</summary>
        public static TableSchema SpiralZones { get; }

        /// <summary>The ring zones, keyed by Type and No.: <c>RebarX_RingZones</c>.</summary>
        public static TableSchema RingZones { get; }

        /// <summary>The piles, keyed by Pile: <c>RebarX_Piles</c>.</summary>
        public static TableSchema Piles { get; }

        /// <summary>The pile caps, keyed by Cap: <c>RebarX_PileCaps</c> (#788).</summary>
        public static TableSchema PileCaps { get; }

        /// <summary>The parties the drawing sheet prints a block for, keyed by Role: <c>RebarX_Parties</c> (#1264).</summary>
        public static TableSchema Parties { get; }

        /// <summary>The drawing sheets' revisions, keyed by Rev: <c>RebarX_Revisions</c> (#1264).</summary>
        public static TableSchema Revisions { get; }

        /// <summary>The drawings and documents the sheet refers to, keyed by Document no.: <c>RebarX_References</c> (#1264).</summary>
        public static TableSchema References { get; }

        /// <summary>The ten, in the order they are created: the piles' seven, then the sheet's blocks' three.</summary>
        public static IReadOnlyList<TableSchema> All { get; }

        /// <summary>
        /// The piles' seven, the tables the BBS reads: Calculate checks, reads and fingerprints these alone, so a sheet's
        /// block table, which the calculation never reads, neither stops it nor marks its inputs changed (#1321's gate, the
        /// task owner's ruling).
        /// </summary>
        public static IReadOnlyList<TableSchema> BbsTables { get; }

        /// <summary>The table the core names so, such as <see cref="PileTables.Types"/>, or <c>null</c> when there is none.</summary>
        public static TableSchema Find(string table)
        {
            Table found;
            return table != null && ByName.TryGetValue(table, out found) ? found.Schema : null;
        }

        /// <summary>The core's names of a table's columns, in the table's order. A table the core does not name throws <see cref="KeyNotFoundException"/>.</summary>
        public static IReadOnlyList<string> CoreColumns(string table) => Get(table).CoreColumns;

        /// <summary>
        /// The header of the column the core names <paramref name="column"/> in the table it names <paramref name="table"/>,
        /// such as "Cage length" for <see cref="PileTables.CageLength"/> in <see cref="PileTables.Types"/>. A name the table
        /// does not hold is the caller's mistake, and throws <see cref="KeyNotFoundException"/>.
        /// </summary>
        public static string HeaderOf(string table, string column) => Spec(table, column).Header;

        /// <summary>
        /// The Settings row creation writes, by header: the stock length, the bars' projection into the pile cap, the piles'
        /// embedment in it, the minimum clear spacing, the cover and #1132's numbers at the core's defaults, the steel grade at B500B, each option at its choice numbered 0, the three laps blank, which the engineer types by
        /// the project's code (the owner's answer 1 on the input tables' page), and the bar sizes as <see cref="DefaultBarSizes"/>
        /// lists them. No other table gets a row.
        /// </summary>
        public static IReadOnlyDictionary<string, CellValue> StartingSettingsRow()
        {
            Table settings = ByName[PileTables.Settings];
            return new ReadOnlyDictionary<string, CellValue>(settings.Columns.ToDictionary(c => c.Spec.Header, c => c.Start));
        }

        /// <summary>
        /// Each option of a table by its header, with the choice a blank cell takes: the one numbered 0, as the reading gives
        /// it the core (<see cref="PileInput"/>, #278 item 11), and as creation writes it. A TRUE or FALSE column is an option
        /// too, its blank taking what creation writes (#1556).
        /// </summary>
        internal static IReadOnlyList<KeyValuePair<string, CellValue>> BlankChoices(string table) =>
            Get(table).Columns.Where(c => c.Choices != null || c.Spec.Type == ColumnType.Boolean)
                      .Select(c => new KeyValuePair<string, CellValue>(c.Spec.Header, c.Start)).ToList();

        /// <summary>The core's number of the choice an option cell holds, or null when the cell holds none of its choices.</summary>
        internal static int? ChoiceNumber(string table, string column, CellValue cell)
        {
            Column option = Get(table).Find(column);
            string choice = option.Spec.FindChoice(cell);
            return choice == null ? (int?)null : option.Choices[choice];
        }

        /// <summary>
        /// The words of an option's choice by the core's number of it, the other way round from <see cref="ChoiceNumber"/>: TRUE
        /// or FALSE for a TRUE or FALSE column. Null for a number that is no choice, and for a column that is no option.
        /// </summary>
        internal static string ChoiceText(string table, string column, double number)
        {
            Column option = Get(table).Find(column);
            if (option.Spec.Type == ColumnType.Boolean) return number == 1 ? "TRUE" : number == 0 ? "FALSE" : null;
            return option.Choices?.Where(c => c.Value == number).Select(c => c.Key).FirstOrDefault();
        }

        /// <summary>Whether a column of a table is an option, a TRUE or FALSE column included.</summary>
        internal static bool IsOption(string table, string column)
        {
            Column found = Get(table).Find(column);
            return found.Choices != null || found.Spec.Type == ColumnType.Boolean;
        }

        /// <summary>The legal owner's column (<see cref="LegalOwner"/>) in Settings.</summary>
        internal static ColumnSpec LegalOwnerSpec => LegalOwnerColumn.Spec;

        /// <summary>What a new project's legal owner cell starts with: the contractor (#1557).</summary>
        internal static CellValue LegalOwnerStart => LegalOwnerColumn.Start;

        /// <summary>The role a legal owner cell chooses; null when the cell holds none of the six.</summary>
        internal static PartyRole? LegalOwnerChoice(CellValue cell)
        {
            string choice = LegalOwnerColumn.Spec.FindChoice(cell);
            return choice == null ? (PartyRole?)null : (PartyRole)LegalOwnerColumn.Choices[choice];
        }

        /// <summary>The column the core names so in a table the core names so; either one missing throws <see cref="KeyNotFoundException"/>.</summary>
        internal static ColumnSpec Spec(string table, string column) => Get(table).Find(column).Spec;

        /// <summary>A core name in words: its first letter as it is, each later capital starting a word in lower case. "OneAndAHalf" reads "One and a half".</summary>
        internal static string Words(string name)
        {
            var words = new StringBuilder(name.Length + 8);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (i > 0 && char.IsUpper(c)) words.Append(' ').Append(char.ToLowerInvariant(c));
                else words.Append(c);
            }
            return words.ToString();
        }

        private static Table Get(string table)
        {
            Table found;
            if (table == null || !ByName.TryGetValue(table, out found)) throw new KeyNotFoundException("RebarX has no table '" + table + "'.");
            return found;
        }

        private static TableSchema Add(string name, string lead, IReadOnlyList<Column> all, params string[] keys)
        {
            IReadOnlyList<Column> columns = all.Where(c => !IsLeftOut(name, c.Core)).ToArray();
            // The units sentence names each unit once, in the order the columns first use it.
            string[] units = columns.Select(c => c.Spec.Unit).Where(u => u != null).Distinct().Select(u => UnitWords[u]).ToArray();
            string description = units.Length == 0 ? lead : lead + " Units: " + string.Join("; ", units) + ".";

            // A sheet's name: the product's, then the table's in words, as StationX's sheets are named (design 4.2.2).
            string sheet = "RebarX " + Words(name);
            var schema = new TableSchema(name, "RebarX_" + name, keys.Select(k => columns.Single(c => c.Core == k).Spec.Header).ToArray(),
                                         columns.Select(c => c.Spec).ToArray(), new TableSheetLayout(sheet, sheet, description));
            ByName.Add(name, new Table(schema, columns));
            return schema;
        }

        private static string Zones(string bars)
            => "Each zone of a type's " + bars + ", numbered from the top of the cage by its " + Header(Zone) + ". It runs its "
               + Header(Length) + " down from where the zone above it ended, the first from the top.";

        private static Column[] ZoneColumns(Column first, Column second)
        {
            return new[]
            {
                Mark(PileTables.Type),
                // No. names a zone and is no quantity, so it stands on the left, as concept v26 has it (#1694).
                new Column(Zone, new ColumnSpec(Header(Zone), ColumnType.Number, required: true, Named[Zone].Unit, side: ColumnSide.Left)),
                Number(Length), first, second,
            };
        }

        /// <summary>The header of the column the core names so, in every table that holds it (<see cref="Named"/>).</summary>
        private static string Header(string core) => Named[core].Header;

        // A name, such as a pile's, which the sheet keeps as typed: Excel's General reads 1-01 as a date and 007 as 7 (#1768).
        private static Column Mark(string core, bool required = true)
            => new Column(core, new ColumnSpec(Header(core), ColumnType.Text, required, keepsTyped: true));

        // Older workbooks lack these fields. Preserve leading zeroes and scales such as 1:50 in Excel.
        private static Column OptionalText(string name, bool keepsTyped = false)
            => new Column(name, new ColumnSpec(Words(name), ColumnType.Text, required: false, keepsTyped: keepsTyped, quietWhenMissing: true));

        private static Column Number(string core, CellValue start = default(CellValue), bool required = true, string format = null)
            => new Column(core, new ColumnSpec(Header(core), ColumnType.Number, required, Named[core].Unit, numberFormat: format), start);

        /// <summary>
        /// An optional text column, which creation writes <paramref name="start"/> in (blank by default), with its unit, and the
        /// module's own check (<paramref name="check"/>) when it has one.
        /// </summary>
        private static Column Text(string core, CellValue start = default(CellValue), Func<CellValue, ValueProblem> check = null,
                                   bool longText = false, bool lines = false)
            => new Column(core, new ColumnSpec(Header(core), ColumnType.Text, required: false, Named[core].Unit, check: check, longText: longText, lines: lines), start);

        /// <summary>
        /// V-01 on a Bar sizes cell (<see cref="BarSizes"/>), the column's own check, which the platform runs on a cell that
        /// is not blank (#1301, part a). An entry is a bar size when it is digits alone (U+0030 to U+0039, at least one, nothing
        /// else: no sign, no point and no space inside) and, read as a whole number, is from <see cref="PileTables.MinBar"/> to
        /// <see cref="PileTables.MaxBar"/>, both included; a number cell holds one size, when it is a whole number in that range;
        /// an empty entry (two commas with nothing between, or a comma first or last) is refused. The first entry refused gives
        /// the problem, naming it as typed and trimmed; a cell with none refused gives <c>null</c>. The words are the owner's to
        /// approve (#1301 Q4).
        /// </summary>
        /// <param name="cell">
        /// The cell. A blank one gives <c>null</c>, since it takes the default list (<see cref="PileInput.BarSizes"/>), and so does
        /// one that holds an error, which the platform reports in its own words.
        /// </param>
        internal static ValueProblem CheckBarSizes(CellValue cell)
        {
            if (cell.IsBlank || cell.Kind == CellKind.Error) return null;
            foreach (string entry in BarSizeEntries(cell))
            {
                double size;
                if (!IsBarSize(entry, out size))
                {
                    return new ValueProblem(PileRules.ValueImpossible,
                        Header(BarSizes) + " holds \"" + entry + "\", which is not a whole number of millimetres from "
                        + PileTables.MinBar.ToString(CultureInfo.InvariantCulture) + " to " + PileTables.MaxBar.ToString(CultureInfo.InvariantCulture) + ".");
                }
            }
            return null;
        }

        /// <summary>
        /// Each entry of a Bar sizes cell as typed and trimmed (<see cref="CheckBarSizes"/>): a text split at U+002C (comma)
        /// alone, an empty entry kept; any other cell, one entry, its text as the platform shows it, so a number cell is a bar
        /// size exactly when it is a whole number in the core's range. The check and the reading (<see cref="PileInput.BarSizes"/>)
        /// both read a cell by this, so they cannot drift apart.
        /// </summary>
        internal static string[] BarSizeEntries(CellValue cell)
            => cell.Kind == CellKind.Text
                ? cell.Text.Split(',').Select(entry => entry.Trim()).ToArray()
                : new[] { cell.ToString() };

        /// <summary>
        /// Whether an entry of a Bar sizes cell is a bar size (<see cref="CheckBarSizes"/>): digits alone, read as a whole
        /// number from <see cref="PileTables.MinBar"/> to <see cref="PileTables.MaxBar"/>, both included. An empty entry is not.
        /// </summary>
        /// <param name="entry">The entry, trimmed (<see cref="BarSizeEntries"/>).</param>
        /// <param name="size">The bar size, mm, when the entry is one; 0 when it is not.</param>
        internal static bool IsBarSize(string entry, out double size)
        {
            size = 0;
            foreach (char digit in entry)
            {
                if (digit < '0' || digit > '9')
                {
                    size = 0;
                    return false;
                }
                size = size * 10 + (digit - '0');
            }
            return entry.Length > 0 && size >= PileTables.MinBar && size <= PileTables.MaxBar;
        }

        /// <summary>
        /// A TRUE or FALSE column (#1556), optional: creation writes <paramref name="start"/>, and a blank cell takes it too
        /// (<see cref="PileInput"/>), so a blank is no finding.
        /// </summary>
        private static Column Flag(string core, bool start)
            => new Column(core, new ColumnSpec(Header(core), ColumnType.Boolean, required: false), CellValue.FromBoolean(start));

        /// <summary>
        /// An option: its header the core's name in words, its choices the core's names of its values in words, in the
        /// order of their numbers, and its starting value the choice numbered 0, the recommended one. A blank cell is not
        /// a finding: it takes that choice too (#278 item 11). An option whose values are names people already write, such as
        /// a standard's "BS 8666:2005" (#669), gives them in <paramref name="name"/> in place of the words. A
        /// <paramref name="required"/> option is a row's key, such as a party's Role (#1264): a blank cell is a finding, and
        /// it has no starting value. A <paramref name="header"/> takes the place of the name in words, where the owner gave one.
        /// </summary>
        private static Column Option<T>(string core, Func<T, string> name = null, bool required = false, string header = null,
                                        bool warnOnInvalidChoice = false, bool quietWhenMissing = false) where T : struct, Enum
        {
            Func<T, string> text = name ?? (v => Words(v.ToString()));
            var choices = Enum.GetValues(typeof(T)).Cast<T>()
                              .ToDictionary(text, v => Convert.ToInt32(v, CultureInfo.InvariantCulture), StringComparer.Ordinal);
            string[] words = choices.OrderBy(c => c.Value).Select(c => c.Key).ToArray();
            var spec = new ColumnSpec(header ?? Words(core), ColumnType.Choice, required, choices: words, warnOnInvalidChoice: warnOnInvalidChoice,
                                      quietWhenMissing: quietWhenMissing);
            CellValue start = required ? CellValue.Empty : CellValue.FromText(words.First(w => choices[w] == 0));
            return new Column(core, spec, start, choices);
        }

        /// <summary>A bundle's stagger as Settings offers it, "1.3 laps" or "One lap" (#1501): a name has no way to write 1.3.</summary>
        private static string StaggerName(BundleLapStagger stagger) =>
            stagger == BundleLapStagger.OnePointThreeLaps ? "1.3 laps" : Words(stagger.ToString());

        /// <summary>Where a zone's words stand, as Settings offers it (#2520): "In the line" alone would hide that the line breaks.</summary>
        private static string ZoneLengthsName(ZoneLengths lengths) =>
            lengths == ZoneLengths.InTheLine ? "In a break of the line" : "Beside the line";

        /// <summary>The levels of piles whose cut-offs differ, as Settings offers them (#1739): the owner's three ways in few words.</summary>
        private static string VaryingLevelsName(VaryingLevels levels) =>
            levels == VaryingLevels.CutOffAndToe ? "Levels at cut-off and toe only"
            : levels == VaryingLevels.FromCutOff ? "Above or below the cut-off" : "From highest to lowest";

        /// <summary>
        /// The Test pile title's choices in the titles' own words (the owner's answer to #1132's Q1, -7983077358), with the
        /// type's mark as a placeholder.
        /// </summary>
        private static string TestPileTitleName(TestPileTitle title) =>
            title == TestPileTitle.TestPileType ? "TEST PILE TYPE <type>" : "PILE TYPE <type> (TEST PILE)";

        /// <summary>A party's role as its Role cell offers it: the owner's words for his six blocks (#1106 -7891703007, #1264).</summary>
        private static string PartyRoleName(PartyRole role)
        {
            switch (role)
            {
                case PartyRole.Contractor: return "Contractor";
                case PartyRole.ContractorDesigner: return "Contractor's designer";
                case PartyRole.OwnerConsultant: return "Owner's consultant";
                case PartyRole.OwnerDesigner: return "Owner's designer";
                case PartyRole.Pmo: return "PMO";
                case PartyRole.Owner: return "Owner";
                default: throw new ArgumentOutOfRangeException(nameof(role));
            }
        }

        /// <summary>One column: the core's name of it, its spec, what creation writes in it, and an option's choices with their numbers.</summary>
        private sealed class Column
        {
            public Column(string core, ColumnSpec spec, CellValue start = default(CellValue), IReadOnlyDictionary<string, int> choices = null)
            {
                Core = core;
                Spec = spec;
                Start = start;
                Choices = choices;
            }

            public string Core { get; }

            public ColumnSpec Spec { get; }

            public CellValue Start { get; }

            public IReadOnlyDictionary<string, int> Choices { get; }
        }

        /// <summary>One table: its schema and its columns by the core's names.</summary>
        private sealed class Table
        {
            private readonly Dictionary<string, Column> _byCore;

            public Table(TableSchema schema, IReadOnlyList<Column> columns)
            {
                Schema = schema;
                Columns = columns;
                CoreColumns = new ReadOnlyCollection<string>(columns.Select(c => c.Core).ToArray());
                _byCore = columns.ToDictionary(c => c.Core, StringComparer.Ordinal);
            }

            public TableSchema Schema { get; }

            public IReadOnlyList<Column> Columns { get; }

            public IReadOnlyList<string> CoreColumns { get; }

            public Column Find(string core)
            {
                Column column;
                if (core == null || !_byCore.TryGetValue(core, out column))
                    throw new KeyNotFoundException("RebarX's table '" + Schema.TableId + "' has no column '" + core + "'.");
                return column;
            }
        }
    }
}
