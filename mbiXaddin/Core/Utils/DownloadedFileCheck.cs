/* ========================================================================================================
 * FILE: DownloadedFileCheck.cs
 * NAMESPACE: mbiXaddin.Core.Utils
 * --------------------------------------------------------------------------------------------------------
 * Says whether a downloaded file is what its name says it is, from its first bytes.
 *
 * A host that cannot hand over a file often answers with a web page and a 200: Drive's virus-scan
 * warning for a file over about 100 MB (#712), a permission or quota page, a login page. Saved under
 * the file's name, that page opened with an error and was served from the cache on every later open,
 * because the cache checks only the URL (#721: the 2.5 KB page saved as the AASHTO 2024 PDF).
 * DownloadEngine asks this before it keeps a download, and before it serves a cached file.
 *
 * The rules:
 *   - an empty file is refused;
 *   - a file whose first bytes are a markup document is refused unless its name ends .htm or .html.
 *     What counts as one is decided once, by SourceIntegrityGate.LooksLikeMarkup (<!DOCTYPE, <html,
 *     <?xml after any BOM or white space), the rule ingestion already uses for the same failure;
 *   - a .pdf must hold "%PDF-" within its first 1024 bytes, where PDF readers look for it.
 * Other types are not checked against a signature: a spreadsheet source may hand over CSV or TSV under
 * an .xlsx name today, and that is not this check's to refuse.
 *
 * Pure (System, System.IO, System.Text and SourceIntegrityGate, itself pure) so it is unit-tested directly.
 * ======================================================================================================== */

using System;
using System.IO;
using System.Text;
using mbiXaddin.Infrastructure.Services;

namespace mbiXaddin.Core.Utils
{
    public static class DownloadedFileCheck
    {
        /// <summary>How many leading bytes the check reads: as far as a PDF reader looks for its header.</summary>
        public const int HeadLength = 1024;

        public const string EmptyFile = "The file is empty.";
        public const string WebPageInsteadOfFile =
            "The server sent a web page instead of the file. The link may be wrong, or the file may not be shared.";
        public const string NotAPdf = "The file is not a PDF.";

        /// <summary>
        /// Returns null when <paramref name="head"/> (the file's first bytes) fits a file named
        /// <paramref name="fileName"/>; otherwise the reason it does not, as a sentence for the user.
        /// </summary>
        public static string Problem(string fileName, byte[] head)
        {
            if (head == null || head.Length == 0) return EmptyFile;

            string ext = (Path.GetExtension(fileName ?? string.Empty) ?? string.Empty).ToLowerInvariant();
            if (ext == ".htm" || ext == ".html") return null;

            int sniff = Math.Min(head.Length, SourceIntegrityGate.MarkupSniffChars);
            if (SourceIntegrityGate.LooksLikeMarkup(Encoding.UTF8.GetString(head, 0, sniff))) return WebPageInsteadOfFile;

            if (ext == ".pdf" && IndexOf(head, PdfHeader, HeadLength) < 0) return NotAPdf;

            return null;
        }

        /// <summary>
        /// Reads the first <see cref="HeadLength"/> bytes of <paramref name="path"/> and checks them as
        /// <see cref="Problem"/> does. The extension comes from <paramref name="nameForType"/> when given
        /// (a ".part" file being downloaded under its final name), otherwise from the path. A missing file
        /// counts as empty. A file that exists but cannot be read now (held by another process) is not
        /// judged: null.
        /// </summary>
        public static string ProblemOnDisk(string path, string nameForType = null)
        {
            byte[] head;
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return EmptyFile;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var buf = new byte[HeadLength];
                    int read = 0, n;
                    while (read < buf.Length && (n = fs.Read(buf, read, buf.Length - read)) > 0) read += n;
                    head = new byte[read];
                    Array.Copy(buf, head, read);
                }
            }
            // [EXPECTED] A lock or an access refusal says nothing about the file's content, so this check
            // passes it on: the move or the open that follows meets the same lock and reports it there.
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }

            return Problem(nameForType ?? path, head);
        }

        private static readonly byte[] PdfHeader = Encoding.ASCII.GetBytes("%PDF-");

        /// <summary>First index of <paramref name="pattern"/> wholly inside the first <paramref name="within"/> bytes.</summary>
        private static int IndexOf(byte[] data, byte[] pattern, int within)
        {
            int end = Math.Min(data.Length, within) - pattern.Length;
            for (int i = 0; i <= end; i++)
            {
                int k = 0;
                while (k < pattern.Length && data[i + k] == pattern[k]) k++;
                if (k == pattern.Length) return i;
            }
            return -1;
        }
    }
}
