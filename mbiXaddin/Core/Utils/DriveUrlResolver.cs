/* ========================================================================================================
 * FILE: DriveUrlResolver.cs
 * NAMESPACE: mbiXaddin.Core.Utils
 * --------------------------------------------------------------------------------------------------------
 * Converts a Google Drive share/view link into a DIRECT-download URL.
 *
 * Used when a metadata URL column is tagged MENU_DRIVE_URL (a Drive link) rather than MENU_URL (already
 * a direct link). A Drive "view" link (…/file/d/{ID}/view or …/open?id={ID}) returns an HTML page when
 * fetched. The direct form is drive.usercontent.google.com/download?id={ID}&export=download&confirm=t,
 * which returns the file bytes at every size. The older drive.google.com/uc?export=download&id={ID}
 * answers a file over about 100 MB with an HTML "can't scan this file for viruses" page instead (#712:
 * the 247 MB AASHTO LRFD 10th Edition), so a link in that old form is moved to the new one too.
 *
 * Pure and dependency-free (System + Regex only) so it is unit-tested directly.
 * ======================================================================================================== */

using System;
using System.Text.RegularExpressions;

namespace mbiXaddin.Core.Utils
{
    public static class DriveUrlResolver
    {
        private const string UserContentHost = "drive.usercontent.google.com";

        /// <summary>
        /// Returns a direct-download URL for a Google Drive link. If the input is already a direct link,
        /// or is not a recognizable Drive link, it is returned unchanged (best-effort — never throws).
        /// </summary>
        public static string ToDirectDownload(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return url;
            string trimmed = url.Trim();

            string host = Uri.TryCreate(trimmed, UriKind.Absolute, out Uri uri) ? uri.Host : string.Empty;

            // A download link on any host but drive.google.com (the direct endpoint itself included)
            // is left alone; only drive.google.com's old uc form is moved.
            if (!host.Equals("drive.google.com", StringComparison.OrdinalIgnoreCase)
                && trimmed.IndexOf("export=download", StringComparison.OrdinalIgnoreCase) >= 0)
                return trimmed;

            string id = ExtractId(trimmed);
            return string.IsNullOrEmpty(id)
                ? trimmed
                : $"https://{UserContentHost}/download?id={id}&export=download&confirm=t";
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
