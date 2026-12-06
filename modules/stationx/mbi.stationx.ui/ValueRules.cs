using System;

namespace mbi.stationx.ui
{
    /// <summary>
    /// The kind of a value, judged the same way for text typed in the window and a cell read from a table
    /// (STATIONX-DESIGN.md 3.6.8, stage 1): text where a number belongs is C-01, a blank where a value is required is
    /// C-02, a choice StationX does not know is C-06. Typed numbers are read in the invariant culture, never the
    /// thread's; a table's text is never read as a number at all (4.2.3). The words come with the findings.
    /// </summary>
    public static class ValueRules
    {
        /// <summary>Text where a number is expected.</summary>
        public const string TextForNumber = "C-01";

        /// <summary>A required value is blank.</summary>
        public const string BlankRequired = "C-02";

        /// <summary>A choice StationX does not recognise.</summary>
        public const string UnknownChoice = "C-06";

        /// <summary>
        /// Judges text typed for a field. Accepted, the value is what to write: null for a blank, a double, or the
        /// choice's canonical spelling. Refused, nothing is written.
        /// </summary>
        public static ValueCheck Typed(AlignmentField field, string text)
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// Reads a table's cell for a field: a double or a choice's canonical spelling, or null when it is blank,
        /// whether or not the field is required: what a blank means is the reader's, by row.
        /// </summary>
        public static ValueCheck Read(AlignmentField field, object cell)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>A value judged by <see cref="ValueRules"/>: accepted with its value, or refused with its rule.</summary>
    public sealed class ValueCheck
    {
        private ValueCheck(object value, string ruleId)
        {
            Value = value;
            RuleId = ruleId;
        }

        /// <summary>Null for a blank, a double, or a choice's canonical spelling; null when refused.</summary>
        public object Value { get; }

        /// <summary>The rule that refused the value; null when it was accepted.</summary>
        public string RuleId { get; }

        /// <summary>True when the value was accepted.</summary>
        public bool Accepted
        {
            get { return RuleId == null; }
        }

        internal static ValueCheck Accept(object value)
        {
            return new ValueCheck(value, null);
        }

        internal static ValueCheck Refuse(string ruleId)
        {
            return new ValueCheck(null, ruleId);
        }
    }
}
