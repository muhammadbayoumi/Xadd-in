using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace mbi.stationx.core
{
    /// <summary>
    /// The order and values of Xadd-in's <c>ValidationSeverity</c> (mbiXaddin/Core/Validation/Validation.cs),
    /// without Critical: under owner ruling R4 nothing stops the whole project.
    /// </summary>
    public enum IssueSeverity
    {
        /// <summary>Information to act on, or a state. Never counted as an error.</summary>
        Info = 0,

        /// <summary>Computed, but probably a mistake or a risk.</summary>
        Warning = 1,

        /// <summary>The outputs it blocks are not computed, nor anything that needs them.</summary>
        Error = 2,
    }

    /// <summary>The table cell an input came from, so an issue can point at it.</summary>
    public readonly struct SourceRef
    {
        /// <summary>No cell: an input built in code, as tests do.</summary>
        public static readonly SourceRef None = new SourceRef(null, -1, null);

        /// <summary>Creates a reference to a cell.</summary>
        /// <param name="table">The table's name.</param>
        /// <param name="row">
        /// The 0-based row in the read; -1 for the whole table, or for the whole column when a column is named.
        /// </param>
        /// <param name="column">The column's header; null for the whole row.</param>
        public SourceRef(string table, int row, string column)
        {
            Table = table;
            Row = row;
            Column = column;
        }

        /// <summary>The table's name; null for <see cref="None"/>.</summary>
        public string Table { get; }

        /// <summary>
        /// The 0-based row in the read; -1 for the whole table, or for the whole column when a column is named.
        /// </summary>
        public int Row { get; }

        /// <summary>The column's header; null for the whole row.</summary>
        public string Column { get; }

        /// <summary>Whether this names one cell: a table, a row of 0 or more, and a column.</summary>
        internal bool IsOneCell => !string.IsNullOrEmpty(Table) && Row >= 0 && !string.IsNullOrEmpty(Column);
    }

    /// <summary>
    /// An output an Error can block (design 4.4.5): the ones the geometry's builders block. The table reader adds the
    /// rest (a secondary axis in plan, sections, placements, levels, the layout gate) with the rules that block them.
    /// </summary>
    public enum OutputKind
    {
        /// <summary>The road axis, and so every plan value.</summary>
        RoadAxis = 0,

        /// <summary>The profile, and so every elevation.</summary>
        Profile = 1,

        /// <summary>The crossfall and surfacing rows.</summary>
        RoadSurface = 2,

        /// <summary>One secondary axis's offsets (subject: the axis's name).</summary>
        AxisOffsets = 3,

        /// <summary>Editing the project in the window: an editable workbook at this build's layout.</summary>
        Editing = 4,

        /// <summary>Calculating the project: a layout this build knows.</summary>
        Calculation = 5,
    }

    /// <summary>One output an Error blocks directly.</summary>
    public readonly struct OutputKey
    {
        /// <summary>Creates the key of one output.</summary>
        /// <param name="kind">The kind of output.</param>
        /// <param name="subject">Its subject, such as an axis's name; null for a single output.</param>
        public OutputKey(OutputKind kind, string subject)
        {
            Kind = kind;
            Subject = subject;
        }

        /// <summary>The kind of output.</summary>
        public OutputKind Kind { get; }

        /// <summary>Its subject, such as an axis's name; null for a single output.</summary>
        public string Subject { get; }
    }

    /// <summary>
    /// A data problem, as data (design 4.4.1, rule 4: data problems are issues, never exceptions). The words come with
    /// the table reader (piece SX-3); the reader also fills the fixes, because only it knows the cells (#100 item 7).
    /// </summary>
    public sealed class Issue
    {
        internal Issue(string ruleId, IssueSeverity severity, IEnumerable<SourceRef> cells,
                       IEnumerable<OutputKey> blocks, IEnumerable<KeyValuePair<string, string>> data,
                       IEnumerable<FixSuggestion> fixes)
        {
            if (string.IsNullOrEmpty(ruleId)) throw new ArgumentException("A rule id is required.", nameof(ruleId));
            RuleId = ruleId;
            Severity = severity;
            Cells = new ReadOnlyCollection<SourceRef>((cells ?? Enumerable.Empty<SourceRef>()).ToList());
            Blocks = new ReadOnlyCollection<OutputKey>((blocks ?? Enumerable.Empty<OutputKey>()).ToList());
            if (severity != IssueSeverity.Error && Blocks.Count > 0)
                throw new ArgumentException("Only an Error blocks an output.", nameof(blocks));
            var copy = new Dictionary<string, string>(StringComparer.Ordinal);
            if (data != null)
            {
                foreach (var pair in data)
                    copy.Add(pair.Key, pair.Value);
            }
            Data = new ReadOnlyDictionary<string, string>(copy);
            var offered = new List<FixSuggestion>();
            if (fixes != null)
            {
                foreach (FixSuggestion fix in fixes)
                {
                    if (fix == null) throw new ArgumentException("Fix " + offered.Count + " is null.", nameof(fixes));
                    offered.Add(fix);
                }
            }
            Fixes = new ReadOnlyCollection<FixSuggestion>(offered);
        }

        // An issue with no fix to offer, as the core's builders make them: only the reader knows the cells, so it fills
        // the fixes (#100 item 7).
        internal Issue(string ruleId, IssueSeverity severity, IEnumerable<SourceRef> cells,
                       IEnumerable<OutputKey> blocks, IEnumerable<KeyValuePair<string, string>> data)
            : this(ruleId, severity, cells, blocks, data, null)
        {
        }

        /// <summary>The rule's stable id, such as "V-03"; printed on the result sheets, never reused.</summary>
        public string RuleId { get; }

        /// <summary>Error, Warning or Info.</summary>
        public IssueSeverity Severity { get; }

        /// <summary>The cells the issue is about; the window selects them.</summary>
        public IReadOnlyList<SourceRef> Cells { get; }

        /// <summary>For an Error, the outputs it stops directly; empty otherwise.</summary>
        public IReadOnlyList<OutputKey> Blocks { get; }

        /// <summary>Values for the words, each formatted with the invariant culture.</summary>
        public IReadOnlyDictionary<string, string> Data { get; }

        /// <summary>The fixes the window offers, in order; empty when there is none.</summary>
        public IReadOnlyList<FixSuggestion> Fixes { get; }
    }

    /// <summary>The rule ids this assembly raises, in one place (design 4.5).</summary>
    internal static class Rules
    {
        internal const string TableMissing = "T-01";
        internal const string ColumnMissing = "T-02";
        internal const string SettingRepeated = "T-03";
        internal const string NotUsed = "T-04";
        internal const string TableCopy = "T-08";
        internal const string ValueImpossible = "C-04";
        internal const string TextForNumber = "C-01";
        internal const string RequiredBlank = "C-02";
        internal const string ErrorValue = "C-03";
        /// <summary>C-05: a formula in a cell StationX reads, which <see cref="FormulaRules"/> reports.</summary>
        internal const string Formulas = "C-05";
        internal const string UnknownChoice = "C-06";
        internal const string Tolerance = "G-01";
        internal const string StartIncomplete = "H-01";
        internal const string ElementFieldsDoNotFit = "H-02";
        internal const string ElementLength = "H-03";
        internal const string ClothoidJointRadius = "H-04";
        /// <summary>H-05: an element's No. that is blank or shared, which the reader reports from T2's rows.</summary>
        internal const string ElementNumberBlankOrShared = "H-05";
        internal const string NoElements = "H-06";
        internal const string PviSharedStation = "V-01";
        internal const string CurveAtFirstOrLastPvi = "V-02";
        internal const string CurvePassesPvi = "V-03";
        internal const string CurvesOverlap = "V-04";
        internal const string TooFewPvis = "V-07";
        internal const string AnglePoint = "V-08";
        internal const string SurfaceSharedStation = "X-01";
        internal const string Surfacing = "X-04";
        internal const string SteepSlope = "X-05";
        internal const string NoSurfaceRows = "X-06";          // not in the design's catalogue: #100 item 1
        internal const string NoAxis = "A-01";
        internal const string OffsetSharedStation = "A-03";
    }

    /// <summary>
    /// The reasons of H-02 (<see cref="Rules.ElementFieldsDoNotFit"/>): why an element's fields do not fit its kind.
    /// The table reader raises them from T2's cells and <see cref="HorizontalAlignment.Build"/> from the model's
    /// elements, and the words are the same for both.
    /// </summary>
    internal static class Misfits
    {
        /// <summary>A straight with a radius given. A Warning: the radius is ignored.</summary>
        internal const string StraightWithRadius = "straight-with-radius";

        /// <summary>A straight with only a turn given. A Warning: the turn is ignored.</summary>
        internal const string StraightWithTurn = "straight-with-turn";

        /// <summary>An arc without a start radius.</summary>
        internal const string ArcWithoutRadius = "arc-without-radius";

        /// <summary>An arc without a turn.</summary>
        internal const string ArcWithoutTurn = "arc-without-turn";

        /// <summary>An arc whose end radius differs from its start radius.</summary>
        internal const string ArcRadiiDiffer = "arc-radii-differ";

        /// <summary>A clothoid with both radii blank.</summary>
        internal const string ClothoidWithoutRadius = "clothoid-without-radius";

        /// <summary>A clothoid whose two radii are equal, so that it is an arc.</summary>
        internal const string ClothoidRadiiEqual = "clothoid-radii-equal";

        /// <summary>A clothoid without a turn.</summary>
        internal const string ClothoidWithoutTurn = "clothoid-without-turn";
    }

    /// <summary>Builds issues with data written in the invariant culture (design 4.4.1, rule 2).</summary>
    internal static class IssueText
    {
        /// <summary>A number as text, with every digit kept (G17) and the invariant culture.</summary>
        internal static string Number(double value)
        {
            return value.ToString("G17", CultureInfo.InvariantCulture);
        }

        /// <summary>A count or an index as text, in the invariant culture.</summary>
        internal static string Integer(int value)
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

        internal static KeyValuePair<string, string> Pair(string key, int value)
        {
            return new KeyValuePair<string, string>(key, Integer(value));
        }
    }
}
