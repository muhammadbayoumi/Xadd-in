using System;
using System.Collections.Generic;
using mbi.platform.drawing;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>
    /// The spiral's true helix (#1373, decision 1 of sheet 2 rev 7): s2:391-407 of
    /// docs/rebarx/pages/2026-12-21-sheet-2-content/build.py, with y turned up.
    /// </summary>
    public class HelixTests
    {
        private const double Tolerance = 1e-12;

        private static void At(double x, double y, Point2 actual)
        {
            Assert.InRange(actual.X, x - Tolerance, x + Tolerance);
            Assert.InRange(actual.Y, y - Tolerance, y + Tolerance);
        }

        [Fact]
        public void A_helix_turn_runs_its_front_half_across_and_down_half_a_pitch()
        {
            (IReadOnlyList<Point2[]> front, IReadOnlyList<Point2[]> back) = Helix.Of(0, 2, 0, 1, 1);

            Point2[] half = Assert.Single(front);
            Assert.Equal(13, half.Length);                       // 12 steps, 13 points
            At(0, 0, half[0]);
            At(1, -0.25, half[6]);                               // t = 1/2: the middle, a quarter pitch down
            At(2, -0.5, half[12]);

            Point2[] hidden = Assert.Single(back);
            Assert.Equal(13, hidden.Length);
            At(2, -0.5, hidden[0]);
            At(1, -0.75, hidden[6]);
            At(0, -1, hidden[12]);
        }

        [Fact]
        public void A_helix_has_one_front_and_one_back_half_per_turn()
        {
            (IReadOnlyList<Point2[]> front, IReadOnlyList<Point2[]> back) = Helix.Of(1, 3, 10, 2, 3, 4);

            Assert.Equal(3, front.Count);
            Assert.Equal(3, back.Count);
            for (int k = 0; k < 3; k++)
            {
                Assert.Equal(5, front[k].Length);
                At(1, 10 - 2 * k, front[k][0]);                  // each turn starts a pitch under the one before it
                At(3, 10 - 2 * k - 1, front[k][4]);
                At(3, 10 - 2 * k - 1, back[k][0]);               // the back half starts where the front half ends
                At(1, 10 - 2 * (k + 1), back[k][4]);             // and ends where the next turn starts
            }
        }

        [Theory]
        [InlineData(2, 2, 1, 1, 12, "right")]                     // no width
        [InlineData(0, 2, 0, 1, 12, "pitch")]                     // no pitch
        [InlineData(0, 2, 1, 0, 12, "turns")]                     // no turn
        [InlineData(0, 2, 1, 1, 1, "steps")]                      // a half turn in one piece
        public void A_helix_refuses_what_it_cannot_draw(double left, double right, double pitch, int turns, int steps, string name)
        {
            var e = Assert.Throws<ArgumentOutOfRangeException>(() => Helix.Of(left, right, 0, pitch, turns, steps));
            Assert.Equal(name, e.ParamName);
        }
    }
}
