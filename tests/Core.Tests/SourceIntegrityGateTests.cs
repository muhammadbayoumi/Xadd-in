using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using mbiXaddin.Core.Entities;
using mbiXaddin.Infrastructure.Services;

namespace Core.Tests
{
    /// <summary>
    /// Regression tests for the ingestion payload/header-alignment gate.
    ///
    /// THE INCIDENT (production log 2026-08-01, runs 11:31:02 and 11:35:50): a SOURCE_URI lost its
    /// '?output=tsv' parameter, so Google served the sheet's HTML viewer page with HTTP 200. The download
    /// succeeded, the payload was non-empty and under the size ceiling, and the TSV reader parsed
    /// '&lt;!DOCTYPE html&gt;…' as a ONE-column header. All 12 header mappings then missed, MapRow wrote null
    /// into every column, and those all-null rows still counted as *mapped* — so the Phase-2 zero-valid-rows
    /// guard (which fires only at totalMapped == 0) never tripped. The run truncated a ReplaceAll table,
    /// committed 80 rows of nothing, and reported SUCCESS.
    ///
    /// The table had NO mapped PK, which is the structurally unprotected case: the one existing check that
    /// inspects SourceIndex is the PK check, and it is non-fatal for ReplaceAll anyway.
    /// <see cref="ReplaceAllTableWithNoPkMapping_IsStillCaught"/> pins exactly that.
    /// </summary>
    public class SourceIntegrityGateTests
    {
        // The real payload shape from the log line:
        //   Headers: [<!DOCTYPE html><html><head><meta name="WS" content="efcb2f8a..."><script nonce=...
        private const string GoogleViewerPage =
            "<!DOCTYPE html><html><head><meta name=\"WS\" content=\"efcb2f8a\">" +
            "<script nonce=\"xyz\">window.foo=1;</script></head><body>\n" +
            "<div class=\"grid\">Saudi Contractors Authority</div></body></html>";

        // ── Guard 1: markup payload detection ─────────────────────────────────────────────────────────

        [Fact] public void LooksLikeMarkup_TheIncidentPayload_IsRejected()
            => Assert.True(SourceIntegrityGate.LooksLikeMarkup(GoogleViewerPage));

        [Theory]
        [InlineData("<!DOCTYPE html>")]
        [InlineData("<!doctype HTML PUBLIC \"-//W3C//DTD HTML 4.01//EN\">")]  // case-insensitive
        [InlineData("<html><body>Sign in to continue</body></html>")]          // sign-in page, no doctype
        [InlineData("<HTML>")]
        [InlineData("<?xml version=\"1.0\"?><Error><Code>AccessDenied</Code></Error>")]
        public void LooksLikeMarkup_DocumentOpenings_AreRejected(string payload)
            => Assert.True(SourceIntegrityGate.LooksLikeMarkup(payload));

        [Fact] public void LooksLikeMarkup_LeadingBomAndBlankLines_StillRejected()
            => Assert.True(SourceIntegrityGate.LooksLikeMarkup("﻿\r\n  \n<!DOCTYPE html><html>"));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("Item Code\tUnit Price\tRegion\nA-1\t10\tRiyadh")]           // ordinary TSV
        [InlineData("Item\tNotes\nA-1\t<b>bold</b> in a cell")]                  // markup INSIDE a cell
        [InlineData("Width < Height\tQty\n10\t2")]                               // '<' in a header
        [InlineData("<not-a-known-opening>\tQty\n1\t2")]                         // angle bracket, not a document
        public void LooksLikeMarkup_RealDataIsNeverRejected(string payload)
            => Assert.False(SourceIntegrityGate.LooksLikeMarkup(payload));

        [Fact] public void SniffLooksLikeMarkup_OverAStream_MatchesTheStringPredicate()
        {
            Assert.True(SourceIntegrityGate.SniffLooksLikeMarkup(Utf8(GoogleViewerPage)));
            Assert.False(SourceIntegrityGate.SniffLooksLikeMarkup(Utf8("Item Code\tPrice\nA-1\t10")));
        }

        [Fact] public void SniffLooksLikeMarkup_Utf8BomBeforeDoctype_IsRejected()
        {
            // A BOM-prefixed HTML page: the BOM-detecting reader strips it, and the whitespace skip in
            // LooksLikeMarkup covers the case where it does not.
            var bytes = new List<byte> { 0xEF, 0xBB, 0xBF };
            bytes.AddRange(Encoding.UTF8.GetBytes("<!DOCTYPE html><html></html>"));
            Assert.True(SourceIntegrityGate.SniffLooksLikeMarkup(new MemoryStream(bytes.ToArray())));
        }

        [Fact] public void SniffLooksLikeMarkup_EmptyOrNullStream_IsNotMarkup()
        {
            Assert.False(SourceIntegrityGate.SniffLooksLikeMarkup(new MemoryStream(Array.Empty<byte>())));
            Assert.False(SourceIntegrityGate.SniffLooksLikeMarkup(null));
        }

