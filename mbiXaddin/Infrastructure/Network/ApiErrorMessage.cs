/* ========================================================================================================
 * FILE: ApiErrorMessage.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Network
 * --------------------------------------------------------------------------------------------------------
 * Shapes the body of a failed HTTP response into something safe to put in front of a user.
 *
 * HttpClientService used to concatenate the ENTIRE error body into its failure message, and LicenseService
 * renders that message verbatim in a dialog. An unpublished Google Apps Script answers 404 with a full HTML
 * page, so the "License Security" box filled with markup and inline JavaScript — telling the operator
 * nothing about what to actually fix. (Observed 2026-08-04 08:36:20.)
 *
 * The rule: a body is DIAGNOSTIC material. The log gets it (clipped); the user gets a sentence. A short API
 * error message is genuinely useful and survives; a markup document is replaced by what it MEANS.
 *
 * Pure and dependency-light so the shaping is unit-testable — HttpClientService drags HttpClient, sockets
 * and UI and cannot be file-linked into a net8 test project, which is why this lives apart (same reason as
 * SourceIntegrityGate / MappingHelpers / StreamingTsvReader).
 * ======================================================================================================== */

using System.Text;
using mbiXaddin.Infrastructure.Services;

namespace mbiXaddin.Infrastructure.Network
{
    internal static class ApiErrorMessage
    {
        /// <summary>How much of a failed body reaches the log — room to diagnose.</summary>
        internal const int LogChars = 2000;

        /// <summary>How much of a genuine (non-markup) API error is echoed to the caller — a sentence.</summary>
        internal const int PreviewChars = 160;

        /// <summary>
        /// Returns the suffix to append after "Server Error (NotFound)". Empty when the body carries no
        /// information, an explanation when the body is a web page, otherwise the flattened, clipped text.
        /// </summary>
        internal static string Describe(string body)
        {
            if (string.IsNullOrWhiteSpace(body)) return string.Empty;

            // One definition of "this is a web page, not data", shared with the ingestion payload guard.
            if (SourceIntegrityGate.LooksLikeMarkup(body))
                return " — the server returned a web page instead of data. " +
                       "The endpoint is most likely unpublished, moved, or the URL is wrong.";

            return ": " + Clip(Flatten(body), PreviewChars);
        }

        /// <summary>Collapses every whitespace run to a single space so a multi-line body stays one line.</summary>
        internal static string Flatten(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;

            var sb = new StringBuilder(text.Length);
            bool lastWasSpace = false;

            foreach (char c in text)
            {
                if (char.IsWhiteSpace(c))
                {
                    if (!lastWasSpace) { sb.Append(' '); lastWasSpace = true; }
                    continue;
                }
                sb.Append(c);
                lastWasSpace = false;
            }

            return sb.ToString().Trim();
        }

        internal static string Clip(string text, int max)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return text.Length <= max ? text : text.Substring(0, max) + "…";
        }
    }
}
