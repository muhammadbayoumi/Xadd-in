using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;
using Xunit.Sdk;

namespace mbi.Tests.Web
{
    /// <summary>
    /// The proof of the page-test runner. Each test of a <c>*.test.js</c> file is one row here, and the runner is shown to
    /// fail, with a picture, when the test it runs does. Edge opens no window, so this needs no hidden desktop.
    /// </summary>
    public class PageTests : IClassFixture<Browser>
    {
        // A test as the runner lists it, and a test as a file writes it, between single quotes or not.
        private static readonly Regex Named = new Regex(@"^test\('([^'\r\n]+)',", RegexOptions.Multiline);
        private static readonly Regex Written = new Regex(@"(?<![\w.])test\(");

        private readonly Browser _browser;

        public PageTests(Browser browser)
        {
            _browser = browser;
        }

        // xunit has to know the names before a browser runs, so they are read from the text of the files.
        private static string[] Files() => Directory.GetFiles(Browser.TestFolder, "*.test.js");

        public static IEnumerable<object[]> Pages()
        {
            foreach (string file in Files())
            {
                foreach (Match match in Named.Matches(File.ReadAllText(file)))
                    yield return new[] { Path.GetFileName(file), match.Groups[1].Value };
            }
        }

        public static IEnumerable<object[]> TestFiles() => Files().Select(file => new[] { Path.GetFileName(file) });

        public static readonly TheoryData<string, string, string> Broken = new TheoryData<string, string, string>
        {
            { "broken.js", "It fails", "Error: got 1, expected 2" },
            { "broken.js", "It fails later", "Error: Later" },
            { "broken.js", "It throws a text", "Only text" },
            { "broken.js", "It throws nothing", "undefined" },
            { "broken.js", "It fails in a listener", "Error: got 1, expected 2" },
            { "broken.js", "It awaits nothing", "Error: got 1, expected 2" },
            { "broken.js", "It throws half a sign", "Error: Half " },
            { "broken.js", "It is not there", "broken.js has no test named 'It is not there'." },
            { "broken.js", "It does not await until", "An await is missing." },
            { "broken.js", "It does not await a key", "An await is missing." },
            { "broken.js", "It does not await a text", "An await is missing." },
            { "broken.js", "It does not await a held key", "An await is missing." },
            { "broken.js", "It does not await a hold that waits", "An await is missing." },
            { "broken.js", "It awaits until too late", "An await is missing." },
            { "nothing.js", "Any", "nothing.js" },
        };

        [Theory]
        [MemberData(nameof(Pages))]
        public Task Page(string file, string name) => _browser.Run(file, name);

        [Theory]
        [MemberData(nameof(TestFiles))]
        public void Every_test_of_a_file_is_listed(string file)
        {
            string text = File.ReadAllText(Path.Combine(Browser.TestFolder, file));
            string[] names = Named.Matches(text).Cast<Match>().Select(match => match.Groups[1].Value).ToArray();

            // As many names as tests are written, so one in double quotes or away from the margin is found here too.
            Assert.Equal(names.Length, Written.Matches(text).Count);
            Assert.Equal(names.Length, names.Distinct().Count());
            Assert.All(names, name => Assert.InRange(name.Length, 1, 50)); // xunit cuts a name at 50 characters.
        }

        [Theory]
        [MemberData(nameof(Broken))]
        public async Task A_page_test_that_fails_fails_here_with_a_picture(string file, string name, string says)
        {
            string picture = Path.Combine(Browser.PictureFolder, file + " " + name + ".png");
            // The folder is not there on a fresh copy, and File.Delete refuses a path whose folder is missing.
            Directory.CreateDirectory(Browser.PictureFolder);
            File.Delete(picture);

            FailException failure = await Assert.ThrowsAsync<FailException>(() => _browser.Run(file, name));

            Assert.StartsWith(file + ", '" + name + "': ", failure.Message);
            Assert.Contains(says, failure.Message);
            Assert.EndsWith("Picture: " + picture, failure.Message);
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, File.ReadAllBytes(picture).Take(4).ToArray());
        }

        [Theory]
        [InlineData("It waits for ever", "Picture: ")]
        [InlineData("It never stops", "No picture: the page no longer answers.")]
        public async Task A_page_test_that_never_ends_is_ended_alone(string name, string picture)
        {
            FailException failure = await Assert.ThrowsAsync<FailException>(() => _browser.Run("broken.js", name, TimeSpan.FromSeconds(1)));

            Assert.StartsWith("broken.js, '" + name + "': The test did not end in 1 seconds." + Environment.NewLine + picture, failure.Message);
            await _browser.Run("broken.js", "It passes");
        }

        [Fact]
        public async Task A_test_that_waits_for_what_a_listener_broke_names_both()
        {
            FailException failure = await Assert.ThrowsAsync<FailException>(() => _browser.Run("broken.js", "It waits for its listener", TimeSpan.FromSeconds(1)));

            Assert.Contains("The test did not end in 1 seconds.", failure.Message);
            Assert.Contains("Error: got 1, expected 2", failure.Message);
        }

        [Fact]
        public async Task A_picture_that_cannot_be_written_does_not_hide_the_error()
        {
            // A folder where the picture would go, so no picture can be written.
            string picture = Path.Combine(Browser.PictureFolder, "broken.js It passes not.png");
            Directory.CreateDirectory(picture);
            try
            {
                FailException failure = await Assert.ThrowsAsync<FailException>(() => _browser.Run("broken.js", "It passes not"));

                Assert.StartsWith("broken.js, 'It passes not': ", failure.Message);
                Assert.Contains("Error: got 1, expected 3", failure.Message);
                Assert.Contains("No picture: ", failure.Message);
            }
            finally
            {
                Directory.Delete(picture);
            }
        }

        [Fact]
        public async Task A_file_that_cannot_be_read_is_told_at_once()
        {
            // Held as an editor, a build or a virus scanner holds a file: no other program may read it meanwhile.
            using (var held = new FileStream(Path.Combine(Browser.TestFolder, "broken.js"), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var watch = Stopwatch.StartNew();
                FailException failure = await Assert.ThrowsAsync<FailException>(() => _browser.Run("broken.js", "It passes"));

                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), "It took " + watch.Elapsed.TotalSeconds + " seconds.");
                Assert.Contains("Failed to fetch dynamically imported module", failure.Message);
            }
        }

        [Fact]
        public async Task A_browser_that_is_ended_leaves_nothing_behind()
        {
            var browser = new Browser();
            await browser.InitializeAsync();
            Task run = browser.Run("broken.js", "It waits for ever");
            await Task.Delay(500);
            int id = browser.Process.Id;
            string profile = browser.Profile;

            await browser.DisposeAsync();

            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => run.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal("Edge has ended.", error.Message);
            Assert.Throws<ArgumentException>(() => Process.GetProcessById(id));
            Assert.False(Directory.Exists(profile));

            // Ended again, with its folder gone, as xunit does after a Start that failed: at once, and with no second error.
            await browser.DisposeAsync().WaitAsync(TimeSpan.FromSeconds(5));
        }

        [Fact]
        public async Task A_computer_with_no_Edge_is_told_so()
        {
            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => new Browser().Start(null));

            Assert.Equal("The page tests need Microsoft Edge, and its App Paths registry entry names no program on this computer.", error.Message);
        }
    }
}
