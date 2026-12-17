using System;
using System.IO;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Guards the one-time drop of the retired pipeline log's two tables (_SYS_PIPELINE_LOG and
    /// _SYS_PERSISTENT_ALERTS, #703, the owner's answer B on #706). MetadataOrchestrator carries DB/Office
    /// dependencies and is not file-linked into a test project, so the call sites are asserted against the
    /// source text: each Tier-1 path that leaves an existing database in place must call
    /// DropRetiredLogTables, and the list must name both tables.
    ///
    /// What this cannot see: that the DROP really runs against an old database. That is the owner's check
    /// in Excel, on a machine whose database still holds the two tables.
    /// </summary>
    public class RetiredLogTablesDropGuardTests
    {
        private static readonly string[] FileParts =
            { "mbiXaddin", "Infrastructure", "Services", "Sync", "Metadata", "MetadataOrchestrator.Tier1Schema.cs" };

        private const string DropCall = "DropRetiredLogTables();";

        private static string DenseScrubbed() => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(FileParts));

        /// <summary>The balanced block that opens with <paramref name="opener"/> (which ends with '{').</summary>
        private static string Block(string dense, string opener)
        {
            int at = dense.IndexOf(opener, StringComparison.Ordinal);
            Assert.True(at >= 0, $"No block '{opener}' - re-anchor this guard.");
            Assert.True(dense.IndexOf(opener, at + 1, StringComparison.Ordinal) < 0, $"'{opener}' is not unique.");

            int depth = 0;
            for (int i = at + opener.Length - 1; i < dense.Length; i++)
            {
                if (dense[i] == '{') depth++;
                else if (dense[i] == '}' && --depth == 0) return dense.Substring(at, i - at + 1);
            }

            throw new InvalidOperationException("Unbalanced braces after " + opener);
        }

        [Fact]
        public void UnchangedSchema_DropsTheRetiredTables()
        {
            string ensure = SourceTextGuard.Body(DenseScrubbed(), "privatevoidEnsureTier1Tables(");
            string block = Block(ensure, "if(storedHash==currentHash){");

            Assert.Contains(DropCall, block);
        }

        [Fact]
        public void DeferredRebuild_DropsTheRetiredTables()
        {
            string ensure = SourceTextGuard.Body(DenseScrubbed(), "privatevoidEnsureTier1Tables(");
            string block = Block(ensure, "elseif(!allowDestructiveRebuild){");

            Assert.Contains(DropCall, block);
            Assert.True(block.IndexOf(DropCall, StringComparison.Ordinal) < block.IndexOf("return;", StringComparison.Ordinal),
                "The offline path returns early; the drop must come before that return.");
        }

        [Fact]
        public void Rebuild_DropsTheRetiredTablesAfterItsTransaction()
        {
            string rebuild = SourceTextGuard.Body(DenseScrubbed(), "privatevoidRebuildTier1Tables(");
            int lastCatch = rebuild.LastIndexOf("catch", StringComparison.Ordinal);

            Assert.True(lastCatch >= 0, "RebuildTier1Tables has no catch any more - re-anchor this guard.");
            Assert.True(rebuild.IndexOf(DropCall, lastCatch, StringComparison.Ordinal) > lastCatch,
                "After a rebuild the retired tables must be dropped, outside the rebuild's transaction.");
        }

        [Fact]
        public void TheList_NamesBothRetiredTables()
        {
            // Read unscrubbed: the scrubber blanks string literals, and the table names are literals.
            var parts = new System.Collections.Generic.List<string> { SourceTextGuard.RepoRoot() };
            parts.AddRange(FileParts);
            string dense = SourceTextGuard.Dense(File.ReadAllText(Path.Combine(parts.ToArray())));

            Assert.Contains("RetiredLogTables={\"_SYS_PIPELINE_LOG\",\"_SYS_PERSISTENT_ALERTS\"};", dense);
        }
    }
}
