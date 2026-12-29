using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.designsystem;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using mbi.rebarx.ui;
using mbi.window.web;
using Oxygen.Tokens;

namespace mbi.gallery
{
    /// <summary>
    /// Which sheet the web window shows and in which look, and the two messages that show them. The page keeps nothing over a
    /// reload, so both can be asked for again at any time.
    /// </summary>
    internal sealed class WebSheets
    {
        private readonly RebarXSheets _sheets;
        private readonly TrueTypeFont _font;
        private readonly IReadOnlyList<string> _types;
        private int _type, _look;

        /// <summary>Starts on a pile type and a look.</summary>
        /// <param name="sheets">The project's sheets.</param>
        /// <param name="font">The font a sheet is written in.</param>
        /// <param name="look">The look's id, such as <c>clay.dark</c>.</param>
        /// <param name="type">The type's mark; null for the first type that has a cage.</param>
        /// <exception cref="ArgumentException">The project draws no such type, or there is no such look: words for the person.</exception>
        public WebSheets(RebarXSheets sheets, TrueTypeFont font, string look, string type)
        {
            _sheets = sheets ?? throw new ArgumentNullException(nameof(sheets));
            _font = font ?? throw new ArgumentNullException(nameof(font));
            _types = sheets.Drawings.Types.Select(t => t.Mark).ToList();
            type = type ?? sheets.FirstDrawn;
            // No parameter name: .NET Framework would add a line with it to the words.
            _type = IndexOf(_types, type);
            if (_type < 0) throw new ArgumentException("There is no pile type " + type + ". The project draws " + string.Join(", ", _types) + ".");
            _look = IndexOf(PackRegistry.All.Select(pack => pack.Id), look);
            if (_look < 0) throw new ArgumentException("There is no look " + look + ".");
        }

        /// <summary>The type and the look shown, such as <c>P1, clay.dark</c>.</summary>
        public string Name => _types[_type] + ", " + PackRegistry.All[_look].Id;

        /// <summary>Goes to the next pile type, and from the last to the first.</summary>
        public void NextType() => _type = (_type + 1) % _types.Count;

        /// <summary>Goes to the next look, and from the last to the first.</summary>
        public void NextLook() => _look = (_look + 1) % PackRegistry.All.Count;

        /// <summary>The message that gives the page its look.</summary>
        public string Look()
        {
            Pack pack = PackRegistry.All[_look];
            return WebMessages.ThemeText(pack.Id, pack.Appearance == "dark", false, PackVariables.Of(pack));
        }

        /// <summary>The message that shows the type's elevation sheet, or why it has none.</summary>
        public string Sheet()
        {
            string mark = _types[_type];
            Sheet sheet = _sheets.SheetOf(mark, out string noSheet);
            return sheet == null ? WebMessages.WordsText(noSheet)
                                 : WebMessages.DrawingText(mark + ", " + _sheets.ElevationTitle(mark), SheetSvg.Write(sheet, _font, "sheet"));
        }

        private static int IndexOf(IEnumerable<string> names, string name) => names.ToList().IndexOf(name);
    }
}
