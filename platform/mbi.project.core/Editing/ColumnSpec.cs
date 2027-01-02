using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.platform.editing
{
    /// <summary>The kind of value a column holds (design 3.6.1).</summary>
    public enum ColumnType
    {
        /// <summary>Text. A number or TRUE/FALSE typed into it is kept as Excel gave it; a module that needs text only says so in its check.</summary>
        Text,

        /// <summary>A number. Text is a problem, never parsed.</summary>
        Number,

        /// <summary>A whole number that fits an <c>int</c>, so a module can cast it without overflow.</summary>
        Integer,

        /// <summary>TRUE or FALSE.</summary>
        Boolean,

        /// <summary>One of the column's choices, matched trimmed and ignoring case.</summary>
        Choice,
    }

    /// <summary>
    /// Where the window sets a column: its header, every one of its cells and its editor (#1377). A column's table definition
    /// sets it, as Supabase's table sets a column's side on its header and on each of its cells
    /// (apps/design-system/registry/default/example/table-demo.tsx@86c813ec:76, 88). Never stored in the sheet.
    /// </summary>
    public enum ColumnSide
    {
        /// <summary>
        /// The default, by kind: a number column's header on the right (#1377 record row 9), and each value where its kind
        /// puts it, a number on the right, TRUE, FALSE and an error in the middle, and the rest on the left.
        /// </summary>
        ByKind,

        /// <summary>The header, every value and the editor on the left.</summary>
        Left,

        /// <summary>The header, every value and the editor on the right.</summary>
        Right,
    }

    /// <summary>What a module's own check found wrong with a value (design 3.6.1, SR-d).</summary>
    public sealed class ValueProblem
    {
        /// <summary>Creates a problem with the module's rule id and the message the user reads.</summary>
        public ValueProblem(string ruleId, string message)
        {
            if (string.IsNullOrWhiteSpace(ruleId)) throw new ArgumentException("A rule id is required.", nameof(ruleId));
            if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("A message is required.", nameof(message));
            RuleId = ruleId;
            Message = message;
        }

        /// <summary>The module's id for the rule, carried into the finding.</summary>
        public string RuleId { get; }

        /// <summary>What the user reads.</summary>
        public string Message { get; }
    }

    /// <summary>One column of a module's table (design 3.6.1).</summary>
    public sealed class ColumnSpec
    {
        // Each choice's number, when the choice reads as a finite number in the invariant culture; null otherwise.
        private readonly double?[] _choiceNumbers;

        /// <summary>
        /// Creates a column. A <see cref="ColumnType.Choice"/> column needs its choices, and only it may have them; no two
        /// choices may be the same text ignoring case, or the same number.
        /// </summary>
        /// <param name="header">The header, matched trimmed and ignoring case.</param>
        /// <param name="type">The kind of value.</param>
        /// <param name="required">Whether every row must have a value.</param>
        /// <param name="unit">The unit shown in the window, such as "mm"; never stored in the sheet.</param>
        /// <param name="choices">The allowed values of a choice column.</param>
        /// <param name="numberFormat">The number format the column gets when its table is created (SR-b).</param>
        /// <param name="check">The module's own rule: a problem, or <c>null</c> when the value is fine.</param>
        /// <param name="width">The column's width when its table is created, in Excel's column-width units (characters of the workbook's standard font), from 1 to 255; <c>null</c> lets the host fit the column to its header.</param>
        /// <param name="side">Where the window sets the column's header, its values and its editor; <see cref="ColumnSide.ByKind"/> by their kind.</param>
        /// <param name="keepsTyped">Whether the sheet keeps what is typed in the column as typed (<see cref="KeepsTyped"/>); only a text column with no number format may.</param>
        /// <param name="longText">Whether the values are sentences or lines (<see cref="LongText"/>); only a text column's may be.</param>
        /// <param name="lines">Whether a value holds one item to a line (<see cref="Lines"/>); only a long text may.</param>
        /// <param name="nonNumericWarning">For an optional number with a defined fallback, explain what a non-number does.</param>
        /// <param name="warnOnInvalidChoice">Whether the module can replace an invalid optional choice and explain the fallback.</param>
        /// <param name="quietWhenMissing">Whether an absent optional non-key column reads as blank without a warning.</param>
        /// <param name="holdsDates">Whether numbers in the column represent dates. Typed text stays text.</param>
        public ColumnSpec(string header, ColumnType type, bool required, string unit = null, IReadOnlyList<string> choices = null,
                          string numberFormat = null, Func<CellValue, ValueProblem> check = null, double? width = null,
                          ColumnSide side = ColumnSide.ByKind, bool keepsTyped = false,
                          bool longText = false, bool lines = false, string nonNumericWarning = null, bool warnOnInvalidChoice = false,
                          bool quietWhenMissing = false, bool holdsDates = false)
        {
            if (string.IsNullOrWhiteSpace(header)) throw new ArgumentException("A header is required.", nameof(header));
            if (!Enum.IsDefined(typeof(ColumnType), type)) throw new ArgumentOutOfRangeException(nameof(type));
            if (!Enum.IsDefined(typeof(ColumnSide), side)) throw new ArgumentOutOfRangeException(nameof(side));
            if (nonNumericWarning != null && (type != ColumnType.Number || required || string.IsNullOrWhiteSpace(nonNumericWarning)))
                throw new ArgumentException("Only an optional number can specify a non-numeric warning.", nameof(nonNumericWarning));
            NonNumericWarning = nonNumericWarning;
            if (warnOnInvalidChoice && (type != ColumnType.Choice || required))
                throw new ArgumentException("Only an optional choice can declare a fallback.", nameof(warnOnInvalidChoice));
            WarnOnInvalidChoice = warnOnInvalidChoice;

            // Spelled as what is accepted: a NaN fails both comparisons, so "below 1 or above 255" would let it through.
            if (width.HasValue && !(width.Value >= 1 && width.Value <= 255))
                throw new ArgumentOutOfRangeException(nameof(width), "A column's width is from 1 to 255.");

            if (keepsTyped && (type != ColumnType.Text || numberFormat != null))
                throw new ArgumentException("Only a text column with no number format keeps what is typed.", nameof(keepsTyped));

            if (longText && type != ColumnType.Text)
                throw new ArgumentException("Only a text column holds long texts.", nameof(longText));
            if (lines && !longText)
                throw new ArgumentException("Only a long text holds lines.", nameof(lines));

            string[] list = (choices ?? Array.Empty<string>()).Select(c => c?.Trim()).ToArray();
            double?[] numbers = list.Select(ParseChoiceNumber).ToArray();
            if (type == ColumnType.Choice)
            {
                if (list.Length == 0) throw new ArgumentException("A choice column needs its choices.", nameof(choices));
                if (list.Any(string.IsNullOrEmpty)) throw new ArgumentException("A choice cannot be empty.", nameof(choices));
                if (list.Distinct(StringComparer.OrdinalIgnoreCase).Count() != list.Length || RepeatsANumber(numbers))
                    throw new ArgumentException("The choices repeat a value.", nameof(choices));
            }
            else if (list.Length > 0)
            {
                throw new ArgumentException("Only a choice column has choices.", nameof(choices));
            }

            Header = TableHeaders.Normalize(header);
            Type = type;
            if (quietWhenMissing && required)
                throw new ArgumentException("Only an optional column can be quiet when missing.", nameof(quietWhenMissing));
            QuietWhenMissing = quietWhenMissing;
            Required = required;
            Unit = unit;
            Side = side;
            Choices = Array.AsReadOnly(list);
            _choiceNumbers = numbers;
            NumberFormat = numberFormat;
            HoldsDates = holdsDates;
            Width = width;
            KeepsTyped = keepsTyped;
            LongText = longText;
            Lines = lines;
            Check = check;
        }

        /// <summary>The header, trimmed. Matched ignoring case.</summary>
        public string Header { get; }

        /// <summary>The kind of value.</summary>
        public ColumnType Type { get; }

        /// <summary>Optional explanation of the fallback used for a non-numeric entry.</summary>
        public string NonNumericWarning { get; }

        /// <summary>Whether an invalid choice, including an Excel error, has a fallback supplied by the module.</summary>
        public bool WarnOnInvalidChoice { get; }

        /// <summary>Whether every row must have a value.</summary>
        public bool Required { get; }

        /// <summary>Whether a missing optional column other than a key reads as blank without a warning.</summary>
        public bool QuietWhenMissing { get; }

        /// <summary>The unit shown in the window, or <c>null</c>. Never stored in the sheet.</summary>
        public string Unit { get; }

        /// <summary>Where the window sets the column's header, its values and its editor. Never stored in the sheet.</summary>
        public ColumnSide Side { get; }

        /// <summary>The allowed values, trimmed; empty unless the column is a choice column.</summary>
        public IReadOnlyList<string> Choices { get; }

        /// <summary>The number format set when the table is created (SR-b), or <c>null</c>.</summary>
        public string NumberFormat { get; }

        /// <summary>Whether a number in the column represents a date, with its time kept but not shown.</summary>
        public bool HoldsDates { get; }

        /// <summary>
        /// A number in a text column. A date uses the OLE Automation calendar and omits the time of day.
        /// Other numbers, including those outside that calendar, keep enough digits to identify the value.
        /// </summary>
        public static string NumberAsText(double number, bool asDate = false)
        {
            if (asDate)
            {
                try
                {
                    return DateTime.FromOADate(number).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                }
                catch (ArgumentException)
                {
                    // Even a value just below 2958466 can round to the millisecond past 9999-12-31.
                }
            }
            string shown = number.ToString("G15", CultureInfo.InvariantCulture);
            double read;
            return double.TryParse(shown, NumberStyles.Float, CultureInfo.InvariantCulture, out read) && read == number
                ? shown : number.ToString("G17", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Whether creation formats the column as Excel's Text, so a name typed in the sheet, such as 1-01 or 007, is not
        /// turned into a date or a number (#1768). A formula typed there stays text too. Not a <see cref="NumberFormat"/>:
        /// the window shows a number in the column, from a table made before, as it shows any other.
        /// </summary>
        public bool KeepsTyped { get; }

        /// <summary>The column's width when its table is created, in Excel's column-width units, from 1 to 255; <c>null</c> when the host fits the column to its header.</summary>
        public double? Width { get; }

        /// <summary>
        /// Whether the values are sentences or lines, such as notes. A record wraps them and leaves them out of the width of
        /// its values, so typing one moves no column (#1504).
        /// </summary>
        public bool LongText { get; }

        /// <summary>
        /// Whether a value holds one item to a line, such as notes: a paste into a record's editor keeps its line breaks. Any
        /// other text stops at the first, as a one-line box does.
        /// </summary>
        public bool Lines { get; }

        /// <summary>
        /// The module's own rule, run only on a value that is not blank and passed the type check; <c>null</c> when the
        /// module has none. An exception it throws reaches the code that asked for the read.
        /// </summary>
        public Func<CellValue, ValueProblem> Check { get; }

        /// <summary>
        /// The choice a value stands for, in the column's own spelling, or <c>null</c> when it stands for none (design
        /// 4.2.3). Text and TRUE/FALSE are compared as a person reads them, trimmed and ignoring case. A number is
        /// compared by value with the choices that read as a number in the invariant culture, so a choice "0.1" matches
        /// the number Excel makes of a typed 0.1, whose G17 text is "0.10000000000000001". Only the module's own choices
        /// are parsed, never what the user typed.
        /// </summary>
        public string FindChoice(CellValue value)
        {
            if (value.Kind == CellKind.Number)
            {
                for (int i = 0; i < _choiceNumbers.Length; i++)
                {
                    if (_choiceNumbers[i] == value.Number) return Choices[i];
                }
                return null;
            }

            if (value.Kind != CellKind.Text && value.Kind != CellKind.Boolean) return null;
            // A no-break space reads as a space: a choice copied from a record's Unit, or from a web page, brings one.
            string text = value.ToString().Replace((char)0xA0, ' ').Trim();
            foreach (string choice in Choices)
            {
                if (string.Equals(choice, text, StringComparison.OrdinalIgnoreCase)) return choice;
            }
            return null;
        }

        private static double? ParseChoiceNumber(string choice)
        {
            double number;
            bool isNumber = double.TryParse(choice, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                            && !double.IsNaN(number) && !double.IsInfinity(number);
            return isNumber ? number : (double?)null;
        }

        // Whether two choices read as the same number, so that one typed number would stand for both.
        private static bool RepeatsANumber(double?[] numbers)
        {
            for (int i = 0; i < numbers.Length; i++)
            {
                for (int j = i + 1; j < numbers.Length; j++)
                {
                    if (numbers[i].HasValue && numbers[i] == numbers[j]) return true;
                }
            }
            return false;
        }
    }
}
