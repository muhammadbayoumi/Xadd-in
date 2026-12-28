using System.Linq;
using mbi.gallery;
using Xunit;

namespace Gallery.Tests
{
    public class GalleryArgumentsTests
    {
        [Theory]
        [InlineData(null, null)]
        [InlineData("clay.dark", null)]
        [InlineData("clay.dark", "a.xlsx")]
        public void Web_projects_takes_a_look_and_a_workbook(string look, string file)
        {
            var parsed = GalleryArguments.Parse(new[] { "--web-projects", look, file }.Where(a => a != null).ToArray());
            Assert.Equal((GalleryCommand.WebProjects, look, file), (parsed.Command, parsed.Look, parsed.File));
            Assert.Contains("--web-projects [look] [file.xlsx]", GalleryArguments.Help);
        }

        [Fact]
        public void Web_projects_refuses_a_fourth_word() =>
            Assert.Equal(GalleryCommand.Usage, GalleryArguments.Parse(new[] { "--web-projects", "clay.dark", "a.xlsx", "extra" }).Command);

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
            Assert.Equal(0, parsed.Runs);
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
        [InlineData(null, null, "clay.dark", null)]
        [InlineData("supabase.light", null, "supabase.light", null)]
        [InlineData("clay.light", "P2", "clay.light", "P2")]
        [InlineData("pink", null, "pink", null)]
        public void Web_takes_a_look_and_a_type_or_opens_the_first_look(string look, string type, string expectedLook, string expectedType)
        {
            GalleryArguments parsed = GalleryArguments.Parse(new[] { "--web", look, type }.Where(a => a != null).ToArray());

            Assert.Equal(GalleryCommand.Web, parsed.Command);
            Assert.Equal(expectedLook, parsed.Look);
            Assert.Equal(expectedType, parsed.Type);
        }

        [Theory]
        [InlineData(null, null)]
        [InlineData("supabase.light", "supabase.light")]
        [InlineData("pink", "pink")]
        public void Web_pages_takes_a_look_or_leaves_it_to_the_window(string look, string expected)
        {
            GalleryArguments parsed = GalleryArguments.Parse(new[] { "--web-pages", look }.Where(a => a != null).ToArray());

            Assert.Equal(GalleryCommand.WebPages, parsed.Command);
            Assert.Equal(expected, parsed.Look);
            Assert.Null(parsed.Type);
            Assert.Contains("--web-pages [look]", GalleryArguments.Help);
            Assert.Null(parsed.File);
        }

        [Fact]
        public void Web_pages_accepts_a_workbook_after_the_look()
        {
            var parsed = GalleryArguments.Parse(new[] { "--web-pages", "clay.light", "piles.xlsx" });
            Assert.Equal((GalleryCommand.WebPages, "clay.light", "piles.xlsx"), (parsed.Command, parsed.Look, parsed.File));
        }

        [Theory]
        [InlineData("1", null)]
        [InlineData("5", null)]
        [InlineData("5", "piles.xlsx")]
        [InlineData("20", null)]
        public void Web_start_takes_one_to_twenty_runs_and_an_optional_workbook(string runs, string file)
        {
            var parsed = GalleryArguments.Parse(new[] { "--web-start", runs, "out", file }.Where(a => a != null).ToArray());
            Assert.Equal(GalleryCommand.WebStart, parsed.Command);
            Assert.Equal(int.Parse(runs), parsed.Runs);
            Assert.Equal("out", parsed.Folder);
            Assert.Equal(file, parsed.File);
            Assert.Contains("mbi.gallery --web-start <runs> <folder> [file.xlsx]   opens the web window that many times and writes webstart.json; run it on a hidden desktop", GalleryArguments.Help);
        }

        [Theory]
        [InlineData("--web-start", "0", "out")]
        [InlineData("--web-start", "21", "out")]
        [InlineData("--web-start", "-1", "out")]
        [InlineData("--web-start", "1.5", "out")]
        [InlineData("--web-start", "5")]
        [InlineData("--web-start", "5", " ")]
        [InlineData("--web-start", "5", "out", "a", "b")]
        [InlineData("--web-pages", "clay.dark", "piles.xlsx", "extra")]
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
        [InlineData("--web", "clay.dark", "P2", "x")]
        public void Anything_else_is_a_usage_error(params string[] args)
        {
            GalleryArguments parsed = GalleryArguments.Parse(args);

            Assert.Equal(GalleryCommand.Usage, parsed.Command);
            Assert.Null(parsed.Folder);
            Assert.Equal(0, parsed.Minutes);
            Assert.Equal(0, parsed.Runs);
            Assert.Null(parsed.Look);
            Assert.Null(parsed.Type);
        }
    }
}
