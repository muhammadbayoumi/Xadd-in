using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.designsystem;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using mbi.platform.modules;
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
        private int _type;
        private int _look;

        /// <param name="look">The id of a pack of <see cref="PackRegistry.All"/>.</param>
        /// <param name="type">A pile type's mark, or null for the first one drawn.</param>
        /// <exception cref="ArgumentException">There is no such look or no such type; its message is for the user.</exception>
        public WebSheets(RebarXSheets sheets, TrueTypeFont font, string look, string type)
        {
            _sheets = sheets;
            _font = font;
            _types = sheets.Drawings.Types.Select(t => t.Mark).ToList();
            _type = _types.ToList().IndexOf(type ?? sheets.FirstDrawn);
            _look = PackRegistry.All.ToList().FindIndex(p => p.Id == look);
            if (_type < 0) throw new ArgumentException("There is no pile type " + type + ". The project draws " + string.Join(", ", _types) + ".");
            if (_look < 0) throw new ArgumentException("There is no look " + look + ".");
        }

        /// <summary>What the window's title says it shows: "P1, clay.dark".</summary>
        public string Name => _types[_type] + ", " + PackRegistry.All[_look].Id;

        public void NextType() => _type = (_type + 1) % _types.Count;

        public void NextLook() => _look = (_look + 1) % PackRegistry.All.Count;

        /// <summary>The look, as the page is sent it.</summary>
        public string Look()
        {
            Pack pack = PackRegistry.All[_look];
            return WebMessages.ThemeText(pack.Id, pack.Appearance == "dark", false, PackVariables.Of(pack));
        }

        /// <summary>The type's sheet 2, or the reason it has none, as the page is sent it.</summary>
        public string Sheet()
        {
            string mark = _types[_type];
            Sheet sheet = _sheets.SheetOf(mark, out string noSheet);
            return sheet == null ? WebMessages.WordsText(noSheet) : WebMessages.DrawingText(mark + ", " + RebarXSheets.SheetView, SheetSvg.Write(sheet, _font, "sheet"));
        }
    }
}
