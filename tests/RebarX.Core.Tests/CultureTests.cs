using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>Numbers in issues and marks are invariant (STATIONX-DESIGN.md 4.4.1, rule 2), whatever the thread's culture.</summary>
    public class CultureTests
    {
        [Theory]
        [InlineData("en-US")]
        [InlineData("de-DE")]
        [InlineData("ar-EG")]
        public void Issue_data_and_marks_are_written_in_the_invariant_culture(string culture)
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);
                var input = new Input { Preferences = Input.With(minimum: 150.5) };
                input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 20, 20);

                PileSchedule schedule = input.Build();

                Issue spacing = Expect.Single(schedule, PileRules.ClearSpacing);
                foreach (string key in new[] { "from", "to", "count", "clear", "minimum" })
                {
                    string text = spacing.Data[key];
                    Assert.True(text.All(ch => (ch >= '0' && ch <= '9') || ch == '.' || ch == '-' || ch == 'E' || ch == '+'),
                        key + " is not invariant: " + text);
                }
                // Every digit is kept, so the value reads back exactly.
                double clear = 810 * Math.Sin(Math.PI / 20) - 20;
                Assert.Equal(clear, double.Parse(spacing.Data["clear"], CultureInfo.InvariantCulture));
                Assert.Equal("150.5", spacing.Data["minimum"]);
                Assert.Equal("P1-01", Expect.Type(schedule, "P1").Bars[0].Mark);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }
    }
}
