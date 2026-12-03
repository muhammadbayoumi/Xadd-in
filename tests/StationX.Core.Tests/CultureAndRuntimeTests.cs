using System;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using mbi.stationx.core;
using Xunit;
using Xunit.Abstractions;
using static StationX.Core.Tests.Support.Make;

namespace StationX.Core.Tests
{
    /// <summary>Numbers in issues are invariant (design 4.4.1, rule 2), whatever the thread's culture.</summary>
    public class CultureTests
    {
        [Theory]
        [InlineData("en-US")]
        [InlineData("de-DE")]
        [InlineData("ar-EG")]
        public void Issue_data_is_written_in_the_invariant_culture(string culture)
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);

                var built = BuildProfile(Pvi(1000.5, 100.25), Pvi(1194.982, 108.102), Pvi(1500.75, 102.5));

                Issue anglePoint = Assert.Single(built.Issues);
                foreach (string text in anglePoint.Data.Values)
                {
                    Assert.DoesNotContain(",", text);
                    Assert.DoesNotContain("٫", text);
                    Assert.True(text.All(ch => (ch >= '0' && ch <= '9') || ch == '.' || ch == '-' || ch == 'E' || ch == '+'),
                        "not invariant: " + text);
                }
                // Every digit is kept, so each value reads back exactly.
                Assert.Equal(1194.982, double.Parse(anglePoint.Data["station"], CultureInfo.InvariantCulture));
                double grade1 = (108.102 - 100.25) / (1194.982 - 1000.5);
                double grade2 = (102.5 - 108.102) / (1500.75 - 1194.982);
                Assert.Equal(grade2 - grade1,
                             double.Parse(anglePoint.Data["gradeChange"], CultureInfo.InvariantCulture));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }
    }

    /// <summary>
    /// Which runtime and bitness ran these tests. CI's x86 leg sets CI_TEST_PROCESS_BITS=32, and a leg that silently
    /// ran 64-bit would fail here instead of passing as a second x64 run.
    /// </summary>
    public class RuntimeLegTests
    {
        private readonly ITestOutputHelper _output;

        public RuntimeLegTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public void The_process_has_the_bitness_the_leg_asked_for()
        {
            int bits = IntPtr.Size * 8;
            _output.WriteLine("CI-SUMMARY: " + RuntimeInformation.FrameworkDescription + ", " + bits + "-bit, "
                              + RuntimeInformation.ProcessArchitecture);

            string wanted = Environment.GetEnvironmentVariable("CI_TEST_PROCESS_BITS");
            if (!string.IsNullOrEmpty(wanted))
                Assert.Equal(int.Parse(wanted, CultureInfo.InvariantCulture), bits);
        }
    }
}