        [Fact] public void SniffLooksLikeMarkup_ReadsOnlyTheHead_NotTheWholePayload()
        {
            // A large TSV must not be pulled into memory to be cleared — the sniff is a bounded head read.
            var big = new StringBuilder("Item Code\tPrice\n");
            for (int i = 0; i < 50_000; i++) big.Append("A-").Append(i).Append("\t10\n");

            using (var ms = Utf8(big.ToString()))
            {
                Assert.False(SourceIntegrityGate.SniffLooksLikeMarkup(ms, leaveOpen: true));
                // Bounded: at most one buffer's worth was consumed, nowhere near the full payload.
                Assert.True(ms.Position <= SourceIntegrityGate.MarkupSniffChars * 4);
            }
        }

        // ── Guard 2: header alignment ─────────────────────────────────────────────────────────────────

        [Fact] public void IsTotalHeaderMismatch_TheIncident_AllTwelveTargetsUnresolved_IsFatal()
        {
            // The 12 targets from the failing run; every one logged "... NOT FOUND".
            var bindings = IncidentTargets.Select(t => Header(t, -1)).ToList();

            Assert.True(SourceIntegrityGate.IsTotalHeaderMismatch(bindings, out int declared));
            Assert.Equal(12, declared);
        }

        /// <summary>
        /// TASK ITEM 3 — the unprotected case. This table's plan contains no PK mapping at all, so the
        /// existing PK check cannot fire, and STORAGE_STRATEGY is irrelevant to this gate: the mismatch is
        /// caught on structure alone. Without this, ReplaceAll truncates and commits all-null rows.
        /// </summary>
        [Fact] public void ReplaceAllTableWithNoPkMapping_IsStillCaught()
        {
            var noPkPlan = new List<SourceIntegrityGate.HeaderBinding>
            {
                Header("Report_Month", -1),
                Header("Contractor_Name", -1),
                Header("Grade", -1),
            };

            Assert.DoesNotContain(noPkPlan, b => b.TargetKey == "Key");   // no PK mapped, by construction
            Assert.True(SourceIntegrityGate.IsTotalHeaderMismatch(noPkPlan, out int declared));
            Assert.Equal(3, declared);
        }

        [Fact] public void IsTotalHeaderMismatch_AllResolved_IsFine()
        {
            var bindings = new List<SourceIntegrityGate.HeaderBinding>
            {
                Header("Report_Month", 0), Header("Contractor_Name", 1), Header("Grade", 2),
            };
            Assert.False(SourceIntegrityGate.IsTotalHeaderMismatch(bindings, out int declared));
            Assert.Equal(3, declared);
        }

        [Fact] public void IsTotalHeaderMismatch_PartialResolution_IsNotAMismatch()
        {
            // The bar is deliberately ZERO resolved, not a proportion: a source that legitimately omits some
            // optional columns must keep syncing. Partial drift stays a per-target [MAPPING ERROR] log line.
            var bindings = new List<SourceIntegrityGate.HeaderBinding>
            {
                Header("Report_Month", 0), Header("Contractor_Name", -1), Header("Grade", -1),
            };
            Assert.False(SourceIntegrityGate.IsTotalHeaderMismatch(bindings, out _));
        }

        [Fact] public void IsTotalHeaderMismatch_NoHeaderBoundMappings_IsNotAMismatch()
        {
            // Constant / Context / Index mappings never consult the header row, so there is nothing to be
            // misaligned with. Such a plan is left to the markup sniff and the zero-valid-rows guard.
            var bindings = new List<SourceIntegrityGate.HeaderBinding>
            {
                new SourceIntegrityGate.HeaderBinding("Currency", MapSourceType.Constant, -1),
                new SourceIntegrityGate.HeaderBinding("Sync_Date", MapSourceType.Context, -1),
                new SourceIntegrityGate.HeaderBinding("Legacy_Col", MapSourceType.Index, -1),
            };
            Assert.False(SourceIntegrityGate.IsTotalHeaderMismatch(bindings, out int declared));
            Assert.Equal(0, declared);
        }

        [Fact] public void IsTotalHeaderMismatch_MixedPlan_OneResolvedHeader_Survives()
        {
            var bindings = new List<SourceIntegrityGate.HeaderBinding>
            {
                new SourceIntegrityGate.HeaderBinding("Currency", MapSourceType.Constant, -1),
                Header("Grade", 4),
            };
            Assert.False(SourceIntegrityGate.IsTotalHeaderMismatch(bindings, out int declared));
            Assert.Equal(1, declared);
        }

        [Fact] public void IsTotalHeaderMismatch_MixedPlan_ConstantsCannotMaskADeadHeaderSet()
        {
            // A Constant mapping still produces a value on every row, so it would keep totalMapped > 0 and
            // hide the mismatch from the zero-valid-rows guard. The gate must judge the HEADER bindings only.
            var bindings = new List<SourceIntegrityGate.HeaderBinding>
            {
                new SourceIntegrityGate.HeaderBinding("Currency", MapSourceType.Constant, -1),
                Header("Report_Month", -1),
                Header("Grade", -1),
            };
            Assert.True(SourceIntegrityGate.IsTotalHeaderMismatch(bindings, out int declared));
            Assert.Equal(2, declared);
        }

