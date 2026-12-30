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
    /// today's window. Each is a group with <c>data-anchor</c>: the point it stands on, x and y in the SVG's
    /// own units. A label may also offer shorter text in <c>data-short</c>. What is inside is at its true
    /// size, in millimetres. So at a zoom that draws one unit <c>s</c> CSS pixels long, the page gives the group
    /// <c>translate(x y) scale(k) translate(-x -y)</c> with <c>k = (96 / 25.4) / s</c>, and needs to know nothing else of
    /// it. Without that step the drawing is still right, at its true size. A label sized in metres has no mark, nor has a
    /// marker sized in metres or on paper: they grow with the drawing. A symbol's text has none either: it is part of the
    /// symbol.
    /// </para>
    /// <para>
    /// The element says in <c>data-most</c> how far the drawing zooms in, in CSS pixels a user unit
    /// (<see cref="LabelledFit.MostDipPerMetre"/>). A shape or a text that stands for something has its layer's priority in
    /// <c>data-hit</c>, where it is not 0: of all that lie under a press, the highest is found, as <see cref="HitTesting.Pick"/>
    /// finds it.
    /// </para>
    /// </summary>
    public static class SceneSvg
    {
        /// <summary>
        /// Where a scene is written for a page that fits it itself: its rectangle is the scene's extents and nothing round them,
        /// from (0, 0), so that the page reads the extents from the viewBox. The page leaves room for the labels, by the rule of
        /// <see cref="LabelledFit"/>. A side is 1 mm at least, since a level line has no height.
        /// </summary>
        /// <param name="scene">The scene.</param>
        /// <param name="scale">Millimetres a metre across.</param>
        /// <exception cref="ArgumentNullException"><paramref name="scene"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The scale is out of <see cref="ViewTransform"/>'s range.</exception>
        public static PaperTransform PaperOf(Scene scene, double scale)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            Bounds all = scene.Extents.IsEmpty ? Bounds.Of(new Point2(0, 0)) : scene.Extents;
            return new PaperTransform(new Bounds(0, 0, Math.Max(1, all.Width * scale), Math.Max(1, all.Height * scale * scene.VerticalExaggeration)),
                                      scale, scene.VerticalExaggeration, all.Centre);
        }

        /// <summary>Paper whose millimetres give the fitted scene its true size at 96 logical pixels per inch.</summary>
        public static PaperTransform PaperOf(Scene scene, int width, int height, TextMeasure measure)
        {
            return Fit(scene, width, height, measure, null).Paper;
        }

        /// <summary>Fits the original scene to the pane and returns the drawing whose labels match that scale.</summary>
        public static (Scene Drawing, PaperTransform Paper) Fit(Scene scene, int width, int height, TextMeasure measure, AnnotationLayout layout)
        {
            var size = new System.Drawing.Size(width, height);
            ViewTransform fit;
            if (layout == null)
                fit = LabelledFit.Of(scene, size, 96, LabelledFit.MostDipPerMetre, measure);
            else
                (scene, fit) = layout(scene, size, 96, LabelledFit.MostDipPerMetre, measure, null);
            return (scene, PaperOf(scene, fit.Scale * PaperTransform.MillimetresPerInch / 96));
        }

        /// <summary>A scene as one SVG element, with no line breaks. The same scene, transform and font give the same text.</summary>
        /// <param name="scene">The scene.</param>
        /// <param name="paper">
        /// Where the scene falls, in millimetres: its rectangle is the element's viewBox and its scale the drawing's. The
        /// caller chooses both; nothing is fitted here.
        /// </param>
        /// <param name="bold">Optional face for bold labels.</param>
        /// <param name="font">The font the text is written in, whose widths give each line of text its length: Segoe UI.</param>
        /// <param name="print">The scene's print weights.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="paper"/> draws y another number of times x than the scene, or a line of the scene's text holds a lone surrogate.</exception>
        /// <exception cref="InvalidOperationException">The font's licence forbids a subset, or the scene holds a shape the walk has no drawing for.</exception>
        public static string Write(Scene scene, PaperTransform paper, TrueTypeFont font, PrintPalette print, BoldFace bold = null)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (paper == null) throw new ArgumentNullException(nameof(paper));
            if (font == null) throw new ArgumentNullException(nameof(font));
            if (print == null) throw new ArgumentNullException(nameof(print));
            Require.SameExaggeration(scene, paper.View, nameof(paper));
            var visible = paper.VisibleWorld(0);
            // What stands at the SVG's own zero, which is not the paper's edge where the paper is a part of a sheet.
            var at = new Point2(visible.MinX - paper.Paper.MinX / paper.Scale, -visible.MaxY * paper.VerticalExaggeration);
            var page = new SheetSvg.Page(paper.Paper, null, LabelledFit.MostDipPerMetre / paper.Scale, at);
            FontSubset.CheckLicence(font);
            SheetPdf.DrawScene(scene, paper, font, page, print, bold);
            return page.Finish();
        }
    }
}
