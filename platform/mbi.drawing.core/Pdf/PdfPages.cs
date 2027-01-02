using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.drawing.pdf
{
    /// <summary>A page in millimetres whose content is drawn once the file's font subset is known.</summary>
    public sealed class PdfPage
    {
        private readonly Func<bool?, string> text;
        private readonly Func<FontSubset, BoldFace, PdfContent> draw;

        /// <summary>Describes a page and all the text its content will write in the shared font.</summary>
        public PdfPage(double widthMm, double heightMm, string text, Func<FontSubset, PdfContent> content)
            : this(widthMm, heightMm, bold => bold == true ? "" : text, (subset, bold) => content(subset))
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (content == null) throw new ArgumentNullException(nameof(content));
        }

        internal PdfPage(double widthMm, double heightMm, Func<bool?, string> text, Func<FontSubset, BoldFace, PdfContent> draw)
        {
            Require.Positive(widthMm, nameof(widthMm));
            Require.Positive(heightMm, nameof(heightMm));
            WidthMm = widthMm;
            HeightMm = heightMm;
            this.text = text;
            this.draw = draw;
        }

        /// <summary>The paper width in millimetres.</summary>
        public double WidthMm { get; }

        /// <summary>The paper height in millimetres.</summary>
        public double HeightMm { get; }

        /// <summary>All the text in drawing order when one face is used.</summary>
        public string Text => text(null);

        /// <summary>Draws this page using the file's shared subset.</summary>
        public PdfContent Content(FontSubset subset, BoldFace bold = null) => draw(subset, bold);

        internal string TextOf(bool bold) => text(bold);
    }

    /// <summary>Writes pages in order with one embedded subset per face.</summary>
    public static class PdfPages
    {
        /// <summary>Collects every page's letters before drawing the first page.</summary>
        public static byte[] Write(IEnumerable<PdfPage> pages, TrueTypeFont font, BoldFace bold = null)
        {
            if (pages == null) throw new ArgumentNullException(nameof(pages));
            if (font == null) throw new ArgumentNullException(nameof(font));
            var ordered = pages.ToArray();
            if (ordered.Length == 0) throw new ArgumentException("A PDF needs at least one page.", nameof(pages));
            if (ordered.Any(page => page == null)) throw new ArgumentException("A page cannot be null.", nameof(pages));

            if (bold?.Font != null)
            {
                string text = string.Concat(ordered.Select(page => page.TextOf(true)));
                bold = text.Length == 0 ? null : new BoldFace(bold.Font, FontSubset.Of(bold.Font, text));
            }
            string regular = string.Concat(ordered.Select(page => bold?.Font == null ? page.Text : page.TextOf(false)));
            var subset = FontSubset.Of(font, regular);
            var file = new PdfFile(font, subset, SheetPdf.FontName, bold);
            foreach (var page in ordered)
                file.AddPage(page.WidthMm, page.HeightMm, page.Content(subset, bold));
            return file.ToBytes();
        }
    }
}
