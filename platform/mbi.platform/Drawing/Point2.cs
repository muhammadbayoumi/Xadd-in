using System;
using System.Globalization;

namespace mbi.platform.drawing
{
    /// <summary>
    /// A point of a drawing, in metres, in double precision (design-shell.md 8.1). A scene's points are relative to its
    /// <see cref="Scene.LocalOrigin"/>: a module subtracts the origin with <see cref="RelativeTo"/> while it builds the
    /// scene, so grid coordinates near 2.7 million metres never reach a float. The y axis points up, as on a drawing. Any
    /// finite coordinate makes a point; a scene takes those within <see cref="Scene.MostCoordinate"/>.
    /// </summary>
    public readonly struct Point2 : IEquatable<Point2>
    {
        /// <summary>Creates a point.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate is NaN or infinite.</exception>
        public Point2(double x, double y)
        {
            X = Require.Finite(x, nameof(x));
            Y = Require.Finite(y, nameof(y));
        }

        /// <summary>The x coordinate, in metres; it grows to the right.</summary>
        public double X { get; }

        /// <summary>The y coordinate, in metres; it grows upwards.</summary>
        public double Y { get; }

        /// <summary>This point as seen from <paramref name="origin"/>: the difference, taken in double.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A difference is not a finite number: the point and the origin are more than <see cref="double.MaxValue"/> apart.</exception>
        public Point2 RelativeTo(Point2 origin)
        {
            double x = X - origin.X, y = Y - origin.Y;
            if (double.IsInfinity(x) || double.IsInfinity(y))
                throw new ArgumentOutOfRangeException(nameof(origin), origin, "The point and the origin are at most double.MaxValue apart on each axis.");
            return new Point2(x, y);
        }

        /// <summary>Whether both coordinates are equal.</summary>
        public bool Equals(Point2 other) => X == other.X && Y == other.Y;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is Point2 other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked(X.GetHashCode() * 397 ^ Y.GetHashCode());

        /// <summary>Whether both coordinates are equal.</summary>
        public static bool operator ==(Point2 left, Point2 right) => left.Equals(right);

        /// <summary>Whether a coordinate differs.</summary>
        public static bool operator !=(Point2 left, Point2 right) => !left.Equals(right);

        /// <summary>"(x, y)", each written so that it reads back to the same double.</summary>
        public override string ToString()
            => "(" + X.ToString("R", CultureInfo.InvariantCulture) + ", " + Y.ToString("R", CultureInfo.InvariantCulture) + ")";
    }
}
