/* ========================================================================================================
 * FILE: Tier1DdlFingerprint.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Database
 * --------------------------------------------------------------------------------------------------------
 * Isolates the part of the TIER-1 DDL that the schema rebuild actually acts on, so the drift fingerprint
 * answers the question the rebuild can answer.
 *
 * The fingerprint used to be a SHA-256 of the WHOLE BuildTier1Setup() text. But RebuildTier1Tables only
 * drops and recreates the SchemaGuardMap tables. The DDL then also created the retired pipeline log's two
 * tables, which the rebuild deliberately never dropped (they left the DDL with #703). So a comment edit, a
 * re-indent, or a column added to a non-guarded table
 * changed the hash and triggered a DESTRUCTIVE rebuild that could not, by construction, fix anything.
 * (Observed 2026-08-04: stored=[e14f374f] vs current=[aaab31e9] with all six guarded tables already
 * matching the DDL column-for-column.)
 *
 * This extracts each guarded table's CREATE TABLE body, normalizes away comments and whitespace, and
 * concatenates them in a deterministic order. A rebuild is then triggered by exactly what a rebuild can
 * repair: a column added, removed, renamed or retyped in a table that gets recreated.
 *
 * Pure and dependency-free (string handling only) so the extraction is exhaustively unit-testable —
 * MetadataOrchestrator drags DB/Office and cannot be file-linked into a net8 test project, which is why
 * this policy lives apart (same reason as SourceIntegrityGate / MappingHelpers / StreamingTsvReader).
 *
 * ASSUMPTION: the TIER-1 DDL is a fixed internal string with no '--' sequence inside a quoted literal.
 * That holds today (every DEFAULT is a short word such as 'Free' or 'MergeUpsert') and is asserted by test.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Text;

namespace mbiXaddin.Infrastructure.Database
{
    internal static class Tier1DdlFingerprint
    {
        /// <summary>
        /// Builds the normalized schema text for <paramref name="guardedTables"/> only.
        /// Returns false when any guarded table could not be located in <paramref name="fullDdl"/> — the
        /// caller must then fall back to the full DDL rather than hash a subset, because hashing a subset
        /// that silently lost a table would make a REAL schema change invisible. Over-triggering is a wasted
        /// rebuild; under-triggering is a corrupt cache.
        /// </summary>
        internal static bool TryBuildGuardedSchemaText(
            string fullDdl,
            IEnumerable<string> guardedTables,
            out string schemaText,
            out List<string> missingTables)
        {
            schemaText = null;
            missingTables = new List<string>();

            if (string.IsNullOrEmpty(fullDdl) || guardedTables == null) return false;

            // Deterministic order: the fingerprint must not depend on SchemaGuardMap's declaration order.
            var names = new List<string>(guardedTables);
            names.Sort(StringComparer.OrdinalIgnoreCase);

            var sb = new StringBuilder(1024);
            foreach (string table in names)
            {
                string body = ExtractCreateTableBody(fullDdl, table);
                if (body == null)
                {
                    missingTables.Add(table);
                    continue;
                }

                sb.Append(table.ToUpperInvariant()).Append(Normalize(body)).Append('\n');
            }

            if (missingTables.Count > 0) return false;

            schemaText = sb.ToString();
            return true;
        }

        /// <summary>
        /// Returns the parenthesised column list of `CREATE TABLE [IF NOT EXISTS] [table] ( ... )`, including
        /// both parentheses, or null when the table has no CREATE TABLE statement in the text.
        /// </summary>
        private static string ExtractCreateTableBody(string ddl, string table)
        {
            string bracketed = "[" + table + "]";

            int at = ddl.IndexOf(bracketed, StringComparison.OrdinalIgnoreCase);
            while (at >= 0)
            {
                if (IsPrecededByCreateTable(ddl, at))
                {
                    int open = ddl.IndexOf('(', at + bracketed.Length);
                    if (open < 0) return null;

                    int depth = 1;
                    int i = open + 1;
                    while (i < ddl.Length && depth > 0)
                    {
                        if (ddl[i] == '(') depth++;
                        else if (ddl[i] == ')') depth--;
                        i++;
                    }

                    return depth == 0 ? ddl.Substring(open, i - open) : null;
                }

                at = ddl.IndexOf(bracketed, at + 1, StringComparison.OrdinalIgnoreCase);
            }

            return null;
        }

        /// <summary>
        /// True when the text immediately before <paramref name="at"/> is a CREATE TABLE clause. Guards
        /// against matching the same bracketed name inside an INSERT, an index or a comment.
        /// </summary>
        private static bool IsPrecededByCreateTable(string ddl, int at)
        {
            int from = Math.Max(0, at - 64);
            string before = Normalize(ddl.Substring(from, at - from)).ToUpperInvariant().TrimEnd();

            return before.EndsWith("CREATE TABLE", StringComparison.Ordinal)
                || before.EndsWith("CREATE TABLE IF NOT EXISTS", StringComparison.Ordinal);
        }

        /// <summary>
        /// Strips SQL line comments and collapses every whitespace run to a single space, so re-indenting a
        /// column list or rewriting a comment is NOT schema drift. A column added, removed, renamed or
        /// retyped still changes the result.
        /// </summary>
        private static string Normalize(string sql)
        {
            var sb = new StringBuilder(sql.Length);
            bool lastWasSpace = false;
            int i = 0;

            while (i < sql.Length)
            {
                if (sql[i] == '-' && i + 1 < sql.Length && sql[i + 1] == '-')
                {
                    while (i < sql.Length && sql[i] != '\n') i++;
                    continue;
                }

                if (char.IsWhiteSpace(sql[i]))
                {
                    if (!lastWasSpace) { sb.Append(' '); lastWasSpace = true; }
                    i++;
                    continue;
                }

                sb.Append(sql[i]);
                lastWasSpace = false;
                i++;
            }

            return sb.ToString().Trim();
        }
    }
}
