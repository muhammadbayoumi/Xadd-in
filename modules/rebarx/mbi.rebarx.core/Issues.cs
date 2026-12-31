using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>
    /// The order and values of Xadd-in's <c>ValidationSeverity</c> (mbiXaddin/Core/Validation/Validation.cs), without
    /// Critical: nothing stops the whole project, as in StationX (owner ruling R4).
    /// </summary>
    public enum IssueSeverity
    {
        /// <summary>Information to act on, or a state. Never counted as an error.</summary>
        Info = 0,

        /// <summary>Computed, but probably a mistake or a risk.</summary>
        Warning = 1,

        /// <summary>The outputs it blocks are not computed.</summary>
        Error = 2,
    }

    /// <summary>The table cell an input came from, so an issue can point at it.</summary>
    public readonly struct SourceRef
    {
        /// <summary>No cell: an input built in code, as tests do.</summary>
        public static readonly SourceRef None = new SourceRef(null, -1, null);

        /// <summary>Creates a reference to a cell.</summary>
        /// <param name="table">The table's name, one of <see cref="PileTables"/>.</param>
        /// <param name="row">The 0-based row in the read; -1 for the whole table.</param>
        /// <param name="column">The column's name, one of <see cref="PileTables"/>; null for the whole row.</param>
        public SourceRef(string table, int row, string column)
        {
            Table = table;
            Row = row;
            Column = column;
        }

        /// <summary>The table's name; null for <see cref="None"/>.</summary>
        public string Table { get; }

        /// <summary>The 0-based row in the read; -1 for the whole table.</summary>
        public int Row { get; }

        /// <summary>The column's name; null for the whole row.</summary>
        public string Column { get; }
    }

    /// <summary>An output an issue can leave out.</summary>
    public enum OutputKind
    {
        /// <summary>A pile type's longitudinal bars (subject: the type's mark, or null for every type).</summary>
        LongitudinalBars = 0,

        /// <summary>A pile type's spiral bars (subject: the type's mark, or null for every type).</summary>
        SpiralBars = 1,

        /// <summary>A pile type's rings (subject: the type's mark, or null for every type).</summary>
        RingBars = 2,

        /// <summary>The drawing sheet's key plan of the piles (subject: the type's mark, or null for every type) (#736).</summary>
        KeyPlan = 3,
    }

    /// <summary>One output an issue leaves out.</summary>
    public readonly struct OutputKey
    {
        /// <summary>Creates the key of one output.</summary>
        /// <param name="kind">The kind of output.</param>
        /// <param name="subject">Its subject: a pile type's mark; null for every pile type.</param>
        public OutputKey(OutputKind kind, string subject)
        {
            Kind = kind;
            Subject = subject;
        }

        /// <summary>The kind of output.</summary>
        public OutputKind Kind { get; }

        /// <summary>Its subject: a pile type's mark; null for every pile type.</summary>
        public string Subject { get; }
    }

    /// <summary>
    /// A data problem, as data: data problems are issues, never exceptions (STATIONX-DESIGN.md 4.4.1, rule 4, which
    /// RebarX follows). The words come with the window, which knows the cells; the rule ids are in
    /// <see cref="PileRules"/>.
    /// </summary>
    public sealed class Issue
    {
        internal Issue(string ruleId, IssueSeverity severity, IEnumerable<SourceRef> cells,
                       IEnumerable<OutputKey> blocks, IEnumerable<KeyValuePair<string, string>> data)
        {
            if (string.IsNullOrEmpty(ruleId)) throw new ArgumentException("A rule id is required.", nameof(ruleId));
            RuleId = ruleId;
            Severity = severity;
            Cells = new ReadOnlyCollection<SourceRef>((cells ?? Enumerable.Empty<SourceRef>()).ToList());
            Blocks = new ReadOnlyCollection<OutputKey>((blocks ?? Enumerable.Empty<OutputKey>()).ToList());
            // Save Z-02's: a type with no zones yet is not wrong, and has no bars (#1886).
            if (severity == IssueSeverity.Info && Blocks.Count > 0 && ruleId != PileRules.NoZones)
                throw new ArgumentException("An Info leaves no output out.", nameof(blocks));
            var copy = new Dictionary<string, string>(StringComparer.Ordinal);
            if (data != null)
            {
                foreach (var pair in data)
                    copy.Add(pair.Key, pair.Value);
            }
            Data = new ReadOnlyDictionary<string, string>(copy);
        }

        /// <summary>The rule's stable id, such as "Z-01"; printed on the result sheet, never reused.</summary>
        public string RuleId { get; }

        /// <summary>Error, Warning or Info.</summary>
        public IssueSeverity Severity { get; }

        /// <summary>The cells the issue is about; the window selects them.</summary>
        public IReadOnlyList<SourceRef> Cells { get; }

        /// <summary>
        /// The outputs left out because of it, those that need them included (#1839); empty where nothing is left out, as where
        /// a value was replaced, and for every Info.
        /// </summary>
        public IReadOnlyList<OutputKey> Blocks { get; }

        /// <summary>Values for the words, each formatted with the invariant culture.</summary>
        public IReadOnlyDictionary<string, string> Data { get; }
    }

    /// <summary>
    /// The rule ids this assembly raises, in one place: the catalogue of RebarX v0.1 for piles (#231). Each id is
    /// stable and never reused: L-01 (a count that rises going down) and L-02 (a bar size that changes) were retired
    /// when v0.1 learned to detail both (#231 issuecomment-7517020486), and are not raised again.
    /// </summary>
    public static class PileRules
    {
        /// <summary>
        /// V-01, Warning, an Info for a Pile count left blank on a type with no zones yet (#1886): a number is missing, not finite, or outside its range (data: field, value, min, max, above or whole
        /// where they apply, and used, what was taken in its place, or "blank"; without used, what needs it is left out,
        /// #1839). An Error only for a spiral pitch or ring spacing no more than its bar, whose turns would run into each
        /// other. Also; or the stock length is not a whole number of the cut-length rounding's step (data: field, value,
        /// step; #697); or a longitudinal zone's count is not a whole number of its bars per bundle (data: field = Count,
        /// value, bundle; #1501).
        /// </summary>
        public const string ValueImpossible = "V-01";

        /// <summary>V-02, Warning: a pile type has no mark; the row is left out.</summary>
        public const string TypeWithoutMark = "V-02";

        /// <summary>V-03, Warning: two or more pile types share a mark; the first row is scheduled (#1839).</summary>
        public const string TypeMarkRepeated = "V-03";

        /// <summary>
        /// V-04, Warning: a zone or a pile names a pile type that does not exist; the zone is left out, and the pile belongs
        /// to no type.
        /// </summary>
        public const string UnknownType = "V-04";

        /// <summary>
        /// V-05, Warning: a pile type's mark is longer than <see cref="PileMarks.MaxLength"/>, so its bar marks are cut short to
        /// fit in a cell (data: length, max; #1839). The owner's
        /// answer, 2026-12-16 (#562).
        /// </summary>
        public const string TypeMarkTooLong = "V-05";

        /// <summary>
        /// V-06, Warning: a pile type's cage is shorter than the pile is wide, so its length was likely typed in metres (data:
        /// cage, diameter). It leaves nothing out. The limit is the session's own: no code gives one (#1839, the coordinator's
        /// ruling on case 13).
        /// </summary>
        public const string CageShorterThanDiameter = "V-06";

        /// <summary>V-07, Warning: the project name or another sheet field does not fit its box. Stops nothing.</summary>
        public const string ProjectNameTooLong = "V-07";

        /// <summary>
        /// Z-01 warns when a role's zones end short of or past the cage. Keep the entered lengths (#1839).
        /// Data gives the interval (from, to), problem = uncovered or beyond, and pastToe in mm where known.
        /// Explicit spans that overlap or leave a gap before another zone are still an Error.
        /// </summary>
        public const string ZonesDoNotCover = "Z-01";

        /// <summary>Z-02, Warning: a pile type has no longitudinal or no spiral zones, an Info while it has no zones of any kind (#1886); or all its spiral or ring zones end above the level
        /// the first one may stand at, so none is made (data: cage, its length; first, that level); or the toe leaves them no room (data: toe, its depth; by, "levels" or "cover", which sets it; #2490).
        /// The other bars are made (#1839).</summary>
        public const string NoZones = "Z-02";

        /// <summary>
        /// Z-03, Warning: where two neighbouring longitudinal zones meet and either bundles its bars, a bar that goes on would
        /// change its place, or the bar size changes (data: problem = places or size; from, where the zone below starts;
        /// above and below, the two counts; aboveBundle and belowBundle, their bars per bundle). Continuing bars keep
        /// their places and lap at size changes. Spacing and physical clashes are checked separately (#1579).
        /// </summary>
        public const string BundleChange = "Z-03";

        /// <summary>Z-04, Warning, for the bars laid are not those typed (#2470): main bars continue through a short zone (#1618, #1716, #1822).
        /// Data: type, from, to, typed and actual counts. When the size changes, typedBar and bar give the two sizes
        /// and the source is the zone's Bar. Otherwise the source is Count.</summary>
        public const string BarsContinue = "Z-04";

        /// <summary>
        /// Z-05, Warning: a ring zone places no ring, while others of its type do (#1594). Data: type; from, to; spacing; first, the
        /// level its first ring would stand at; problem = shared, the zone above has a ring there and the next is past this
        /// zone's end, head, the zone ends above that level, or toe, its rings would stand lower than 75 above the toe, first then giving that level (#1561). The cells are its spacing and its end, or its end alone.
        /// </summary>
        public const string EmptyRingZone = "Z-05";

        /// <summary>
        /// Z-06, Warning: the spiral and the rings end 75 mm above the pile's toe, higher than the cage, whose main bars go on to its end
        /// (#1561). Data: type; gap, the cage's end above the toe, mm; last, the lowest level they may stand at; cage, its length; by, levels where the
        /// piles' toes decide and cover where none is given; part, spiral, rings or both, those that moved. The cells are the shortest piles' Toe, or the bottom cover's, then the cage length.
        /// </summary>
        public const string TransverseAboveToe = "Z-06";

        /// <summary>
        /// Z-07, Warning: a spiral pitch rounded down. One per type on the affected Pitch cells.
        /// Data: type, step, zones, then fromN, toN, pitchN and usedN for each zone, numbered from 1.
        /// </summary>
        public const string SpiralPitchRounded = "Z-07";

        /// <summary>
        /// Z-08, Warning: a spiral zone makes no turn while another does. One per type and end on the affected To cells.
        /// Data: type, problem (head or toe), first (the limiting level), zones, then fromN and toN, numbered from 1.
        /// </summary>
        public const string EmptySpiralZone = "Z-08";

        /// <summary>Z-09, Warning on Spacing. Each zone whose gaps all differ from its typed spacing, with that spacing and its first gap, grouped by type.</summary>
        public const string RingGapsDiffer = "Z-09";

        /// <summary>On request, the last differing gap in each ring zone not reported by Z-09. Warning on Spacing.</summary>
        public const string LastRingGapDiffers = "Z-12";

        /// <summary>Z-10, Warning on Count, or on To where a size change's lap is the cause. Bars starting above or stopping below their zone, grouped by type and cause.</summary>
        public const string BarsOutsideZone = "Z-10";

        /// <summary>Z-11, Warning on Settings when ties start at the pile head. Data: type, part (spiral, rings or both), first (recommended depth).</summary>
        public const string TransverseAtHead = "Z-11";

        /// <summary>
        /// Z-13, Warning on To and Spacing: the cage's last ring zone leaves out the ring at the cage's end, since little is left there under the last
        /// whole spacing (#298). Data: type, spacing, bottom (the last ring to the cage's end) and, where the zone is the cage's only one, top (the head to the first ring).
        /// </summary>
        public const string CageEndRingLeftOut = "Z-13";

        /// <summary>Z-14, Warning on To. The shortest overlap at a change of size, the scheduled lap and the number of short lines.</summary>
        public const string ShortSizeLap = "Z-14";

        /// <summary>
        /// F-01, Error for the cage, a Warning for a ring, whose zone is left out (#1839): the bars do not fit inside the pile (data: part = cage, the largest longitudinal bar inside the
        /// spiral; or part = ring, a ring inside the largest longitudinal bar where it sits; room).
        /// </summary>
        public const string NoRoom = "F-01";

        /// <summary>
        /// K-01, Warning: a lap takes half a stock bar or more; it is used as typed, or, where it leaves under 300 mm of the stock
        /// bar (#1903), a blank's is (data: type, role, bar, lap, stock, used; #1839). bar is the size with that lap; it is
        /// not given where only the cutting of a run finds that a lap leaves no room. For a replaced main lap, beside is the longer
        /// length in mm where that bar actually laps beside threes at more than used, and away the shorter
        /// one where used is a bundle of three's and the bar also laps away from threes. Where other sizes also have replaced
        /// laps, others lists them largest first, separated by semicolons. Each row holds comma-separated numbers in mm:
        /// diameter, longest typed lap, shortest finished lap and, only if different, the longer lap beside threes.
        /// The bars are left out only where
        /// the replacement cannot be cut. Or, in
        /// a zone that bundles its bars, the last bar of a bundle starts its first stock bar too short to keep each of its
        /// next laps a stagger or more below the lap of the bundle's first bar above it (data: bundle; stagger, the laps'
        /// stagger, mm; #1501), so the bars are cut without staggering. K-14 reports any actual shortfall.
        /// </summary>
        public const string LapTooLong = "K-01";

        /// <summary>K-02, Warning: a ring is longer than a stock bar (data: length, of the zone's longest ring; stock).</summary>
        public const string RingLongerThanStock = "K-02";

        /// <summary>
        /// K-03, Warning: the lap of the longitudinal bars or of the spiral is shorter than 300 mm with one of a type's bars
        /// (data: type, role, lap, the shortest; minimum). The minimum the owner chose (#231 issuecomment-7550283817): ACI
        /// 318-19's least lap splice (Table 25.5.2.1) and least spiral lap (§25.7.3.6), both from secondary sources. The lap
        /// that closes a ring has none: a welded ring takes its weld length.
        /// </summary>
        public const string LapTooShort = "K-03";

        /// <summary>
        /// K-04, Info: half or more of a longitudinal run's last bar is lap (data: type; mark, the last bar's; length, its
        /// cut length; lap; excess, its length less the lap, which is all it adds to the run; bar; run, the run's length;
        /// stock). It cites the zone the run ends in, by its To (the window's Length), and the stock length. One of the three
        /// cutting notices the owner approved on #1447 («Build as proposed (Rec.)», issuecomment-7950120655): a run cut from
        /// more than one stock bar gets K-04 or K-06, never both.
        /// </summary>
        public const string LastBarHalfLap = "K-04";

        /// <summary>
        /// K-05, Info: a longitudinal run's last bar's lap with the bar above it in its run has a third bar beside it, so the
        /// bar laps two bars at once (data: type; mark; lapped, the bar above; beside, the third bar; from, to, where the
        /// third bar overlaps the lap). Any of the three may share a mark. Once a run, over every bar line: the overlap that starts highest, then the shorter,
        /// then the third bar first in mark order. It cites as K-04 does, the zone of the run the mark is cut from. A full
        /// bar's lap gets none, as #1447's row B is a run's last bar; where any lap crowds the bars, S-01 warns on the same
        /// stretch (#1447).
        /// </summary>
        public const string LapOnLap = "K-05";

        /// <summary>
        /// K-06, Info: a longitudinal run is cut from more than one stock bar, and less than half of its last bar is lap
        /// (data: type; first, the mark of every bar but the last, each a whole stock bar; last, the last bar's mark; bar;
        /// run; stock; laps, how many; from1, to1, from2, to2 and on, where each lap runs, top down). In the run of a
        /// bundle's bar whose laps are staggered and whose first stock bar is cut shorter than a whole one, first is that
        /// bar's mark alone, and full the mark of its whole stock bars, where it has any (#1501); a first bar cut as long as a
        /// whole one is counted with them (#1582's review). It cites as K-04 does (#1447).
        /// </summary>
        public const string RunOverStock = "K-06";

        /// <summary>
        /// K-07, Warning: the steel grade is unknown. Automatic development length and blank laps use
        /// 420 steel (data: grade, as typed; steel, the yield strength used, MPa; #1527).
        /// </summary>
        public const string SteelGradeUnknown = "K-07";

        /// <summary>
        /// K-08, Warning: a lap or projection is blank and the concrete grade needs checking (data: grade, as typed;
        /// problem; concrete, the cylinder strength used, MPa). "unread": it gives no strength, or one over 100 MPa, so
        /// automatic lengths use 30 MPa. "low": it is under <see cref="LapGrades.LeastConcrete"/>, ACI 318-25's least (data
        /// also: least, that least; cube, whether one number was read as a cube's strength), and is used as read (#1800).
        /// </summary>
        public const string ConcreteGradeUnusable = "K-08";

        /// <summary>
        /// K-09, Warning: a lap or projection is blank and the concrete grade is one number, which may be a cylinder's or a
        /// cube's strength: it is read as a cube's, the lower (data: grade, as typed; concrete, the cylinder strength used,
        /// MPa; the owner's answer on #1800).
        /// </summary>
        public const string ConcreteGradeAsCube = "K-09";

        /// <summary>
        /// K-10, Warning: the longitudinal lap is typed, a type bundles its bars in threes with
        /// <see cref="BundleLapStagger.OneLap"/>, ACI's stagger, and the typed lap is shorter than ACI asks of such a bundle: its
        /// blank lap for the project's grades and 20 % more (data: type; bar, the one that asks most in diameters; lap, as
        /// typed, mm; asked, mm; stock, mm; fits, whether the stock bars can take the lap asked). The typed lap stays (the coordinator's ruling on #1580).
        /// </summary>
        public const string BundleLapShort = "K-10";

        /// <summary>
        /// K-11, Info: a pile's cage is made in more than one because the longest the crane lifts is blank and the stock length
        /// was taken for it (data: <see cref="CageKeys"/>: type; limit; cages, how many; from1, to1 and on, where each runs, top
        /// down; and, where half or more of the last cage is its lap with the one above, whole, the length of the two as one
        /// cage; #1222, the owner's «A نحسب 12 متر»).
        /// </summary>
        public const string CageSplitByStock = "K-11";

        /// <summary>
        /// K-12, Warning: a cage is longer than the crane lifts, for no bar is cut short to suit a cage (data:
        /// <see cref="CageKeys"/>: type; length; limit; from, to). The pile is still cut and drawn (#1222).
        /// </summary>
        public const string CageOverLimit = "K-12";

        /// <summary>K-13, automatic projection above cut-off. The longest Ld, bar and grades used.
        /// A warning when it reaches the top of the thinnest known cap, with its available depth.</summary>
        public const string AutomaticProjection = "K-13";

        /// <summary>K-14, Warning: the worst shortfall between finished lap starts on different bars of one
        /// bundle. Depths, actual and required distances are in mm. Neither the schedule nor drawing is blocked.</summary>
        public const string BundleStaggerShort = "K-14";

        /// <summary>
        /// K-15, Warning: the bars of a bundle lap level at a joint between two cages, not a stagger apart, for each cage is made
        /// alone (data: <see cref="CageKeys"/>: type; bundle, the most bars that lap at a place; joints, how many; from1, to1 and
        /// on, where each lap runs, top down; #1222, the owner's «الوصلات هتبقى فى نفس مكان مع تحذير»).
        /// </summary>
        public const string BundleLapsLevel = "K-15";

        /// <summary>
        /// K-16, Warning: the lap of two spiral sizes reaches past a joint between two cages (data: <see cref="CageKeys"/>:
        /// type; at, where the size changes; joint, the upper cage's foot; #1222).
        /// </summary>
        public const string SpiralLapPastJoint = "K-16";

        /// <summary>K-17, Warning on Ring lap. Typed and rounded lengths for each affected bar size on the type.</summary>
        public const string RingLapRounded = "K-17";

        /// <summary>
        /// K-18, Warning: a zone's Raise lap by is not used as typed (data: type; typed; used, mm, 0 where the lap is not raised; to, where the
        /// zone ends; reason: size, the bars do not change size there; above, the lower bars run up, so the lap is above the change
        /// already; lap, it rises by the whole lap at most; start, a bar it joins starts there; lapAbove, the bars would end
        /// inside their lap at change, mm, above; #1628).
        /// </summary>
        public const string LapNotRaised = "K-18";

        /// <summary>
        /// S-01, Warning: the clear spacing of the longitudinal bars is under the project's minimum (data: from, to,
        /// count, clear, minimum): in a zone, with its own count and bar, between its places less a bundle's width (data:
        /// bundle, where the zone bundles its bars; #1501); or at a lap, with every bar there (data: lap = pairs, the bars
        /// at each place, a bundle's and those lapping them, counted as one bar, or bars, each bar alone; count, the bars so
        /// counted; clear, the smallest over the lap; level, at a cage joint where K-15 is raised, its bundle's bars that lap there, #1222). One of the two checks the v0.1 draft lists (#231,
        /// issuecomment-7507302329).
        /// </summary>
        public const string ClearSpacing = "S-01";

        /// <summary>
        /// D-01, Warning: fewer main bars than the detailing reference asks for (data of every D rule: type; reference; clause;
        /// value; limit). Here also from and to, the zone's, and small, true for a pile that may have a single centre bar. The rules and their limits are in <see cref="DetailingRules"/> (#1522).
        /// </summary>
        public const string DetailingBarCount = "D-01";

        /// <summary>D-02, Warning: less main steel than the reference asks for, as a share of the pile's area (data: from, to).</summary>
        public const string DetailingLeastSteel = "D-02";

        /// <summary>D-03, Warning: the main bars stop too high, mm (data: whole, true where the limit is the whole pile).</summary>
        public const string DetailingTopLength = "D-03";

        /// <summary>D-04, Warning: too small a spiral bar, mm (data: from, to; large, true where the main bars raise the limit).</summary>
        public const string DetailingTieSize = "D-04";

        /// <summary>D-05, Warning: too few extra turns at the spiral's ends.</summary>
        public const string DetailingEndTurns = "D-05";

        /// <summary>D-06, Warning: a typed spiral lap under the Class B splice, mm (data: bar; steelMpa; concreteMpa; #1792).</summary>
        public const string DetailingTieLap = "D-06";

        /// <summary>D-07, Warning: too little cover, mm (data: own, true where the type gives it).</summary>
        public const string DetailingCover = "D-07";

        /// <summary>D-08, Warning: too wide a spiral pitch, mm, beside much main steel (data: from, to; steel, its share of the area).</summary>
        public const string DetailingPitch = "D-08";

        /// <summary>P-01, Warning: two or more piles share a mark.</summary>
        public const string PileMarkRepeated = "P-01";

        /// <summary>P-02, Warning: a pile has no mark.</summary>
        public const string PileWithoutMark = "P-02";

        /// <summary>
        /// P-03, Warning: a pile type's number of piles is 0; its bars are listed for one pile, with totals of zero.
        /// </summary>
        public const string TypeWithoutPiles = "P-03";

        /// <summary>
        /// P-04, Warning: a pile type's number of piles is not the number of its piles the piles table gives coordinates
        /// for, as in "P1: 24 piles, 23 coordinates" (data: type, count, coordinates). A pile has coordinates when its X
        /// and Y are both given and finite. The number of piles is the type's rows in the piles table, or, with none, the
        /// number typed (R1b); a type with no coordinates at all is not warned, since the coordinates are for the shop
        /// drawing alone (#231 issuecomment-7517020486).
        /// </summary>
        public const string PileCountDiffers = "P-04";

        /// <summary>
        /// P-05, Warning: a pile's levels do not hold its type's cage (data: type, pile, problem = toe, cutOff, toe; or
        /// problem = cage, with cage, length and bottomCover, mm). "toe": the toe is above the cut-off; "cage": the cage and
        /// its bottom cover are longer than cut-off − toe (#231 issuecomment-7516569156, #1304); its cells end with the
        /// type's cage length and the bottom cover's cell, the type's own or Settings'.
        /// </summary>
        public const string LevelsDoNotHoldCage = "P-05";

        /// <summary>
        /// P-06, Warning: the number of piles typed for a type is not the number of its rows in the piles table, as in
        /// "P1: 24 typed, 23 rows" (data: type; count, the number typed; piles, the rows). The schedule counts the rows (#310
        /// issuecomment-7747486697: «من Piles إن وُجدت صفوف», and a difference from the typed count is shown). A type with
        /// no rows, or with its number left blank, is not warned; P-08 informs of the first. A new id, since an id never takes another meaning (#512).
        /// </summary>
        public const string TypedCountDiffers = "P-06";

        /// <summary>
        /// P-07, Warning: a pile type's piles are not all one length, so one cage does not suit them all, and the user may
        /// split the type, one type per length (#592; the owner's answer «طول الخازوق (مُوصى به)», #592
        /// issuecomment-7769602871). A pile's length is cut-off − toe, mm, the length P-05 checks; a pile whose levels are
        /// not both given and valid, or whose toe is above its cut-off, has none and is in no kind, so the piles of the kinds
        /// can be fewer than the type's. Any difference counts, so only lengths within the core's tolerance (1e-6 mm) are
        /// one (the owner's «Any difference (Recommended)», #592 issuecomment-7770199724),
        /// each the shortest of its kind. Raised once per type (data: type; lengths, how many; length1, piles1, length2,
        /// piles2 …, the lengths from the shortest, each with its number of piles). The cells are each pile's cut-off and
        /// toe, two to a pile: the piles of length1 in the order of their rows, then those of length2, and
        /// so on. A new id, since an id never takes another meaning (#512).
        /// </summary>
        public const string PileLengthsDiffer = "P-07";

        /// <summary>
        /// P-08, Info: the piles table holds piles, none of them of this type, so the type is counted from the number typed for
        /// it, over 0 (data: type; count, the number typed). The rule on the count stands (#310 issuecomment-7747486697); the
        /// line only says which count was used (#1962, the owner's «أيوه، سطر معلومة»). With no pile in the table at all, a
        /// project may be entered by counts alone, and none is raised.
        /// </summary>
        public const string CountedAsTyped = "P-08";

        /// <summary>
        /// P-09, Warning, once for a type: some of its piles have no cut-off or no toe, so the schedule has no toe and no length
        /// below the cage for it, and sheet 2 does not write them (data: type; count, the piles with a blank; piles, the type's;
        /// cutOffs and toes, how many of each are blank). The cells are the blanks, pile by pile. Silent if the type has no levels.
        /// </summary>
        public const string MissingPileLevels = "P-09";

        /// <summary>
        /// C-01, Warning: a row of the pile caps table has no name; the row is left out, its thickness unread, and no pile can
        /// stand under it. The cell is the row's Cap. The pile caps are the owner's table (#788 issuecomment-7836615841).
        /// </summary>
        public const string CapWithoutName = "C-01";

        /// <summary>
        /// C-02, Warning: two or more rows of the pile caps table share a name, trimmed and ignoring case as a pile names
        /// it; the first row counts, the later ones' thicknesses are checked and unused (data: cap, count). The cells are
        /// each row's Cap, in the order of the rows.
        /// </summary>
        public const string CapNameRepeated = "C-02";

        /// <summary>
        /// C-03, Warning: a pile names a cap the pile caps table does not hold, so it stands under none (data: pile, cap). The
        /// cell is the pile's Cap.
        /// </summary>
        public const string UnknownCap = "C-03";

        /// <summary>
        /// C-04, Warning: a pile type's piles stand under caps of different thickness, so one elevation does not suit them
        /// all; it draws the thickness most of them have, and of two as common the one whose first pile comes first (the
        /// owner's answer, #788 issuecomment-7836615841). Raised once per type, as P-07 is (data: type; thicknesses, how
        /// many; thickness1, piles1, thickness2, piles2 …, from the thinnest, each with its number of piles, then drawn in mm). Only thicknesses
        /// within the core's tolerance (1e-6 mm) are one, each the thinnest of its kind. A pile that stands under no cap, or
        /// under one whose thickness V-01 refused, is in no kind. The cells are the piles' Cap, the piles of thickness1 in
        /// the order of their rows, then those of thickness2, and so on.
        /// </summary>
        public const string CapThicknessesDiffer = "C-04";

        /// <summary>
        /// C-05, Warning: the typed Bar projection takes a type's main bars past the room in its thinnest cap, which is its
        /// thickness less the embedment and the cap's top cover (#1747, the owner's «A تحذير»). The bars are made and drawn as typed.
        /// Data: type; bar, the size that allows the least; projection and unit, d or mm, as typed; above, thickness, embedment,
        /// cover and room, mm, room less than 0 where there is none; most, the largest whole projection that fits, in that unit; least, the
        /// thinnest cap that takes the bars; piles, how many stand under a thinner one, under, under any with a thickness, and thickest, the thickest of those. The cells are Settings' projection,
        /// then those piles' Cap.
        /// </summary>
        public const string BarsPassCap = "C-05";

        /// <summary>The requested cap steel exceeds the projection, lacks room or has no working spiral at the head.</summary>
        public const string CapTies = "C-06";
    }

    /// <summary>The data keys of K-10 (<see cref="PileRules.BundleLapShort"/>), which the core writes and the window's words read.</summary>
    public static class BundleLapKeys
    {
        /// <summary>The type.</summary>
        public const string Type = "type";

        /// <summary>The bar that asks most, mm.</summary>
        public const string Bar = "bar";

        /// <summary>Its typed lap, mm.</summary>
        public const string Lap = "lap";

        /// <summary>The lap ACI asks for it in a bundle of three, mm.</summary>
        public const string Asked = "asked";

        /// <summary>The stock bar's length, mm.</summary>
        public const string Stock = "stock";

        /// <summary>"true" where three bars with that lap can be cut from the stock bars, "false" where K-01 would refuse it.</summary>
        public const string Fits = "fits";
    }

    /// <summary>The data keys and problems of K-07 to K-09, which the core writes and the window's words read.</summary>
    public static class GradeKeys
    {
        /// <summary>The grade as typed.</summary>
        public const string Grade = "grade";

        /// <summary>K-07: the yield strength the laps are worked out for, MPa.</summary>
        public const string Steel = "steel";

        /// <summary>K-08 and K-09: the cylinder strength the laps are worked out for, MPa.</summary>
        public const string Concrete = "concrete";

        /// <summary>K-08: <see cref="Unread"/> or <see cref="Low"/>.</summary>
        public const string Problem = "problem";

        /// <summary>K-08's problem: the grade gives no strength, or one over 100 MPa.</summary>
        public const string Unread = "unread";

        /// <summary>K-08's problem: the strength is under ACI 318-25's least.</summary>
        public const string Low = "low";

        /// <summary>K-08, low: that least, MPa.</summary>
        public const string Least = "least";

        /// <summary>K-08, low: "true" where one number was read as a cube's strength.</summary>
        public const string Cube = "cube";
    }

    /// <summary>The data of K-11 to K-16, on the cages a pile is made in (#1222).</summary>
    public static class CageKeys
    {
        /// <summary>The pile type's mark.</summary>
        public const string Type = "type";

        /// <summary>The longest cage, mm: the one typed, or the stock length where it is blank.</summary>
        public const string Limit = "limit";

        /// <summary>K-11: how many cages.</summary>
        public const string Cages = "cages";

        /// <summary>K-11: the length, mm, of the last two cages as one, where the last is half lap or more.</summary>
        public const string Whole = "whole";

        /// <summary>K-11, beside <see cref="Whole"/>: "first" where the half-lap cage is the first, the full stock bars starting from the bottom; else none.</summary>
        public const string Short = "short";

        /// <summary>K-12: the cage's length, mm.</summary>
        public const string Length = "length";

        /// <summary>K-12: where the cage starts, mm from the cut-off. K-11 numbers it, from1 and on.</summary>
        public const string From = "from";

        /// <summary>K-12: where the cage ends, mm from the cut-off. K-11 numbers it, to1 and on.</summary>
        public const string To = "to";

        /// <summary>K-15: the most bars of one bundle that lap at a joint. Its joints are numbered from1, to1 and on.</summary>
        public const string Bundle = "bundle";

        /// <summary>K-15: how many joints.</summary>
        public const string Joints = "joints";

        /// <summary>K-16: where the spiral's bar size changes, mm from the cut-off.</summary>
        public const string At = "at";

        /// <summary>K-16: the joint its lap reaches past, the upper cage's foot, mm from the cut-off.</summary>
        public const string Joint = "joint";
    }

    /// <summary>
    /// The data keys of the cutting notices, K-04 to K-06 (<see cref="PileRules.LastBarHalfLap"/>): the core writes them
    /// and the window's words read them, so each is named once, here (#1492's gate, code quality SHOULD-2). The reference
    /// model writes the same strings, and the vector theories compare every pair.
    /// </summary>
    public static class CuttingKeys
    {
        /// <summary>Every cutting notice: the pile type's mark.</summary>
        public const string Type = "type";

        /// <summary>K-04: the last bar's mark. K-05: the bar that laps two bars at once.</summary>
        public const string Mark = "mark";

        /// <summary>K-04: the last bar's cut length, in whole mm.</summary>
        public const string Length = "length";

        /// <summary>K-04: the lap, in mm.</summary>
        public const string Lap = "lap";

        /// <summary>K-04: the last bar's length less the lap, all it adds to the run.</summary>
        public const string Excess = "excess";

        /// <summary>K-04 and K-06: the bar's diameter, in mm.</summary>
        public const string Bar = "bar";

        /// <summary>K-04 and K-06: the run's length, in mm.</summary>
        public const string Run = "run";

        /// <summary>K-04 and K-06: the stock bar's length, in mm.</summary>
        public const string Stock = "stock";

        /// <summary>
        /// K-06: the mark of every bar but the last, each a whole stock bar; in the run of a bundle's bar whose laps are
        /// staggered and whose first stock bar is cut shorter than a whole one, the mark of that bar alone (#1501, #1582's
        /// review).
        /// </summary>
        public const string First = "first";

        /// <summary>
        /// K-06, in the run of a bundle's bar whose laps are staggered and whose first stock bar is cut shorter than a whole
        /// one: the mark of its whole stock bars, between that bar and its last, where it has any (#1501, #1582's review).
        /// </summary>
        public const string Full = "full";

        /// <summary>K-06: the last bar's mark, also first or full when the cuts match.</summary>
        public const string Last = "last";

        /// <summary>K-06: how many laps the run has.</summary>
        public const string Laps = "laps";

        /// <summary>K-05: where the third bar starts to overlap the lap. K-06 numbers it: <see cref="LapFrom"/>.</summary>
        public const string From = "from";

        /// <summary>K-05: where that overlap ends. K-06 numbers it: <see cref="LapTo"/>.</summary>
        public const string To = "to";

        /// <summary>K-05: the bar above, the one the mark laps in its own run.</summary>
        public const string Lapped = "lapped";

        /// <summary>K-05: the third bar, beside the lap.</summary>
        public const string Beside = "beside";

        /// <summary>
        /// K-04's suggestion (#1447, the owner's lap rise, -7965792946): the size, mm, of the bars below the size change, whose
        /// lap with the run's bars it raises. The suggestion's keys, this one to <see cref="Longer"/>, are there only where
        /// K-04 has a suggestion.
        /// </summary>
        public const string NextBar = "nextBar";

        /// <summary>K-04's suggestion: how far Raise lap by raises the lap now, mm, where it does (#1628).</summary>
        public const string Raised = "raised";

        /// <summary>K-04's suggestion: how far the lap rises, mm, its zones' Lengths left as typed.</summary>
        public const string Rise = "rise";

        /// <summary>K-04's suggestion: where the raised lap starts, mm down the cage.</summary>
        public const string RaisedFrom = "raisedFrom";

        /// <summary>K-04's suggestion: where the raised lap ends, mm down the cage.</summary>
        public const string RaisedTo = "raisedTo";

        /// <summary>
        /// K-04's suggestion: how many stock bars the run is cut from once the lap rises, one fewer than before (#1595's
        /// review).
        /// </summary>
        public const string RaisedBars = "raisedBars";

        /// <summary>K-04's suggestion: the change it makes in the type's kg a pile, negative where it saves steel.</summary>
        public const string Kg = "kg";

        /// <summary>
        /// K-04's suggestion: how many runs, other than its own, it cuts from more stock bars, counted by their bar lines that
        /// end alike, in one zone, from as many stock bars before and after. Each is numbered from 1, in mark order:
        /// <see cref="LongerBar"/>, <see cref="LongerLines"/>, <see cref="LongerRun"/>, <see cref="LongerZone"/>,
        /// <see cref="LongerEnd"/>, <see cref="LongerHeld"/> and <see cref="LongerBars"/>.
        /// </summary>
        public const string Longer = "longer";

        /// <summary>K-04's suggestion: how many cages the pile is then made in, where more than one: the joint moves with the lap (#1222).</summary>
        public const string Cages = "cages";

        /// <summary>The length, mm, of cage <paramref name="j"/> once K-04's suggestion is taken: cage1 and on, top down.</summary>
        public static string Cage(int j)
        {
            return Numbered("cage", j);
        }

        /// <summary>A run of how <see cref="LongerEnd"/> says its lines end: they stop at the end of its zone.</summary>
        public const string Stops = "stop";

        /// <summary>A run of how <see cref="LongerEnd"/> says its lines end: their bar size changes at the end of its zone.</summary>
        public const string ChangesSize = "size";

        /// <summary>A run of how <see cref="LongerEnd"/> says its lines end: they reach the cage bottom.</summary>
        public const string ReachesBottom = "bottom";

        /// <summary>The bar of the run <paramref name="j"/> that K-04's suggestion cuts from more stock bars: longerBar1 and on.</summary>
        public static string LongerBar(int j)
        {
            return Numbered("longerBar", j);
        }

        /// <summary>How many bar lines of that run end alike: longerLines1 and on.</summary>
        public static string LongerLines(int j)
        {
            return Numbered("longerLines", j);
        }

        /// <summary>That run's length, mm, after the suggestion: longerRun1 and on.</summary>
        public static string LongerRun(int j)
        {
            return Numbered("longerRun", j);
        }

        /// <summary>
        /// The longitudinal zone that run ends in, counted from 1, top down, among its type's zones: longerZone1 and on.
        /// </summary>
        public static string LongerZone(int j)
        {
            return Numbered("longerZone", j);
        }

        /// <summary>
        /// How that run's lines end: <see cref="Stops"/>, <see cref="ChangesSize"/> or <see cref="ReachesBottom"/>: longerEnd1
        /// and on.
        /// </summary>
        public static string LongerEnd(int j)
        {
            return Numbered("longerEnd", j);
        }

        /// <summary>
        /// How many stock bars held that run before the suggestion, which then cuts it from more: longerHeld1 and on (#1595's
        /// review).
        /// </summary>
        public static string LongerHeld(int j)
        {
            return Numbered("longerHeld", j);
        }

        /// <summary>
        /// How many stock bars that run is cut from once the lap rises, more than <see cref="LongerHeld"/>: longerBars1 and on
        /// (#1595's review; the owner's words, "cut from three stock bars instead of two", #1447 -7979059092).
        /// </summary>
        public static string LongerBars(int j)
        {
            return Numbered("longerBars", j);
        }

        private static string Numbered(string key, int j)
        {
            return key + j.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Where K-06's lap <paramref name="j"/> starts, counted from 1, top down: from1, from2 and on.</summary>
        public static string LapFrom(int j)
        {
            return From + j.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Where K-06's lap <paramref name="j"/> ends: to1, to2 and on.</summary>
        public static string LapTo(int j)
        {
            return To + j.ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Builds issue data written in the invariant culture.</summary>
    internal static class IssueText
    {
        /// <summary>A number as text, with every digit kept (G17) and the invariant culture.</summary>
        internal static string Number(double value)
        {
            return value.ToString("G17", CultureInfo.InvariantCulture);
        }

        /// <summary>A count as text, in the invariant culture.</summary>
        internal static string Integer(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        internal static KeyValuePair<string, string> Pair(string key, string value)
        {
            return new KeyValuePair<string, string>(key, value);
        }

        internal static KeyValuePair<string, string> Pair(string key, double value)
        {
            return new KeyValuePair<string, string>(key, Number(value));
        }

        /// <summary>
        /// A number the core computed, such as a length from two levels, without the noise of its arithmetic (#1508): one within
        /// 1e-8 of a number of three decimals is written as that number, so (-2.5 - -16.6) x 1000 reads 14100 and not
        /// 14100.000000000002; any other in the fewest digits that give it back. Never for a value the user gave: V-01 shows
        /// what it refuses in every digit (<see cref="Pair(string, double)"/>). A length from levels of up to 10,000 m is less than
        /// 2e-9 mm off.
        /// </summary>
        internal static KeyValuePair<string, string> Computed(string key, double value)
        {
            double clean = Math.Round(value, 3);
            return new KeyValuePair<string, string>(key, (Math.Abs(value - clean) <= 1e-8 ? clean : value).ToString("R", CultureInfo.InvariantCulture));
        }

        internal static KeyValuePair<string, string> Pair(string key, long value)
        {
            return new KeyValuePair<string, string>(key, Integer(value));
        }
    }
}
