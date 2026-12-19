using System;
using System.IO;
using mbi.gallery;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// What a script that runs the gallery reads: an exit code, and a reason on standard error. Nothing on this
    /// path may open a window, which would hold the script; the STA bound fails the test if one does.
    /// </summary>
    public class CommandLineTests
    {
        private static readonly TimeSpan NoWindow = TimeSpan.FromSeconds(10);

        [Theory]
        [InlineData("--capture")]
        [InlineData("--check")]
        [InlineData("--capture", "a", "b")]
        [InlineData("--budget", "0", "a")]
        public void A_usage_error_writes_the_usage_to_standard_error_and_exits_2(params string[] args)
        {
            var error = new StringWriter();
            int code = -1;

            Sta.Run(() => code = Program.RunCommand(GalleryArguments.Parse(args), ScenarioCatalog.All, error), NoWindow);

            Assert.Equal(2, code);
            Assert.Contains(GalleryArguments.Help, error.ToString());
        }

        [Fact]
        public void A_capture_that_cannot_start_exits_1_with_its_reason_on_standard_error()
        {
            string file = Path.GetTempFileName();
            try
            {
                // A folder under a file cannot be created: the run fails before any window opens.
                string folder = Path.Combine(file, "pictures");
                Assert.Throws<IOException>(() => CaptureRun.Run(ScenarioCatalog.All, folder));

                var error = new StringWriter();
                int code = -1;
                Sta.Run(() => code = Program.RunCommand(GalleryArguments.Parse(new[] { "--capture", folder }), ScenarioCatalog.All, error), NoWindow);

                Assert.Equal(1, code);
                Assert.Contains(nameof(IOException), error.ToString());
            }
            finally
            {
                File.Delete(file);
            }
        }

        [Fact]
        public void A_budget_that_cannot_start_exits_1_with_its_reason_on_standard_error_before_any_window()
        {
            string file = Path.GetTempFileName();
            try
            {
                var error = new StringWriter();
                int code = -1;
                Sta.Run(() => code = Program.RunCommand(GalleryArguments.Parse(new[] { "--budget", "1", Path.Combine(file, "budget") }), ScenarioCatalog.All, error), NoWindow);

                Assert.Equal(1, code);
                Assert.Contains(nameof(IOException), error.ToString());
            }
            finally
            {
                File.Delete(file);
            }
        }
    }
}
