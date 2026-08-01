using System;
using System.Collections.Generic;
using System.IO;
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
    /// suite silently.
    /// </summary>
    public class SkipRowsWiringGuardTests
    {
        private static string ReadIngestionServiceSource()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;

            Assert.True(dir != null,
                $"Could not locate the repository root (mbiXaddin.slnx) from {AppContext.BaseDirectory}");

            string path = Path.Combine(
                dir.FullName, "mbiXaddin", "Infrastructure", "Services", "Ingestion", "DataIngestionService.cs");
            Assert.True(File.Exists(path), $"Expected DataIngestionService.cs at {path}");

            return File.ReadAllText(path);
        }

        /// <summary>
        /// Returns the argument text of every StreamingTsvReader.FromStream(...) call, paren-balanced so a
        /// call split across lines or wrapping File.OpenRead(...) is captured whole.
        /// </summary>
        private static List<string> FromStreamCallArguments(string source)
        {
            const string marker = "StreamingTsvReader.FromStream(";
            var calls = new List<string>();

            int at = source.IndexOf(marker, StringComparison.Ordinal);
            while (at >= 0)
            {
                int open = at + marker.Length;
                int depth = 1;
                int i = open;
                while (i < source.Length && depth > 0)
                {
                    if (source[i] == '(') depth++;
                    else if (source[i] == ')') depth--;
                    if (depth > 0) i++;
                }

                calls.Add(source.Substring(open, i - open));
                at = source.IndexOf(marker, i, StringComparison.Ordinal);
            }

            return calls;
        }

        [Fact]
        public void EveryFromStreamCall_PassesSkipRows()
        {
            var calls = FromStreamCallArguments(ReadIngestionServiceSource());

            // Pinning the count is deliberate: it stops the guard passing vacuously if the reads are moved or
            // removed, and forces any NEW read site to make a conscious skipRows decision.
            Assert.Equal(2, calls.Count); // Phase 1 header read + Phase 2 row stream

            foreach (var args in calls)
                Assert.Contains("skipRows", args, StringComparison.Ordinal);
        }
    }
}
