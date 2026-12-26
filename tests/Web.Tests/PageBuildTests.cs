using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Xunit;

namespace mbi.Tests.Web
{
    /// <summary>
    /// The window's page and its build: the sources pass their type check, the committed page is what they build, and the tool
    /// that runs Node and npm says what went wrong when something does.
    /// </summary>
    public class PageBuildTests
    {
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

        [Fact]
        public async Task The_committed_page_is_what_its_sources_build()
        {
            string built = Path.Combine(Path.GetTempPath(), "mbi-window-page-" + Guid.NewGuid().ToString("N"));
            // Made here: a build that fails makes no folder, and deleting one that is not there would hide the build's own words.
            Directory.CreateDirectory(built);
            try
            {
                await PageBuild.Node("build.mjs", built);

                string[] names = { "index.html", "main.css", "main.js" };
                Assert.Equal(names, Held(Browser.PageFolder));
                Assert.Equal(names, Held(built));
                foreach (string name in names)
                    Assert.True(SameBytes(Path.Combine(Browser.PageFolder, name), Path.Combine(built, name)),
                                "platform/mbi.window.web/page/" + name + " is not what the sources build. Run 'npm run build' in " +
                                "platform/mbi.window.web/app and commit the page.");
            }
            finally
            {
                Directory.Delete(built, true);
            }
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
