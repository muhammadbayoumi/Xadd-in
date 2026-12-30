using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using mbi.platform.drawing.pdf;

namespace mbi.platform.drawing.svg
{
    /// <summary>
    /// The least height a drawing with labels of a fixed size can be read at: every label is there, none meets another, and no
    /// upright stroke runs through one.
    /// </summary>
    public static class ShortFit
    {
        /// <summary>
        /// Fits a scene to the least height that keeps its labels clear, from <paramref name="height"/> up to
        /// <paramref name="most"/>, which is taken as it is when nothing under it is clear.
        /// </summary>
        /// <param name="scene">The scene.</param>
        /// <param name="width">The width, in CSS pixels.</param>
        /// <param name="height">The height to start from, and then the height that was found, in CSS pixels.</param>
        /// <param name="most">The full height, over the one to start from.</param>
        /// <param name="measure">How wide and tall a label's text is.</param>
        /// <param name="bold">Optional face for bold labels.</param>
        /// <param name="font">The font the text is written in.</param>
        /// <param name="layout">Where the labels go at a size, or null where they stay.</param>
        /// <exception cref="ArgumentNullException"><paramref name="scene"/>, <paramref name="measure"/> or <paramref name="font"/> is null.</exception>
        public static (Scene Drawing, PaperTransform Paper) Of(Scene scene, int width, ref int height, int most, TextMeasure measure,
                                                               TrueTypeFont font, AnnotationLayout layout, BoldFace bold = null)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (measure == null) throw new ArgumentNullException(nameof(measure));
            if (font == null) throw new ArgumentNullException(nameof(font));
            // Moving a label changes neither its text nor its device size. Share measurements
            // across the layout and browser fits, only for this search.
            TextMeasure boldMeasure = bold == null ? measure : FontMeasure.Of(font, bold);
            var sizes = new Dictionary<(string, double, bool), SizeF>();
            SizeF Measure(Label label, double em)
            {
                var key = (label.Text, em, label.Bold);
                if (!sizes.TryGetValue(key, out var size))
                {
                    size = (label.Bold ? boldMeasure : measure)(label, em);
                    sizes.Add(key, size);
                }
                return size;
            }

            int labels = scene.Layers.Sum(layer => layer.Primitives.OfType<Label>().Count());
            var fit = SceneSvg.Fit(scene, width, height, Measure, layout);
            // Placement can change order. Sample upwards, then check every pixel of the
            // last interval in order. Keep the original full height as the fallback.
            if (Clear(fit.Drawing, labels, width, height, Measure, font, bold)) return fit;
            while (height < most)
            {
                int start = height;
                height = Math.Min(height + 8, most);
                fit = SceneSvg.Fit(scene, width, height, Measure, layout);
                if (height < most && !Clear(fit.Drawing, labels, width, height, Measure, font, bold)) continue;
                for (int h = start + 1; h < height; h++)
                {
                    var candidate = SceneSvg.Fit(scene, width, h, Measure, layout);
                    if (!Clear(candidate.Drawing, labels, width, h, Measure, font, bold)) continue;
                    height = h;
                    return candidate;
                }
                break;
            }
            return fit;
        }

        // The browser fits the arranged scene again. Check its final scale, including upright
        // strokes that would run through words as the drawing narrows.
        private static bool Clear(Scene scene, int count, int width, int height, TextMeasure measure, TrueTypeFont font, BoldFace bold)
        {
            var shapes = scene.Layers.SelectMany(layer => layer.Primitives);
            var labels = shapes.OfType<Label>().ToArray();
            if (labels.Length != count) return false;
            var paper = SceneSvg.PaperOf(scene, width, height, measure);
            var words = new List<Bounds>();
            var ink = new List<Bounds>();
            foreach (var label in labels)
            {
                var box = FontMeasure.OnPaper(label, paper, font, bold: bold);
                if (words.Any(box.Intersects)) return false;
                words.Add(box);
                // Capitals and figures have no descenders. Their line spacing can overlap a stroke.
                if (label.Angle == 0 && !label.Text.Any(char.IsLower))
                {
                    var face = label.Bold ? bold?.Font : null;
                    double em = paper.PaperLength(label.Em * BoldFace.Scale(face), label.Unit);
                    double below = face == null ? Label.DescentPerEm : -face.Descent / (double)face.UnitsPerEm;
                    double above = face == null ? Label.AscentPerEm - Label.CapHeightPerEm
                                                : (face.Ascent - face.CapHeight) / (double)face.UnitsPerEm;
                    box = new Bounds(box.MinX, box.MinY + below * em, box.MaxX, box.MaxY - above * em);
                }
                ink.Add(box);
            }
            foreach (var line in shapes.OfType<Polyline>())
            {
                if (line.Bounds.Width != 0) continue;
                double half = paper.PaperLength(line.Stroke.Width, line.Stroke.Unit) / 2;
                // The selected stroke grows one pixel on either side, with a two-pixel halo.
                double reach = half + paper.PaperLength(1 + Label.HaloDip, SizeUnit.Device);
                var stroke = Bounds.Of(line.Points.Select(paper.ToPaper)).Inflate(reach, half);
                if (ink.Any(stroke.Intersects)) return false;
            }
            return true;
        }
    }
}
