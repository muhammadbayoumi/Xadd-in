using System;

namespace mbi.platform.drawing
{
    /// <summary>A sheet of paper in landscape, in millimetres: the ISO 216 sizes, or any other (#1106).</summary>
    public sealed class SheetSize
    {
        /// <summary>Creates a sheet size.</summary>
        /// <param name="name">The size's name, such as "A1".</param>
        /// <param name="width">The width in millimetres: over 0 and at most <see cref="Scene.MostSize"/>.</param>
        /// <param name="height">The height in millimetres: over 0 and at most the width.</param>
        /// <exception cref="ArgumentException">The name is null, empty or white space, or the height passes the width.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The width or the height is not over 0, not finite or too large.</exception>
        public SheetSize(string name, double width, double height)
        {
            Name = Require.Text(name, nameof(name));
            Width = Require.Size(width, nameof(width));
            Height = Require.Size(height, nameof(height));
            if (Height > Width)
                throw new ArgumentException("A sheet is landscape: its height is at most its width.", nameof(height));
        }

        /// <summary>Default title column width in millimetres for this paper.</summary>
        public double DefaultTitleColumnWidth => Width >= A1.Width ? 170 : Width >= A2.Width ? 130 : 100;

        /// <summary>The title column width in millimetres, including any project override.</summary>
        public double TitleColumnWidth => _titleColumnWidth ?? DefaultTitleColumnWidth;
        private double? _titleColumnWidth;

        /// <summary>Returns paper with the same dimensions and the requested title column width in millimetres.</summary>
        public SheetSize WithTitleColumnWidth(double width)
            => width == TitleColumnWidth ? this : new SheetSize(Name, Width, Height) { _titleColumnWidth = Require.Size(width, nameof(width)) };

        /// <summary>ISO 216 A0: 1189 × 841 mm.</summary>
        public static SheetSize A0 { get; } = new SheetSize("A0", 1189, 841);

        /// <summary>ISO 216 A1: 841 × 594 mm.</summary>
        public static SheetSize A1 { get; } = new SheetSize("A1", 841, 594);

        /// <summary>ISO 216 A2: 594 × 420 mm.</summary>
        public static SheetSize A2 { get; } = new SheetSize("A2", 594, 420);

        /// <summary>ISO 216 A3: 420 × 297 mm.</summary>
        public static SheetSize A3 { get; } = new SheetSize("A3", 420, 297);

        /// <summary>ISO 216 A4: 297 × 210 mm.</summary>
        public static SheetSize A4 { get; } = new SheetSize("A4", 297, 210);

        /// <summary>The size's name, such as "A1".</summary>
        public string Name { get; }

        /// <summary>The width in millimetres, the longer side.</summary>
        public double Width { get; }

        /// <summary>The height in millimetres, at most the width.</summary>
        public double Height { get; }

        /// <summary>The sheet's rectangle, from its lower left corner, x right and y up.</summary>
        public Bounds Paper => new Bounds(0, 0, Width, Height);
    }
}
