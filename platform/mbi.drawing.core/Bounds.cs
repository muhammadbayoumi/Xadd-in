using System;
using System.Collections.Generic;
using System.Globalization;

namespace mbi.platform.drawing
{
    /// <summary>
    /// An axis-aligned rectangle in a scene's coordinates, edges included. <c>default(Bounds)</c> is <see cref="Empty"/>:
    /// it holds no point, meets nothing, and is the identity of <see cref="Union(Bounds)"/>.
    /// </summary>
    public readonly struct Bounds : IEquatable<Bounds>
    {
        private readonly bool _notEmpty;
        private readonly double _minX, _minY, _maxX, _maxY;

        /// <summary>Creates a rectangle from its edges.</summary>
        /// <exception cref="ArgumentOutOfRangeException">An edge is NaN or infinite, or a minimum is above its maximum.</exception>
        public Bounds(double minX, double minY, double maxX, double maxY)
        {
            _minX = Require.Finite(minX, nameof(minX));
            _minY = Require.Finite(minY, nameof(minY));
            _maxX = Require.Finite(maxX, nameof(maxX));
            _maxY = Require.Finite(maxY, nameof(maxY));
            if (minX > maxX) throw new ArgumentOutOfRangeException(nameof(maxX), maxX, "The right edge is at or after the left.");
            if (minY > maxY) throw new ArgumentOutOfRangeException(nameof(maxY), maxY, "The top edge is at or above the bottom.");
            _notEmpty = true;
        }

        /// <summary>The rectangle that holds no point.</summary>
        public static Bounds Empty => default(Bounds);

        /// <summary>Whether the rectangle holds no point.</summary>
        public bool IsEmpty => !_notEmpty;

        /// <summary>The left edge.</summary>
        /// <exception cref="InvalidOperationException">The rectangle is empty.</exception>
        public double MinX => NotEmpty()._minX;

        /// <summary>The bottom edge.</summary>
        /// <exception cref="InvalidOperationException">The rectangle is empty.</exception>
        public double MinY => NotEmpty()._minY;

        /// <summary>The right edge.</summary>
        /// <exception cref="InvalidOperationException">The rectangle is empty.</exception>
        public double MaxX => NotEmpty()._maxX;

        /// <summary>The top edge.</summary>
        /// <exception cref="InvalidOperationException">The rectangle is empty.</exception>
        public double MaxY => NotEmpty()._maxY;

        /// <summary>The width; 0 for a single point. Infinite only when the edges are more than <see cref="double.MaxValue"/> apart.</summary>
        /// <exception cref="InvalidOperationException">The rectangle is empty.</exception>
        public double Width => MaxX - MinX;

        /// <summary>The height; 0 for a single point. Infinite only when the edges are more than <see cref="double.MaxValue"/> apart.</summary>
        /// <exception cref="InvalidOperationException">The rectangle is empty.</exception>
        public double Height => MaxY - MinY;

        /// <summary>The centre, computed so that it is finite for any edges.</summary>
        /// <exception cref="InvalidOperationException">The rectangle is empty.</exception>
        public Point2 Centre => new Point2(MinX / 2 + MaxX / 2, MinY / 2 + MaxY / 2);

        /// <summary>The rectangle of one point.</summary>
        public static Bounds Of(Point2 point) => new Bounds(point.X, point.Y, point.X, point.Y);

        /// <summary>The smallest rectangle holding every point; empty when there is none.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="points"/> is null.</exception>
        public static Bounds Of(IEnumerable<Point2> points)
        {
            if (points == null) throw new ArgumentNullException(nameof(points));
            Bounds result = Empty;
            foreach (Point2 point in points)
                result = result.Union(Of(point));
            return result;
        }

        /// <summary>The smallest rectangle holding both.</summary>
        public Bounds Union(Bounds other)
        {
            if (IsEmpty) return other;
            if (other.IsEmpty) return this;
            return new Bounds(Math.Min(_minX, other._minX), Math.Min(_minY, other._minY),
                              Math.Max(_maxX, other._maxX), Math.Max(_maxY, other._maxY));
        }

        /// <summary>The rectangle grown by <paramref name="dx"/> left and right and <paramref name="dy"/> down and up.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A growth is negative, NaN or infinite.</exception>
        public Bounds Inflate(double dx, double dy)
        {
            Require.NotNegative(dx, nameof(dx));
            Require.NotNegative(dy, nameof(dy));
            return IsEmpty ? this : new Bounds(_minX - dx, _minY - dy, _maxX + dx, _maxY + dy);
        }

        /// <summary>Whether the two share a point, an edge or a corner counting as shared.</summary>
        public bool Intersects(Bounds other)
            => !IsEmpty && !other.IsEmpty
               && _minX <= other._maxX && other._minX <= _maxX && _minY <= other._maxY && other._minY <= _maxY;

        /// <summary>Whether the point is inside or on an edge.</summary>
        public bool Contains(Point2 point)
            => !IsEmpty && _minX <= point.X && point.X <= _maxX && _minY <= point.Y && point.Y <= _maxY;

        /// <summary>Whether every point of <paramref name="other"/> is inside or on an edge; false for an empty one.</summary>
        public bool Contains(Bounds other)
            => !IsEmpty && !other.IsEmpty
               && _minX <= other._minX && other._maxX <= _maxX && _minY <= other._minY && other._maxY <= _maxY;

        /// <summary>Whether both are empty, or both have the same edges.</summary>
        public bool Equals(Bounds other)
            => IsEmpty ? other.IsEmpty
                       : !other.IsEmpty && _minX == other._minX && _minY == other._minY && _maxX == other._maxX && _maxY == other._maxY;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is Bounds other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode()
            => IsEmpty ? 0 : unchecked(((_minX.GetHashCode() * 397 ^ _minY.GetHashCode()) * 397 ^ _maxX.GetHashCode()) * 397 ^ _maxY.GetHashCode());

        /// <summary>Whether both are empty, or both have the same edges.</summary>
        public static bool operator ==(Bounds left, Bounds right) => left.Equals(right);

        /// <summary>Whether one is empty and the other is not, or an edge differs.</summary>
        public static bool operator !=(Bounds left, Bounds right) => !left.Equals(right);

        /// <summary>"[minX, minY .. maxX, maxY]", or "[empty]".</summary>
        public override string ToString()
            => IsEmpty ? "[empty]" : string.Format(CultureInfo.InvariantCulture, "[{0:R}, {1:R} .. {2:R}, {3:R}]", _minX, _minY, _maxX, _maxY);

        private Bounds NotEmpty()
        {
            if (IsEmpty) throw new InvalidOperationException("An empty rectangle has no edges.");
            return this;
        }
    }
}
