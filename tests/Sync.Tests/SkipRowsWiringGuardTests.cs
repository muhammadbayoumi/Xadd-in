using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Guards the SkipRows WIRING, which no other test can reach. StreamingTsvReaderTests proves the reader
    /// itself honours skipRows, but the defect being pinned here lived in DataIngestionService: it computed
    /// skipRows and then built the HEADER reader without it, so the header was taken from line 1 and every
    /// Exact header mapping missed (the Saudi Contractors source ingested 0 rows). DataIngestionService.cs
    /// carries DB/Office dependencies and cannot be file-linked into net8 like the pure classes above, so the
    /// call sites are asserted against the source text instead — a revert would otherwise pass the whole
    /// suite silently. See <see cref="SourceTextGuard"/> for the shared scanning machinery.
    ///
    /// Scope notes, each earned by a demonstrated hole in the first version of this guard:
    ///  • The WHOLE Ingestion folder is scanned, not one hardcoded file, so a read added to a sibling partial
    ///    (DataIngestionService.Mapping.cs) or any new file cannot slip past.
    ///  • BOTH construction forms are matched — the static factory AND `new StreamingTsvReader(...)`, whose
    ///    skipRows parameter is optional and defaults to 0.
    ///  • Comments and string literals are blanked first. Without that, a `//` mention of the marker was
    ///    counted as a call (letting the guard pass with ZERO real call sites) and a stray parenthesis inside
    ///    a string literal unbalanced the scanner.
    ///  • A literal `skipRows: 0` is rejected: passing the argument by name but hard-wiring it to zero
    ///    reproduces the original production symptom while satisfying a mere "is the token present" check.
    /// </summary>
    public class SkipRowsWiringGuardTests
    {
        // The two production reads (Phase 1 header + Phase 2 row stream) in DataIngestionService.cs, plus the
        // internal `new StreamingTsvReader(sr, skipRows)` inside StreamingTsvReader.FromStream itself.
        private const int ExpectedConstructionSites = 3;

        private static readonly string[] Markers =
        {
            "StreamingTsvReader.FromStream(",
            "new StreamingTsvReader(",
        };

        private static string IngestionFolder()
        {
            string path = Path.Combine(
                SourceTextGuard.RepoRoot(), "mbiXaddin", "Infrastructure", "Services", "Ingestion");
            Assert.True(Directory.Exists(path), $"Expected the Ingestion folder at {path}");
            return path;
        }

        private static List<(string File, string Args)> ConstructionSites()
        {
            var sites = new List<(string, string)>();

            foreach (string file in Directory.GetFiles(IngestionFolder(), "*.cs", SearchOption.AllDirectories)
                                             .OrderBy(f => f, StringComparer.Ordinal))
            {
                string code = SourceTextGuard.Scrub(File.ReadAllText(file));
                string name = Path.GetFileName(file);

                foreach (string marker in Markers)
                    foreach (string args in SourceTextGuard.CallArguments(code, marker))
                        sites.Add((name, args));
            }

            return sites;
        }

        [Fact]
        public void EveryConstructionSite_PassesAConfiguredSkipRows()
        {
            var sites = ConstructionSites();

            // Pinning the count stops the guard passing vacuously if the reads are moved, inlined or removed.
            // If you legitimately ADDED a StreamingTsvReader construction, that is not a wiring break — decide
            // what skipRows it needs, then bump ExpectedConstructionSites.
            Assert.True(sites.Count == ExpectedConstructionSites,
                $"Expected {ExpectedConstructionSites} StreamingTsvReader construction sites in the Ingestion " +
                $"folder but found {sites.Count}: " +
                string.Join(" | ", sites.Select(s => $"{s.File}({s.Args.Trim()})")));

            foreach (var (file, args) in sites)
            {
                Assert.True(args.IndexOf("skipRows", StringComparison.Ordinal) >= 0,
                    $"{file}: a StreamingTsvReader is constructed without passing skipRows, so the header " +
                    $"would be read from line 1 regardless of CONTEXT_PROPS. Args: <<{args.Trim()}>>");

                // Passing the argument by name but hard-wiring it to zero is the same defect wearing the
                // token that the presence check looks for.
                Assert.True(
                    SourceTextGuard.Dense(args).IndexOf("skipRows:0", StringComparison.Ordinal) < 0,
                    $"{file}: skipRows is hard-wired to 0, which reproduces the original defect for any " +
                    $"source configuring SkipRows. Args: <<{args.Trim()}>>");
            }
        }

        [Fact]
        public void SkipRows_IsReadFromConfig_AndCarriedIntoPhase2()
        {
            string code = SourceTextGuard.ReadScrubbed(
                "mbiXaddin", "Infrastructure", "Services", "Ingestion", "DataIngestionService.cs");

            // The value must come from configuration, not a constant. Hard-wiring the local to 0 would leave
            // every call site above still "passing skipRows" while ingesting with the defective semantics.
            Assert.True(code.IndexOf("CONTEXT_PROPS?.SkipRows", StringComparison.Ordinal) >= 0,
                "DataIngestionService no longer reads SkipRows from CONTEXT_PROPS — the configured value " +
                "cannot reach the header read.");

            // Phase 1 computes skipRows locally; Phase 2 re-reads the staged file from prep.SkipRows. If the
            // handoff is dropped, the two phases silently disagree about where the header is.
            Assert.True(
                SourceTextGuard.Dense(code).IndexOf("prep.SkipRows=skipRows;", StringComparison.Ordinal) >= 0,
                "DataIngestionService does not carry skipRows into PreparedSource, so Phase 2 would stream " +
                "the row body with a different skip than Phase 1 used for the header.");
        }
    }
}
