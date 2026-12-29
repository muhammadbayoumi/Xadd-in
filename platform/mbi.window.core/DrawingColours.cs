using System;

namespace mbi.window.core
{
    /// <summary>
    /// A colour the user can give to a part of the drawing on the screen (#2920). Each has one value for light and one for
    /// dark, which the platform's <c>DrawingPalettes</c> holds.
    /// </summary>
    public enum DrawingColour
    {
        /// <summary>The part's own grey, as at install.</summary>
        Standard,

        /// <summary>A dark yellow.</summary>
        Ochre,

        /// <summary>A blue green.</summary>
        Teal,

        /// <summary>A purple red.</summary>
        Magenta
    }

    /// <summary>
    /// The user's colours for the steel of a drawing on the screen (#2920): its main bars, its spiral and its rings, which are
    /// the drawing's roles <c>drawing.bar</c>, <c>drawing.spiral</c> and <c>drawing.ring</c>. A PDF and a CAD file never take
    /// them. Each <c>With...</c> method returns a copy with one value changed.
    /// </summary>
    public sealed class DrawingColours : IEquatable<DrawingColours>
    {
        /// <summary>Makes the colours of the three parts.</summary>
        /// <exception cref="ArgumentOutOfRangeException">One is not a <see cref="DrawingColour"/>.</exception>
        public DrawingColours(DrawingColour bars, DrawingColour spiral, DrawingColour rings)
        {
            Bars = Known(bars, nameof(bars));
            Spiral = Known(spiral, nameof(spiral));
            Rings = Known(rings, nameof(rings));
        }

        /// <summary>Every part in its own grey, as at install.</summary>
        public static DrawingColours Standard { get; } =
            new DrawingColours(DrawingColour.Standard, DrawingColour.Standard, DrawingColour.Standard);

        /// <summary>The main bars' colour, whatever their size.</summary>
        public DrawingColour Bars { get; }

        /// <summary>The spiral's colour.</summary>
        public DrawingColour Spiral { get; }

        /// <summary>The rings' colour.</summary>
        public DrawingColour Rings { get; }

        /// <summary>The same with another colour for the main bars.</summary>
        public DrawingColours WithBars(DrawingColour value) => new DrawingColours(value, Spiral, Rings);

        /// <summary>The same with another colour for the spiral.</summary>
        public DrawingColours WithSpiral(DrawingColour value) => new DrawingColours(Bars, value, Rings);

        /// <summary>The same with another colour for the rings.</summary>
        public DrawingColours WithRings(DrawingColour value) => new DrawingColours(Bars, Spiral, value);

        /// <summary>Whether the other colours are the same three.</summary>
        public bool Equals(DrawingColours other) =>
            !ReferenceEquals(other, null) && Bars == other.Bars && Spiral == other.Spiral && Rings == other.Rings;

        /// <summary>Whether the object is the same three colours.</summary>
        public override bool Equals(object obj) => Equals(obj as DrawingColours);

        /// <summary>A hash from the three.</summary>
        public override int GetHashCode() => ((int)Bars * 31 + (int)Spiral) * 31 + (int)Rings;

        private static DrawingColour Known(DrawingColour value, string name) => Enum.IsDefined(typeof(DrawingColour), value)
            ? value
            : throw new ArgumentOutOfRangeException(name, value, "A part's colour is Standard, Ochre, Teal or Magenta.");
    }
}
