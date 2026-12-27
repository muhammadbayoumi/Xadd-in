using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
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
            Process[] parts;
            try
            {
                // A run beside this one removes old folders, and this one is in use: it stays whole, whatever its age.
                Directory.SetCreationTimeUtc(browser.Profile, DateTime.UtcNow.AddDays(-1));
                Browser.RemoveOldProfiles();
                Assert.True(File.Exists(Path.Combine(browser.Profile, "DevToolsActivePort")));
                parts = await PartsOf(browser);
            }
            finally
            {
                await browser.DisposeAsync();
            }

            // Edge itself, and one part at least that is not it.
            Assert.InRange(parts.Length, 2, 100);

            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => run.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal("Edge has ended.", error.Message);
            // On a busy computer Windows was seen to take 38 seconds for the last of them (#2049).
            Assert.All(parts, part => Assert.True(part.WaitForExit(60000)));

            // Ended again, as xunit does after a Start that failed: with no second error, and after the folder's 10 seconds at most.
            await browser.DisposeAsync().WaitAsync(TimeSpan.FromSeconds(20));
        }

        [Fact]
        public async Task A_folder_that_Windows_holds_fails_no_test()
        {
            var browser = new Browser();
            await browser.InitializeAsync();
            string held = Path.Combine(browser.Profile, "held");
            using (new FileStream(held, FileMode.Create, FileAccess.Write, FileShare.None))
                await browser.DisposeAsync();

            Assert.True(File.Exists(held));
            // Its owner's file stays and is free, so a later run finds the folder.
            File.Open(browser.Profile + Browser.OwnerName, FileMode.Open, FileAccess.Write, FileShare.None).Dispose();
        }

        [Fact]
        public void A_folder_goes_when_nobody_owns_it_any_more()
        {
            string Folder(string start) => Directory.CreateTempSubdirectory(start).FullName;
            string left = Folder(Browser.ProfileName), used = Folder(Browser.ProfileName), held = Folder(Browser.ProfileName), foreign = Folder(Browser.ProfileName);
            string[] all = { left, used, held, foreign };
            File.WriteAllText(Path.Combine(used, "part"), "");
            try
            {
                // Each is held before its owner's file is there: a run beside this one removes old folders too.
                using (new FileStream(used + Browser.OwnerName, FileMode.Create, FileAccess.Write, FileShare.None))
                using (new FileStream(Path.Combine(held, "part"), FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    File.WriteAllText(held + Browser.OwnerName, "");
                    File.WriteAllText(left + Browser.OwnerName, "");

                    Browser.RemoveOldProfiles();

                    Assert.Equal(new[] { false, true, true, true }, all.Select(Directory.Exists));
                    Assert.Equal(new[] { false, true, true, false }, all.Select(folder => File.Exists(folder + Browser.OwnerName)));
                    Assert.True(File.Exists(Path.Combine(used, "part")));
                }
            }
            finally
            {
                foreach (string folder in all)
                {
                    if (Directory.Exists(folder))
                        Directory.Delete(folder, true);
                    File.Delete(folder + Browser.OwnerName);
                }
            }
        }

        [Theory]
        [InlineData(0)]
        [InlineData(30)]
        public async Task A_run_that_the_end_of_Edge_cuts_says_so(int wait)
        {
            var browser = new Browser();
            await browser.InitializeAsync();
            Task run = browser.Run("broken.js", "It waits for ever");
            await Task.Delay(wait);

            await browser.DisposeAsync();

            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => run.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal("Edge has ended.", error.Message);
        }

        [Fact]
        public async Task A_send_that_the_end_of_Edge_cuts_says_so()
        {
            var browser = new Browser();
            await browser.InitializeAsync();
            // Long enough that Edge goes in the middle of one: the socket then cancels it. Windows can take over 20 seconds to end
            // Edge on a busy computer.
            var sent = new JsonObject { ["nothing"] = new string('x', 20000000) };
            Task<JsonObject>[] sends = Enumerable.Range(0, 5).Select(_ => browser.Command("Browser.getVersion", sent.DeepClone().AsObject(), limit: TimeSpan.FromMinutes(2))).ToArray();
            browser.Process.Kill();

            // Edge can still have answered the first ones.
            Exception[] errors = await Task.WhenAll(sends.Select(send => Record.ExceptionAsync(() => send)));
            Assert.NotNull(errors.Last());
            Assert.All(errors.Where(error => error != null), error => Assert.Equal("InvalidOperationException: Edge has ended.", error.GetType().Name + ": " + error.Message));
            await browser.DisposeAsync();
        }

        [Fact]
        public async Task A_tab_behind_another_keeps_its_share_of_the_computer()
        {
            var browser = new Browser();
            await browser.InitializeAsync();
            try
            {
                string[] sessions = new string[2];
                for (int i = 0; i < sessions.Length; i++)
                {
                    JsonObject tab = await browser.Command("Target.createTarget", new JsonObject { ["url"] = "about:blank" });
                    var attach = new JsonObject { ["targetId"] = (string)tab["targetId"], ["flatten"] = true };
                    sessions[i] = (string)(await browser.Command("Target.attachToTarget", attach))["sessionId"];
                }
                JsonObject seen = await browser.Command("Runtime.evaluate", new JsonObject { ["expression"] = "document.visibilityState" }, sessions[0]);
                Assert.Equal("hidden", (string)seen["result"]["value"]);

                // An idle part runs only when nothing else wants the processor: on a busy computer its page then stands still.
                ProcessPriorityClass[] parts = (await PartsOf(browser)).Where(part => !part.HasExited).Select(part => part.PriorityClass).ToArray();
                Assert.InRange(parts.Length, 2, 100);
                Assert.DoesNotContain(ProcessPriorityClass.Idle, parts);
            }
            finally
            {
                await browser.DisposeAsync();
            }
        }

        // Edge and its parts, as it names them itself. A part that has just gone is left out.
        private static async Task<Process[]> PartsOf(Browser browser)
        {
            var parts = new List<Process>();
            foreach (JsonNode part in (await browser.Command("SystemInfo.getProcessInfo"))["processInfo"].AsArray())
            {
                try
                {
                    Process process = Process.GetProcessById((int)part["id"]);
                    // Its handle is taken now, so what is asked later is this process and not another one with its number.
                    _ = process.Handle;
                    parts.Add(process);
                }
                catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
                {
                }
            }
            return parts.ToArray();
        }

        [Fact]
        public async Task A_computer_with_no_Edge_is_told_so()
        {
            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => new Browser().Start(null));

            Assert.Equal("The page tests need Microsoft Edge, and its App Paths registry entry names no program on this computer.", error.Message);
        }
    }
}
