using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace mbi.stationx.core
{
    /// <summary>
    /// Says whether one cell of a table holds a value of its column's kind, and gives the issue when it does not
    /// (design 4.2.3 and 4.4.4). The table reader calls it for every cell it reads and the shell's stage 1 for a
    /// value typed in the window, so one cell has one finding whoever reads it. Four rules run here, and the first
    /// that applies decides: C-03, an Excel error value; C-02, a required value that is blank; C-01, text where a
    /// number is expected; C-06, a choice StationX does not recognise. C-04 and C-05 are the reader's.
    /// </summary>
    public static class ValueRules
    {
        /// <summary>
        /// A number typed with a point as its decimal sign, such as 12.5, 1,234.5 or -0.25. The patterns use [0-9]
        /// and never \d: in .NET \d also matches Arabic-Indic digits, which double.Parse refuses.
        /// </summary>
        private static readonly Regex PointDecimal =
            new Regex(@"^[+-]?([0-9]{1,3}(,[0-9]{3})+|[0-9]+)(\.[0-9]+)?$", RegexOptions.CultureInvariant);

        /// <summary>A number typed with a comma as its decimal sign, such as 12,5; 1.234,5; -0,25.</summary>
        private static readonly Regex CommaDecimal =
            new Regex(@"^[+-]?([0-9]{1,3}(\.[0-9]{3})+|[0-9]+)(,[0-9]+)?$", RegexOptions.CultureInvariant);

        /// <summary>The choices of every kind but Choice: none.</summary>
        private static readonly string[] NoChoices = new string[0];

        /// <summary>
        /// Checks one cell of a column. Returns null when the cell is fine, and otherwise the one issue it raises: an
        /// Error about that cell which blocks <paramref name="blocks"/>. A column StationX does not read is never
        /// checked, whatever its cell holds.
        /// </summary>
        /// <param name="column">The cell's column.</param>
        /// <param name="raw">
        /// The cell as <c>Value2</c> gave it: a <c>double</c>, a <c>string</c>, a <c>bool</c>, an <c>int</c> (an
        /// Excel error code) or null for an empty cell.
        /// </param>
        /// <param name="cell">The cell, so the issue points at it and its fix can write it.</param>
        /// <param name="blocks">
        /// What the row feeds: the outputs an Error blocks, copied into the issue as given. Null means none.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="column"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="cell"/> is not one cell, or the column's type is <see cref="LayoutColumnType.BySetting"/>:
        /// its cells are checked through the setting's overload.
        /// </exception>
        public static Issue Check(LayoutColumn column, object raw, SourceRef cell, IEnumerable<OutputKey> blocks)
        {
            if (column == null) throw new ArgumentNullException(nameof(column));
            if (column.Type == LayoutColumnType.BySetting)
            {
                throw new ArgumentException("A BySetting column's cells are checked through their settings.",
                                             nameof(column));
            }
            RequireCell(cell);
            // A column StationX does not read is ignored, whatever its cell holds.
            if (!column.ReadByStationX) return null;
            return Check(column.Type, column.Required, column.Choices, raw, cell, blocks);
        }

        /// <summary>
        /// Checks the Value cell of one of T1's settings, whose kind its setting gives. Returns null when the cell is
        /// fine, and otherwise the one issue it raises: an Error about that cell which blocks
        /// <paramref name="blocks"/>.
        /// </summary>
        /// <param name="setting">The setting whose value the cell holds.</param>
        /// <param name="raw">
        /// The cell as <c>Value2</c> gave it: a <c>double</c>, a <c>string</c>, a <c>bool</c>, an <c>int</c> (an
        /// Excel error code) or null for an empty cell.
        /// </param>
        /// <param name="cell">The cell, so the issue points at it and its fix can write it.</param>
        /// <param name="blocks">
        /// What the setting feeds: the outputs an Error blocks, copied into the issue as given. Null means none.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="setting"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="cell"/> is not one cell.</exception>
        public static Issue Check(LayoutSetting setting, object raw, SourceRef cell, IEnumerable<OutputKey> blocks)
        {
            if (setting == null) throw new ArgumentNullException(nameof(setting));
            RequireCell(cell);
            return Check(setting.Type, setting.Required, NoChoices, raw, cell, blocks);
        }

        /// <summary>The rules, in their order: the first that applies decides and the rest are not run.</summary>
        private static Issue Check(LayoutColumnType type, bool required, IReadOnlyList<string> choices, object raw,
                                   SourceRef cell, IEnumerable<OutputKey> blocks)
        {
            // 1. An Excel error value is never a value, whatever the column and whatever it requires.
            if (raw is int code)
                return Raise(Rules.ErrorValue, cell, blocks, new[] { IssueText.Pair("code", code) }, GoTo());

            // 2. A blank: null, or text that is empty or only white space. An Error when a value is required.
            string text = raw as string;
            if (raw == null || (text != null && string.IsNullOrWhiteSpace(text)))
                return required ? Raise(Rules.RequiredBlank, cell, blocks, null, GoTo()) : null;

            // 3. By kind. Text takes anything: a number or a bool there is written as text.
            if (type == LayoutColumnType.Text)
                return null;
            if (type == LayoutColumnType.Choice)
            {
                // A number or a bool is compared as AsText writes it, so a number never matches.
                return Choice(text ?? AsText(raw), choices, cell, blocks);
            }

            // Number and Integer share one rule. Whether an Integer has a fraction is not checked here: the reader
            // and the layout gate do that. A bool has no reading; only text has.
            if (raw is double)
                return null;
            double? reading = text == null ? (double?)null : Reading(text.Trim());
            return TextForNumber(text ?? AsText(raw), reading, cell, blocks);
        }

        /// <summary>
        /// The issue every rule here raises: an Error about one cell only, which blocks what the row feeds, with its
        /// data and its fixes in order.
        /// </summary>
        private static Issue Raise(string rule, SourceRef cell, IEnumerable<OutputKey> blocks,
                                   KeyValuePair<string, string>[] data, params FixSuggestion[] fixes)
        {
            return new Issue(rule, IssueSeverity.Error, new[] { cell }, blocks, data, fixes);
        }

        /// <summary>
        /// Throws when a reference is not one cell: the issue points at it, and its fix may write it.
        /// </summary>
        private static void RequireCell(SourceRef cell)
        {
            if (!cell.IsOneCell)
                throw new ArgumentException("A check needs one cell: a table, a row and a column.", nameof(cell));
        }

        /// <summary>
        /// A cell that is neither a number nor text, as C-01 and C-06 report it: a bool as Excel spells it, and
        /// anything else in the invariant culture.
        /// </summary>
        internal static string AsText(object raw)
        {
            return raw is bool flag ? (flag ? "TRUE" : "FALSE") : Convert.ToString(raw, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Whether a cell is blank, as rule 2 reads it: null, or text that is empty or only white space.
        /// </summary>
        internal static bool Blank(object raw)
        {
            string text = raw as string;
            return raw == null || (text != null && string.IsNullOrWhiteSpace(text));
        }

        /// <summary>
        /// A cell as a name or a text: the text trimmed, or a cell that is not text as <see cref="AsText"/> writes
        /// it.
        /// </summary>
        internal static string Text(object raw)
        {
            string text = raw as string;
            return text != null ? text.Trim() : AsText(raw);
        }

        /// <summary>
        /// C-01: text where a number is expected. The issue's data is the text as the cell held it. With exactly one
        /// reading the fix offers to write that number and GoToCell comes second; with none, or with two, GoToCell is
        /// the only fix.
        /// </summary>
        private static Issue TextForNumber(string text, double? reading, SourceRef cell, IEnumerable<OutputKey> blocks)
        {
            if (reading == null)
                return Raise(Rules.TextForNumber, cell, blocks, new[] { IssueText.Pair("text", text) }, GoTo());
            double value = reading.Value;
            return Raise(Rules.TextForNumber, cell, blocks, new[] { IssueText.Pair("text", text) },
                         SetCells(cell, value, IssueText.Number(value)), GoTo());
        }

        /// <summary>
        /// The one number a text reads as, or null when it reads as none or as two. It is never read with the
        /// thread's culture (design 4.2.3): once with a point for its decimal sign, and once with a comma.
        /// </summary>
        private static double? Reading(string trimmed)
        {
            double? point = Read(trimmed, false);
            double? comma = Read(trimmed, true);
            if (point == null) return comma;
            if (comma == null || comma.Value == point.Value) return point;
            return null;
        }

        /// <summary>
        /// What a trimmed text reads as under one reading, when its pattern matches and the parse is a finite number.
        /// net48 throws <see cref="OverflowException"/> for a value too large, and net8.0 returns an infinity there:
        /// neither is a reading.
        /// </summary>
        private static double? Read(string trimmed, bool commaDecimal)
        {
            if (!(commaDecimal ? CommaDecimal : PointDecimal).IsMatch(trimmed))
                return null;
            string number = commaDecimal ? trimmed.Replace(".", string.Empty).Replace(',', '.')
                                         : trimmed.Replace(",", string.Empty);
            try
            {
                double value = double.Parse(number, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                                             CultureInfo.InvariantCulture);
                return double.IsInfinity(value) ? (double?)null : value;
            }
            catch (OverflowException)
            {
                return null;
            }
        }

        /// <summary>
        /// C-06: a choice StationX does not recognise. The issue's data is the trimmed text and the choices, in the
        /// layout's order. With exactly one choice one letter from the text the fix offers to write that choice as
        /// the layout spells it, and GoToCell comes second; otherwise GoToCell is the only fix.
        /// </summary>
        private static Issue Choice(string text, IReadOnlyList<string> choices, SourceRef cell,
                                    IEnumerable<OutputKey> blocks)
        {
            string trimmed = text.Trim();
            foreach (string choice in choices)
            {
                if (string.Equals(trimmed, choice, StringComparison.OrdinalIgnoreCase))
                    return null;
            }

            string offered = null;
            int near = 0;
            foreach (string choice in choices)
            {
                if (Distance(trimmed, choice) == 1)
                {
                    offered = choice;
                    near++;
                }
            }
            var data = new[] { IssueText.Pair("text", trimmed), IssueText.Pair("choices", string.Join(", ", choices)) };
            if (near != 1)
                return Raise(Rules.UnknownChoice, cell, blocks, data, GoTo());
            return Raise(Rules.UnknownChoice, cell, blocks, data, SetCells(cell, offered, offered), GoTo());
        }

        /// <summary>
        /// How many single characters, each inserted, deleted or substituted, turn one text into the other, each
        /// compared without case.
        /// </summary>
        private static int Distance(string a, string b)
        {
            var previous = new int[b.Length + 1];
            var current = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++)
                previous[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                current[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int same = char.ToUpperInvariant(a[i - 1]) == char.ToUpperInvariant(b[j - 1]) ? 0 : 1;
                    current[j] = Math.Min(Math.Min(current[j - 1], previous[j]) + 1, previous[j - 1] + same);
                }
                int[] swap = previous;
                previous = current;
                current = swap;
            }
            return previous[b.Length];
        }

        /// <summary>The fix that writes one value to the cell, with what it writes as the fix's data.</summary>
        private static FixSuggestion SetCells(SourceRef cell, object value, string written)
        {
            return new FixSuggestion(SuggestionKind.SetCells, new[] { new CellChange(cell, value) },
                                     new[] { IssueText.Pair("value", written) });
        }

        /// <summary>The fix that selects the cell, where only the user knows the value.</summary>
        internal static FixSuggestion GoTo()
        {
            return new FixSuggestion(SuggestionKind.GoToCell, null, null);
        }
    }
}
