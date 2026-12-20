using System;

namespace mbi.platform.drawing
{
    /// <summary>One cell of a row of a table on paper: its width, its text and where the text sits (#1106).</summary>
    public sealed class SheetCell
    {
        /// <summary>Creates a cell.</summary>
        /// <param name="width">The width in millimetres: over 0 and at most <see cref="Scene.MostSize"/>.</param>
        /// <param name="text">The text, kept as given; null, empty or white space means the cell has no text.</param>
        /// <param name="alignment">Where the text sits on the row's middle line: <see cref="LabelAlignment.MiddleLeft"/>, <see cref="LabelAlignment.Centre"/> or <see cref="LabelAlignment.MiddleRight"/>.</param>
        /// <exception cref="ArgumentOutOfRangeException">The width is not over 0, not finite or too large, or the alignment is not one of the three a cell takes.</exception>
        public SheetCell(double width, string text, LabelAlignment alignment)
        {
            Width = Require.Size(width, nameof(width));
            Text = text;
            Require.Defined(alignment, nameof(alignment));
            if (alignment != LabelAlignment.MiddleLeft && alignment != LabelAlignment.Centre && alignment != LabelAlignment.MiddleRight)
                throw new ArgumentOutOfRangeException(nameof(alignment), alignment,
                                                      "A cell's text sits on its row's middle line: MiddleLeft, Centre or MiddleRight.");
            Alignment = alignment;
        }

        /// <summary>The width in millimetres.</summary>
        public double Width { get; }

        /// <summary>The text as given; it may be null, empty or white space.</summary>
        public string Text { get; }

        /// <summary>Where the text sits on the row's middle line.</summary>
        public LabelAlignment Alignment { get; }

        /// <summary>Whether the cell has text: <see cref="Text"/> is not null, empty or white space.</summary>
        public bool HasText => !string.IsNullOrWhiteSpace(Text);
    }
}
