using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>How often to repeat unchanged reinforcement.</summary>
    public enum CageSections
    {
        /// <summary>Show every cage.</summary>
        EveryCage,
        /// <summary>Show the first cage of each run.</summary>
        SameSteelOnce
    }

    /// <summary>Which laps get an additional section.</summary>
    public enum LapSections
    {
        /// <summary>No extra cuts.</summary>
        None,
        /// <summary>Spacing fails or the bar count changes.</summary>
        WhereNeeded,
        /// <summary>Every joint between cages.</summary>
        EveryLap
    }

    /// <summary>
    /// The names of the tables and columns the piles calculation reads, as issues cite them. The workbook's tables are
    /// defined from these names in mbi.rebarx.ui, which gives each column its header words and each table its sheet.
    /// </summary>
    public static class PileTables
    {
        /// <summary>
        /// The longest cage the core accepts, mm, and so the lowest a zone may end: V-01 refuses a Cage length, a From or a
        /// To past it. A range that catches typing mistakes, the core's own (no code sets it); the reading uses it too, so
        /// that a zone's Length past it ends no zone (#512).
        /// </summary>
        public const double MaxCageLength = 200000;

        /// <summary>
        /// The thickest pile cap the core accepts, mm: V-01 refuses a Thickness past it. A range that catches typing mistakes,
        /// the core's own (no code sets it).
        /// </summary>
        public const double MaxCapThickness = 10000;

        /// <summary>
        /// The largest pile diameter the core accepts, mm: V-01's range, the core's own, to catch typing mistakes. The window
        /// reads it too, so that it shows no CSL tube count for a diameter V-01 refuses (#1132).
        /// </summary>
        public const double MaxDiameter = 10000;

        /// <summary>The most CSL tubes a type may be given: V-01's range, the core's own, to catch typing mistakes (#1132).</summary>
        public const double MaxCslTubes = 16;

        /// <summary>The smallest bar size the core accepts, mm: V-01's range, the core's own.</summary>
        public const double MinBar = 4;

        /// <summary>The largest bar size the core accepts, mm: V-01's range, the core's own.</summary>
        public const double MaxBar = 60;

        /// <summary>
        /// The most bars a longitudinal zone may bundle, V-01's range (#1501): a pile cage's bars are lapped, and EN 1992-1-1
        /// §8.9.3(3) laps no bundle of more than three bars.
        /// </summary>
        public const double MaxBarsPerBundle = 3;

        /// <summary>
        /// The project's values, Settings, the page's name the owner chose (#310 issuecomment-7761283160): stock length,
        /// the three laps, the minimum clear spacing, the cover a pile type takes unless it gives its own, the three
        /// options for where the longitudinal bars change, and the options for how S-01 counts the bars at a lap, how the
        /// rings are spread, the spiral's end turns, how cut lengths are rounded and the bar-shapes reference (one row).
        /// </summary>
        public const string Settings = "Settings";

        /// <summary>One row per pile type.</summary>
        public const string Types = "PileTypes";

        /// <summary>The longitudinal zones of every pile type.</summary>
        public const string Longitudinal = "LongitudinalZones";

        /// <summary>The spiral zones of every pile type.</summary>
        public const string Spiral = "SpiralZones";

        /// <summary>The ring zones of every pile type.</summary>
        public const string Rings = "RingZones";

        /// <summary>One row per pile, for the shop drawing: mark, type, coordinates and levels.</summary>
        public const string Piles = "Piles";

        /// <summary>
        /// One row per pile cap, for the shop drawing: its name and its thickness, typed once (#788, the owner's «جدول Pile
        /// caps (مُوصى به)», issuecomment-7836615841).
        /// </summary>
        public const string Caps = "PileCaps";

        /// <summary>Column: the length of a stock bar, mm.</summary>
        public const string StockLength = "StockLength";

        /// <summary>Column: the lap of the longitudinal bars, in bar diameters.</summary>
        public const string LapLongitudinal = "LapLongitudinal";

        /// <summary>Column: the lap of the spiral bars, in bar diameters.</summary>
        public const string LapSpiral = "LapSpiral";

        /// <summary>Column: the lap that closes a ring, in bar diameters.</summary>
        public const string LapRing = "LapRing";

        /// <summary>Column: the minimum clear spacing of the longitudinal bars, mm.</summary>
        public const string MinClearSpacing = "MinClearSpacing";

        /// <summary>Optional maximum aggregate size, mm, used for the default limit at a lap.</summary>
        public const string MaxAggregateSize = "MaxAggregateSize";

        /// <summary>Ordinary section frequency.</summary>
        public const string CageSections = "CageSections";

        /// <summary>Additional sections at laps.</summary>
        public const string LapSections = "LapSections";

        /// <summary>Column: which bar runs on past a change of bar size (<see cref="BarPastSizeChange"/>).</summary>
        public const string BarPastSizeChange = "BarPastSizeChange";

        /// <summary>Column: where bars added going down start (<see cref="AddedBarsStart"/>).</summary>
        public const string AddedBarsStart = "AddedBarsStart";

        /// <summary>
        /// Column: how far the longitudinal bars that stop, where a zone has fewer bars than the one above, run past the end
        /// of the zone above (<see cref="mbi.rebarx.core.BarsPastZoneChange"/>; #1494 -7954944071).
        /// </summary>
        public const string BarsPastZoneChange = "BarsPastZoneChange";

        /// <summary>
        /// Column: that run, mm, read when <see cref="mbi.rebarx.core.BarsPastZoneChange.TypedLength"/> is chosen (#1500).
        /// </summary>
        public const string BarsPastZoneChangeLength = "BarsPastZoneChangeLength";

        /// <summary>
        /// Column: how far apart the laps of a bundle's bars are staggered (<see cref="mbi.rebarx.core.BundleLapStagger"/>;
        /// #1501).
        /// </summary>
        public const string BundleLapStagger = "BundleLapStagger";

        /// <summary>Column: the longest cage the crane lifts alone, mm; blank takes the stock length (#1222).</summary>
        public const string MaxLiftedCageLength = "MaxLiftedCageLength";

        /// <summary>Column: the spiral where two cages meet (<see cref="mbi.rebarx.core.SpiralAtCageJoint"/>, #1222).</summary>
        public const string SpiralAtCageJoint = "SpiralAtCageJoint";

        /// <summary>Column: the end of the pile its full stock bars start from (<see cref="mbi.rebarx.core.FullStockBars"/>, #1222).</summary>
        public const string FullStockBars = "FullStockBars";

        /// <summary>Column: the code a pile's cage is checked against (<see cref="mbi.rebarx.core.DetailingReference"/>, #1522).</summary>
        public const string DetailingReference = "DetailingReference";

        /// <summary>Column: how S-01 counts the bars at a lap (<see cref="mbi.rebarx.core.LapClearSpacing"/>).</summary>
        public const string LapClearSpacing = "LapClearSpacing";

        /// <summary>Column: how a ring zone's rings are spread (<see cref="mbi.rebarx.core.RingDistribution"/>).</summary>
        public const string RingDistribution = "RingDistribution";

        /// <summary>Column: the spiral's extra turns at its ends (<see cref="mbi.rebarx.core.SpiralEndTurns"/>).</summary>
        public const string SpiralEndTurns = "SpiralEndTurns";

        /// <summary>Whether to continue the spiral and rings into the cap.</summary>
        public const string SpiralIntoCap = "SpiralIntoCap";

        /// <summary>Height of the loose spiral and rings above cut-off, mm.</summary>
        public const string SpiralIntoCapLength = "SpiralIntoCapLength";

        /// <summary>Whether the first spiral turn and ring start below the pile head.</summary>
        public const string TransverseBelowHead = "TransverseBelowHead";

        /// <summary>
        /// Column: whether the schedule rounds as its bar-shapes reference says, or rounds its cut lengths up to the whole mm
        /// alone (<see cref="PilePreferences.RoundAsCode"/>; #1556, in the place of #670's step).
        /// </summary>
        public const string RoundAsCode = "RoundAsCode";

        /// <summary>Column: the standard the bar shapes are read from (<see cref="mbi.rebarx.core.BarShapeReference"/>).</summary>
        public const string BarShapeReference = "BarShapeReference";

        /// <summary>Column: which piles the drawing sheet's key plan shows (<see cref="mbi.rebarx.core.KeyPlanPiles"/>).</summary>
        public const string KeyPlanPiles = "KeyPlanPiles";

        /// <summary>
        /// Column: how far the longitudinal bars that reach the cut-off run above it, into the pile cap, in the selected unit
        /// (#788 item 3).
        /// </summary>
        public const string Projection = "Projection";
        /// <summary>The unit selected for the main bars' projection into the cap.</summary>
        public const string ProjectionUnit = "ProjectionUnit";

        /// <summary>
        /// Column: how far every pile's head enters its cap, mm, typed once in Settings: the cap's soffit is the cut-off less
        /// it (#788, issuecomment-7836615841).
        /// </summary>
        public const string Embedment = "Embedment";

        /// <summary>Column: a pile type's mark, in the types, zone and pile tables; in the references table, a reference's kind.</summary>
        public const string Type = "Type";

        /// <summary>Column: the pile's diameter, mm.</summary>
        public const string Diameter = "Diameter";

        /// <summary>Column: the clear cover to the spiral, mm, in the preferences and in the types table.</summary>
        public const string Cover = "Cover";

        /// <summary>
        /// Column: the clear cover from the bottom of the cage to the pile's toe, mm, in the preferences and in the types
        /// table (#1304).
        /// </summary>
        public const string BottomCover = "BottomCover";

        /// <summary>Column: the cage's length, mm.</summary>
        public const string CageLength = "CageLength";

        // ---- #1132's inputs (#1488): held by the model, read by nothing yet ----

        /// <summary>Column: the CSL tubes' outside diameter, mm, in the preferences (#1132).</summary>
        public const string CslTubeDiameter = "CslTubeDiameter";

        /// <summary>Column: how far the CSL tubes run above the cut-off, mm, in the preferences (#1132).</summary>
        public const string CslAboveCutOff = "CslAboveCutOff";

        /// <summary>Column: the fewest spacers a level of the cage takes, in the preferences (#1132).</summary>
        public const string SpacerFewest = "SpacerFewest";

        /// <summary>Column: the most that two levels of spacers stand apart, mm, in the preferences (#1132).</summary>
        public const string SpacerSpacing = "SpacerSpacing";

        /// <summary>Column: the concrete cast above the cut-off, mm, in the preferences (#1132).</summary>
        public const string OverCasting = "OverCasting";

        /// <summary>Column: the pile's position tolerance, mm, in the preferences (#1132).</summary>
        public const string PositionTolerance = "PositionTolerance";

        /// <summary>Column: the pile's verticality tolerance, as the N of 1:N, in the preferences (#1132).</summary>
        public const string VerticalityTolerance = "VerticalityTolerance";

        /// <summary>Column: the concrete's grade, text, in the preferences (#1132).</summary>
        public const string ConcreteGrade = "ConcreteGrade";

        /// <summary>Column: the concrete's slump, text, in the preferences (#1132).</summary>
        public const string Slump = "Slump";

        /// <summary>Column: the piling method, text, in the preferences (#1132).</summary>
        public const string ConcreteMethod = "ConcreteMethod";

        /// <summary>Column: the pile tests, text, in the preferences (#1132).</summary>
        public const string ConcreteTests = "ConcreteTests";

        /// <summary>Column: the reinforcement's steel grade, text, in the preferences (#1132).</summary>
        public const string SteelGrade = "SteelGrade";

        /// <summary>The Settings cell holding the project name printed on the sheets.</summary>
        public const string ProjectName = "Project";

        /// <summary>Column: how a test pile type's sheet is titled (<see cref="mbi.rebarx.core.TestPileTitle"/>), in the preferences (#1132).</summary>
        public const string TestPileTitle = "TestPileTitle";

        /// <summary>Column: where a zone's length stands on the drawing (<see cref="mbi.rebarx.core.ZoneLengths"/>), in the preferences (#2520).</summary>
        public const string ZoneLengths = "ZoneLengths";

        /// <summary>Column: how a level is written where the piles' cut-offs differ (<see cref="mbi.rebarx.core.VaryingLevels"/>), in the preferences (#1739).</summary>
        public const string VaryingLevels = "VaryingLevels";

        /// <summary>Column: which piles the setting-out table lists (<see cref="mbi.rebarx.core.SettingOutPiles"/>), in the preferences (#1132).</summary>
        public const string SettingOutPiles = "SettingOutPiles";

        /// <summary>Column: the grid the setting-out table's E and N are on (<see cref="mbi.rebarx.core.CoordinateGrid"/>), in the preferences (#1132).</summary>
        public const string CoordinateGrid = "CoordinateGrid";

        /// <summary>Column: a pile type's CSL tube count, as typed, in the types table (#1132).</summary>
        public const string CslTubes = "CslTubes";

        /// <summary>Column: whether a pile type is a test pile (<see cref="mbi.rebarx.core.TestPile"/>), in the types table (#1132).</summary>
        public const string TestPile = "TestPile";

        /// <summary>Column: a pile's working platform level, m, in the piles table (#1132).</summary>
        public const string Platform = "Platform";

        /// <summary>Column: a pile type's number of piles, as typed.</summary>
        public const string PileCount = "PileCount";

        /// <summary>
        /// Where a zone starts, mm down from the top of the cage. No table holds it: the reading sums the lengths of the
        /// zones before it (#310 issuecomment-7747731959), and a cell cited by it is the Length it came from.
        /// </summary>
        public const string From = "From";

        /// <summary>
        /// Where a zone ends, mm down from the top of the cage: its <see cref="From"/> and its length. No table holds it, and
        /// a cell cited by it is the zone's Length.
        /// </summary>
        public const string To = "To";

        /// <summary>Column: the number of longitudinal bars in a zone.</summary>
        public const string Count = "Count";

        /// <summary>
        /// Column: how many of a longitudinal zone's bars are bundled side by side, 1 to <see cref="MaxBarsPerBundle"/>;
        /// blank is 1, single bars (#1501).
        /// </summary>
        public const string BarsPerBundle = "BarsPerBundle";

        /// <summary>
        /// Column: how far the lap at the end of a longitudinal zone, where the bar size changes, is raised, mm; blank leaves it
        /// where Settings places it (#1628).
        /// </summary>
        public const string RaiseLapBy = "RaiseLapBy";

        /// <summary>Column: a zone's bar diameter, mm.</summary>
        public const string Bar = "Bar";

        /// <summary>Column: a spiral zone's pitch, mm.</summary>
        public const string Pitch = "Pitch";

        /// <summary>Column: a ring zone's spacing, mm.</summary>
        public const string Spacing = "Spacing";

        /// <summary>Column: a pile's mark.</summary>
        public const string Pile = "Pile";

        /// <summary>Column: a pile's easting, m. It passes through to the shop drawing.</summary>
        public const string X = "X";

        /// <summary>Column: a pile's northing, m. It passes through to the shop drawing.</summary>
        public const string Y = "Y";

        /// <summary>Column: a pile's cut-off level, m.</summary>
        public const string CutOff = "CutOff";

        /// <summary>Column: a pile's toe level, m.</summary>
        public const string Toe = "Toe";

        /// <summary>Column: whether a pile is one the key plan shows when it shows the chosen piles (<see cref="mbi.rebarx.core.OnKeyPlan"/>).</summary>
        public const string OnKeyPlan = "OnKeyPlan";

        /// <summary>Column: a pile cap's name, in the pile caps table, and the cap a pile stands under, in the piles table (#788).</summary>
        public const string Cap = "Cap";

        /// <summary>Column: a pile cap's thickness, mm (#788): its top is its soffit and this.</summary>
        public const string Thickness = "Thickness";

        /// <summary>
        /// The parties the drawing sheet prints a block for, one row per party, keyed by its <see cref="Role"/> (#1106 T5a,
        /// the owner's blocks of -7891703007; #1264). The calculation never reads it: the sheet does (<see cref="Party"/>).
        /// </summary>
        public const string Parties = "Parties";

        /// <summary>The drawing sheets' revisions, one row per revision, keyed by its <see cref="Rev"/> (#1264; <see cref="Revision"/>).</summary>
        public const string Revisions = "Revisions";

        /// <summary>
        /// The drawings and documents the sheet refers to, one row each, keyed by its <see cref="Document"/> (#1264;
        /// <see cref="Reference"/>).
        /// </summary>
        public const string References = "References";

        /// <summary>Column: a party's role, which places its block on the sheet (<see cref="PartyRole"/>).</summary>
        public const string Role = "Role";

        /// <summary>Column: a party's name in English.</summary>
        public const string Name = "Name";

        /// <summary>Column: a party's name in Arabic, optional.</summary>
        public const string ArabicName = "ArabicName";

        /// <summary>Column: a party's address, optional.</summary>
        public const string Address = "Address";

        /// <summary>Column: a revision's number or letter, such as 0, 1 or A.</summary>
        public const string Rev = "Rev";

        /// <summary>Column: a revision's date, an Excel date or text, optional.</summary>
        public const string Date = "Date";

        /// <summary>Column: what a revision changed.</summary>
        public const string Description = "Description";

        /// <summary>Column: who drew a revision, optional.</summary>
        public const string By = "By";

        /// <summary>Column: who checked a revision, optional.</summary>
        public const string Checked = "Checked";

        /// <summary>Column: who approved a revision, optional.</summary>
        public const string Approved = "Approved";

        /// <summary>Column: a reference's document number. A reference's kind is in <see cref="Type"/>, such as GENERAL ARRANGEMENT.</summary>
        public const string Document = "Document";
    }

    /// <summary>
    /// How the core knows a pile type by its mark, wherever a row names one: trimmed, and ignoring case, so " p1 " in the
    /// piles or a zone table is the type P1 (#231). The reading of the tables matches marks by the same rule (#512).
    /// </summary>
    public static class PileMarks
    {
        /// <summary>Compares two marks once each is <see cref="Normalize"/>d: ordinal, ignoring case.</summary>
        public static StringComparer Comparer => StringComparer.OrdinalIgnoreCase;

        /// <summary>A mark as the core matches it: trimmed; "" for null.</summary>
        public static string Normalize(string mark) => mark == null ? string.Empty : mark.Trim();

        /// <summary>
        /// How many of <paramref name="types"/> name each type, by its mark <see cref="Normalize"/>d and compared by
        /// <see cref="Comparer"/>: what a type's rows in the piles table count as, which a blank Pile count takes. A blank
        /// mark is counted under "". The schedule and the window's italic Pile count both count with it (#986).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="types"/> is null.</exception>
        public static IReadOnlyDictionary<string, int> CountByType(IEnumerable<string> types)
        {
            if (types == null) throw new ArgumentNullException(nameof(types));
            var counts = new Dictionary<string, int>(Comparer);
            foreach (string type in types)
            {
                string mark = Normalize(type);
                int count;
                counts.TryGetValue(mark, out count);
                counts[mark] = count + 1;
            }
            return counts;
        }

        /// <summary>
        /// The digits a bar's number has room for in its mark (<see cref="BarMark"/>): seven, for up to 9,999,999 bars in
        /// one type. The core does not check this bound: the most bars come from rings, one mark per ring zone and
        /// longitudinal stretch, so a type passes it only with thousands of rows in both zone tables.
        /// </summary>
        public const int BarNumberDigits = 7;

        /// <summary>
        /// The longest pile type mark the core takes, trimmed: a bar mark (<see cref="BarMark"/>) is the type's mark, a
        /// hyphen and a number, and it must fit in one Excel cell of <see cref="CellLength"/> characters, so the mark leaves
        /// room for the hyphen and <see cref="BarNumberDigits"/> digits. V-05 refuses a longer one.
        /// </summary>
        public const int MaxLength = CellLength - 1 - BarNumberDigits;

        /// <summary>The most characters an Excel cell holds.</summary>
        private const int CellLength = 32767;

        /// <summary>
        /// A bar's mark: the type's mark, a hyphen, and the bar's number in the type, from 1, with at least two digits
        /// ("P1-01"). <see cref="MaxLength"/> leaves it room for <see cref="BarNumberDigits"/>.
        /// </summary>
        internal static string BarMark(string typeMark, int number)
        {
            // A mark too long for its bars' marks to fit a cell is cut short there (V-05, #1839).
            string type = typeMark.Length > MaxLength ? typeMark.Substring(0, MaxLength) : typeMark;
            return string.Format(CultureInfo.InvariantCulture, "{0}-{1:00}", type, number);
        }
    }

    /// <summary>
    /// Which bar runs on into the other's zone where the bar size changes between two longitudinal or two spiral zones: by
    /// size, wherever it stands, so it runs down or up (#1558, #1559, the owner's words of 2026-12-23). The other bar stops at
    /// the change. It runs on by one lap of the larger bar, whichever is chosen: that lap is never short of what ACI 318-19
    /// §25.5.2.2 asks of two sizes where the laps are left blank.
    /// </summary>
    public enum BarPastSizeChange
    {
        /// <summary>The larger bar: the default.</summary>
        Larger = 0,

        /// <summary>
        /// The smaller bar. Only the smaller bars then cross the change, so the larger bar's development past it (ACI 318-19
        /// §25.4.1.1) is the designer's to decide.
        /// </summary>
        Smaller = 1,
    }

    /// <summary>Where the longitudinal bars added going down start (#231 issuecomment-7517656844).</summary>
    public enum AddedBarsStart
    {
        /// <summary>At the top of that zone, as entered. The default for new and blank settings (#1511).</summary>
        AtZoneTop = 0,

        /// <summary>One lap above the top of the zone that needs them.</summary>
        OneLapAbove = 1,

        /// <summary>Extend added bars up to the start of a matching lower cage, otherwise keep the zone top.</summary>
        AtLowerCageStart = 2,
    }

    /// <summary>
    /// How far the longitudinal bars that stop, where a zone has fewer bars than the zone above, run past the end of the zone
    /// above (#1494, the owner's «A · عند حد الـ zone (موصى به)», -7954944071). That end is the design drawing's: the designer
    /// sets where a bar is no longer needed and its anchorage past it (ACI 318-19 §9.7.3.3 and §9.7.3.4), so a shop drawing
    /// that runs the bar on counts that anchorage twice. Where the bar size changes, the bars that go on keep
    /// <see cref="BarPastSizeChange"/>.
    /// </summary>
    public enum BarsPastZoneChange
    {
        /// <summary>None: the bars stop at the zone's end, as the design drawing gives it: the default, the owner's choice.</summary>
        None = 0,

        /// <summary>One lap of the bar past the zone's end, as RebarX ran them before #1494.</summary>
        OneLap = 1,

        /// <summary>The length typed in <see cref="PileTables.BarsPastZoneChangeLength"/>, mm, past the zone's end.</summary>
        TypedLength = 2,
    }

    /// <summary>
    /// How far apart the laps of a bundle's bars are staggered (#1501, the owner's «A · حزم بوصلات متخالفة (موصى به)», #1494
    /// -7955087371): each bar of a bundle after its first has its laps this far or more above those of the bar before it,
    /// start to start, as its first stock bar is rounded down to the step. A bundle is never lapped at one section.
    /// </summary>
    public enum BundleLapStagger
    {
        /// <summary>
        /// 1.3 laps, as EN 1992-1-1 §8.9.3(3) asks for a bundle of two bars of 32 mm (φn ≥ 32 mm) or of three bars: the
        /// default, the owner's choice.
        /// </summary>
        OnePointThreeLaps = 0,

        /// <summary>One lap, the least that keeps the laps apart, as ACI 318-19 §25.6.1.7 asks: no two of them overlap.</summary>
        OneLap = 1,
    }

    /// <summary>
    /// How S-01 counts the bars at a lap, where a bar laps its own continuation: a stock-length lap, or the lap where the
    /// longitudinal bar size changes (#231 issuecomment-7550283817).
    /// </summary>
    public enum LapClearSpacing
    {
        /// <summary>
        /// The bars that lap each other are one bar, as wide as they are together: the default, the recommended choice.
        /// </summary>
        PairAsOneBar = 0,

        /// <summary>Each bar alone, as if every bar at the lap were spread evenly around the cage.</summary>
        EachBarAlone = 1,
    }

    /// <summary>How a ring zone's rings are spread over it (#231 issuecomment-7550283817).</summary>
    public enum RingDistribution
    {
        /// <summary>
        /// From the zone's top at its spacing, with a ring at its bottom where the spacing leaves none: the default, the
        /// owner's choice. Where little is left at the cage's end, no ring stands there and every gap stays the spacing (Z-13, #298).
        /// </summary>
        FromTopWithBottomRing = 0,

        /// <summary>Evenly, as few rings as keep the spacing at most the zone's, with a ring at each end.</summary>
        EvenWithBothEnds = 1,

        /// <summary>From the zone's top at its spacing alone.</summary>
        FromTop = 2,
    }

    /// <summary>How the projection of a main bar into the pile cap is measured.</summary>
    public enum ProjectionUnit
    {
        /// <summary>A multiple of each bar's diameter, including in older workbooks.</summary>
        BarDiameters = 0,
        /// <summary>A fixed length for every diameter.</summary>
        Millimetres = 1,
    }

    /// <summary>
    /// The end of the pile the main bars' full stock bars start from (#1222, the owner's «العلوى default والاخر اختيار»). Each
    /// run takes its shorter bar at the other end, so the cages' joints move with the choice; no bar is cut short to suit a cage.
    /// </summary>
    public enum FullStockBars
    {
        /// <summary>The top bar is a full one, and the lowest takes the remainder: the default.</summary>
        FromTop = 0,

        /// <summary>The lowest bar is a full one, and the top bar takes the remainder.</summary>
        FromBottom = 1,
    }

    /// <summary>
    /// What joins the spirals of two cages where they meet (#1222, the owner's answers, issuecomment-7890875539 and
    /// -7891110755). In each the upper cage's spiral reaches the foot of its main bars, and the lower cage's starts there.
    /// </summary>
    public enum SpiralAtCageJoint
    {
        /// <summary>The upper spiral runs on by one lap, and neither has closing turns there: the default, the owner's choice.</summary>
        Lap = 0,

        /// <summary>One and a half closing turns on each spiral, and no lap: the two meet end to end.</summary>
        ClosingTurns = 1,

        /// <summary>The lap, and one and a half closing turns on each spiral.</summary>
        LapAndClosingTurns = 2,
    }

    /// <summary>
    /// The spiral's extra turns at its two ends, its top and its bottom; a change of pitch is no end (#231
    /// issuecomment-7550283817).
    /// </summary>
    public enum SpiralEndTurns
    {
        /// <summary>
        /// One and a half extra turns at each end, as ACI 318-19 §25.7.3.4 asks (from secondary sources): the default, the
        /// recommended choice.
        /// </summary>
        OneAndAHalf = 0,

        /// <summary>No extra turns, as the owner's workbook.</summary>
        None = 1,
    }

    /// <summary>
    /// Which piles the drawing sheet's key plan shows, beside each type's cage (#736, the owner's answer «اجعله اختيار بحيث
    /// يمكن اختيار الخوازيق بعينها او النوع او المشروع او او» on #610 issuecomment-7809234872): the type's own piles are
    /// drawn filled, any other open. Other values may follow.
    /// </summary>
    public enum KeyPlanPiles
    {
        /// <summary>The piles of the type the sheet is for: the default, the owner's «النوع (مُوصى به)» (#736).</summary>
        Type = 0,

        /// <summary>Every pile of the project.</summary>
        Project = 1,

        /// <summary>The piles marked <see cref="OnKeyPlan.Yes"/> in the piles table, whatever their type (#736 issuecomment-7834837007).</summary>
        ChosenPiles = 2,
    }

    /// <summary>
    /// How a test pile type's drawing sheet is titled (#1132, the owner's answer at #1132 -7888654155: a Settings option,
    /// the first the default). The two wordings the page drew, by the owner's «Keep the two (Rec.)» (2026-12-22, #1488).
    /// </summary>
    public enum TestPileTitle
    {
        /// <summary>"SHOP DRAWING: TEST PILE TYPE &lt;type&gt; REINFORCEMENT": the default.</summary>
        TestPileType = 0,

        /// <summary>"SHOP DRAWING: PILE TYPE &lt;type&gt; REINFORCEMENT (TEST PILE)".</summary>
        PileTypeTestPile = 1,
    }

    /// <summary>
    /// Where the pile's elevation writes a reinforcement zone's words, its steel and its length in one line (#2520, the
    /// owner's answer of 2026-12-28: both offered, the first the default).
    /// </summary>
    public enum ZoneLengths
    {
        /// <summary>Beside the dimension line: the default.</summary>
        BesideTheLine = 0,

        /// <summary>In a break of the dimension line.</summary>
        InTheLine = 1,
    }

    /// <summary>
    /// How a pile type's drawings write its levels where its piles' cut-offs differ (#1739, the owner's answer of 2026-12-28:
    /// every way offered, the first the default). Where the piles share one cut-off, its levels are written whatever this says.
    /// </summary>
    public enum VaryingLevels
    {
        /// <summary>The level at the highest pile, to the level at the lowest: the default.</summary>
        HighestToLowest = 0,

        /// <summary>The cut-off and the toe from the highest to the lowest, the rest as depths above or below the cut-off.</summary>
        CutOffAndToe = 1,

        /// <summary>From the cut-off, which is ±0.000: + up and − down.</summary>
        FromCutOff = 2,
    }

    /// <summary>Whether a pile is one of the chosen piles a key plan of <see cref="KeyPlanPiles.ChosenPiles"/> shows.</summary>
    public enum OnKeyPlan
    {
        /// <summary>Not chosen: the default, which a blank cell takes.</summary>
        No = 0,

        /// <summary>Chosen.</summary>
        Yes = 1,
    }

    /// <summary>Whether a pile type is a test pile (#1132): a list, as <see cref="OnKeyPlan"/> is, so a mistyped one is refused.</summary>
    public enum TestPile
    {
        /// <summary>Not a test pile: the default, which a blank cell takes.</summary>
        No = 0,

        /// <summary>A test pile.</summary>
        Yes = 1,
    }

    /// <summary>
    /// The standard every bar's shape code, its dimension letters, the steel's letter and the ring's length are read from
    /// (#669: a RebarX setting, BS 8666 its first value; #1555: both editions stay in the settings, the owner's answer
    /// -7963549076). <see cref="BarShapes"/> holds what each gives. The workbook keeps a project's edition by its name
    /// (<see cref="BarShapes.Name"/>), so a project that names one keeps it whatever its number.
    /// </summary>
    public enum BarShapeReference
    {
        /// <summary>
        /// BS 8666:2020, in effect since 31 December 2020, when it withdrew 2005 (its foreword): the default, the owner's
        /// choice for a new project (#1555 -7963703376, «2020 هي الافتراضية للمشروع الجديد»), which a blank cell takes too.
        /// </summary>
        Bs8666Of2020 = 0,

        /// <summary>
        /// BS 8666:2005, RebarX's first reference (#669 issuecomment-7799899845), which a project may keep: its sheet is the
        /// one RebarX drew before #1555.
        /// </summary>
        Bs8666Of2005 = 1,
    }

    /// <summary>
    /// The project's values for the piles calculation, the Settings page (#231: the least information, grown later).
    /// A value set here is written once for the project, and a pile type writes only what differs (#310
    /// issuecomment-7747486697).
    /// </summary>
    public sealed class PilePreferences
    {
        /// <summary>The usual stock bar, mm.</summary>
        public const double DefaultStockLength = 12000;

        /// <summary>The usual minimum clear spacing of longitudinal bars, mm (MNL-66's drilled pier detail).</summary>
        public const double DefaultMinClearSpacing = 100;

        /// <summary>
        /// The cover a new project starts with, mm: the concept page's example (#310, concept v9), and ACI 318-19's least
        /// cover for concrete cast against and permanently in contact with the ground, Table 20.5.1.3.1 (from secondary
        /// sources).
        /// </summary>
        public const double DefaultCover = 75;

        /// <summary>
        /// The bottom cover a blank cell takes, mm (#1304): the session's own value, which takes <see cref="DefaultCover"/>
        /// and its source, ACI 318-19 Table 20.5.1.3.1: 75 mm for concrete cast against and permanently in contact with the
        /// ground.
        /// </summary>
        public const double DefaultBottomCover = 75;

        /// <summary>The position tolerance a blank one takes, mm: 75, the owner's answer (#1132 -7888654155).</summary>
        public const double DefaultPositionTolerance = 75;

        /// <summary>The verticality tolerance a blank one takes, the N of 1:N: 75, the owner's answer (#1132 -7888654155).</summary>
        public const double DefaultVerticalityTolerance = 75;

        /// <summary>The steel grade a new project starts with: B500B, the owner's answer (#1132 -7888654155).</summary>
        public const string DefaultSteelGrade = "B500B";

        /// <summary>
        /// K-03: the shortest lap, mm, the owner's minimum (#231 issuecomment-7550283817): 300 mm (12 in) is ACI 318-19's
        /// least lap splice (Table 25.5.2.1) and least spiral lap (§25.7.3.6), both from secondary sources. The schedule
        /// refuses a shorter lap; the window's Settings shows it as a fixed row (#1022).
        /// </summary>
        public const double MinimumLap = 300;

        /// <summary>The least length of stock beyond a lap, in mm (#1903).</summary>
        public const double LeastLeftOfStock = 300;

        /// <summary>
        /// Default depth of the first ring and spiral turn, mm, when TransverseBelowHead is ticked.
        /// ACI MNL-66(20), FND-150 item 9, the first transverse tie not less than
        /// 3 in. (75 mm) from the top. The zones stay typed from the head, and Z-01 checks them from there.
        /// </summary>
        public const double FirstTransverseBelowHead = 75;

        /// <summary>How far above the pile's toe the last ring and the last spiral turn stand at the least, mm: the owner's same rule for the bottom (#1561).</summary>
        public const double LastTransverseAboveToe = 75;

        /// <summary>
        /// The longitudinal lap a blank cell takes for a bar from <see cref="LargeBarFrom"/> up, in bar diameters, with 420
        /// steel and f'c 30: the owner's own rounding (#1368) of ACI 318-25's Class B splice, 58.6Ø
        /// (<see cref="LapGrades.LapInBars"/> gives every other).
        /// </summary>
        public const double DefaultLapLongitudinalLarge = 60;

        /// <summary>
        /// The lap a blank cell takes for a spiral bar from <see cref="LargeBarFrom"/> up, in bar diameters, with 420 steel
        /// and f'c 30: the longitudinal bar's, since a wound bar is a tie spliced as Class B (ACI 318-25 §13.4.4.1.1(e)). The
        /// owner's table of #1368 has 48 here; the change is put to them on #1800. This constant alone holds the number.
        /// </summary>
        public const double DefaultLapSpiralLarge = 60;

        /// <summary>How many times a single bar's lap ACI asks of a bar in a bundle of three (ACI 318-25 §25.6.1.5, #1580).</summary>
        public const double BundleOfThreeLap = 1.2;

        /// <summary>
        /// The smallest bar, mm, that takes the longer lap: ACI 318-25 §25.4.2.3 parts its development lengths between
        /// No. 6 (19 mm) and No. 7 (22 mm) bars; the owner's table puts 20 mm with the larger.
        /// </summary>
        public const double LargeBarFrom = 20;

        /// <summary>
        /// The shortest lap a blank cell takes for a spiral, and for a ring, in bar diameters: ACI 318-25 §25.7.3.6, 48Ø. For
        /// a ring it is not from the code, but the spiral's by the owner's choice (#1368, «A ولكن وضح انها مش طبقاا للكود»).
        /// </summary>
        public const double LeastLapSpiral = 48;

        /// <summary>
        /// The projection into the pile cap a new project starts with, in bar diameters: the example the owner approved
        /// (#788 item 3, «اوافق على الموصى» on #660 issuecomment-7834487602), the drawn page's own, typed as laps are.
        /// </summary>
        public const double DefaultProjection = 40;

        /// <summary>
        /// The embedment of the piles' heads in their caps a new project starts with, mm: the owner's «100 مم هو الافتراضي
        /// للمشروع الجديد» (#1635 -7967481323), after the CRSI <i>Design Guide for Pile Caps</i> (2015), 4 in. for concrete
        /// piles (PDF pp. 16-17). It meets IBC 2018 §1810.3.11's minimum of 3 in. (75 mm). A workbook keeps the value it
        /// holds, and a blank one is none.
        /// </summary>
        public const double DefaultEmbedment = 100;

        /// <summary>Creates the project's numbers.</summary>
        /// <param name="stockLength">The length of a stock bar, mm.</param>
        /// <param name="lapLongitudinal">
        /// The lap of the longitudinal bars, in bar diameters; shorter than 300 mm with one of a type's bars, it is refused
        /// for that type (K-03). NaN when blank: each bar takes the code's (<see cref="LapGrades.LapInBars"/>), raised to
        /// 300 mm.
        /// </param>
        /// <param name="lapSpiral">
        /// The lap of the spiral bars, in bar diameters; under 300 mm, refused as that lap is. NaN when blank: the
        /// code's (<see cref="LapGrades.LapInBars"/>), raised to 300 mm.
        /// </param>
        /// <param name="lapRing">
        /// The lap that closes a ring, in bar diameters; a welded ring takes its weld length, so it has no minimum. NaN when
        /// blank: the spiral's of a small bar (<see cref="LapGrades.LapInBars"/>).
        /// </param>
        /// <param name="minClearSpacing">The minimum clear spacing of the longitudinal bars, mm.</param>
        /// <param name="barPastSizeChange">Which bar runs on where the bar size changes.</param>
        /// <param name="addedBarsStart">Where longitudinal bars added going down start.</param>
        /// <param name="lapClearSpacing">How S-01 counts the bars at a lap.</param>
        /// <param name="cageSections">Ordinary section frequency.</param>
        /// <param name="lapSections">Which laps to detail.</param>
        /// <param name="everyRingGap">Whether to report differences confined to the last ring gap.</param>
        /// <param name="ringDistribution">How a ring zone's rings are spread.</param>
        /// <param name="spiralEndTurns">The spiral's extra turns at its ends.</param>
        /// <param name="roundAsCode">
        /// Whether the schedule rounds as <paramref name="barShapeReference"/> says (#1556; <see cref="RoundAsCode"/>):
        /// <see cref="DefaultRoundAsCode"/> when none is given. False rounds the cut lengths up to the whole mm and leaves the
        /// dimensions as they are. Null is a box neither ticked nor cleared, which the schedule refuses (V-01).
        /// </param>
        /// <param name="barShapeReference">The standard the bar shapes are read from.</param>
        /// <param name="keyPlanPiles">Which piles the drawing sheet's key plan shows.</param>
        /// <param name="cover">
        /// The clear cover to the spiral, mm, that a type which gives none takes; NaN when blank, refused only if a type
        /// takes it.
        /// </param>
        /// <param name="projection">
        /// Main bar length above cut-off, in the selected unit. An empty worksheet cell passes NaN for automatic
        /// development length. An explicit zero or a code caller omitting this argument projects nothing.
        /// </param>
        /// <param name="embedment">
        /// How far every pile's head enters its cap, mm; NaN when blank, which is none: the soffit is then at the cut-off.
        /// </param>
        /// <param name="bottomCover">
        /// The clear cover from the cage's bottom to the toe, mm, that a type which gives none takes; NaN when blank, which
        /// takes <see cref="DefaultBottomCover"/>. Left out, it is 0: the cage may reach the toe (#1372).
        /// </param>
        /// <param name="cslTubeDiameter">The CSL tubes' outside diameter, mm; NaN when blank (#1132).</param>
        /// <param name="cslAboveCutOff">How far the CSL tubes run above the cut-off, mm; NaN when blank (#1132).</param>
        /// <param name="spacerFewest">The fewest spacers a level takes, a whole number; NaN when blank (#1132).</param>
        /// <param name="spacerSpacing">The most that two levels of spacers stand apart, mm; NaN when blank (#1132).</param>
        /// <param name="overCasting">The concrete cast above the cut-off, mm; NaN when blank (#1132).</param>
        /// <param name="positionTolerance">The position tolerance, mm; NaN when blank (#1132).</param>
        /// <param name="verticalityTolerance">The verticality tolerance, the N of 1:N; NaN when blank (#1132).</param>
        /// <param name="concreteGrade">The concrete's grade; null or blank when not given (#1132).</param>
        /// <param name="slump">The concrete's slump; null or blank when not given (#1132).</param>
        /// <param name="concreteMethod">The piling method; null or blank when not given (#1132).</param>
        /// <param name="concreteTests">The pile tests; null or blank when not given (#1132).</param>
        /// <param name="steelGrade">The steel grade; null or blank when not given (#1132).</param>
        /// <param name="testPileTitle">How a test pile type's sheet is titled; a value outside the enum is refused.</param>
        /// <param name="settingOutPiles">Which piles the setting-out table lists; a value outside the enum is refused.</param>
        /// <param name="coordinateGrid">The setting-out table's grid; a value outside the enum is refused.</param>
        /// <param name="barsPastZoneChange">
        /// How far the longitudinal bars that stop where a zone has fewer bars run past the zone above (#1494); a value outside
        /// the enum is refused.
        /// </param>
        /// <param name="barsPastZoneChangeLength">
        /// That run, mm, read when <paramref name="barsPastZoneChange"/> is
        /// <see cref="mbi.rebarx.core.BarsPastZoneChange.TypedLength"/>; NaN when blank, which is then refused.
        /// </param>
        /// <param name="bundleLapStagger">
        /// How far apart the laps of a bundle's bars are staggered (#1501); a value outside the enum is refused.
        /// </param>
        /// <param name="maxLiftedCageLength">The longest cage the crane lifts alone, mm; NaN when blank (#1222).</param>
        /// <param name="spiralAtCageJoint">The spiral where two cages meet (#1222); a value outside the enum is refused.</param>
        /// <param name="fullStockBars">The end the full stock bars start from (#1222); a value outside the enum is refused.</param>
        /// <param name="detailingReference">The code the cage is checked against (#1522); a value outside the enum is refused.</param>
        /// <param name="projectionUnit">Unit for the projection, defaulting to bar diameters.</param>
        /// <param name="maxAggregateSize">Maximum aggregate size in mm. Blank keeps the usual minimum along laps.</param>
        /// <param name="transverseBelowHead">Start the spiral and rings below the pile head. Null denotes an invalid cell.</param>
        /// <param name="spiralIntoCap">Continue the head spiral and rings above cut-off as loose bars.</param>
        /// <param name="spiralIntoCapLength">Their height in mm, or NaN to stop 75 mm below the shortest projection.</param>
        /// <param name="zoneLengths">Where a zone's length stands on the drawing (#2520); a value outside the enum is refused.</param>
        /// <param name="varyingLevels">How the levels are written where a type's piles have different cut-offs.</param>
        public PilePreferences(double stockLength, double lapLongitudinal, double lapSpiral, double lapRing,
                               double minClearSpacing, BarPastSizeChange barPastSizeChange = BarPastSizeChange.Larger,
                               AddedBarsStart addedBarsStart = AddedBarsStart.AtZoneTop,
                               LapClearSpacing lapClearSpacing = LapClearSpacing.PairAsOneBar,
                               RingDistribution ringDistribution = RingDistribution.FromTopWithBottomRing,
                               SpiralEndTurns spiralEndTurns = SpiralEndTurns.OneAndAHalf,
                               bool? roundAsCode = DefaultRoundAsCode,
                               BarShapeReference barShapeReference = BarShapeReference.Bs8666Of2020,
                               KeyPlanPiles keyPlanPiles = KeyPlanPiles.Type, double cover = double.NaN,
                               double projection = 0, double embedment = double.NaN,
                               double bottomCover = 0, double cslTubeDiameter = double.NaN,
                               double cslAboveCutOff = double.NaN, double spacerFewest = double.NaN,
                               double spacerSpacing = double.NaN, double overCasting = double.NaN,
                               double positionTolerance = double.NaN, double verticalityTolerance = double.NaN,
                               string concreteGrade = null, string slump = null, string concreteMethod = null,
                               string concreteTests = null, string steelGrade = null,
                               TestPileTitle testPileTitle = TestPileTitle.TestPileType,
                               SettingOutPiles settingOutPiles = SettingOutPiles.KeyPlanPiles,
                               CoordinateGrid coordinateGrid = CoordinateGrid.Wgs84UtmZone38N,
                               BarsPastZoneChange barsPastZoneChange = BarsPastZoneChange.None,
                               double barsPastZoneChangeLength = double.NaN,
                               BundleLapStagger bundleLapStagger = BundleLapStagger.OnePointThreeLaps,
                               double maxLiftedCageLength = double.NaN,
                               SpiralAtCageJoint spiralAtCageJoint = SpiralAtCageJoint.Lap,
                               ProjectionUnit projectionUnit = ProjectionUnit.BarDiameters, double maxAggregateSize = double.NaN,
                               FullStockBars fullStockBars = FullStockBars.FromTop,
                               DetailingReference detailingReference = DetailingReference.Aci318Of2025,
                               bool spiralIntoCap = false, double spiralIntoCapLength = double.NaN,
                               bool? transverseBelowHead = DefaultTransverseBelowHead,
                               ZoneLengths zoneLengths = ZoneLengths.BesideTheLine,
                               VaryingLevels varyingLevels = VaryingLevels.HighestToLowest,
                               bool everyRingGap = false, CageSections cageSections = CageSections.EveryCage,
                               LapSections lapSections = LapSections.None)
        {
            StockLength = stockLength;
            LapLongitudinal = lapLongitudinal;
            LapSpiral = lapSpiral;
            LapRing = lapRing;
            MinClearSpacing = minClearSpacing;
            MaxAggregateSize = maxAggregateSize;
            CageSections = cageSections;
            LapSections = lapSections;
            BarPastSizeChange = barPastSizeChange;
            AddedBarsStart = addedBarsStart;
            LapClearSpacing = lapClearSpacing;
            RingDistribution = ringDistribution;
            EveryRingGap = everyRingGap;
            SpiralEndTurns = spiralEndTurns;
            TransverseBelowHead = transverseBelowHead;
            SpiralIntoCap = spiralIntoCap;
            SpiralIntoCapLength = spiralIntoCapLength;
            RoundAsCode = roundAsCode;
            BarShapeReference = barShapeReference;
            KeyPlanPiles = keyPlanPiles;
            Cover = cover;
            Projection = projection;
            ProjectionUnit = projectionUnit;
            Embedment = embedment;
            BottomCover = bottomCover;
            CslTubeDiameter = cslTubeDiameter;
            CslAboveCutOff = cslAboveCutOff;
            SpacerFewest = spacerFewest;
            SpacerSpacing = spacerSpacing;
            OverCasting = overCasting;
            PositionTolerance = positionTolerance;
            VerticalityTolerance = verticalityTolerance;
            ConcreteGrade = Text(concreteGrade);
            Slump = Text(slump);
            ConcreteMethod = Text(concreteMethod);
            ConcreteTests = Text(concreteTests);
            SteelGrade = Text(steelGrade);
            LapGrades = new LapGrades(SteelGrade, ConcreteGrade);
            TestPileTitle = testPileTitle;
            SettingOutPiles = settingOutPiles;
            CoordinateGrid = coordinateGrid;
            BarsPastZoneChange = barsPastZoneChange;
            BarsPastZoneChangeLength = barsPastZoneChangeLength;
            BundleLapStagger = bundleLapStagger;
            MaxLiftedCageLength = maxLiftedCageLength;
            SpiralAtCageJoint = spiralAtCageJoint;
            FullStockBars = fullStockBars;
            DetailingReference = detailingReference;
            ZoneLengths = zoneLengths;
            VaryingLevels = varyingLevels;
        }

        /// <summary>The same settings again, for <see cref="UsablePreferences"/> to change: a project keeps its own as typed.</summary>
        internal PilePreferences Copy() => (PilePreferences)MemberwiseClone();

        private static string Text(string value) => (value ?? string.Empty).Trim();

        private static double OrDefault(double value, double blank) => double.IsNaN(value) ? blank : value;

        /// <summary>The length of a stock bar, mm.</summary>
        public double StockLength { get; internal set; }

        /// <summary>The lap of the longitudinal bars, in bar diameters; NaN when blank, which takes the code's lap.</summary>
        public double LapLongitudinal { get; internal set; }

        /// <summary>The lap of the spiral bars, in bar diameters; NaN when blank, which takes the code's lap.</summary>
        public double LapSpiral { get; internal set; }

        /// <summary>The lap that closes a ring, in bar diameters; NaN when blank, which takes the spiral's of a small bar.</summary>
        public double LapRing { get; internal set; }

        /// <summary>The minimum clear spacing of the longitudinal bars, mm.</summary>
        public double MinClearSpacing { get; internal set; }

        /// <summary>Maximum aggregate size, mm. NaN means unknown.</summary>
        public double MaxAggregateSize { get; }

        /// <summary>Ordinary section frequency.</summary>
        public CageSections CageSections { get; }

        /// <summary>Which laps to detail.</summary>
        public LapSections LapSections { get; }

        // #1222, #1692. EN 1536 7.5.2.6–7: the 80 mm allowance applies along the lap only.
        // The project treats 100 as the default. Any other specified minimum holds everywhere.
        internal double LapMinimumSpacing => MinClearSpacing == DefaultMinClearSpacing && MaxAggregateSize > 0 && MaxAggregateSize <= 20
            ? 80 : MinClearSpacing;

        /// <summary>The cover a type that gives none takes, mm; NaN when blank or unreadable.</summary>
        public double Cover { get; }

        /// <summary>Which bar runs on where the bar size changes, by one lap of the larger bar; a value outside the enum is refused.</summary>
        public BarPastSizeChange BarPastSizeChange { get; internal set; }

        /// <summary>Where longitudinal bars added going down start; a value outside the enum is refused.</summary>
        public AddedBarsStart AddedBarsStart { get; internal set; }

        /// <summary>How S-01 counts the bars at a lap; a value outside the enum is refused.</summary>
        public LapClearSpacing LapClearSpacing { get; internal set; }

        /// <summary>How a ring zone's rings are spread; a value outside the enum is refused.</summary>
        public RingDistribution RingDistribution { get; internal set; }

        /// <summary>Whether to report a differing last gap even when the other ring gaps match.</summary>
        public bool EveryRingGap { get; }

        /// <summary>The spiral's extra turns at its ends; a value outside the enum is refused.</summary>
        public SpiralEndTurns SpiralEndTurns { get; internal set; }

        /// <summary>Continue the head spiral and rings as separate bars in the cap.</summary>
        public bool SpiralIntoCap { get; internal set; }

        /// <summary>A new project or a blank cell starts the first ring and turn below the head.</summary>
        public const bool DefaultTransverseBelowHead = true;

        /// <summary>Whether to start below the head. Null denotes a refused value.</summary>
        public bool? TransverseBelowHead { get; internal set; }

        /// <summary>Minimum depth of the first ring and spiral turn below the pile head, mm.</summary>
        internal double FirstTransverseDepth => TransverseBelowHead == false ? 0 : FirstTransverseBelowHead;

        /// <summary>Height above cut-off in mm. A blank (NaN) leaves 75 mm below the shortest projecting bar.</summary>
        public double SpiralIntoCapLength { get; internal set; }

        /// <summary>
        /// Whether the schedule rounds as its bar-shapes reference says (#1556: the owner's check box beside the code,
        /// -7964274316, ticked in a new project, -7964322326): every cut length up to the reference's
        /// <see cref="BarShapes.LengthStep"/>, and every dimension in mm to its <see cref="BarShapes.DimensionStep"/>
        /// (<see cref="DimensionStep"/>). False takes the place of #670's 1 mm step: the cut lengths go up to the whole mm,
        /// so that no bar is short, and the dimensions stay as they are worked out. Null is a box neither ticked nor cleared:
        /// V-01 refuses it, as it refused #670's step outside its choices, and stops every bar, so no length is rounded by it.
        /// </summary>
        public bool? RoundAsCode { get; internal set; }

        /// <summary>
        /// The box a new project is made with, and the box a blank cell reads as: ticked (#1556, the owner's
        /// «مُعلَّمة (مُوصى به)», -7964322326). One decider: Settings writes it at creation, the reading gives it a blank cell,
        /// and a project that gives no box takes it.
        /// </summary>
        public const bool DefaultRoundAsCode = true;

        /// <summary>
        /// The step every bar's cut length is rounded up to, mm: the reference's <see cref="BarShapes.LengthStep"/> while
        /// <see cref="RoundAsCode"/> is true, else 1. A bar's count does not change with it (#670).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <see cref="RoundAsCode"/>, with a <see cref="BarShapeReference"/> RebarX does not have.
        /// </exception>
        public int CutLengthStep
        {
            get { return RoundAsCode == true ? BarShapes.LengthStep(BarShapeReference) : 1; }
        }

        /// <summary>
        /// The step the schedule's dimensions in mm go to: the reference's <see cref="BarShapes.DimensionStep"/> while
        /// <see cref="RoundAsCode"/> is true, else 0, for dimensions left as they are worked out (#1556). Each goes to the multiple
        /// on the side that keeps its bar in place: the schedule says which (<see cref="PileSchedule.Build"/>).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <see cref="RoundAsCode"/>, with a <see cref="BarShapeReference"/> RebarX does not have.
        /// </exception>
        public int DimensionStep
        {
            get { return RoundAsCode == true ? BarShapes.DimensionStep(BarShapeReference) : 0; }
        }

        /// <summary>The standard the bar shapes are read from; a value outside the enum is refused.</summary>
        public BarShapeReference BarShapeReference { get; internal set; }

        /// <summary>Which piles the drawing sheet's key plan shows; a value outside the enum is refused.</summary>
        public KeyPlanPiles KeyPlanPiles { get; internal set; }

        /// <summary>
        /// A bar type's lap for a bar, in bar diameters: its typed preference, or where that is blank the code's for the bar
        /// and the project's steel and concrete (<see cref="LapGrades.LapInBars"/>; #1368, #1527, #1800).
        /// </summary>
        /// <param name="role">The bar type.</param>
        /// <param name="bar">The bar diameter, mm.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="role"/> is not one of the enum's values.</exception>
        public double LapInBars(BarRole role, double bar)
        {
            double typed = TypedLap(role);
            return double.IsNaN(typed) ? LapGrades.LapInBars(role, bar) : typed;
        }

        /// <summary>
        /// A bar's lap, mm: <see cref="LapInBars"/> times the bar. A typed lap is that alone, and K-03 refuses one shorter
        /// than <see cref="MinimumLap"/>; a blank one is raised to <see cref="MinimumLap"/> for a longitudinal or spiral bar,
        /// and a ring's has no minimum (#1368). The schedule cuts every bar with it, and sheet 2's notes print it (#1450).
        /// </summary>
        /// <param name="role">The bar type.</param>
        /// <param name="bar">The bar diameter, mm.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="role"/> is not one of the enum's values.</exception>
        public double LapLength(BarRole role, double bar)
        {
            double length = LapInBars(role, bar) * bar;
            if (!double.IsNaN(TypedLap(role)) || role == BarRole.Ring) return length;
            return Math.Max(MinimumLap, length);
        }

        /// <summary>
        /// How much longer than a single bar's a blank longitudinal lap is in a bundle of <paramref name="bundle"/> bars: 20 %
        /// for three, nothing for a pair or a bar alone (ACI 318-25 §25.6.1.5, §25.6.1.7; the coordinator's ruling on #1580). A
        /// typed lap never changes, so for it this is 1.
        /// </summary>
        /// <param name="bundle">The bars in the bundle; 1 or NaN for single bars.</param>
        public double BundleLapFactor(double bundle)
        {
            return double.IsNaN(LapLongitudinal) && bundle == 3 ? BundleOfThreeLap : 1;
        }

        /// <summary>
        /// The settings a bar's lap is read from: these; or, where a typed lap leaves too little of the stock bar (<see cref="Cuts"/>),
        /// these with that lap blank (K-01, #1839). The schedule and the sheet's notes both read it here.
        /// </summary>
        internal PilePreferences LapSource(BarRole role, double bar)
        {
            if (role == BarRole.Ring || double.IsNaN(TypedLap(role)) || Cuts(LapLength(role, bar))) return this;
            PilePreferences blank = Copy();
            if (role == BarRole.Longitudinal) blank.LapLongitudinal = double.NaN;
            else blank.LapSpiral = double.NaN;
            return blank;
        }

        /// <summary>
        /// Whether the lap leaves at least <see cref="PilePreferences.LeastLeftOfStock"/> mm of each stock bar.
        /// </summary>
        internal bool Cuts(double lap)
        {
            return StockLength - lap >= LeastLeftOfStock - BarCutting.Tolerance;
        }

        /// <summary>The bar type's lap as typed, in bar diameters; NaN when blank.</summary>
        private double TypedLap(BarRole role)
        {
            switch (role)
            {
                case BarRole.Longitudinal:
                    return LapLongitudinal;
                case BarRole.Spiral:
                    return LapSpiral;
                case BarRole.Ring:
                    return LapRing;
                default:
                    throw new ArgumentOutOfRangeException(nameof(role), role, "RebarX has no such bar type.");
            }
        }

        /// <summary>
        /// The extra turns the spiral takes at each of its two ends: 1.5 with
        /// <see cref="mbi.rebarx.core.SpiralEndTurns.OneAndAHalf"/> (ACI 318-19 §25.7.3.4, from secondary sources; the owner's
        /// default, #231 issuecomment-7550283817), and none otherwise. The schedule winds them onto its top and bottom spiral
        /// zones, and sheet 2's notes print them (#1450).
        /// </summary>
        public double SpiralExtraTurns
        {
            get { return SpiralEndTurns == SpiralEndTurns.OneAndAHalf ? 1.5 : 0; }
        }

        /// <summary>
        /// Projection above cut-off in the selected unit. A blank (NaN) uses the bar's tension development length.
        /// </summary>
        public double Projection { get; internal set; }

        /// <summary>The project-wide unit for the main bars' projection.</summary>
        public ProjectionUnit ProjectionUnit { get; internal set; }

        /// <summary>Extension in mm for a bar reaching the cut-off, before stock cutting or rounding.</summary>
        internal double ProjectionInMm(double diameter, bool spaced, int bundle) =>
            diameter <= 0 ? 0 : double.IsNaN(Projection) ? LapGrades.DevelopmentMm(diameter, spaced, bundle) :
            ProjectionUnit == ProjectionUnit.Millimetres ? Projection : Projection * diameter;

        /// <summary>
        /// How far every pile's head enters its cap, mm (#788, issuecomment-7836615841): the cap's soffit is the cut-off less
        /// it, and its top the soffit and the cap's thickness. NaN when blank, which is none.
        /// </summary>
        public double Embedment { get; internal set; }

        /// <summary>
        /// The cover a pile cap keeps over a main bar's end, mm: 50 over 16 mm, and 40 to 16 mm (ACI 318-19 Table 20.5.1.3.1 and SBC
        /// 304-CR-18 Table 20.6.1.3.1, concrete in contact with ground; #1747). RebarX holds no cover of the cap's own; one would win.
        /// </summary>
        internal static double CapTopCover(double bar) => bar > 16 ? 50 : 40;

        /// <summary>
        /// The bottom cover a type that gives none takes, mm (#1304), as given; NaN when blank, which takes
        /// <see cref="DefaultBottomCover"/>.
        /// </summary>
        public double BottomCover { get; }

        // #1132's inputs (#1488). Each number is held as given, NaN when blank; its ...OrDefault is the value as typed, or
        // the default where it is blank. V-01 refuses a typed value out of range, but the ...OrDefault still returns it: a
        // calculator reads the schedule's CheckedInputs, which hold none for a refused one.

        /// <summary>The CSL tubes' outside diameter, mm, as given; NaN when blank.</summary>
        public double CslTubeDiameter { get; }

        /// <summary>The CSL tubes' outside diameter, mm: <see cref="mbi.rebarx.core.CslTubes.DefaultTubeDiameter"/> when blank.</summary>
        public double CslTubeDiameterOrDefault => OrDefault(CslTubeDiameter, mbi.rebarx.core.CslTubes.DefaultTubeDiameter);

        /// <summary>How far the CSL tubes run above the cut-off, mm, as given; NaN when blank.</summary>
        public double CslAboveCutOff { get; }

        /// <summary>How far the CSL tubes run above the cut-off, mm: <see cref="mbi.rebarx.core.CslTubes.DefaultAboveCutOff"/> when blank.</summary>
        public double CslAboveCutOffOrDefault => OrDefault(CslAboveCutOff, mbi.rebarx.core.CslTubes.DefaultAboveCutOff);

        /// <summary>The fewest spacers a level takes, as given; NaN when blank.</summary>
        public double SpacerFewest { get; }

        /// <summary>The fewest spacers a level takes: <see cref="Spacers.DefaultFewestPerLevel"/> when blank.</summary>
        public double SpacerFewestOrDefault => OrDefault(SpacerFewest, Spacers.DefaultFewestPerLevel);

        /// <summary>The most that two levels of spacers stand apart, mm, as given; NaN when blank.</summary>
        public double SpacerSpacing { get; }

        /// <summary>The most that two levels of spacers stand apart, mm: <see cref="Spacers.DefaultLevelSpacing"/> when blank.</summary>
        public double SpacerSpacingOrDefault => OrDefault(SpacerSpacing, Spacers.DefaultLevelSpacing);

        /// <summary>The concrete cast above the cut-off, mm, as given; NaN when blank.</summary>
        public double OverCasting { get; }

        /// <summary>The concrete cast above the cut-off, mm: <see cref="PileLevels.DefaultOverCasting"/> when blank.</summary>
        public double OverCastingOrDefault => OrDefault(OverCasting, PileLevels.DefaultOverCasting);

        /// <summary>The position tolerance, mm, as given; NaN when blank.</summary>
        public double PositionTolerance { get; }

        /// <summary>The position tolerance, mm: <see cref="DefaultPositionTolerance"/> when blank.</summary>
        public double PositionToleranceOrDefault => OrDefault(PositionTolerance, DefaultPositionTolerance);

        /// <summary>The verticality tolerance, the N of 1:N, as given; NaN when blank.</summary>
        public double VerticalityTolerance { get; }

        /// <summary>The verticality tolerance, the N of 1:N: <see cref="DefaultVerticalityTolerance"/> when blank.</summary>
        public double VerticalityToleranceOrDefault => OrDefault(VerticalityTolerance, DefaultVerticalityTolerance);

        /// <summary>The concrete's grade, trimmed; empty when not given.</summary>
        public string ConcreteGrade { get; }

        /// <summary>The concrete's slump, trimmed; empty when not given.</summary>
        public string Slump { get; }

        /// <summary>The piling method, trimmed; empty when not given.</summary>
        public string ConcreteMethod { get; }

        /// <summary>The pile tests, trimmed; empty when not given.</summary>
        public string ConcreteTests { get; }

        /// <summary>The steel grade, trimmed; empty when not given (a new project starts with <see cref="DefaultSteelGrade"/>).</summary>
        public string SteelGrade { get; }

        /// <summary>The two grades as the blank laps read them (#1527, #1800).</summary>
        public LapGrades LapGrades { get; }

        /// <summary>How a test pile type's sheet is titled; a value outside the enum is refused.</summary>
        public TestPileTitle TestPileTitle { get; }

        /// <summary>Where a zone's length stands on the drawing; a value outside the enum is refused.</summary>
        public ZoneLengths ZoneLengths { get; }

        /// <summary>How levels are written where the piles' cut-offs differ; a value outside the enum is refused.</summary>
        public VaryingLevels VaryingLevels { get; }

        /// <summary>Which piles the setting-out table lists; a value outside the enum is refused.</summary>
        public SettingOutPiles SettingOutPiles { get; }

        /// <summary>The grid the setting-out table's E and N are on; a value outside the enum is refused.</summary>
        public CoordinateGrid CoordinateGrid { get; }

        /// <summary>
        /// How far the longitudinal bars that stop where a zone has fewer bars run past the zone above (#1494); a value
        /// outside the enum is refused.
        /// </summary>
        public BarsPastZoneChange BarsPastZoneChange { get; internal set; }

        /// <summary>
        /// That run, mm, when <see cref="BarsPastZoneChange"/> is <see cref="mbi.rebarx.core.BarsPastZoneChange.TypedLength"/>;
        /// NaN when blank.
        /// </summary>
        public double BarsPastZoneChangeLength { get; internal set; }

        /// <summary>How far apart the laps of a bundle's bars are staggered (#1501); a value outside the enum is refused.</summary>
        public BundleLapStagger BundleLapStagger { get; internal set; }

        /// <summary>
        /// The longest cage the crane lifts alone, mm, the bars' projection counted (#1222); NaN when blank. A longer cage is made
        /// in more, which <see cref="CageLimit"/> decides.
        /// </summary>
        public double MaxLiftedCageLength { get; internal set; }

        /// <summary>What joins the spirals of two cages where they meet (#1222); a value outside the enum is refused.</summary>
        public SpiralAtCageJoint SpiralAtCageJoint { get; internal set; }

        /// <summary>The end of the pile the main bars' full stock bars start from (#1222).</summary>
        public FullStockBars FullStockBars { get; internal set; }

        /// <summary>The one code a pile's cage is checked against, D-01 to D-08 (#1522, the owner's «A مرجع واحد»).</summary>
        public DetailingReference DetailingReference { get; internal set; }

        /// <summary>Whether the upper of two cages' spirals laps the lower one's.</summary>
        internal bool SpiralLapsAtJoint => SpiralAtCageJoint != SpiralAtCageJoint.ClosingTurns;

        /// <summary>
        /// The closing turns on each side of a cage joint: 1.5 where <see cref="SpiralAtCageJoint"/> asks for them, whatever
        /// <see cref="SpiralEndTurns"/> says of the pile's own two ends, and none otherwise.
        /// </summary>
        internal double SpiralJointTurns => SpiralAtCageJoint == SpiralAtCageJoint.Lap ? 0 : 1.5;

        /// <summary>The longest cage, mm: <see cref="MaxLiftedCageLength"/>, or the stock length where it is blank (#1222).</summary>
        public double CageLimit => OrDefault(MaxLiftedCageLength, StockLength);
    }

    /// <summary>One pile type: the pile and its cage.</summary>
    public sealed class PileTypeRow
    {
        /// <summary>Creates a pile type.</summary>
        /// <param name="row">The 0-based row in the types table; -1 when built in code.</param>
        /// <param name="mark">The type's mark, such as "P1"; it starts every bar mark of the type.</param>
        /// <param name="diameter">The pile's diameter, mm.</param>
        /// <param name="cover">
        /// The clear cover to the spiral, mm; null when left blank, so the type takes the preferences' cover.
        /// </param>
        /// <param name="cageLength">The cage's length, mm.</param>
        /// <param name="piles">
        /// The number of piles of the type, a whole number, as typed; null when left blank. A type with rows in the piles
        /// table is counted from them, and this number is only compared with them (P-06).
        /// </param>
        /// <param name="bottomCover">
        /// The clear cover from the cage's bottom to the toe, mm; null when left blank, so the type takes the preferences'
        /// bottom cover (#1304).
        /// </param>
        /// <param name="cslTubes">
        /// The CSL tube count, a whole number, as typed; null when blank, so the type takes <see cref="mbi.rebarx.core.CslTubes.Count"/>'s rule (#1132).
        /// </param>
        /// <param name="testPile">Whether the type is a test pile (#1132), No when blank; a value outside the enum is refused.</param>
        public PileTypeRow(int row, string mark, double diameter, double? cover, double cageLength, double? piles,
                           double? bottomCover = null, double? cslTubes = null, TestPile testPile = TestPile.No)
        {
            Row = row;
            Mark = mark;
            Diameter = diameter;
            Cover = cover;
            CageLength = cageLength;
            Piles = piles;
            BottomCover = bottomCover;
            CslTubes = cslTubes;
            TestPile = testPile;
        }

        /// <summary>The 0-based row in the types table; -1 when built in code.</summary>
        public int Row { get; }

        /// <summary>The type's mark, as typed.</summary>
        public string Mark { get; }

        /// <summary>The pile's diameter, mm.</summary>
        public double Diameter { get; }

        /// <summary>The clear cover to the spiral, mm, as typed; null when blank: the type takes the preferences' cover.</summary>
        public double? Cover { get; }

        /// <summary>The cage's length, mm.</summary>
        public double CageLength { get; }

        /// <summary>
        /// The number of piles of the type, as typed; a whole number when valid, null when blank. The schedule's totals use
        /// it only when the piles table has no row of the type; otherwise they use the rows (#310 issuecomment-7747486697,
        /// «من Piles إن وُجدت صفوف»).
        /// </summary>
        public double? Piles { get; }

        /// <summary>The bottom cover, mm, as typed; null when blank: the type takes the preferences' bottom cover.</summary>
        public double? BottomCover { get; }

        /// <summary>The CSL tube count, as typed; null when blank: the type takes the rule's count (#1132).</summary>
        public double? CslTubes { get; }

        /// <summary>Whether the type is a test pile (#1132), No when blank; a value outside the enum is refused.</summary>
        public TestPile TestPile { get; }
    }

    /// <summary>A stretch of one pile type's cage where one bar type keeps the same arrangement.</summary>
    public abstract class PileZoneRow
    {
        internal PileZoneRow(int row, string type, double from, double to, double bar)
        {
            Row = row;
            Type = type;
            From = from;
            To = to;
            Bar = bar;
        }

        /// <summary>The 0-based row in the zone's table; -1 when built in code.</summary>
        public int Row { get; }

        /// <summary>The pile type's mark, as typed.</summary>
        public string Type { get; }

        /// <summary>Where the zone starts, mm down from the top of the cage.</summary>
        public double From { get; }

        /// <summary>Where the zone ends, mm down from the top of the cage.</summary>
        public double To { get; }

        /// <summary>The bar diameter, mm.</summary>
        public double Bar { get; }

        internal abstract BarRole Role { get; }

        internal abstract string Table { get; }
    }

    /// <summary>A longitudinal zone: how many bars of which size.</summary>
    public sealed class LongitudinalZoneRow : PileZoneRow
    {
        /// <summary>Creates a longitudinal zone.</summary>
        /// <param name="row">The 0-based row in the longitudinal zones table; -1 when built in code.</param>
        /// <param name="type">The pile type's mark.</param>
        /// <param name="from">Where the zone starts, mm down from the top of the cage.</param>
        /// <param name="to">Where the zone ends, mm down from the top of the cage.</param>
        /// <param name="count">The number of bars, a whole number.</param>
        /// <param name="bar">The bar diameter, mm.</param>
        /// <param name="barsPerBundle">
        /// How many of the bars are bundled side by side, a whole number 1 to <see cref="PileTables.MaxBarsPerBundle"/> that
        /// divides <paramref name="count"/>; NaN when blank, single bars (#1501).
        /// </param>
        /// <param name="raiseLapBy">
        /// How far the lap at the zone's end, where the bar size changes, is raised, mm; null when blank, NaN when not a number (#1628).
        /// </param>
        public LongitudinalZoneRow(int row, string type, double from, double to, double count, double bar,
                                   double barsPerBundle = double.NaN, double? raiseLapBy = null)
            : base(row, type, from, to, bar)
        {
            Count = count;
            BarsPerBundle = barsPerBundle;
            RaiseLapBy = raiseLapBy;
        }

        /// <summary>The number of bars, as read; a whole number when valid.</summary>
        public double Count { get; }

        /// <summary>
        /// How many of the bars are bundled side by side, as read; NaN when blank, single bars (#1501). The zone's places are
        /// <see cref="Count"/> divided by it.
        /// </summary>
        public double BarsPerBundle { get; }

        /// <summary>How far the lap at the zone's end is raised, mm, as read; null when blank (#1628).</summary>
        public double? RaiseLapBy { get; }

        internal override BarRole Role
        {
            get { return BarRole.Longitudinal; }
        }

        internal override string Table
        {
            get { return PileTables.Longitudinal; }
        }
    }

    /// <summary>A spiral zone: the bar and the pitch. Each zone is its own run of bars (#231).</summary>
    public sealed class SpiralZoneRow : PileZoneRow
    {
        /// <summary>Creates a spiral zone.</summary>
        /// <param name="row">The 0-based row in the spiral zones table; -1 when built in code.</param>
        /// <param name="type">The pile type's mark.</param>
        /// <param name="from">Where the zone starts, mm down from the top of the cage.</param>
        /// <param name="to">Where the zone ends, mm down from the top of the cage.</param>
        /// <param name="bar">The bar diameter, mm.</param>
        /// <param name="pitch">The pitch, mm: the advance of one turn.</param>
        public SpiralZoneRow(int row, string type, double from, double to, double bar, double pitch)
            : base(row, type, from, to, bar)
        {
            Pitch = pitch;
        }

        /// <summary>The pitch, mm.</summary>
        public double Pitch { get; }

        internal override BarRole Role
        {
            get { return BarRole.Spiral; }
        }

        internal override string Table
        {
            get { return PileTables.Spiral; }
        }
    }

    /// <summary>A ring zone: the bar and the spacing of the stiffener rings.</summary>
    public sealed class RingZoneRow : PileZoneRow
    {
        /// <summary>Creates a ring zone.</summary>
        /// <param name="row">The 0-based row in the ring zones table; -1 when built in code.</param>
        /// <param name="type">The pile type's mark.</param>
        /// <param name="from">Where the zone starts, mm down from the top of the cage.</param>
        /// <param name="to">Where the zone ends, mm down from the top of the cage.</param>
        /// <param name="bar">The bar diameter, mm.</param>
        /// <param name="spacing">The spacing of the rings, mm.</param>
        public RingZoneRow(int row, string type, double from, double to, double bar, double spacing)
            : base(row, type, from, to, bar)
        {
            Spacing = spacing;
        }

        /// <summary>The spacing of the rings, mm.</summary>
        public double Spacing { get; }

        internal override BarRole Role
        {
            get { return BarRole.Ring; }
        }

        internal override string Table
        {
            get { return PileTables.Rings; }
        }
    }

    /// <summary>
    /// One pile: one of its type's piles, which the schedule counts whatever it gives (#310 issuecomment-7747486697). Its
    /// coordinates pass through to the shop drawing, and its levels are checked against its type's cage (P-05).
    /// </summary>
    public sealed class PileRow
    {
        /// <summary>Creates a pile.</summary>
        /// <param name="row">The 0-based row in the piles table; -1 when built in code.</param>
        /// <param name="mark">The pile's mark.</param>
        /// <param name="type">The pile type's mark.</param>
        /// <param name="x">The easting, m; null when not given.</param>
        /// <param name="y">The northing, m; null when not given.</param>
        /// <param name="cutOff">The cut-off level, m; null when not given.</param>
        /// <param name="toe">The toe level, m; null when not given.</param>
        /// <param name="onKeyPlan">Whether the pile is one of the chosen piles of a key plan; a value outside the enum is refused.</param>
        /// <param name="cap">The name of the pile cap the pile stands under; null or blank when it stands under none.</param>
        /// <param name="platform">The working platform's level, m; null when not given, so none is drawn (#1132).</param>
        public PileRow(int row, string mark, string type, double? x, double? y, double? cutOff, double? toe,
                       OnKeyPlan onKeyPlan = OnKeyPlan.No, string cap = null, double? platform = null)
        {
            Cap = cap;
            Platform = platform;
            OnKeyPlan = onKeyPlan;
            Row = row;
            Mark = mark;
            Type = type;
            X = x;
            Y = y;
            CutOff = cutOff;
            Toe = toe;
        }

        /// <summary>The 0-based row in the piles table; -1 when built in code.</summary>
        public int Row { get; }

        /// <summary>The pile's mark, as typed.</summary>
        public string Mark { get; }

        /// <summary>The pile type's mark, as typed.</summary>
        public string Type { get; }

        /// <summary>The easting, m; null when not given.</summary>
        public double? X { get; }

        /// <summary>The northing, m; null when not given.</summary>
        public double? Y { get; }

        /// <summary>The cut-off level, m; null when not given.</summary>
        public double? CutOff { get; }

        /// <summary>The toe level, m; null when not given.</summary>
        public double? Toe { get; }

        /// <summary>Whether the pile is one of the chosen piles of a key plan of <see cref="KeyPlanPiles.ChosenPiles"/>.</summary>
        public OnKeyPlan OnKeyPlan { get; }

        /// <summary>
        /// The name of the pile cap the pile stands under, as typed, one of the pile caps table's (#788); null or blank when
        /// it stands under none.
        /// </summary>
        public string Cap { get; }

        /// <summary>The working platform's level, m; null when not given (#1132).</summary>
        public double? Platform { get; }

        /// <summary>
        /// The pile has a place on a plan, for P-04 and the key plan alike, when its X and Y are both given and finite: one
        /// alone places no pile, and a cell that holds no number reaches the core as NaN.
        /// </summary>
        public bool HasCoordinates
        {
            get
            {
                return X.HasValue && Y.HasValue
                       && !double.IsNaN(X.Value) && !double.IsInfinity(X.Value)
                       && !double.IsNaN(Y.Value) && !double.IsInfinity(Y.Value);
            }
        }
    }

    /// <summary>
    /// One pile cap: its name, which the piles that stand under it give, and its thickness (#788, the owner's «جدول Pile caps
    /// (مُوصى به)», issuecomment-7836615841: «كل مجموعة خوازيق فى pile cap هيكون اكيد لهم نفس سمك pile cap»).
    /// </summary>
    public sealed class PileCapRow
    {
        /// <summary>Creates a pile cap.</summary>
        /// <param name="row">The 0-based row in the pile caps table; -1 when built in code.</param>
        /// <param name="cap">The cap's name, such as "PC1".</param>
        /// <param name="thickness">The cap's thickness, mm; NaN when blank or unreadable, which V-01 refuses.</param>
        public PileCapRow(int row, string cap, double thickness)
        {
            Row = row;
            Cap = cap;
            Thickness = thickness;
        }

        /// <summary>The 0-based row in the pile caps table; -1 when built in code.</summary>
        public int Row { get; }

        /// <summary>The cap's name, as typed; a pile names it as a type is named, trimmed and ignoring case.</summary>
        public string Cap { get; }

        /// <summary>The cap's thickness, mm.</summary>
        public double Thickness { get; }
    }

    /// <summary>
    /// Everything the piles calculation reads, as the tables give it. A number it reads that is blank or unreadable is
    /// passed as NaN, which V-01 reports; 0 is a value, not a blank. A pile's coordinates and levels may be left out, and
    /// are null when not given; a level given but unreadable is NaN, which V-01 reports.
    /// </summary>
    public sealed class PileProject
    {
        /// <summary>Creates the input; a null list is an empty table.</summary>
        /// <param name="preferences">The project's values.</param>
        /// <param name="types">The pile types.</param>
        /// <param name="longitudinal">The longitudinal zones.</param>
        /// <param name="spiral">The spiral zones.</param>
        /// <param name="rings">The ring zones.</param>
        /// <param name="piles">The piles.</param>
        /// <param name="caps">The pile caps; null, as a project without the table, is none.</param>
        /// <param name="projectNameFits">Whether the name fits its sheet block. Omit when unknown.</param>
        /// <param name="titleOverflows">Cells that exceed their sheet boxes and any shortened text printed instead.</param>
        public PileProject(PilePreferences preferences, IEnumerable<PileTypeRow> types,
                           IEnumerable<LongitudinalZoneRow> longitudinal, IEnumerable<SpiralZoneRow> spiral,
                           IEnumerable<RingZoneRow> rings, IEnumerable<PileRow> piles, IEnumerable<PileCapRow> caps = null,
                           bool projectNameFits = true,
                           Func<IEnumerable<PileTypeSchedule>, IEnumerable<(SourceRef Cell, string Printed)>> titleOverflows = null)
        {
            if (preferences == null) throw new ArgumentNullException(nameof(preferences));
            Preferences = preferences;
            Types = Copy(types);
            Longitudinal = Copy(longitudinal);
            Spiral = Copy(spiral);
            Rings = Copy(rings);
            Piles = Copy(piles);
            Caps = Copy(caps);
            ProjectNameFits = projectNameFits;
            TitleOverflows = titleOverflows ?? (_ => Array.Empty<(SourceRef, string)>());
        }

        internal Func<IEnumerable<PileTypeSchedule>, IEnumerable<(SourceRef Cell, string Printed)>> TitleOverflows { get; }

        /// <summary>Whether the name fits its sheet block. True when the interface cannot measure it.</summary>
        public bool ProjectNameFits { get; }

        /// <summary>The project's values.</summary>
        public PilePreferences Preferences { get; }

        /// <summary>The pile types, in table order.</summary>
        public IReadOnlyList<PileTypeRow> Types { get; }

        /// <summary>The longitudinal zones, in table order.</summary>
        public IReadOnlyList<LongitudinalZoneRow> Longitudinal { get; }

        /// <summary>The spiral zones, in table order.</summary>
        public IReadOnlyList<SpiralZoneRow> Spiral { get; }

        /// <summary>The ring zones, in table order.</summary>
        public IReadOnlyList<RingZoneRow> Rings { get; }

        /// <summary>The piles, in table order.</summary>
        public IReadOnlyList<PileRow> Piles { get; }

        /// <summary>The pile caps, in table order.</summary>
        public IReadOnlyList<PileCapRow> Caps { get; }

        private static IReadOnlyList<T> Copy<T>(IEnumerable<T> rows) where T : class
        {
            var list = (rows ?? Enumerable.Empty<T>()).ToList();
            if (list.Any(r => r == null)) throw new ArgumentException("A table holds a null row.", nameof(rows));
            return new ReadOnlyCollection<T>(list);
        }
    }
}
