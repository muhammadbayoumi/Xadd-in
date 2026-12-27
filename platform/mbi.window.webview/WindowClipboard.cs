using System;
using mbi.platform.window;
using mbi.window.web;

namespace mbi.window.webview
{
    /// <summary>Reads Excel's formats on the window thread when the page asks to paste.</summary>
    internal sealed class WindowClipboard : IWindowClipboard
    {
        internal delegate string SpreadsheetReader(string text, out bool failed);

        private readonly Func<string> _text;
        private readonly SpreadsheetReader _spreadsheet;

        internal WindowClipboard() : this(ExcelClipboard.ReadText, ExcelClipboard.ReadSpreadsheet) { }

        internal WindowClipboard(Func<string> text, SpreadsheetReader spreadsheet)
        {
            _text = text;
            _spreadsheet = spreadsheet;
        }

        /// <summary>Reads the displayed text.</summary>
        public string ReadText() => _text();

        /// <summary>Reads Excel's optional XML and reports a failed read separately.</summary>
        public string ReadSpreadsheet(string text, out bool failed) => _spreadsheet(text, out failed);
    }

    /// <summary>A clipboard that is read with nothing of the page taken meanwhile (<see cref="WebPage.Alone{T}"/>).</summary>
    internal sealed class QuietClipboard : IWindowClipboard
    {
        private readonly IWindowClipboard _clipboard;
        private readonly WebPage _page;

        internal QuietClipboard(IWindowClipboard clipboard, WebPage page)
        {
            _clipboard = clipboard;
            _page = page;
        }

        public string ReadText() => _page.Alone(_clipboard.ReadText);

        public string ReadSpreadsheet(string text, out bool failed)
        {
            bool notRead = false;
            string xml = _page.Alone(() => _clipboard.ReadSpreadsheet(text, out notRead));
            failed = notRead;
            return xml;
        }
    }
}
