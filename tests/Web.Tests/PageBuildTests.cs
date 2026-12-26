using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;

namespace mbi.Tests.Web
{
    /// <summary>
    /// The window's page and its build: the sources pass their type check, the committed page is what they build wherever it ships,
    /// and the tool that runs Node and npm says what went wrong when something does.
    /// </summary>
    public class PageBuildTests
    {
        private readonly ITestOutputHelper _output;

        public PageBuildTests(ITestOutputHelper output)
        {
            _output = output;
        }

        // Every file a folder holds, subfolders included, by its path under it, sorted.
        private static string[] Held(string folder) => Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
                                                                 .Select(file => file.Substring(folder.Length + 1).Replace(Path.DirectorySeparatorChar, '/'))
                                                                 .OrderBy(name => name, StringComparer.Ordinal).ToArray();

        private static bool SameBytes(string one, string other) => File.ReadAllBytes(one).SequenceEqual(File.ReadAllBytes(other));

        [Fact]
        public async Task The_sources_pass_the_type_check()
        {
            await PageBuild.Node("node_modules/typescript/bin/tsc");
        }

        // What is wrong with a committed page beside the one its sources build, or null.
        private static string Older(string committed, string built)
        {
            string[] names = { "index.html", "main.css", "main.js" };
            Assert.Equal(names, Held(committed));
            Assert.Equal(names, Held(built));
            string[] other = names.Where(name => !SameBytes(Path.Combine(committed, name), Path.Combine(built, name))).ToArray();
            return other.Length == 0 ? null : "platform/mbi.window.web/page is not what its sources build: " + string.Join(", ", other) +
                   ". Run 'npm run build' in platform/mbi.window.web/app and commit the page in a pull request of its own.";
        }

        // Where the committed page has to be the one its sources build: on a release's branch, and wherever it is asked for, as
        // tools/after-merge.ps1 does. GitHub names a pull request's branch in GITHUB_HEAD_REF alone, and leaves that empty in a run
        // started by hand, whose branch is GITHUB_REF_NAME.
        private static bool HasToMatch(string asked, string pulled, string run) =>
            asked == "1" || (string.IsNullOrEmpty(pulled) ? run ?? "" : pulled).StartsWith("claude/release-", StringComparison.Ordinal);

        [Fact]
        public async Task The_committed_page_is_what_its_sources_build_where_it_ships()
        {
            // The page is built in batches, so that two tasks on it do not meet in its two built files (issue 1969). Anywhere but
            // where it ships, an older one is told and is no failure.
            string older = Older(Browser.CommittedPage, await PageBuild.PageAsync());
            if (older == null)
                return;
            Assert.False(HasToMatch(Environment.GetEnvironmentVariable("MBI_PAGE_MUST_MATCH"), Environment.GetEnvironmentVariable("GITHUB_HEAD_REF"),
                                    Environment.GetEnvironmentVariable("GITHUB_REF_NAME")), older);
            _output.WriteLine("Warning, no failure: " + older);
            string summary = Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY");
            if (!string.IsNullOrEmpty(summary))
                File.AppendAllText(summary, "Warning, no failure: " + older + "\n");
        }

        [Theory]
        [InlineData("1", null, null, true)]
        [InlineData(null, "claude/release-1.0.2.0", "7/merge", true)]
        [InlineData("", "", "claude/release-1.0.2.0", true)]
        [InlineData(null, "claude/a-page-task", "8/merge", false)]
        [InlineData(null, "task/claude/release-1", "9/merge", false)]
        [InlineData("", "", "main", false)]
        [InlineData(null, null, null, false)]
        public void The_committed_page_has_to_match_on_a_release_and_where_it_is_asked(string asked, string pulled, string run, bool expected)
        {
            Assert.Equal(expected, HasToMatch(asked, pulled, run));
        }

        [Fact]
        public async Task A_committed_page_older_than_its_sources_is_named()
        {
            string built = await PageBuild.PageAsync(), copy = Directory.CreateTempSubdirectory("mbi-window-page-").FullName;
            try
            {
                foreach (string file in Directory.GetFiles(built))
                    File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
                Assert.Null(Older(copy, built));

                File.AppendAllText(Path.Combine(copy, "main.css"), " ");

                Assert.StartsWith("platform/mbi.window.web/page is not what its sources build: main.css. Run ", Older(copy, built));
            }
            finally
            {
                Directory.Delete(copy, true);
            }
        }

