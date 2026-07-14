/* ========================================================================================================
 * FILE: SqlIdentifier.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Database
 * --------------------------------------------------------------------------------------------------------
 * One place to bracket-quote a SQLite identifier (table/column name) that MUST be interpolated because
 * SQLite cannot parameterize identifiers. Trims surrounding whitespace and strips ']' so a hostile or
 * typo'd name cannot break out of the [ ] quoting (DRY audit finding E: this guard was hand-reimplemented
 * in ExportQuerySql and several LocalDbManager sites, and MISSING at three others).
 *
 * Deliberately DISTINCT from SqlBuilderService.Sanitize(): Sanitize rewrites every non-alphanumeric char to
 * '_' when generating a NEW physical name, whereas BracketQuote must PRESERVE the real existing name and
 * only neutralize the single breakout character ']'.
 * ======================================================================================================== */

namespace mbiXaddin.Infrastructure.Database
{
    internal static class SqlIdentifier
    {
        /// <summary>Returns <c>[name]</c> with surrounding whitespace trimmed and any ']' stripped.</summary>
        public static string BracketQuote(string name)
            => "[" + (name ?? string.Empty).Trim().Replace("]", string.Empty) + "]";
    }
}
