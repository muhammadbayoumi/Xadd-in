/* ========================================================================================================
 * FILE: SourceIntegrityGate.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * The PURE "is this payload actually the data we asked for?" policy, extracted so it is unit-testable in
 * isolation (DataIngestionService itself drags LocalDbManager / Office interop and cannot be file-linked
 * into a net8 test project — same reason MappingHelpers / BatchAccumulator / StreamingTsvReader were split
 * out). Dependency-light: System.IO/System.Text + MapSourceType.
 *
 * WHY THIS EXISTS — the incident it closes:
 * A SOURCE_URI lost its '?output=tsv' parameter, so Google returned the sheet's HTML *viewer page* with
 * HTTP 200. The download succeeded, the payload was non-empty and under the size ceiling, and the TSV reader
 * dutifully parsed the single line '<!DOCTYPE html>...' as a ONE-column header. Every one of the 12 header
 * mappings then failed to resolve, so MapRow wrote `null` into every column of every row. Those all-null
 * rows still counted as *mapped*, so the Phase-2 zero-valid-rows guard (which only fires at totalMapped == 0)
 * never tripped: the run truncated a ReplaceAll table and committed 80 rows of nothing, reporting SUCCESS.
 *
 * Nothing upstream caught it because each existing check was individually satisfied:
 *   • the PK integrity check is non-fatal for ReplaceAll — and that table had no mapped PK at all, so the
 *     one check that inspects SourceIndex could not protect it;
 *   • the mandatory-column check tests only whether a SYS_DATA_MAP *row exists*, not whether its header
 *     actually resolved against the file;
 *   • the zero-valid-rows guard counts rows, and 80 all-null rows are 80 rows.
 *
 * Two independent guards close it, deliberately at different layers so neither is a single point of failure:
 *
 *   1. LooksLikeMarkup / SniffLooksLikeMarkup — the payload never reaches the parser. Catches the root cause
 *      (an HTML viewer / login / error page served with 200) with a message that names the actual fix.
 *   2. IsTotalHeaderMismatch — the structural backstop. If a profile declares N header-bound columns and NOT
 *      ONE of them is present in the file, the file is not the file we think it is, whatever it contains and
 *      whatever the storage strategy is. This is the check that protects a table with NO mapped PK, which is
 *      precisely the unprotected case above.
 *
 * The bar for guard 2 is deliberately ZERO resolved, not a proportion: a source legitimately omitting some
 * optional columns must keep syncing, and a proportional threshold would fail those. Partial drift stays a
 * per-target '[MAPPING ERROR] ... NOT FOUND' log line, as before.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using mbiXaddin.Core.Entities;

namespace mbiXaddin.Infrastructure.Services
{
    /// <summary>
    /// Pure pre-ingestion integrity checks: payload-shape detection (markup served instead of TSV) and
    /// header-alignment detection (a plan whose header bindings resolve against nothing).
    /// </summary>
    internal static class SourceIntegrityGate
    {
        /// <summary>
        /// How many characters of the payload the markup sniff inspects. A real document type declaration is
        /// within the first few bytes; the allowance covers a BOM plus stray leading whitespace/blank lines.
        /// </summary>
        internal const int MarkupSniffChars = 256;

        /// <summary>
        /// Openings that mean "this is a document, not a TSV table". Matched case-insensitively at the very
        /// start of the payload (after BOM/whitespace), so a cell that merely *contains* angle brackets in
        /// some later row can never trip this.
        /// </summary>
        private static readonly string[] MarkupOpenings =
        {
            "<!DOCTYPE",   // HTML5 viewer / error page
            "<HTML",       // bare HTML page
            "<?XML",       // XML error document
        };

        // ============================================================
        // GUARD 1 — payload shape
        // ============================================================

        /// <summary>
        /// True when <paramref name="sample"/> begins with a markup document opening. The sample is the raw
        /// start of the payload; a UTF-8 BOM and any leading whitespace are ignored so a page preceded by a
        /// blank line is still caught. Anchored at the start by design — TSV data containing '&lt;' mid-file
        /// is legitimate and must not be rejected.
        /// </summary>
        internal static bool LooksLikeMarkup(string sample)
        {
            if (string.IsNullOrEmpty(sample)) return false;

            // Skip a UTF-8 BOM (when the caller read raw bytes rather than a BOM-detecting reader) and any
            // leading whitespace, including the newlines of leading blank lines.
            int i = 0;
            while (i < sample.Length && (sample[i] == '﻿' || char.IsWhiteSpace(sample[i]))) i++;
            if (i >= sample.Length || sample[i] != '<') return false;

            string head = sample.Substring(i);
            for (int m = 0; m < MarkupOpenings.Length; m++)
            {
                if (head.StartsWith(MarkupOpenings[m], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Reads at most <see cref="MarkupSniffChars"/> characters from the head of <paramref name="stream"/>
        /// and applies <see cref="LooksLikeMarkup"/>. The stream is read with BOM detection (mirroring
        /// StreamingTsvReader) and is disposed unless <paramref name="leaveOpen"/> is true. Never throws on
        /// content: an unreadable/empty stream simply reports false, so the sniff can only ever *add* a
        /// rejection, never invent one.
        /// </summary>
        internal static bool SniffLooksLikeMarkup(Stream stream, bool leaveOpen = false)
        {
            if (stream == null) return false;

            using (var sr = new StreamReader(
                stream,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                detectEncodingFromByteOrderMarks: true,
                bufferSize: MarkupSniffChars,
                leaveOpen: leaveOpen))
            {
                var buffer = new char[MarkupSniffChars];
                int read = sr.Read(buffer, 0, buffer.Length);
                if (read <= 0) return false;
                return LooksLikeMarkup(new string(buffer, 0, read));
            }
        }

        // ============================================================
        // GUARD 2 — header alignment
        // ============================================================

        /// <summary>
        /// One compiled mapping reduced to just what the alignment policy needs. Keeping the policy off the
        /// (private, dependency-heavy) MappingAction type is what makes it testable.
        /// </summary>
        internal readonly struct HeaderBinding
        {
            /// <summary>The SYS_SCHEMA_RULES column this mapping targets.</summary>
            public readonly string TargetKey;

            /// <summary>Where the value comes from (only <see cref="MapSourceType.Header"/> reads the header row).</summary>
            public readonly MapSourceType SourceType;

            /// <summary>Resolved index into the source header row, or -1 when the header was not found.</summary>
            public readonly int SourceIndex;

            public HeaderBinding(string targetKey, MapSourceType sourceType, int sourceIndex)
            {
                TargetKey = targetKey;
                SourceType = sourceType;
                SourceIndex = sourceIndex;
            }

            /// <summary>True when this mapping's value is looked up by header name in the source file.</summary>
            public bool IsHeaderBound => SourceType == MapSourceType.Header;

            /// <summary>
            /// True when this mapping can produce a value. Header bindings need a resolved index; Constant /
            /// Context / Index / Formula bindings do not consult the header row at all and are therefore
            /// always considered bound (their own failure modes are unchanged by this gate).
            /// </summary>
            public bool IsBound => !IsHeaderBound || SourceIndex >= 0;
        }

        /// <summary>
        /// The structural backstop: true when the plan declares at least one header-bound mapping and NOT ONE
        /// of them resolved against the source's header row. That means the file's columns and the profile's
        /// mappings have nothing in common — the wrong file, the wrong tab, or (as in the incident above) not
        /// a data file at all — and every row it produces would be entirely null.
        /// <para>
        /// A plan with zero header-bound mappings (all Constant/Context/Index) is NOT a mismatch: it never
        /// consults the header row, so there is nothing to be misaligned with.
        /// </para>
        /// </summary>
        /// <param name="bindings">The compiled plan projected to <see cref="HeaderBinding"/>.</param>
        /// <param name="declared">Number of header-bound mappings the profile declares (0 when N/A).</param>
        internal static bool IsTotalHeaderMismatch(IReadOnlyList<HeaderBinding> bindings, out int declared)
        {
            declared = 0;
            if (bindings == null) return false;

            int resolved = 0;
            for (int i = 0; i < bindings.Count; i++)
            {
                if (!bindings[i].IsHeaderBound) continue;
                declared++;
                if (bindings[i].SourceIndex >= 0) resolved++;
            }

            return declared > 0 && resolved == 0;
        }
    }
}
