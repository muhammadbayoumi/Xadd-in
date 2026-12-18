using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>
    /// The checks every drawing type makes on what it is given, in one place so they cannot drift apart. The ranges are
    /// <see cref="Scene"/>'s; within them every number the drawing code derives from a scene stays finite.
    /// </summary>
    internal static class Require
    {
        // The view draws y as many times x as its scene, so what is drawn and what is picked never part (the #789 review).
        public static void SameExaggeration(Scene scene, ViewTransform view, string name)
        {
            if (view.VerticalExaggeration != scene.VerticalExaggeration)
                throw new ArgumentException("The view draws y " + view.VerticalExaggeration + " times x, and the scene "
                                            + scene.VerticalExaggeration + " times.", name);
        }

        public static double Finite(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, value, "The value is a finite number.");
            return value;
        }

        /// <summary>An angle in radians, finite and within <see cref="Scene.MostAngle"/> either way.</summary>
        public static double Angle(double value, string name)
        {
            if (Math.Abs(Finite(value, name)) > Scene.MostAngle)
                throw new ArgumentOutOfRangeException(name, value, "The angle is within " + Scene.MostAngle + " radians either way.");
            return value;
        }

        /// <summary>A point of a scene: each coordinate within <see cref="Scene.MostCoordinate"/> either way.</summary>
        public static Point2 Point(Point2 point, string name)
        {
            if (!Scene.Takes(point))
                throw new ArgumentOutOfRangeException(name, point, "Each coordinate is within " + Scene.MostCoordinate + " m either way.");
            return point;
        }

        /// <summary>A size: over 0 and at most <see cref="Scene.MostSize"/> in its unit.</summary>
        public static double Size(double value, string name)
        {
            if (Positive(value, name) > Scene.MostSize)
                throw new ArgumentOutOfRangeException(name, value, "The value is at most " + Scene.MostSize + ".");
            return value;
        }

        /// <summary>A length that may be 0, such as a margin: 0 or more and at most <see cref="Scene.MostSize"/> in its unit.</summary>
        public static double Length(double value, string name)
        {
            if (NotNegative(value, name) > Scene.MostSize)
                throw new ArgumentOutOfRangeException(name, value, "The value is at most " + Scene.MostSize + ".");
            return value;
        }

        /// <summary>A margin in device pixels: 0 or more and at most <see cref="ViewTransform.MostMargin"/>.</summary>
        public static double Margin(double value, string name)
        {
            if (NotNegative(value, name) > ViewTransform.MostMargin)
                throw new ArgumentOutOfRangeException(name, value, "The margin is at most " + ViewTransform.MostMargin + " pixels.");
            return value;
        }

        /// <summary>A vertical exaggeration: within <see cref="Scene.MostExaggeration"/> of 1 either way.</summary>
        public static double Exaggeration(double value, string name)
        {
            if (!Scene.TakesExaggeration(value))
                throw new ArgumentOutOfRangeException(name, value, "The exaggeration is from " + 1 / Scene.MostExaggeration + " to " + Scene.MostExaggeration + ".");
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

        /// <summary>A copy of the points, each a point of a scene, so a later change to the caller's list does not reach the drawing.</summary>
        public static ReadOnlyCollection<Point2> Points(IReadOnlyList<Point2> points, int fewest, string name)
        {
            if (points == null) throw new ArgumentNullException(name);
            if (points.Count < fewest)
                throw new ArgumentException("It takes at least " + fewest + " points; " + points.Count + " were given.", name);
            Point2[] copy = points.ToArray();
            foreach (Point2 point in copy) Point(point, name);
            return new ReadOnlyCollection<Point2>(copy);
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
