using mbi.gallery;
using Xunit;

namespace Gallery.Tests
{
    public class GalleryArgumentsTests
    {
        [Fact]
        public void No_argument_opens_the_picker()
        {
            GalleryArguments parsed = GalleryArguments.Parse(new string[0]);

            Assert.Equal(GalleryCommand.Picker, parsed.Command);
            Assert.Null(parsed.Folder);
        }

        [Fact]
        public void Capture_takes_the_folder_that_follows_it()
        {
            GalleryArguments parsed = GalleryArguments.Parse(new[] { "--capture", @"C:\captures\run 1" });

            Assert.Equal(GalleryCommand.Capture, parsed.Command);
            Assert.Equal(@"C:\captures\run 1", parsed.Folder);
        }

        [Fact]
        public void Budget_takes_its_minutes_and_the_folder_that_follow_it()
        {
            GalleryArguments parsed = GalleryArguments.Parse(new[] { "--budget", "60", @"C:\budget\run 1" });

            Assert.Equal(GalleryCommand.Budget, parsed.Command);
            Assert.Equal(60, parsed.Minutes);
            Assert.Equal(@"C:\budget\run 1", parsed.Folder);
        }

        [Theory]
        [InlineData("--budget", "1", "f", 1)]
        [InlineData("--budget", "600", "f", 600)]
        public void Budget_takes_one_to_600_minutes(string command, string minutes, string folder, int expected)
        {
            Assert.Equal(expected, GalleryArguments.Parse(new[] { command, minutes, folder }).Minutes);
        }

        [Theory]
        [InlineData("--capture")]
        [InlineData("--capture", "")]
        [InlineData("--capture", "a", "b")]
        [InlineData("--check")]
        [InlineData("capture", "a")]
        [InlineData("--budget", "60")]
        [InlineData("--budget", "0", "f")]
        [InlineData("--budget", "601", "f")]
        [InlineData("--budget", "-5", "f")]
        [InlineData("--budget", "1.5", "f")]
        [InlineData("--budget", "60", " ")]
        [InlineData("--budget", "f", "60")]
        public void Anything_else_is_a_usage_error(params string[] args)
        {
            GalleryArguments parsed = GalleryArguments.Parse(args);

            Assert.Equal(GalleryCommand.Usage, parsed.Command);
            Assert.Null(parsed.Folder);
            Assert.Equal(0, parsed.Minutes);
        }
    }
}
