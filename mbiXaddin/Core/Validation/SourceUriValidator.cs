/* ========================================================================================================
 * FILE: SourceUriValidator.cs
 * NAMESPACE: mbiXaddin.Core.Validation
 * --------------------------------------------------------------------------------------------------------
 * Pure SOURCE_URI validation, extracted verbatim from DataSourceEntity.Validate() (Phase 2 SRP pass) so
 * the ~100 lines of URI rules are unit-testable in isolation and the entity's Validate() stays readable.
 *
 * RULES:
 *   - missing            → Critical (sync cannot fetch anything)
 *   - neither http nor local path → Error (ftp/relative/bare names unsupported)
 *   - http without a domain dot   → Warning (likely a typo)
 *   - names a Sheets host but is not served by one   → Error (see "Host matching" below)
 *   - Google Sheets URL without output=tsv/format=tsv → Error (edit-view URL copied instead of the
 *     published TSV URL — the single most common data-entry mistake)
 *   - Google Sheets URL without gid=                  → Warning (always reads the first tab)
 *   - local path without .csv/.tsv/.txt              → Warning
 *
 * HOST MATCHING:
 *   "Is this a Google Sheet?" is decided by PARSING the host, not by searching the whole string.
 *   A substring search answered yes for 'https://example.net/x?ref=docs.google.com' and for
 *   'https://docs.google.com.example.net/pub' — neither is Google serving a sheet, and the TSV/gid
 *   advice below is wrong for both. It also answered NO for spreadsheets.google.com, a real Sheets
 *   host, so the most valuable rule in this file (the edit-URL error) never fired for it.
 *
 *   Only the two hosts that actually serve published sheets qualify. drive.google.com and
 *   script.google.com are Google but are NOT Sheets: their URLs legitimately carry no output=tsv
 *   and no gid=, so matching them would raise a false error on URLs this add-in builds itself
 *   (see Core/Utils/DriveUrlResolver.cs). This is why the rule is an exact host list and not a
 *   '.google.com' suffix.
 *
 * SCOPE — this is a data-entry aid, NOT an access-control gate:
 *   Nothing in this file restricts WHERE a source may be fetched from; any https:// URL validates
 *   clean whether or not it mentions Google. Findings are advisory — MetadataOrchestrator raises
 *   them as ETL alerts and ingests regardless. Do not read the Sheets branch as a trust boundary.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using mbiXaddin.Core.Constants;

namespace mbiXaddin.Core.Validation
{
    /// <summary>Validates a data source's SOURCE_URI. Field name in findings is always "SOURCE_URI".</summary>
    public static class SourceUriValidator
    {
        private const string Field = "SOURCE_URI";

        /// <summary>The only two hosts that serve a published Google Sheet. See the file header.</summary>
        private const string DocsHost = "docs.google.com";
        private const string SpreadsheetsHost = "spreadsheets.google.com";

        public static IEnumerable<ValidationResult> Validate(string sourceKey, string sourceUri)
        {
            if (string.IsNullOrWhiteSpace(sourceUri))
            {
                yield return ValidationResult.Critical(
                    Field,
                    $"[ERR_NULL] Source '{sourceKey}' is missing SOURCE_URI. " +
                    "SyncManager cannot fetch any data without a URI. " +
                    "Fix for Google Sheets: File → Share → Publish to web → " +
                    "select sheet → TSV format → copy the URL into this field.",
                    SystemConstants.ErrorCodes.MissingRequired);
                yield break;
            }

            // ── Format check ─────────────────────────────────────────────────
            bool isHttp = sourceUri.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                       || sourceUri.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

            bool isLocalPath = sourceUri.StartsWith("/", StringComparison.Ordinal)
                            || sourceUri.Contains("\\")
                            || (sourceUri.Length >= 3 && sourceUri[1] == ':'); // C:\...

            if (!isHttp && !isLocalPath)
            {
                yield return ValidationResult.Fail(
                    Field,
                    $"[ERR_FORMAT] Source '{sourceKey}' has an invalid SOURCE_URI: '{sourceUri}'. " +
                    "Expected: a URL starting with https:// or http://, " +
                    "or a local file path (C:\\... or /path/to/file). " +
                    "FTP, relative paths, and bare filenames are not supported.",
                    SystemConstants.ErrorCodes.InvalidFormat);
                yield break;
            }

            if (isHttp)
            {
                // ── HTTP URI sanity — must contain a domain dot ──────────────
                string uriBody = sourceUri.Substring(sourceUri.IndexOf("//", StringComparison.Ordinal) + 2);
                if (!uriBody.Contains("."))
                {
                    yield return ValidationResult.Warn(
                        Field,
                        $"[ERR_FORMAT] Source '{sourceKey}': SOURCE_URI starts with http " +
                        $"but does not contain a valid domain (no '.' found): '{sourceUri}'. " +
                        "Check for typos in the URL.",
                        SystemConstants.ErrorCodes.InvalidFormat);
                }

                // ── Google Sheets — must be published as TSV ─────────────────
                // The most common mistake: user copies the Sheet edit URL instead of
                // the published TSV URL. The edit URL opens a login page, not data.
                //
                // Decided on the PARSED host — see "Host matching" in the file header for why a
                // substring search over the whole URI got this wrong in both directions.
                bool mentionsSheetsHost =
                    sourceUri.IndexOf(DocsHost, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sourceUri.IndexOf(SpreadsheetsHost, StringComparison.OrdinalIgnoreCase) >= 0;

                bool isGoogleSheets = false;
                string actualHost = null;

                if (Uri.TryCreate(sourceUri, UriKind.Absolute, out Uri parsedUri))
                {
                    // Uri.Host lower-cases the host and strips any port and userinfo, so
                    // 'https://DOCS.GOOGLE.COM:443/…' matches and the classic
                    // 'https://docs.google.com@elsewhere.example/…' confusion does not.
                    actualHost = parsedUri.Host;

                    // A fully-qualified name may carry the trailing root dot ('docs.google.com.').
                    // It resolves to the same host, so it is normalised away rather than reported
                    // as an impostor — that would be a false alarm on a working URL.
                    string comparableHost = actualHost.TrimEnd('.');

                    isGoogleSheets =
                        comparableHost.Equals(DocsHost, StringComparison.OrdinalIgnoreCase) ||
                        comparableHost.Equals(SpreadsheetsHost, StringComparison.OrdinalIgnoreCase);
                }

                // ── Names a Sheets host but is not served by one ─────────────
                // Reached by a mistyped domain, a wrapper/redirect URL that carries the real sheet
                // address in its query string, or a look-alike domain. Named explicitly rather than
                // quietly treated as "not a Google Sheet", because falling through would ALSO skip
                // the TSV and gid checks below and the URI would be fetched with no comment at all.
                if (!isGoogleSheets && mentionsSheetsHost)
                {
                    yield return ValidationResult.Fail(
                        Field,
                        $"[ERR_FORMAT] Source '{sourceKey}': SOURCE_URI names a Google Sheets host " +
                        $"but is served by '{actualHost ?? "an unparseable host"}': '{sourceUri}'. " +
                        "Only docs.google.com and spreadsheets.google.com serve published sheets. " +
                        "Check the domain for a typo, and paste the published URL directly rather " +
                        "than a redirect or wrapper link that carries it in a parameter.",
                        SystemConstants.ErrorCodes.InvalidFormat);
                }

                if (isGoogleSheets)
                {
                    bool hasTsvParam =
                        sourceUri.IndexOf("output=tsv", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        sourceUri.IndexOf("format=tsv", StringComparison.OrdinalIgnoreCase) >= 0;

                    bool hasGid =
                        sourceUri.IndexOf("gid=", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (!hasTsvParam)
                    {
                        yield return ValidationResult.Fail(
                            Field,
                            $"[ERR_FORMAT] Source '{sourceKey}': Google Sheets URI is missing " +
                            "the TSV output parameter. " +
                            "The URL must contain '?output=tsv' or '&output=tsv'. " +
                            "Fix: in Google Sheets go to File → Share → Publish to web → " +
                            "select the exact sheet tab → choose 'Tab-separated values (.tsv)' → " +
                            "click Publish → copy the generated URL. " +
                            "Do NOT copy the browser URL from the sheet edit view.",
                            SystemConstants.ErrorCodes.InvalidFormat);
                    }

                    if (!hasGid)
                    {
                        yield return ValidationResult.Warn(
                            Field,
                            $"[ERR_FORMAT] Source '{sourceKey}': Google Sheets URI is missing " +
                            "the 'gid=' sheet tab parameter. " +
                            "Without it, the URL always reads the first tab regardless of " +
                            "which tab you intended. " +
                            "Fix: the published TSV URL should include '&gid=NNNNNNNN'. " +
                            "Check that you published the correct tab.",
                            SystemConstants.ErrorCodes.InvalidFormat);
                    }
                }
            }
            else
            {
                // ── Local file — must have a known data file extension ───────
                bool isLocalCsvUri =
                    sourceUri.IndexOf(".csv", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sourceUri.IndexOf(".tsv", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sourceUri.IndexOf(".txt", StringComparison.OrdinalIgnoreCase) >= 0;

                if (!isLocalCsvUri)
                {
                    yield return ValidationResult.Warn(
                        Field,
                        $"[ERR_FORMAT] Source '{sourceKey}': local path '{sourceUri}' " +
                        "does not have a recognised data file extension (.csv / .tsv / .txt). " +
                        "Ensure the file exists and is readable by the application.",
                        SystemConstants.ErrorCodes.InvalidFormat);
                }
            }
        }
    }
}
