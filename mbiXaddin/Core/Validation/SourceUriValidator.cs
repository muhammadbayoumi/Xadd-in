/* ========================================================================================================
 * FILE: SourceUriValidator.cs
 * NAMESPACE: mbiXaddin.Core.Validation
 * --------------------------------------------------------------------------------------------------------
 * Pure SOURCE_URI validation, extracted verbatim from DataSourceEntity.Validate() (Phase 2 SRP pass) so
 * the ~100 lines of URI rules are unit-testable in isolation and the entity's Validate() stays readable.
 *
 * RULES (unchanged):
 *   - missing            → Critical (sync cannot fetch anything)
 *   - neither http nor local path → Error (ftp/relative/bare names unsupported)
 *   - http without a domain dot   → Warning (likely a typo)
 *   - Google Sheets URL without output=tsv/format=tsv → Error (edit-view URL copied instead of the
 *     published TSV URL — the single most common data-entry mistake)
 *   - Google Sheets URL without gid=                  → Warning (always reads the first tab)
 *   - local path without .csv/.tsv/.txt              → Warning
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
                bool isGoogleSheets = sourceUri.IndexOf("docs.google.com",
                    StringComparison.OrdinalIgnoreCase) >= 0;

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
