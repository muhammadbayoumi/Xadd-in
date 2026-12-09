using System;
using System.Collections.Generic;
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
        /// <summary>Creates a column. A <see cref="ColumnType.Choice"/> column needs its choices, and only it may have them.</summary>
        /// <param name="header">The header, matched trimmed and ignoring case.</param>
        /// <param name="type">The kind of value.</param>
        /// <param name="required">Whether every row must have a value.</param>
        /// <param name="unit">The unit shown in the window, such as "mm"; never stored in the sheet.</param>
        /// <param name="choices">The allowed values of a choice column.</param>
        /// <param name="numberFormat">The number format the column gets when its table is created (SR-b).</param>
        /// <param name="check">The module's own rule: a problem, or <c>null</c> when the value is fine.</param>
        public ColumnSpec(string header, ColumnType type, bool required, string unit = null, IReadOnlyList<string> choices = null,
                          string numberFormat = null, Func<CellValue, ValueProblem> check = null)
        {
            if (string.IsNullOrWhiteSpace(header)) throw new ArgumentException("A header is required.", nameof(header));
            if (!Enum.IsDefined(typeof(ColumnType), type)) throw new ArgumentOutOfRangeException(nameof(type));

            string[] list = (choices ?? Array.Empty<string>()).Select(c => c?.Trim()).ToArray();
            if (type == ColumnType.Choice)
            {
                if (list.Length == 0) throw new ArgumentException("A choice column needs its choices.", nameof(choices));
                if (list.Any(string.IsNullOrEmpty)) throw new ArgumentException("A choice cannot be empty.", nameof(choices));
                if (list.Distinct(StringComparer.OrdinalIgnoreCase).Count() != list.Length)
                    throw new ArgumentException("The choices repeat a value.", nameof(choices));
            }
            else if (list.Length > 0)
            {
                throw new ArgumentException("Only a choice column has choices.", nameof(choices));
            }

            Header = header.Trim();
            Type = type;
            Required = required;
            Unit = unit;
            Choices = Array.AsReadOnly(list);
            NumberFormat = numberFormat;
            Check = check;
        }

        /// <summary>The header, trimmed. Matched ignoring case.</summary>
        public string Header { get; }

        /// <summary>The kind of value.</summary>
        public ColumnType Type { get; }

        /// <summary>Whether every row must have a value.</summary>
        public bool Required { get; }

        /// <summary>The unit shown in the window, or <c>null</c>. Never stored in the sheet.</summary>
        public string Unit { get; }

        /// <summary>The allowed values, trimmed; empty unless the column is a choice column.</summary>
        public IReadOnlyList<string> Choices { get; }

        /// <summary>The number format set when the table is created (SR-b), or <c>null</c>.</summary>
        public string NumberFormat { get; }

        /// <summary>
        /// The module's own rule, run only on a value that is not blank and passed the type check; <c>null</c> when the
        /// module has none. An exception it throws reaches the code that asked for the read.
        /// </summary>
        public Func<CellValue, ValueProblem> Check { get; }

        /// <summary>
        /// The choice a value stands for, in the column's own spelling, or <c>null</c> when it stands for none. The value
        /// is compared as a person reads it (<see cref="CellValue.ToString"/>), trimmed and ignoring case, so a choice
        /// "8" also matches the number 8 that Excel makes of a typed 8 (design 4.2.3). Nothing is parsed.
        /// </summary>
        public string FindChoice(CellValue value)
        {
            if (value.Kind == CellKind.Empty || value.Kind == CellKind.Error) return null;
            string text = value.ToString().Trim();
            foreach (string choice in Choices)
            {
                if (string.Equals(choice, text, StringComparison.OrdinalIgnoreCase)) return choice;
            }
            return null;
        }
    }
}
