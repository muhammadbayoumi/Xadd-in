using System;
using System.Globalization;
using System.Linq;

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
            if (field == null) throw new ArgumentNullException(nameof(field));
            if (string.IsNullOrWhiteSpace(text))
                return field.Required ? ValueCheck.Refuse(BlankRequired) : ValueCheck.Accept(null);
            if (!field.IsNumber) return Choice(field, text);

            double number;
            bool read = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                        && !double.IsNaN(number) && !double.IsInfinity(number);
            return read ? ValueCheck.Accept(number) : ValueCheck.Refuse(TextForNumber);
        }

        /// <summary>
        /// Reads a table's cell for a field: a double or a choice's canonical spelling, or null when it is blank,
        /// whether or not the field is required: what a blank means is the reader's, by row.
        /// </summary>
        public static ValueCheck Read(AlignmentField field, object cell)
        {
            if (field == null) throw new ArgumentNullException(nameof(field));
            TableGrid.CheckCell(cell, nameof(cell));
            var text = cell as string;
            if (cell == null || (text != null && string.IsNullOrWhiteSpace(text))) return ValueCheck.Accept(null);
            if (field.IsNumber) return text == null ? ValueCheck.Accept(cell) : ValueCheck.Refuse(TextForNumber);
            return text == null ? ValueCheck.Refuse(UnknownChoice) : Choice(field, text);
        }

        /// <summary>The choice the text names, in its canonical spelling, or C-06.</summary>
        private static ValueCheck Choice(AlignmentField field, string text)
        {
            string choice = field.Choices.FirstOrDefault(c => Names.Same(text, c));
            return choice != null ? ValueCheck.Accept(choice) : ValueCheck.Refuse(UnknownChoice);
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
