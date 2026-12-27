using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;

namespace mbi.rebarx.ui
{
    // Only the elevation canvas uses this layout. Work from its original scene on each resize and zoom.
    internal static class ElevationLayout
    {
        internal static (Scene Drawing, ViewTransform View) Place(Scene source, Size size, double dpi, double mostScale,
            TextMeasure measure, ViewTransform zoom)
        {
            Layer layer = source.Layers.Single(l => l.Id == "annotation");
            Label[] labels = layer.Primitives.OfType<Label>().ToArray();
            // ElevationScene.Texts centres just the title and the proportion note, in that order.
            Label[] captions = labels.Where(l => l.Alignment == LabelAlignment.Centre).ToArray();
            Label title = captions[0], note = captions[1];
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
                    // Fit the cage independently of the length of the name, below the heading.
                    int reserve = (int)Math.Ceiling(band);
                    var body = new Size(size.Width, Math.Max(1, size.Height - reserve));
                    Scene cage = Replace(source, layer, layer.Primitives.Where(l => l != title && l != note).ToArray());
                    view = LabelledFit.Of(cage, body, dpi, mostScale, measure)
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
            var occupied = new List<RectangleF>();
            var placed = new List<Primitive>();
            void Add(Label l)
            {
                placed.Add(l);
                occupied.Add(Box(l));
            }

            Add(title);
            // A cut has two strokes and two matching letters. Replace any earlier sloping leaders from the
            // nominal page layout with ones from the same strokes to the final device positions.
            Polyline[] cuts = source.Layers.Where(l => l.Id == "section-cut").SelectMany(l => l.Primitives).Cast<Polyline>().ToArray();
            Label[] letters = labels.Where(l => l.Alignment == LabelAlignment.MiddleRight || l.Alignment == LabelAlignment.MiddleLeft)
                .Where(l => l.Text.All(c => c >= 'A' && c <= 'Z')).ToArray();
            var tick = new StrokeStyle(layer.Role, LineKind.Solid, 1, SizeUnit.Device);
            foreach (Primitive shape in layer.Primitives.Where(p => !(p is Label)))
            {
                if (shape is Polyline line && line.Points[0].Y != line.Points[1].Y) continue;
                placed.Add(shape);
            }

            Label Nearest(Label l, bool optional)
            {
                RectangleF box = Box(l);
                // Adjacent text on the same baseline must still read as two words (A and 8H16).
                float gap = optional ? 3 * dip : dip;
                var obstacles = occupied.Where(b => b.Left < box.Right + gap && b.Right > box.Left - gap).ToList();
                if (obstacles.All(b => box.Bottom <= b.Top || box.Top >= b.Bottom)) return l;
                // The closest free centre must be immediately above or below one of the blocking boxes.
                var starts = obstacles.SelectMany(b => new[] { b.Top - dip - box.Height, b.Bottom + dip })
                    .OrderBy(y => Math.Abs(y - box.Top));
                foreach (float y in starts)
                {
                    if (y < top || y + box.Height > bottom || obstacles.Any(b => y < b.Bottom && y + box.Height > b.Top)) continue;
                    PointF p = view.ToDevice(l.Anchor);
                    return Copy(l, view.ToWorld(new PointF(p.X, p.Y + y - box.Top)), l.Text);
                }
                return optional ? null : l;
            }

            foreach (Label l in labels.Except(captions).Except(letters).OrderBy(l => Box(l).Top))
            {
                Label moved = Nearest(l, false);
                if (moved != l && l.Alignment == LabelAlignment.MiddleRight)
                {
                    // Continue the level tick to its displaced figure.
                    var line = layer.Primitives.OfType<Polyline>().First(p => p.Points[0].Y == l.Anchor.Y && p.Points[1].Y == l.Anchor.Y);
                    placed.Add(new Polyline(l.Entity, new[] { line.Points[0], moved.Anchor }, false, tick));
                }
                Add(moved);
            }
            // Try the note last. If a letter has to use its space, the note gives way first.
            bool showNote = note != null && !occupied.Any(Box(note).IntersectsWith);
            if (showNote) occupied.Add(Box(note));
            for (int i = 0; i < letters.Length; i++)
            {
                Label l = letters[i];
                Label moved = Nearest(l, true);
                if (moved == null && showNote)
                {
                    occupied.Remove(Box(note));
                    top = zoom == null ? 0 : float.NegativeInfinity;
                    showNote = false;
                    moved = Nearest(l, true);
                }
                if (moved == null) continue;
                Point2 end = cuts[i].Points[i % 2];
                if (end.Y != moved.Anchor.Y)
                    placed.Add(new Polyline(l.Entity, new[] { end, moved.Anchor }, false, tick));
                Add(moved);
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
            new Label(l.Entity, anchor, text, l.Size, l.Unit, l.Alignment, l.Angle, l.Role);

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
