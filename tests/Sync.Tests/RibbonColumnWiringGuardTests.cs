using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// A column added to `_SYS_RIBBON_CONTROLS` has to land in THREE places, and missing one fails in a
    /// different way each time:
    ///
    ///   entity     — SchemaIntegrityCheck raises MISSING_COLUMN as a hard error if the DDL lacks it,
    ///                so this pair is at least loud
    ///   DDL        — same
    ///   ParseRow   — SILENT. RibbonControlService reads rows back from SQLite with a hand-written
    ///                column list; `SELECT *` loads the column and ParseRow then drops it on the floor.
    ///                The sheet has the value, the database has the value, and the ribbon never sees it.
    ///
    /// That third one is why this guard exists. It cannot be caught by a behavioural test — the code
    /// compiles, the sync succeeds, and the feature simply does nothing.
    /// </summary>
    public class RibbonColumnWiringGuardTests
    {
        /// <summary>Every column of the ribbon-controls row, as the sheet spells it.</summary>
        private static readonly string[] Columns =
        {
            "ITEM_KEY", "CONTROL_KEY", "PARENT_KEY", "ORDER", "REGION",
            "ACTION_CLASS", "MENU_LAYOUT", "ACTION_TAG", "LABEL",
            "SCREEN_TIP", "SUPER_TIP", "ICON", "IS_ACTIVE",
            // A library menu's footer (#707).
            "SOURCE", "LATEST_EDITION", "LATEST_YEAR",
        };

        /// <summary>
        /// RAW, deliberately — not SourceTextGuard.ReadScrubbed. Every column name here lives INSIDE a
        /// string literal (`[JsonProperty("MENU_LAYOUT")]`, `SafeStr(row, "MENU_LAYOUT")`, the SQL text),
        /// and the scrubber blanks literals. Scrubbing would make this guard pass on an empty file.
        /// </summary>
        private static string Raw(params string[] parts)
            => File.ReadAllText(Path.Combine(
                   new[] { SourceTextGuard.RepoRoot() }.Concat(parts).ToArray()));

        private static string Entity() => Raw("mbiXaddin", "Core", "Entities", "RibbonControlEntity.cs");
        private static string Ddl() => Raw("mbiXaddin", "Infrastructure", "Database", "SqlBuilderService.cs");
        private static string Reader() => Raw("mbiXaddin", "UI", "Commands", "RibbonControlService.cs");

        /// <summary>The body of ParseRow, from its signature to its closing brace at the method's indent.</summary>
        private static string ParseRowBody()
        {
            string reader = Reader().Replace("\r", string.Empty);
            const string signature = "private static RibbonControlEntity ParseRow(DataRow row)";
            int start = reader.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(start >= 0, signature + " is gone.");
            int end = reader.IndexOf("\n        }\n", start, StringComparison.Ordinal);
            Assert.True(end > start, "ParseRow has no closing brace at its own indent.");
            return reader.Substring(start, end - start);
        }

        [Fact]
        public void EveryColumnReachesTheEntityTheDdlAndTheReader()
        {
            string entity = Entity(), ddl = Ddl();

            // Bounded to ParseRow, and the name matched in quotes: a loose match over the whole file passed
            // on unrelated text (SOURCE inside SOURCE_REGION, item.LATEST_YEAR at a call site) (#939 review).
            string reader = ParseRowBody();

            foreach (string col in Columns)
            {
                Assert.True(entity.IndexOf($"\"{col}\"", StringComparison.Ordinal) >= 0,
                    $"{col} has no [JsonProperty] on RibbonControlEntity — the sheet value never reaches the entity.");

                Assert.True(ddl.IndexOf(col, StringComparison.Ordinal) >= 0,
                    $"{col} is missing from the _SYS_RIBBON_CONTROLS DDL. SchemaIntegrityCheck will fail the " +
                    "next sync with MISSING_COLUMN.");

                // IS_ACTIVE is filtered in the SQL and set, not read; every other column must appear as a
                // quoted column name inside ParseRow (row["ITEM_KEY"], SafeInt(row, "ORDER"), SafeStr(...)).
                string expected = col == "IS_ACTIVE" ? "IS_ACTIVE = true" : $"\"{col}\"";
                Assert.True(reader.IndexOf(expected, StringComparison.Ordinal) >= 0,
                    $"{col} is not read by RibbonControlService.ParseRow. SELECT * loads it and ParseRow " +
                    "drops it silently — the value exists everywhere except where it is used.");
            }
        }

        [Fact]
        public void TheLayoutColumnIsActuallyConsulted()
        {
            // Present-in-ParseRow is not the same as used. Without this, MENU_LAYOUT could be read into
            // the entity and never asked about.
            string reader = Reader();

            Assert.True(reader.IndexOf("MenuLayoutParser.Parse", StringComparison.Ordinal) >= 0,
                "MENU_LAYOUT is read but never parsed — no menu can change shape.");
            Assert.True(reader.IndexOf("layout: ResolveLayout(item)", StringComparison.Ordinal) >= 0,
                "The resolved layout is never passed to the menu builder.");
        }

        [Fact]
        public void TheStaleActionClassDefaultIsGone()
        {
            // "ExportEntity" is a spelling ActionRouter has never accepted; a row omitting ACTION_CLASS
            // fell through to "no action configured" while the default implied it would export.
            foreach (var (name, code) in new[] { ("ParseRow", Reader()), ("the DDL", Ddl()) })
                Assert.True(code.IndexOf("'ExportEntity'", StringComparison.Ordinal) < 0
                         && code.IndexOf("\"ExportEntity\"", StringComparison.Ordinal) < 0,
                    $"{name} still defaults ACTION_CLASS to ExportEntity, which the router rejects.");
        }
    }
}
