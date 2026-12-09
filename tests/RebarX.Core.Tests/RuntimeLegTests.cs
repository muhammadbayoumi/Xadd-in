using System;
using System.Globalization;
using System.Runtime.InteropServices;
using Xunit;
using Xunit.Abstractions;

namespace RebarX.Core.Tests
{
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
            _output.WriteLine("CI-SUMMARY: RebarX " + RuntimeInformation.FrameworkDescription + ", " + bits + "-bit, "
                              + RuntimeInformation.ProcessArchitecture);

            string wanted = Environment.GetEnvironmentVariable("CI_TEST_PROCESS_BITS");
            if (!string.IsNullOrEmpty(wanted))
                Assert.Equal(int.Parse(wanted, CultureInfo.InvariantCulture), bits);
        }
    }
}
