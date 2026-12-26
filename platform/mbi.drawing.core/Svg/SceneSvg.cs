using System;
using mbi.platform.drawing.pdf;

namespace mbi.platform.drawing.svg
{
    /// <summary>
    /// One drawing as the text of one SVG element, for a pane that is panned and zoomed: the drawing beside the table in the
    /// web window (#1969). It comes from the walk that writes a sheet's PDF and its SVG, so the three cannot drift apart:
    /// line widths, dashes, symbols and a dimension's ticks are the sheet's, in millimetres, and grow with the drawing.
    /// The whole scene is written, also what falls outside the rectangle, which the user can pan to, and nothing
    /// is clipped, so the text holds no id.
    /// <para>
    /// The page that shows it does what <see cref="SheetSvg"/> asks: it gives the colour variables their values
    /// (<see cref="SheetSvg.VariableOf"/>), paints the paper behind the drawing, and turns the font's kerning and ligatures
    /// off in its style sheet.
    /// </para>
    /// <para>
    /// A label sized on the screen or on paper, and a marker sized on the screen, keep their size at every zoom, as in
    /// today's window. Each is a group with one attribute, <c>data-anchor</c>: the point it stands on, x and y in the SVG's
    /// own units; a label that stands off that point keeps its distance too. What is inside is at its true
    /// size, in millimetres. So at a zoom that draws one unit <c>s</c> CSS pixels long, the page gives the group
    /// <c>translate(x y) scale(k) translate(-x -y)</c> with <c>k = (96 / 25.4) / s</c>, and needs to know nothing else of
    /// it. Without that step the drawing is still right, at its true size. A label sized in metres has no mark, nor has a
    /// marker sized in metres or on paper: they grow with the drawing. A symbol's text has none either: it is part of the
    /// symbol.
    /// </para>
    /// </summary>
    public static class SceneSvg
    {
        /// <summary>A scene as one SVG element, with no line breaks. The same scene, transform and font give the same text.</summary>
        /// <param name="scene">The scene.</param>
        /// <param name="paper">
        /// Where the scene falls, in millimetres: its rectangle is the element's viewBox and its scale the drawing's. The
        /// caller chooses both; nothing is fitted here.
        /// </param>
        /// <param name="font">The font the text is written in, whose widths give each line of text its length: Segoe UI.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="paper"/> draws y another number of times x than the scene, or a line of the scene's text holds a lone surrogate.</exception>
        /// <exception cref="InvalidOperationException">The font's licence forbids a subset, or the scene holds a shape the walk has no drawing for.</exception>
        public static string Write(Scene scene, PaperTransform paper, TrueTypeFont font)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (paper == null) throw new ArgumentNullException(nameof(paper));
            if (font == null) throw new ArgumentNullException(nameof(font));
            Require.SameExaggeration(scene, paper.View, nameof(paper));
            var page = new SheetSvg.Page(paper.Paper, null);
            SheetPdf.DrawScene(scene, paper, font, FontSubset.Of(font, SheetPdf.TextOfScene(scene, paper)), page);
            return page.Finish();
        }
    }
}
