using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>The checks every drawing type makes on what it is given, in one place so they cannot drift apart.</summary>
    internal static class Require
    {
        public static double Finite(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, value, "The value is a finite number.");
            return value;
        }

        public static double Positive(double value, string name)
        {
            if (!(Finite(value, name) > 0))
                throw new ArgumentOutOfRangeException(name, value, "The value is over 0.");
            return value;
        }

        public static double NotNegative(double value, string name)
        {
            if (Finite(value, name) < 0)
                throw new ArgumentOutOfRangeException(name, value, "The value is 0 or more.");
            return value;
        }

        public static string Text(string value, string name)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("The text is not null, empty or white space.", name);
            return value;
        }

        public static T Defined<T>(T value, string name) where T : struct
        {
            if (!Enum.IsDefined(typeof(T), value))
                throw new ArgumentOutOfRangeException(name, value, "The value is one of " + typeof(T).Name + "'s.");
            return value;
        }

        public static StrokeStyle Stroke(StrokeStyle stroke, string name)
        {
            if (stroke.IsEmpty)
                throw new ArgumentException("A stroke names its colour role: default(StrokeStyle) draws nothing.", name);
            return stroke;
        }

        /// <summary>A copy of the points, so a later change to the caller's list does not reach the drawing.</summary>
        public static ReadOnlyCollection<Point2> Points(IReadOnlyList<Point2> points, int fewest, string name)
        {
            if (points == null) throw new ArgumentNullException(name);
            if (points.Count < fewest)
                throw new ArgumentException("It takes at least " + fewest + " points; " + points.Count + " were given.", name);
            return new ReadOnlyCollection<Point2>(points.ToArray());
        }

        /// <summary>A copy of the items, refusing a null list and a null item.</summary>
        public static ReadOnlyCollection<T> Items<T>(IReadOnlyList<T> items, string name) where T : class
        {
            if (items == null) throw new ArgumentNullException(name);
            T[] copy = items.ToArray();
            int nullAt = Array.IndexOf(copy, null);
            if (nullAt >= 0) throw new ArgumentException("Item " + nullAt + " is null.", name);
            return new ReadOnlyCollection<T>(copy);
        }
    }
}