        [Fact] public void IsTotalHeaderMismatch_EmptyOrNullPlan_IsNotAMismatch()
        {
            Assert.False(SourceIntegrityGate.IsTotalHeaderMismatch(
                new List<SourceIntegrityGate.HeaderBinding>(), out int declared));
            Assert.Equal(0, declared);
            Assert.False(SourceIntegrityGate.IsTotalHeaderMismatch(null, out _));
        }

        // ── HeaderBinding.IsBound (what CHECK 2 now uses instead of "a map row exists") ───────────────

        [Fact] public void IsBound_HeaderNeedsAResolvedIndex_OtherTypesDoNot()
        {
            Assert.False(Header("X", -1).IsBound);
            Assert.True(Header("X", 0).IsBound);
            Assert.True(new SourceIntegrityGate.HeaderBinding("X", MapSourceType.Constant, -1).IsBound);
            Assert.True(new SourceIntegrityGate.HeaderBinding("X", MapSourceType.Context, -1).IsBound);
        }

        // ── End-to-end: the production chain, through the real parser ─────────────────────────────────

        /// <summary>
        /// Reproduces the incident with the real components: the HTML page goes through the real
        /// StreamingTsvReader and the real MappingHelpers.ResolveHeaderIndex, exactly as PrepareSource does.
        /// Asserts the pre-fix symptom (one bogus header, zero resolved mappings) AND that both guards now
        /// reject it — so the test fails if either guard is weakened.
        /// </summary>
        [Fact] public void IncidentChain_HtmlPageParsedAsTsv_IsRejectedByBothGuards()
        {
            // Guard 1 — the payload never should have reached the parser.
            Assert.True(SourceIntegrityGate.SniffLooksLikeMarkup(Utf8(GoogleViewerPage)));

            // Guard 2 — and if it somehow did, the header set is structurally dead.
            string[] headers;
            using (var reader = StreamingTsvReader.FromStream(Utf8(GoogleViewerPage)))
                headers = reader.Headers;

            // The pre-fix symptom from the log: "Prepared source with 1 columns."
            Assert.Single(headers);
            Assert.StartsWith("<!DOCTYPE html>", headers[0]);

            var bindings = IncidentTargets
                .Select(target =>
                {
                    var map = new DataMapEntity
                    {
                        TARGET_ATTRIBUTE_KEY = target,
                        SOURCE_TYPE = MapSourceType.Header,
                        SOURCE_EXPRESSION = target.Replace('_', ' '),
                        MATCH_MODE = MapMatchMode.Exact,
                    };
                    return new SourceIntegrityGate.HeaderBinding(
                        target, map.SOURCE_TYPE, MappingHelpers.ResolveHeaderIndex(headers, map));
                })
                .ToList();

            Assert.All(bindings, b => Assert.Equal(-1, b.SourceIndex));   // every target logged "NOT FOUND"
            Assert.True(SourceIntegrityGate.IsTotalHeaderMismatch(bindings, out int declared));
            Assert.Equal(IncidentTargets.Length, declared);
        }

        /// <summary>
        /// The counterpart: the same profile against the sheet it was written for still syncs. This is the
        /// false-positive guard — the fix must not block a healthy source.
        /// </summary>
        [Fact] public void IncidentChain_CorrectTsvPayload_PassesBothGuards()
        {
            string tsv =
                string.Join("\t", IncidentTargets.Select(t => t.Replace('_', ' '))) + "\n" +
                string.Join("\t", IncidentTargets.Select((_, i) => "v" + i)) + "\n";

            Assert.False(SourceIntegrityGate.SniffLooksLikeMarkup(Utf8(tsv)));

            string[] headers;
            using (var reader = StreamingTsvReader.FromStream(Utf8(tsv)))
                headers = reader.Headers;

            var bindings = IncidentTargets
                .Select(target => new SourceIntegrityGate.HeaderBinding(
                    target,
                    MapSourceType.Header,
                    MappingHelpers.ResolveHeaderIndex(headers, new DataMapEntity
                    {
                        TARGET_ATTRIBUTE_KEY = target,
                        SOURCE_TYPE = MapSourceType.Header,
                        SOURCE_EXPRESSION = target.Replace('_', ' '),
                        MATCH_MODE = MapMatchMode.Exact,
                    })))
                .ToList();

            Assert.All(bindings, b => Assert.True(b.SourceIndex >= 0));
            Assert.False(SourceIntegrityGate.IsTotalHeaderMismatch(bindings, out _));
        }

        // ── helpers ───────────────────────────────────────────────────────────────────────────────────

        private static readonly string[] IncidentTargets =
        {
            "Report_Month", "Contractor_Name", "Contractor_Number", "Grade",
            "Activity", "Classification_Date", "Expiry_Date", "Region",
            "City", "Status", "Capital", "Employees",
        };

        private static SourceIntegrityGate.HeaderBinding Header(string target, int index)
            => new SourceIntegrityGate.HeaderBinding(target, MapSourceType.Header, index);

        private static MemoryStream Utf8(string s) => new MemoryStream(Encoding.UTF8.GetBytes(s));
    }
}
