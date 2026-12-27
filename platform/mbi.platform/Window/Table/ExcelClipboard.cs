using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using mbi.window.pages;

namespace mbi.platform.window
{
    /// <summary>Reads the displayed text and, when available, Excel's full numbers alongside it.</summary>
    public static class ExcelClipboard
    {
        /// <summary>The clipboard text, or null when there is none. A busy clipboard throws ExternalException.</summary>
        public static string ReadText() => ReadText(Clipboard.GetText, Clipboard.ContainsText);

        internal static string ReadText(Func<string> read, Func<bool> listed) => CheckFormat(read(), listed);

        private static string CheckFormat(string text, Func<bool> listed)
        {
            // WinForms can return nothing even when the clipboard still advertises the format.
            if (!string.IsNullOrEmpty(text)) return text;
            if (listed()) throw new ExternalException();
            return null;
        }

        /// <summary>Our spreadsheet XML or, when absent, Excel's XML for numeric text.</summary>
        public static string ReadSpreadsheet(string text) => ReadSpreadsheet(text, out _);

        /// <summary>Reads the optional spreadsheet XML and reports whether the second read failed.</summary>
        public static string ReadSpreadsheet(string text, out bool failed) => ReadSpreadsheet(text, ReadStream, out failed);

        internal static string ReadSpreadsheet(string text, Func<string> read, out bool failed)
        {
            failed = false;
            // Excel generates this format on demand. A failed second read never costs the first.
            if (text == null || !text.Any(char.IsDigit)) return null;
            try { return read(); }
            catch (Exception ex) when (ex is ExternalException || ex is IOException ||
                                       ex is InvalidOperationException || ex is NotSupportedException)
            {
                failed = true;
                return null;
            }
        }

        /// <summary>Reads one paste, distinguishing a busy clipboard from a failed second format.</summary>
        public static CopiedText Read(Func<string> read, Func<string> readSpreadsheet)
        {
            string text;
            try { text = read(); }
            catch (ExternalException) { return new CopiedText(null, null, false, true); }
            string xml = ReadSpreadsheet(text, readSpreadsheet ?? (() => null), out bool failed);
            return new CopiedText(text, xml, failed, false);
        }

        // Excel may prefer "XML Spreadsheet" to text and paste cell formatting too.
        // Keep our XML private so other programs see the same choices as before.
        internal const string ExactNumbersFormat = "mbi.table.ExactNumbers";

        internal static string ReadStream() => ReadStream(Clipboard.GetData, Clipboard.ContainsData);

        internal static string ReadStream(Func<string, object> get, Func<string, bool> listed)
        {
            string ReadFormat(string format) => ReadStream(() => get(format) as Stream, () => listed(format));
            return ReadFormat(ExactNumbersFormat) ?? ReadFormat("XML Spreadsheet");
        }

        internal static string ReadStream(Func<Stream> read, Func<bool> listed)
        {
            string xml = null;
            using (var stream = read())
            {
                if (stream != null)
                    using (var reader = new StreamReader(stream, Encoding.UTF8))
                        xml = reader.ReadToEnd();
            }
            return CheckFormat(xml, listed);
        }
    }
}
