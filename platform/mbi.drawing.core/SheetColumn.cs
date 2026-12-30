using System;
using System.Collections.Generic;

namespace mbi.platform.drawing
{
    /// <summary>One box in a sheet column, with its minimum height in paper millimetres.</summary>
    public sealed class SheetColumnBox
    {
        /// <summary>Creates a fixed box or one that can also take the remaining height.</summary>
        public SheetColumnBox(string id, string name, double height, bool fills = false)
        {
            Id = Require.Text(id, nameof(id));
            Name = string.IsNullOrWhiteSpace(name) ? id : name;
            if (!(height > 0) || double.IsInfinity(height))
                throw new ArgumentException($"Box {Name} ({id}) needs a finite positive height.", nameof(height));
            Height = height;
            Fills = fills;
        }

        /// <summary>The stable id within this column.</summary>
        public string Id { get; }

        /// <summary>The name reported when the box does not fit: the id where the box has no name.</summary>
        public string Name { get; }

        /// <summary>The minimum height in millimetres.</summary>
        public double Height { get; }

        /// <summary>Whether this box takes all remaining height when placed.</summary>
        public bool Fills { get; }
    }

    /// <summary>A top-down list of boxes and the rules for fitting them into a sheet column (#2912).</summary>
    public sealed class SheetColumn
    {
        private const double Tolerance = 1e-9;

        /// <summary>Copies the boxes in order. By default they share borders and leave spare room at the top.</summary>
        public SheetColumn(IReadOnlyList<SheetColumnBox> boxes, bool separate = false, string growId = null)
        {
            Boxes = Require.Items(boxes, nameof(boxes));
            Separate = separate;
            GrowId = growId;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            SheetColumnBox filler = null;
            foreach (var box in Boxes)
            {
                if (!ids.Add(box.Id))
                    throw new ArgumentException($"Box {box.Name} repeats id {box.Id}.", nameof(boxes));
                if (!box.Fills) continue;
                if (filler != null)
                    throw new ArgumentException($"Both {filler.Name} ({filler.Id}) and {box.Name} ({box.Id}) fill.", nameof(boxes));
                filler = box;
            }
        }

        /// <summary>The requested boxes from top to bottom.</summary>
        public IReadOnlyList<SheetColumnBox> Boxes { get; }

        /// <summary>Whether boxes have individual frames with 2 mm gaps and margins.</summary>
        public bool Separate { get; }

        /// <summary>The optional id to receive spare height when no placed box fills.</summary>
        public string GrowId { get; }

        /// <summary>Fits boxes from the bottom up and returns their geometry in paper millimetres, y up.</summary>
        public SheetColumnLayout Stack(Bounds column)
        {
            if (column.IsEmpty || column.Width <= 0 || column.Height <= 0)
                throw new ArgumentException("The column needs a width and a height.", nameof(column));

            double gap = Separate ? SheetBlocks.GapMm : 0;
            double left = column.MinX + gap, right = column.MaxX - gap;
            double top = column.MaxY - gap;
            double remaining = column.Height - 2 * gap;
            var kept = new List<SheetColumnBox>();
            var omitted = new List<string>();
            SheetColumnBox grow = null;
            for (int i = Boxes.Count - 1; i >= 0; i--)
            {
                var box = Boxes[i];
                double need = box.Height + (kept.Count == 0 ? 0 : gap);
                if (right <= left || need > remaining + Tolerance)
                {
                    omitted.Add(box.Name);
                    continue;
                }
                kept.Add(box);
                remaining -= need;
                if (box.Fills || (grow == null && box.Id == GrowId)) grow = box;
            }
            omitted.Reverse();

            var placed = new List<(SheetColumnBox, Bounds)>();
            var rectangles = new List<Bounds> { column };
            var lines = new List<(Point2, Point2)>();
            Bounds free = Bounds.Empty;
            double y = column.MinY + gap;
            for (int i = 0; i < kept.Count; i++)
            {
                var box = kept[i];
                double end = y + box.Height + (box == grow ? remaining : 0);
                if (i == kept.Count - 1)
                {
                    if (grow == null && remaining > Tolerance)
                        free = new Bounds(left, end, right, top);
                    else
                        end = top;
                }
                placed.Add((box, new Bounds(left, y, right, end)));
                y = end + gap;
            }
            placed.Reverse();
            foreach (var pair in placed)
            {
                Bounds frame = pair.Item2;
                if (Separate)
                    rectangles.Add(frame);
                else if (frame.MaxY < top)
                    lines.Add((new Point2(left, frame.MaxY), new Point2(right, frame.MaxY)));
            }
            return new SheetColumnLayout(placed, rectangles, lines, omitted, free);
        }
    }

    /// <summary>Column geometry without styling. Each border appears once in the drawing lists.</summary>
    public sealed class SheetColumnLayout
    {
        internal SheetColumnLayout(List<(SheetColumnBox, Bounds)> placed, List<Bounds> rectangles,
            List<(Point2, Point2)> lines, List<string> leftOut, Bounds free)
        {
            Placed = placed.AsReadOnly();
            Rectangles = rectangles.AsReadOnly();
            Lines = lines.AsReadOnly();
            LeftOut = leftOut.AsReadOnly();
            Free = free;
        }

        /// <summary>Boxes with their frames, top to bottom.</summary>
        public IReadOnlyList<(SheetColumnBox Box, Bounds Frame)> Placed { get; }

        /// <summary>The column perimeter followed by any separate frames, top to bottom.</summary>
        public IReadOnlyList<Bounds> Rectangles { get; }

        /// <summary>Joined frame dividers, top to bottom.</summary>
        public IReadOnlyList<(Point2 Start, Point2 End)> Lines { get; }

        /// <summary>Names that did not fit, in requested order.</summary>
        public IReadOnlyList<string> LeftOut { get; }

        /// <summary>Spare room above the stack inside the margins, or empty when none or no boxes placed.</summary>
        public Bounds Free { get; }
    }
}
