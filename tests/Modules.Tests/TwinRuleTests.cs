using System;
using System.Reflection;
using mbi.platform;
using mbi.platform.drawing;
using mbi.stationx.core;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// Rules that a module's core and the platform each decide, because G7 keeps the cores off the platform
    /// (DependencyRuleTests). Each pair is tied here, where both are in reach, so that neither changes alone.
    /// </summary>
    public class TwinRuleTests
    {
        [Fact]
        public void The_drawing_takes_every_full_turn_StationX_accepts_as_a_full_turn()
        {
            FieldInfo mostTurn = typeof(HorizontalAlignment).GetField("MostTurn", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.True(mostTurn != null, "StationX's largest turn, HorizontalAlignment.MostTurn, is not found: tie its new name here.");
            double turn = (double)mostTurn.GetValue(null);
            Assert.True(turn > 2 * Math.PI, "StationX's largest turn lets a computed full circle through, or this tests nothing.");
            var stroke = new StrokeStyle("drawing.alignment", LineKind.Solid, 1, SizeUnit.Device);

            Assert.Equal(2 * Math.PI, new Arc(default(EntityRef), new Point2(0, 0), 50, 0, turn, stroke).SweepAngle);
            Assert.Equal(-2 * Math.PI, new Arc(default(EntityRef), new Point2(0, 0), 50, 0, -turn, stroke).SweepAngle);
        }
    }
}
