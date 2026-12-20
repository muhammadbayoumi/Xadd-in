using System;

namespace mbi.platform.editing
{
    /// <summary>What is wrong in a table that was read (design 3.6.3).</summary>
    public enum TableProblemKind
    {
        /// <summary>A required column, or a key column even when it is optional, is not in the table.</summary>
        MissingHeader,

        /// <summary>
        /// An optional column that is not a key is not in the table. A warning, not an error: the read goes on, the
        /// column's cells read as empty, and the finding names the column, so a renamed header is never silent (#339).
        /// </summary>
        MissingOptionalHeader,

        /// <summary>Two columns have the same header once trimmed and compared ignoring case.</summary>
        DuplicateHeader,

        /// <summary>A row has no value in a column that identifies it.</summary>
        MissingKey,

        /// <summary>Two or more rows have the same key.</summary>
        DuplicateKey,

        /// <summary>A table without key columns does not hold exactly one row.</summary>
        WrongRowCount,

        /// <summary>A required cell is empty.</summary>
        MissingValue,

        /// <summary>A value of the wrong kind, such as text in a number column.</summary>
        WrongType,

        /// <summary>A choice column holds a value outside its choices.</summary>
        NotAChoice,

        /// <summary>A cell holds an Excel error.</summary>
        ErrorValue,

        /// <summary>The module's own check refused the value; the rule id is the module's.</summary>
        RuleFailed,

        /// <summary>Excel gave a value of a kind it never gives, so it was read as empty.</summary>
        UnsupportedValue,
    }

    /// <summary>The platform's rule ids for the problems it finds itself; a <see cref="TableProblemKind.RuleFailed"/> carries the module's.</summary>
    public static class TableRuleIds
    {
        /// <summary>See <see cref="TableProblemKind.MissingHeader"/>.</summary>
        public const string MissingHeader = "table.missing-header";

        /// <summary>See <see cref="TableProblemKind.MissingOptionalHeader"/>.</summary>
        public const string MissingOptionalHeader = "table.missing-optional-header";

        /// <summary>See <see cref="TableProblemKind.DuplicateHeader"/>.</summary>
        public const string DuplicateHeader = "table.duplicate-header";

        /// <summary>See <see cref="TableProblemKind.MissingKey"/>.</summary>
        public const string MissingKey = "table.missing-key";

        /// <summary>See <see cref="TableProblemKind.DuplicateKey"/>.</summary>
        public const string DuplicateKey = "table.duplicate-key";

        /// <summary>See <see cref="TableProblemKind.WrongRowCount"/>.</summary>
        public const string WrongRowCount = "table.wrong-row-count";

        /// <summary>See <see cref="TableProblemKind.MissingValue"/>.</summary>
        public const string MissingValue = "value.missing";

        /// <summary>See <see cref="TableProblemKind.WrongType"/>.</summary>
        public const string WrongType = "value.wrong-type";

        /// <summary>See <see cref="TableProblemKind.NotAChoice"/>.</summary>
        public const string NotAChoice = "value.not-a-choice";

        /// <summary>See <see cref="TableProblemKind.ErrorValue"/>.</summary>
        public const string ErrorValue = "value.error";

        /// <summary>See <see cref="TableProblemKind.UnsupportedValue"/>.</summary>
        public const string UnsupportedValue = "value.unsupported";
    }

    /// <summary>One problem in a table that was read: what, where, and what the user reads.</summary>
    public sealed class TableProblem
    {
        /// <summary>
        /// Creates a problem. A problem of a row carries the row's key and sheet row; a problem of a header carries the
        /// header row; a problem of the whole table has sheet row 0. None of the last two has a key.
        /// </summary>
        public TableProblem(TableProblemKind kind, string ruleId, string message, string header = null, string key = null, int sheetRow = 0)
        {
            if (string.IsNullOrWhiteSpace(ruleId)) throw new ArgumentException("A rule id is required.", nameof(ruleId));
            if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("A message is required.", nameof(message));
            if (sheetRow < 0) throw new ArgumentOutOfRangeException(nameof(sheetRow));
            Kind = kind;
            RuleId = ruleId;
            Message = message;
            Header = header;
            Key = key;
            SheetRow = sheetRow;
        }

        /// <summary>What is wrong.</summary>
        public TableProblemKind Kind { get; }

        /// <summary>The rule's id: one of <see cref="TableRuleIds"/>, or the module's for <see cref="TableProblemKind.RuleFailed"/>.</summary>
        public string RuleId { get; }

        /// <summary>What the user reads.</summary>
        public string Message { get; }

        /// <summary>The column the problem is in, as the schema spells it, or <c>null</c> when it is in no one column.</summary>
        public string Header { get; }

        /// <summary>The row's key, "" when the row has none, or <c>null</c> when the problem is in no row.</summary>
        public string Key { get; }

        /// <summary>The sheet row the problem is on, a body row or the header row, or 0 for a problem of the whole table.</summary>
        public int SheetRow { get; }

        /// <summary>
        /// Whether the problem is a warning, not an error: only a missing optional column is (#339), as the read goes on
        /// and its cells read as empty. The one rule a view of the read follows for the problem's role and prefix.
        /// </summary>
        public bool IsWarning => Kind == TableProblemKind.MissingOptionalHeader;
    }
}
