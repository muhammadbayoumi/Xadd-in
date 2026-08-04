using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Configuration;
using mbiXaddin.Infrastructure.Database;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Pins the TIER-1 drift TRIGGER to what a TIER-1 rebuild can actually repair.
    ///
    /// The fingerprint used to hash the whole BuildTier1Setup() text while RebuildTier1Tables only drops the
    /// SchemaGuardMap tables. Observed on 2026-08-04: stored=[e14f374f] vs current=[aaab31e9] while all six
    /// guarded tables already matched the DDL column-for-column — a destructive rebuild demanded for a
    /// difference it could not fix. These tests state the contract in both directions: schema changes to a
    /// recreated table MUST trigger, and everything else MUST NOT.
    /// </summary>
    public class Tier1DdlFingerprintTests
    {
        private static readonly string[] Guarded = { "_SYS_ALPHA", "_SYS_BETA" };

        // Normalized to LF deliberately. .gitattributes sets `* text=auto`, so this source file is checked
        // out with CRLF on Windows and LF elsewhere — and a verbatim string literal captures whichever the
        // working copy has. Tests below edit the DDL by searching for text that includes a newline, which
        // silently matched NOTHING on a CRLF checkout: the "edited" DDL came back identical, the two
        // fingerprints compared equal, and the assertion failed on CI while passing locally.
        private static readonly string SyntheticDdl = RawSyntheticDdl.Replace("\r\n", "\n");

        private const string RawSyntheticDdl = @"
-- header comment
CREATE TABLE IF NOT EXISTS [_SYS_ALPHA] (
    KEY_COL   TEXT PRIMARY KEY NOT NULL,   -- the key
    NAME_COL  TEXT
);

CREATE TABLE IF NOT EXISTS [_SYS_BETA] (
    A TEXT NOT NULL,
    B INTEGER DEFAULT 0,
    PRIMARY KEY (A, B)
);

-- never dropped by the rebuild
CREATE TABLE IF NOT EXISTS [_SYS_UNGUARDED] (
    LOG_ID INTEGER PRIMARY KEY AUTOINCREMENT
);
";

        private static string Text(string ddl, IEnumerable<string> tables = null)
        {
            string result;
            List<string> missing;
            Assert.True(
                Tier1DdlFingerprint.TryBuildGuardedSchemaText(ddl, tables ?? Guarded, out result, out missing),
                "extraction failed; missing: " + string.Join(", ", missing));
            return result;
        }

        // ── MUST NOT trigger a rebuild ────────────────────────────────────────────────────────────────

        [Fact]
        public void CommentEdit_InsideAGuardedTable_DoesNotChangeTheFingerprint()
        {
            string edited = SyntheticDdl.Replace("-- the key", "-- the primary key, renamed comment only");
            Assert.Equal(Text(SyntheticDdl), Text(edited));
        }

        [Fact]
        public void Reindenting_DoesNotChangeTheFingerprint()
        {
            string edited = SyntheticDdl
                .Replace("    KEY_COL   TEXT", "\t\tKEY_COL TEXT")
                .Replace("    NAME_COL  TEXT", "        NAME_COL     TEXT");
            Assert.Equal(Text(SyntheticDdl), Text(edited));
        }

        [Fact]
        public void ChangingANonGuardedTable_DoesNotChangeTheFingerprint()
        {
            string edited = SyntheticDdl.Replace(
                "LOG_ID INTEGER PRIMARY KEY AUTOINCREMENT",
                "LOG_ID INTEGER PRIMARY KEY AUTOINCREMENT,\n    SEVERITY TEXT,\n    PAYLOAD TEXT");
            Assert.Equal(Text(SyntheticDdl), Text(edited));
        }

        [Fact]
        public void DeclarationOrderOfGuardedTables_DoesNotChangeTheFingerprint()
        {
            Assert.Equal(Text(SyntheticDdl, new[] { "_SYS_ALPHA", "_SYS_BETA" }),
                         Text(SyntheticDdl, new[] { "_SYS_BETA", "_SYS_ALPHA" }));
        }

        // ── MUST trigger a rebuild ────────────────────────────────────────────────────────────────────

        [Fact]
        public void AddingAColumnToAGuardedTable_ChangesTheFingerprint()
        {
            string edited = SyntheticDdl.Replace("    NAME_COL  TEXT\n", "    NAME_COL  TEXT,\n    EXTRA TEXT\n");
            Assert.NotEqual(Text(SyntheticDdl), Text(edited));
        }

        [Fact]
        public void RenamingAColumnInAGuardedTable_ChangesTheFingerprint()
        {
            Assert.NotEqual(Text(SyntheticDdl), Text(SyntheticDdl.Replace("NAME_COL", "LABEL_COL")));
        }

        [Fact]
        public void RetypingAColumnInAGuardedTable_ChangesTheFingerprint()
        {
            Assert.NotEqual(Text(SyntheticDdl), Text(SyntheticDdl.Replace("B INTEGER DEFAULT 0", "B TEXT DEFAULT ''")));
        }

        [Fact]
        public void ChangingACompositePrimaryKey_ChangesTheFingerprint()
        {
            Assert.NotEqual(Text(SyntheticDdl), Text(SyntheticDdl.Replace("PRIMARY KEY (A, B)", "PRIMARY KEY (A)")));
        }

        // ── Failure handling ──────────────────────────────────────────────────────────────────────────

        [Fact]
        public void AGuardedTableAbsentFromTheDdl_FailsAndNamesIt()
        {
            string result;
            List<string> missing;
            bool ok = Tier1DdlFingerprint.TryBuildGuardedSchemaText(
                SyntheticDdl, new[] { "_SYS_ALPHA", "_SYS_GONE" }, out result, out missing);

            // Returning a partial hash would make a genuinely missing table look like "no drift" — the one
            // failure mode worse than an unnecessary rebuild.
            Assert.False(ok);
            Assert.Null(result);
            Assert.Equal(new[] { "_SYS_GONE" }, missing.ToArray());
        }

        [Fact]
        public void ABracketedNameOutsideACreateTable_IsNotMistakenForTheDefinition()
        {
            string withIndex = SyntheticDdl + "\nCREATE INDEX IX ON [_SYS_ALPHA] (NAME_COL);\n";
            Assert.Equal(Text(SyntheticDdl), Text(withIndex));
        }

        // ── Against the REAL shipped DDL ──────────────────────────────────────────────────────────────

        [Fact]
        public void EveryGuardedTable_IsLocatableInTheRealDdl()
        {
            string result;
            List<string> missing;
            bool ok = Tier1DdlFingerprint.TryBuildGuardedSchemaText(
                SqlBuilderService.BuildTier1Setup(),
                SchemaGuardMap.Entries.Select(e => e.TableName),
                out result, out missing);

            Assert.True(ok,
                "The real TIER-1 DDL no longer yields a CREATE TABLE for every SchemaGuardMap table, so drift " +
                "detection has silently fallen back to hashing the whole text. Missing: " +
                string.Join(", ", missing));

            foreach (var entry in SchemaGuardMap.Entries)
                Assert.Contains(entry.TableName, result);
        }

        [Fact]
        public void TheRealFingerprint_ExcludesTablesTheRebuildNeverDrops()
        {
            string result = Text(SqlBuilderService.BuildTier1Setup(),
                                 SchemaGuardMap.Entries.Select(e => e.TableName));

            // These exist in the DDL but are deliberately never dropped, so a change to them must not be
            // able to demand a destructive rebuild.
            Assert.DoesNotContain("_SYS_PIPELINE_LOG", result);
            Assert.DoesNotContain("_SYS_PERSISTENT_ALERTS", result);
        }

        [Fact]
        public void TheRealDdl_HasNoCommentMarkerInsideAQuotedLiteral()
        {
            // Tier1DdlFingerprint.Normalize strips '--' to end-of-line without tracking quotes. That is safe
            // only while no '--' sits inside a string literal. Checked PER LINE: a SQL literal in this DDL
            // never spans lines, and a whole-file scan would be desynchronised by apostrophes in prose
            // comments ("the table's key"), making the tripwire cry wolf instead of catching the real case.
            string[] lines = SqlBuilderService.BuildTier1Setup().Split('\n');

            for (int n = 0; n < lines.Length; n++)
            {
                string line = lines[n];
                bool inLiteral = false;

                for (int i = 0; i < line.Length; i++)
                {
                    if (line[i] == '\'') { inLiteral = !inLiteral; continue; }
                    if (line[i] != '-' || i + 1 >= line.Length || line[i + 1] != '-') continue;

                    Assert.False(inLiteral,
                        $"Line {n + 1} of the TIER-1 DDL has '--' inside a quoted literal: {line.Trim()} " +
                        "— Normalize would treat it as a comment and silently drop the rest of the line " +
                        "from the fingerprint.");

                    break;   // a genuine comment marker: everything after it on this line is prose
                }
            }
        }
    }
}
