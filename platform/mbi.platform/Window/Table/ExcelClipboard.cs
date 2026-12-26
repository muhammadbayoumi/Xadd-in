using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace mbi.platform.window
{
    /// <summary>Reads the displayed text and, when available, Excel's full numbers alongside it.</summary>
    public static class ExcelClipboard
    {
        /// <summary>The clipboard text, or null when there is none. A busy clipboard throws ExternalException.</summary>
        public static string ReadText()
        {
            string text = Clipboard.GetText();
            return text.Length == 0 ? null : text;
        }

        /// <summary>Excel's optional XML Spreadsheet for numeric text, or null if it cannot be read.</summary>
        public static string ReadSpreadsheet(string text) => ReadSpreadsheet(text, ReadStream, out _);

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

        internal static string ReadStream()
        {
            using (var stream = Clipboard.GetData("XML Spreadsheet") as Stream)
            {
                if (stream == null) return null;
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    return reader.ReadToEnd();
            }
        }
    }
}
