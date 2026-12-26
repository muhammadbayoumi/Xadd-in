using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
#if NETCOREAPP
using System.Diagnostics;
using System.Text.Json;
#endif
using Xunit;

namespace Window.Web.Tests
{
    public class ProjectRuleTests
    {
        internal static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;
            Assert.True(dir != null, "Could not find the repository root from " + AppContext.BaseDirectory);
            return dir.FullName;
        }

        [Fact]
        public void The_solution_lists_the_project_and_its_tests()
        {
            var solution = XDocument.Load(Path.Combine(RepoRoot(), "mbiXaddin.slnx"));
            var projects = solution.Descendants("Project").Select(p => (string)p.Attribute("Path")).ToList();
            Assert.Contains("platform/mbi.window.web/mbi.window.web.csproj", projects);
            Assert.Contains("tests/Window.Web.Tests/Window.Web.Tests.csproj", projects);
        }

#if NETCOREAPP
        [Fact]
        public void The_project_embeds_the_page_and_takes_nothing_from_its_sources()
        {
            DirectoryInfo folder = Directory.CreateTempSubdirectory("window-web-");
            try
            {
                const string project = "mbi.window.web.csproj";
                string copy = Path.Combine(folder.FullName, project);
                File.Copy(Path.Combine(RepoRoot(), "platform", "mbi.window.web", project), copy);
                foreach (string file in new[] { "page/index.html", "page/deep/main.ar.js", "app/src/main.tsx",
                                                "app/node_modules/a/a.cs", "app/node_modules/a/a.resx" })
                {
                    string path = Path.Combine(folder.FullName, file);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, "");
                }

                JsonElement items = Evaluate(copy);
                var files = items.GetProperty("EmbeddedResource").EnumerateArray().ToList();
                Assert.Equal(new[] { "page/deep/main.ar.js", "page/index.html" },
                    files.Select(f => f.GetProperty("LogicalName").GetString()).OrderBy(n => n, StringComparer.Ordinal));
                Assert.All(files, f => Assert.Equal("false", f.GetProperty("WithCulture").GetString()));
                foreach (string kind in new[] { "Compile", "Content", "None" })
                    Assert.Empty(items.GetProperty(kind).EnumerateArray());
            }
            finally
            {
                folder.Delete(true);
            }
        }

        private static JsonElement Evaluate(string project)
        {
            var start = new ProcessStartInfo("dotnet")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                ArgumentList = { "msbuild", project, "-nologo", "-p:TargetFramework=net8.0",
                                 "-getItem:EmbeddedResource,Compile,Content,None" }
            };
            using var process = Process.Start(start);
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(120000))
            {
                process.Kill(true);
                throw new TimeoutException("dotnet msbuild did not finish evaluating the web window project.");
            }
            Assert.True(process.ExitCode == 0, error.Result + output.Result);
            using var json = JsonDocument.Parse(output.Result);
            return json.RootElement.GetProperty("Items").Clone();
        }
#endif
    }
}