        [Fact]
        public async Task The_page_draws_every_icon_of_today_s_window()
        {
            string list = File.ReadAllText(Path.Combine(PageBuild.AppFolder, "..", "..", "mbi.platform", "Window", "LucideIcons.cs"));
            int start = list.IndexOf("Dictionary<string, string[]> Shapes", StringComparison.Ordinal);
            list = list.Substring(start, list.IndexOf("        };", start, StringComparison.Ordinal) - start);
            string[] names = Regex.Matches(list, @"\{ ""([^""]+)"", new").Select(match => match.Groups[1].Value).ToArray();

            JsonObject shapes = JsonNode.Parse(await PageBuild.Node("-e", "import('./icons.mjs').then(async icons => console.log(JSON.stringify(await icons.readShapes())))")).AsObject();

            Assert.NotEmpty(names);
            // The product's own mark is no icon of the window: the window sends it with the product's content.
            Assert.Equal(names.Where(name => name != "rebarx"), shapes.Select(pair => pair.Key));
            Assert.All(shapes, pair => Assert.NotEmpty(pair.Value.AsArray()));
            Assert.Equal(Regex.Matches(Regex.Replace(list, @"\{ ""rebarx"".*", ""), @"""(path|line|circle|rect|polyline) ").Count, shapes.Sum(pair => pair.Value.AsArray().Count));
            Assert.Equal(@"[{""tag"":""rect"",""fields"":{""x"":""2"",""y"":""3"",""width"":""20"",""height"":""5"",""rx"":""1""}}," +
                         @"{""tag"":""path"",""fields"":{""d"":""M4 8v11a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8""}},{""tag"":""path"",""fields"":{""d"":""M10 12h4""}}]",
                         shapes["archive"].ToJsonString());
            Assert.Equal(@"[{""tag"":""path"",""fields"":{""d"":""M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4""}},{""tag"":""polyline"",""fields"":{""points"":""17 8 12 3 7 8""}}," +
                         @"{""tag"":""line"",""fields"":{""x1"":""12"",""y1"":""3"",""x2"":""12"",""y2"":""15""}}]",
                         shapes["upload"].ToJsonString());
            Assert.Contains(@"{""tag"":""circle"",""fields"":{""cx"":""12"",""cy"":""12"",""r"":""10""}}", shapes["info"].ToJsonString());
        }

        [Fact]
        public async Task An_icon_is_drawn_and_one_that_is_not_there_is_an_empty_place()
        {
            // A small page that draws three icons, built as the page is and drawn as text. React's text renderer keeps a port open,
            // so Node is ended by hand once the text is out.
            const string page = "import { renderToStaticMarkup } from 'react-dom/server.browser'; import { Icon } from './Icon'; " +
                                "console.log(renderToStaticMarkup(<><Icon name='chevron-left'/><Icon name='toString'/><Icon name='none'/></>));";
            string printed = await PageBuild.Node("-e", "Promise.all([import('esbuild'), import('./icons.mjs')]).then(async ([{ build }, { icons }]) => { " +
                "const text = (await build({ stdin: { contents: " + JsonSerializer.Serialize(page) + ", resolveDir: 'src', loader: 'tsx' }, bundle: true, write: false, format: 'iife', " +
                "jsx: 'automatic', plugins: [icons], define: { 'process.env.NODE_ENV': '\"production\"' } })).outputFiles[0].text; " +
                "console.log(/rebarx|stationx/i.test(text)); (0, eval)(text); process.stdout.write('', () => process.exit()); })");

            string[] lines = printed.Split('\n');
            Assert.Equal("false", lines[0]);
            string[] icons = lines[1].Split("<svg", StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(3, icons.Length);
            Assert.Equal(" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\" " +
                         "aria-hidden=\"true\"><path d=\"m15 18-6-6 6-6\"></path></svg>", icons[0]);
            Assert.EndsWith("aria-hidden=\"true\"></svg>", icons[1]);
            Assert.EndsWith("aria-hidden=\"true\"></svg>", icons[2]);
        }

        [Fact]
        public void The_page_uses_six_packages_at_exact_versions()
        {
            JsonObject manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(PageBuild.AppFolder, "package.json"))).AsObject();
            var lists = new Dictionary<string, string[]>
            {
                ["dependencies"] = new[] { "react", "react-dom" },
                ["devDependencies"] = new[] { "@types/react", "@types/react-dom", "esbuild", "typescript" },
            };

            foreach (KeyValuePair<string, string[]> list in lists)
            {
                JsonObject packages = manifest[list.Key].AsObject();
                Assert.Equal(list.Value.OrderBy(name => name, StringComparer.Ordinal), packages.Select(pair => pair.Key).OrderBy(name => name, StringComparer.Ordinal));
                Assert.All(packages, pair => Assert.Matches(@"^\d+\.\d+\.\d+$", (string)pair.Value));
            }
        }

        [Fact]
        public void A_computer_with_no_Node_is_told_so()
        {
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => PageBuild.OnPath("node.exe", @"C:\none;C:\nowhere"));

            Assert.Equal("The page's tests need Node.js 22 or later, and no folder of PATH holds node.exe.", error.Message);
        }

        [Fact]
        public async Task A_script_that_fails_says_what_it_printed()
        {
            // The million is more than a pipe holds: when the streams are read only after the exit, the script never ends.
            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                PageBuild.Node("-e", "console.error('x'.repeat(1000000)); console.log('one'); console.error('two'); process.exitCode = 3"));

            Assert.StartsWith("'node.exe -e ", error.Message);
            Assert.EndsWith(" failed.\none\n" + new string('x', 1000000) + "\ntwo", error.Message);
        }

        [Fact]
        public async Task A_script_that_never_ends_is_ended()
        {
            TimeoutException error = await Assert.ThrowsAsync<TimeoutException>(() =>
                PageBuild.Run(TimeSpan.FromSeconds(1), PageBuild.OnPath("node.exe", Environment.GetEnvironmentVariable("PATH")), "-e", "setInterval(() => {}, 1000)"));

            Assert.Equal("'node.exe -e setInterval(() => {}, 1000)' did not end in 1 seconds.", error.Message);
        }

        [Fact]
        public async Task Reacts_notice_sits_beside_the_sources()
        {
            await PageBuild.Node("--version");
            string notice = File.ReadAllText(Path.Combine(PageBuild.AppFolder, "react-LICENSE.txt"));

            foreach (string name in new[] { "react", "react-dom", "scheduler" })
                Assert.Equal(notice, File.ReadAllText(Path.Combine(PageBuild.AppFolder, "node_modules", name, "LICENSE")));
        }
    }
}
