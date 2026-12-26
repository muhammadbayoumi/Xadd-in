using System;
using System.Collections.Generic;
using System.Globalization;

namespace mbi.platform.drawing
{
    /// <summary>
    /// A sheet's right-hand column as a stack of framed blocks, in paper millimetres, x right and y up from the sheet's
    /// lower left corner (#1263, #1106 T5a). The look is the example the owner agreed on 2026-12-20 (#1106 -7891703007,
    /// docs/rebarx/pages/2026-12-21-a1-sheet-blocks/build.py): each block its own frame, a gap between blocks, and a
    /// small gray label at each block's top left.
    /// </summary>
    public static class SheetBlocks
    {
        /// <summary>The gap between two blocks, in millimetres: the example's value, which the example calls the session's own.</summary>
        public const double GapMm = 2;

        /// <summary>The band at a block's top that holds its label, in millimetres (the example's LBL).</summary>
        public const double LabelBandMm = 4;

        /// <summary>The em of a block's label, in millimetres (the example), until #1469 gives it ISO 3098's capital height.</summary>
        public const double LabelTextMm = 1.7;

        /// <summary>How far a block's label sits in from the block's left side, in millimetres (the example).</summary>
        public const double LabelInsetMm = 1.5;

        /// <summary>
        /// The ids of the blocks in the owner's default order, bottom to top (#1106 -7891703007). The kebab-case ids are
        /// this session's own. "code" is optional (the owner's item 6): a caller leaves it out when it is not used.
        /// </summary>
        public static IReadOnlyList<string> OwnerOrder { get; } = Array.AsReadOnly(new[]
        {
            "title", "code", "contractor", "contractor-designer", "owner-consultant", "owner-designer", "pmo",
            "project", "owner", "revisions", "references", "notes", "keyplan",
        });

        /// <summary>
        /// Lays the blocks out up the column in the list's order: the first on the column's bottom, each next one
        /// <paramref name="gapMm"/> above the one before, each as wide as the column. A filling block takes what the
        /// others and the gaps leave; without one, the room left over stays at the top.
        /// </summary>
        /// <param name="column">The column, in paper millimetres.</param>
        /// <param name="blocks">The blocks, bottom to top.</param>
        /// <param name="gapMm">The gap between two blocks: 0 or more, as <see cref="GapMm"/>.</param>
        /// <returns>Each block with its box, in the list's order.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="blocks"/> is null.</exception>
        /// <exception cref="ArgumentException">The column is empty or has no width or height, a block is null, two blocks share an id, more than one block fills, or the blocks do not fit (a filling block needs at least <see cref="LabelBandMm"/>).</exception>
        /// <exception cref="ArgumentOutOfRangeException">The gap is negative, not finite or too large.</exception>
        public static IReadOnlyList<(SheetBlock Block, Bounds Box)> Stack(Bounds column, IReadOnlyList<SheetBlock> blocks, double gapMm)
        {
            blocks = Require.Items(blocks, nameof(blocks));
            if (column.IsEmpty || !(column.Width > 0) || !(column.Height > 0))
                throw new ArgumentException("The column has a width and a height.", nameof(column));
            Require.Length(gapMm, nameof(gapMm));

            var ids = new HashSet<string>(StringComparer.Ordinal);
            int filling = -1;
            double need = 0;
            for (int i = 0; i < blocks.Count; i++)
            {
                SheetBlock block = blocks[i];
                if (!ids.Add(block.Id))
                    throw new ArgumentException("Two blocks have the id \"" + block.Id + "\".", nameof(blocks));
                if (block.Fills)
                {
                    if (filling >= 0)
                        throw new ArgumentException("Only one block takes the height left over; \"" + blocks[filling].Id + "\" and \"" + block.Id + "\" both do.", nameof(blocks));
                    filling = i;
                    need += LabelBandMm;
                }
                else
                {
                    need += block.Height;
                }
                if (i > 0) need += gapMm;
            }

            // A hair's tolerance, so blocks that fill the column to the last millimetre are not refused for a rounding.
            if (need > column.Height + 1e-9)
                throw new ArgumentException(string.Format(CultureInfo.InvariantCulture, "The blocks need {0:0.##} mm and the column has {1:0.##} mm.",
                                                          need, column.Height), nameof(blocks));
            double fill = column.Height - (need - LabelBandMm);

            var boxes = new List<(SheetBlock, Bounds)>(blocks.Count);
            double y = column.MinY;
            for (int i = 0; i < blocks.Count; i++)
            {
                double height = i == filling ? fill : blocks[i].Height;
                // The filling block ends on the column's top, whatever the sum's rounding.
                double top = i == filling && i == blocks.Count - 1 ? column.MaxY : Math.Min(y + height, column.MaxY);
                boxes.Add((blocks[i], new Bounds(column.MinX, y, column.MaxX, top)));
                y = top + gapMm;
            }
            return boxes.AsReadOnly();
        }

        /// <summary>
        /// Draws each block's frame, and its label in upper case at its top left. The look is the agreed example's.
        /// </summary>
        /// <param name="id">The layer's id.</param>
        /// <param name="boxes">The blocks and their boxes, as <see cref="Stack"/> gives them.</param>
        /// <returns>One layer, its role <see cref="SheetRoles.TableBorder"/>: for each box its frame, then its label if it has one.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="boxes"/> is null.</exception>
        /// <exception cref="ArgumentException">The id is null, empty or white space, a block is null or a box is empty.</exception>
        public static Layer Frames(string id, IReadOnlyList<(SheetBlock Block, Bounds Box)> boxes)
        {
            if (boxes == null) throw new ArgumentNullException(nameof(boxes));
            var stroke = new StrokeStyle(SheetRoles.TableBorder, LineKind.Solid, 0.5, SizeUnit.Paper);
            var primitives = new List<Primitive>();
            for (int i = 0; i < boxes.Count; i++)
            {
                (SheetBlock block, Bounds box) = boxes[i];
                if (block == null) throw new ArgumentException("Item " + i + "'s block is null.", nameof(boxes));
                if (box.IsEmpty) throw new ArgumentException("Item " + i + "'s box is empty.", nameof(boxes));
                primitives.Add(new Polyline(default(EntityRef), new[]
                {
                    new Point2(box.MinX, box.MinY), new Point2(box.MaxX, box.MinY),
                    new Point2(box.MaxX, box.MaxY), new Point2(box.MinX, box.MaxY),
                }, true, stroke));
                if (block.HasLabel)
                    primitives.Add(new Label(default(EntityRef), new Point2(box.MinX + LabelInsetMm, box.MaxY - 1),
                                             block.Label.ToUpper(CultureInfo.InvariantCulture), LabelTextMm * Label.CapHeightPerEm, SizeUnit.Paper,
                                             LabelAlignment.TopLeft, 0, SheetRoles.BlockLabel));
            }
            return new Layer(id, SheetRoles.TableBorder, primitives, 0);
        }
    }
}
