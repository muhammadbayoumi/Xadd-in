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

        [Theory]
        [InlineData("--capture")]
        [InlineData("--capture", "")]
        [InlineData("--capture", "a", "b")]
        [InlineData("--check")]
        [InlineData("capture", "a")]
        public void Anything_else_is_a_usage_error(params string[] args)
        {
            GalleryArguments parsed = GalleryArguments.Parse(args);

            Assert.Equal(GalleryCommand.Usage, parsed.Command);
            Assert.Null(parsed.Folder);
        }
    }
}
