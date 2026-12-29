namespace mbi.platform.drawing
{
    /// <summary>The unit a size is given in (design-shell.md 8.1).</summary>
    public enum SizeUnit
    {
        /// <summary>Device-independent pixels, 1/96 inch on screen.</summary>
        Device,

        /// <summary>Millimetres on paper; on screen, millimetres at the window's DPI.</summary>
        Paper,

        /// <summary>
        /// Metres in the drawing, so the size grows and shrinks with the zoom. It is drawn at the scale across, so it keeps
        /// its shape under a vertical exaggeration.
        /// </summary>
        World,
    }

    /// <summary>How a line is drawn; the renderer chooses the dash lengths.</summary>
    public enum LineKind
    {
        /// <summary>A continuous line.</summary>
        Solid,

        /// <summary>Dashes.</summary>
        Dashed,

        /// <summary>Dashes and dots in turn.</summary>
        DashDot,

        /// <summary>
        /// The phantom line of ISO 128-2, type 05: one long dash and two short ones in turn. A partly hidden line (the
        /// owner's stage-6 answer 3 on #149, -7834551849).
        /// </summary>
        Phantom,
    }

    /// <summary>
    /// How a line is drawn: a colour role, never a colour (design-shell.md 8.1), so the renderer resolves it through the
    /// theme on screen, a print palette on paper and an export map for DXF. <c>default(StrokeStyle)</c> names no role and
    /// is refused wherever a stroke is required.
    /// </summary>
    public readonly struct StrokeStyle
    {
        /// <summary>Creates a stroke.</summary>
        /// <param name="role">The colour role, such as "drawing.structure".</param>
        /// <param name="kind">Solid, dashed or dash-dot.</param>
        /// <param name="width">The width, over 0 and at most <see cref="Scene.MostSize"/>, in <paramref name="unit"/>.</param>
        /// <param name="flatEnds">Whether to end a solid stroke square at the last point.</param>
        /// <param name="unit">The unit of <paramref name="width"/>.</param>
        /// <exception cref="System.ArgumentException">The role is null, empty or white space.</exception>
        /// <exception cref="System.ArgumentOutOfRangeException">The width is not a finite number over 0 and at most <see cref="Scene.MostSize"/>, or an enum value is undefined.</exception>
        public StrokeStyle(string role, LineKind kind, double width, SizeUnit unit, bool flatEnds = false)
        {
            FlatEnds = flatEnds;
            Role = Require.Text(role, nameof(role));
            Kind = Require.Defined(kind, nameof(kind));
            Width = Require.Size(width, nameof(width));
            Unit = Require.Defined(unit, nameof(unit));
        }

        /// <summary>Terminate an open path exactly at its end planes.</summary>
        public bool FlatEnds { get; }

        /// <summary>The colour role.</summary>
        public string Role { get; }

        /// <summary>Solid, dashed or dash-dot.</summary>
        public LineKind Kind { get; }

        /// <summary>The width, in <see cref="Unit"/>.</summary>
        public double Width { get; }

        /// <summary>The unit of <see cref="Width"/>.</summary>
        public SizeUnit Unit { get; }

        /// <summary>Whether this is <c>default(StrokeStyle)</c>, which names no role.</summary>
        public bool IsEmpty => Role == null;
    }
}
