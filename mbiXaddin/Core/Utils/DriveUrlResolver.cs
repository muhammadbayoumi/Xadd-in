/* ========================================================================================================
 * FILE: DriveUrlResolver.cs
 * NAMESPACE: mbiXaddin.Core.Utils
 * --------------------------------------------------------------------------------------------------------
 * Converts a Google Drive share/view link into a DIRECT-download URL.
 *
 * Used when a metadata URL column is tagged MENU_DRIVE_URL (a Drive link) rather than MENU_URL (already
 * a direct link). A Drive "view" link (…/file/d/{ID}/view or …/open?id={ID}) returns an HTML page when
 * fetched; the direct form (…/uc?export=download&id={ID}) returns the file bytes.
 *
 * Pure and dependency-free (System + Regex only) so it is unit-tested directly.
 * ======================================================================================================== */

using System;
using System.Text.RegularExpressions;

namespace mbiXaddin.Core.Utils
{
    public static class DriveUrlResolver
    {
        /// <summary>
        /// Returns a direct-download URL for a Google Drive link. If the input is already a direct link,
        /// or is not a recognizable Drive link, it is returned unchanged (best-effort — never throws).
        /// </summary>
        public static string ToDirectDownload(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return url;
            string trimmed = url.Trim();

            // Already a direct-download form — leave it alone.
            if (trimmed.IndexOf("export=download", StringComparison.OrdinalIgnoreCase) >= 0)
                return trimmed;

            string id = ExtractId(trimmed);
            return string.IsNullOrEmpty(id)
                ? trimmed
                : $"https://drive.google.com/uc?export=download&id={id}";
        }

        /// <summary>
        /// Extracts the Drive file id from the common link shapes:
        ///   .../d/{ID}/...   (file/d, document/d, spreadsheets/d, …)   and   ...?id={ID} / ...&amp;id={ID}
        /// Returns null when no id is found.
        /// </summary>
        public static string ExtractId(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;

            var m = Regex.Match(url, @"/d/([A-Za-z0-9_-]{10,})");
            if (m.Success) return m.Groups[1].Value;

            m = Regex.Match(url, @"[?&]id=([A-Za-z0-9_-]{10,})");
            return m.Success ? m.Groups[1].Value : null;
        }
    }
}
