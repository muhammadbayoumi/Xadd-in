using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>Places device-sized annotations for a fit (zoom is null) or a given zoom, preserving the scene's entities.</summary>
    public delegate (Scene Drawing, ViewTransform View) AnnotationLayout(Scene source, Size size, double dpi,
        double mostScale, TextMeasure measure, ViewTransform zoom);

    /// <summary>Fits a layer of horizontal device labels with a heading, a note and optional marks.</summary>
    public static class AnnotationFit
    {
        /// <summary>Arranges the named layer, keeping required labels ahead of marks and the note.</summary>
        public static AnnotationLayout ForLayer(string id) =>
            (source, size, dpi, mostScale, measure, zoom) =>
                Place(source, source.Layers.Single(l => l.Id == id), size, dpi, mostScale, measure, zoom);

        private static (Scene Drawing, ViewTransform View) Place(Scene source, Layer layer, Size size, double dpi,
            double mostScale, TextMeasure measure, ViewTransform zoom)
        {
            Label[] labels = layer.Primitives.OfType<Label>().ToArray();
            Label title = labels.Single(l => l.Annotation == AnnotationKind.Title);
            Label note = labels.Single(l => l.Annotation == AnnotationKind.Note);
            var required = labels.Where(l => l.Annotation == AnnotationKind.Required).ToArray();
            var marks = labels.Where(l => l.Annotation == AnnotationKind.Mark).ToArray();
            float dip = (float)(dpi / 96);
            float margin = (float)LabelledFit.MarginDip * dip;
            var view = zoom ?? LabelledFit.Of(source, size, dpi, mostScale, measure);
            SizeF Measure(Label l) => measure(l, view.DeviceLength(l.Em, l.Unit));
            RectangleF Box(Label l)
            {
                PointF p = view.ToDevice(l.Anchor);
                SizeF s = Measure(l);
                var corner = l.BoxCorner(s.Width, s.Height, dip);
                return new RectangleF(p.X + (float)corner.Across, p.Y + (float)corner.Down, s.Width, s.Height);
            }

            var boxes = labels.Select(Box).ToArray();
            bool clear = true;
            for (int i = 0; i < boxes.Length && clear; i++)
                clear = !boxes.Take(i).Any(boxes[i].IntersectsWith);
            RectangleF name = Box(title);
            float width = Math.Max(1, size.Width - 2 * margin);
            bool wrap = name.Width > width;
            if (clear && !wrap && (zoom != null || name.Left >= 0 && name.Right <= size.Width))
                return (source, view);

            if (zoom == null && !wrap)
            {
                // A single line at the foot needs its height, but must not set the scale across.
                view = LabelledFit.Of(source, size, dpi, mostScale, (l, em) =>
                {
                    SizeF box = measure(l, em);
                    return l == title ? new SizeF(0, box.Height) : box;
                });
                name = Box(title);
            }
            float top = zoom == null ? 0 : float.NegativeInfinity;
            float bottom = zoom == null ? size.Height : float.PositiveInfinity;
            if (wrap || zoom == null && (name.Left < 0 || name.Right > size.Width)
                || labels.Any(l => l != title && Box(l).IntersectsWith(name)))
            {
                string text = wrap ? Wrap(title, width, Measure) : title.Text;
                Label heading = Copy(title, title.Anchor, text);
                SizeF titleSize = Measure(heading), noteSize = Measure(note);
                bool keepNote = noteSize.Width <= width && titleSize.Height + noteSize.Height + 2 * margin < size.Height;
                float band = titleSize.Height + (keepNote ? noteSize.Height + dip : 0);
                float x, y;
                if (zoom == null)
                {
                    // Fit the drawing independently of the length of the name, below the heading.
                    int reserve = (int)Math.Ceiling(band);
                    var body = new Size(size.Width, Math.Max(1, size.Height - reserve));
                    Scene bodyScene = Replace(source, layer, layer.Primitives.Where(l => l != title && l != note).ToArray());
                    view = LabelledFit.Of(bodyScene, body, dpi, mostScale, measure)
                        .WithDevice(size, dpi).PanBy(new SizeF(0, reserve / 2f));
                    x = size.Width / 2f;
                    y = margin / 2;
                    top = y + band + dip;
                }
                else
                {
                    x = view.ToDevice(title.Anchor).X;
                    y = labels.Where(l => l != title && l != note).Min(l => Box(l).Top) - band - dip;
                }
                title = Copy(heading, view.ToWorld(new PointF(x, y + titleSize.Height / 2)), text);
                note = keepNote ? Copy(note, view.ToWorld(new PointF(x, y + band - noteSize.Height / 2)), note.Text) : null;
            }
            else if (zoom == null && (name.Left < margin || name.Right > size.Width - margin))
            {
                // An off-centre heading at the foot must not widen the browser's second fit.
                var anchor = new PointF(size.Width / 2f, view.ToDevice(title.Anchor).Y);
                title = Copy(title, view.ToWorld(anchor), title.Text);
            }

            var occupied = new List<(RectangleF Box, float From)>();
            var placed = new List<Primitive>();
            void Add(Label l, Label original)
            {
                placed.Add(l);
                occupied.Add((Box(l), Box(original).Top));
            }

            Add(title, title);

            // A moved mark replaces its original leader, even when several marks share an entity.
            var leaders = new HashSet<Primitive>(labels.Select(l => l.Leader));
            placed.AddRange(layer.Primitives.Where(p => !(p is Label) && !leaders.Contains(p)));
            var tick = new StrokeStyle(layer.Role, LineKind.Solid, 1, SizeUnit.Device);

            void Connect(Label original, Label moved)
            {
                if (original.LeaderFrom is Point2 end && end.Y != moved.Anchor.Y)
                    placed.Add(new Polyline(original.Entity, new[] { end, moved.Anchor }, false, tick));
            }

            Label Nearest(Label l, bool optional)
            {
                RectangleF box = Box(l);
                // Adjacent text on the same baseline must still read as two words.
                float gap = optional ? 3 * dip : dip;
                var beside = occupied.Where(b => b.Box.Left < box.Right + gap && b.Box.Right > box.Left - gap).ToList();
                // The words keep the order of their places: none goes over a word that stands higher on the drawing.
                float least = beside.Where(b => b.From <= box.Top).Select(b => b.Box.Top).DefaultIfEmpty(top).Max();
                var obstacles = beside.Select(b => b.Box).ToList();
                if (box.Top >= least && obstacles.All(b => box.Bottom <= b.Top || box.Top >= b.Bottom)) return l;
                // The closest free centre must be immediately above or below one of the blocking boxes.
                var starts = obstacles.SelectMany(b => new[] { b.Top - dip - box.Height, b.Bottom + dip })
                    .OrderBy(y => y < least).ThenBy(y => Math.Abs(y - box.Top));
                foreach (float y in starts)
                {
                    if (y < top || y + box.Height > bottom || obstacles.Any(b => y < b.Bottom && y + box.Height > b.Top)) continue;
                    PointF p = view.ToDevice(l.Anchor);
                    return Copy(l, view.ToWorld(new PointF(p.X, p.Y + y - box.Top)), l.Text);
                }
                return optional ? null : l;
            }

            foreach (Label l in required.OrderBy(l => Box(l).Top))
            {
                Label moved = Nearest(l, false);
                Connect(l, moved);
                Add(moved, l);
            }
            // Try the note last. If a letter has to use its space, the note gives way first.
            bool showNote = note != null && !occupied.Any(b => b.Box.IntersectsWith(Box(note)));
            if (showNote) occupied.Add((Box(note), Box(note).Top));
            foreach (Label l in marks)
            {
                Label moved = Nearest(l, true);
                if (moved == null && showNote)
                {
                    occupied.Remove((Box(note), Box(note).Top));
                    top = zoom == null ? 0 : float.NegativeInfinity;
                    showNote = false;
                    moved = Nearest(l, true);
                }
                if (moved == null) continue;
                Connect(l, moved);
                Add(moved, l);
            }
            if (showNote) placed.Add(note);
            return (Replace(source, layer, placed), view);
        }

        private static Scene Replace(Scene source, Layer layer, IReadOnlyList<Primitive> placed)
        {
            var replacement = new Layer(layer.Id, layer.Role, placed, layer.HitPriority);
            return new Scene(source.LocalOrigin, source.Layers.Select(l => l == layer ? replacement : l).ToArray(),
                source.VerticalExaggeration, source.Version);
        }

        private static Label Copy(Label l, Point2 anchor, string text) =>
            new Label(l.Entity, anchor, text, l.Size, l.Unit, l.Alignment, l.Angle, l.Role, l.Halo, l.OffsetAcross, l.OffsetUp).WithBold(l.Bold)
                .WithAnnotation(l.Annotation, l.LeaderFrom, l.Leader);

        private static string Wrap(Label title, float width, Func<Label, SizeF> measure)
        {
            string text = title.Text;
            var lines = new List<string>();
            int start = 0;
            while (start < text.Length)
            {
                int end = start, boundary = start;
                while (end < text.Length)
                {
                    int next = end + StringInfo.GetNextTextElement(text, end).Length;
                    string candidate = text.Substring(start, next - start);
                    if (end > start && !string.IsNullOrWhiteSpace(candidate) && measure(Copy(title, title.Anchor, candidate)).Width > width) break;
                    end = next;
                    if (text[end - 1] == '-' || text[end - 1] == ' ') boundary = end;
                }
                if (end < text.Length && boundary > start && !string.IsNullOrWhiteSpace(text.Substring(start, boundary - start)))
                    end = boundary;
                lines.Add(text.Substring(start, end - start));
                start = end;
            }
            return string.Join("\n", lines);
        }
    }
}
