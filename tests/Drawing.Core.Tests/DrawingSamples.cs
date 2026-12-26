using System;
using System.Drawing;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// The places, sizes and arcs the drawing tests share, those that paint included (Platform.Tests links this file), so that
    /// both are held to the same numbers.
    /// </summary>
    public static class DrawingSamples
    {
        internal static readonly Point2 Grid = new Point2(2_700_100.125, 1_234_050.25);
        internal static readonly Size Screen = new Size(640, 480);

        /// <summary>The point <paramref name="u"/> pixels across and <paramref name="v"/> pixels up from <see cref="Grid"/> in the view.</summary>
        internal static Point2 At(ViewTransform view, double u, double v)
            => new Point2(Grid.X + u / view.Scale, Grid.Y + v / view.ScaleUp);

        /// <summary>
        /// The test's canvas: a label's box is half an em wide for each character of its longest line, and one and a
        /// quarter em tall for each of its lines.
        /// </summary>
        internal static SizeF Box(Label label, double em)
        {
            string[] lines = label.Text.Split('\n');
            return new SizeF((float)(0.5 * em * lines.Max(line => line.Length)), (float)(1.25 * em * lines.Length));
        }

        // An arc's rectangle is its two ends and the quadrant points it passes: centre (10, 20), radius 2. The scene
        // picture "arcs" draws the same cases (ScenePictureTests).
        public static TheoryData<double, double, double, double, double, double> ArcCases =>
            new TheoryData<double, double, double, double, double, double>
            {
                { 0, 90, 10, 20, 12, 22 },                // the first quadrant
                { 45, 90, 8.585786437626905, 21.414213562373096, 11.414213562373096, 22 },     // over the top
                { -45, 90, 11.414213562373096, 18.585786437626905, 12, 21.414213562373096 },   // across angle 0
                { 315, 90, 11.414213562373096, 18.585786437626905, 12, 21.414213562373096 },   // the same, started past a turn
                { 90, -90, 10, 20, 12, 22 },              // the first quadrant, clockwise
                { 10, 10, 11.879385241571818, 20.34729635533386, 11.969615506024416, 20.684040286651337 },  // no quadrant point
                { 0, 360, 8, 18, 12, 22 },                // a full turn
                { 30, -360, 8, 18, 12, 22 },              // a full turn, clockwise
                { 0, 270, 8, 18, 12, 22 },                // three quarters, its ends on two quadrant points
            };

        internal static double Radians(double degrees) => degrees * Math.PI / 180;

        internal static void AssertBounds(Bounds expected, Bounds actual, double tolerance)
        {
            Assert.False(actual.IsEmpty, "The bounds are empty.");
            Assert.True(Math.Abs(expected.MinX - actual.MinX) <= tolerance
                        && Math.Abs(expected.MinY - actual.MinY) <= tolerance
                        && Math.Abs(expected.MaxX - actual.MaxX) <= tolerance
                        && Math.Abs(expected.MaxY - actual.MaxY) <= tolerance,
                        "Expected " + expected + ", got " + actual + ".");
        }
    }
}
