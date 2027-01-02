using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using Xunit;

namespace Core.Tests
{
    public class ReleaseRootTests
    {
        private const string Version = "1.0.1.91";
        private const string Name = "mbiXaddin.vsto";
        private const string Nested = "Application Files/mbiXaddin_1_0_1_91/" + Name;

        [Fact]
        public void Packaging_checks_each_root_and_the_finished_zip_before_hashing()
        {
            var workflow = File.ReadAllText(Path.Combine(RepoRoot(), ".github", "workflows", "release.yml"));
            int position = 0;
            foreach (string line in new[] {
                "./tools/verify-release-root.ps1 -Directory $publishDir",
                "Copy-Item \"$publishDir\\*\" -Destination $stage",
                "./tools/verify-release-root.ps1 -Directory $stage",
                "Compress-Archive -Path $stage -DestinationPath $zip",
                "./tools/verify-release-root.ps1 -Package $zip -Version $v",
                "Get-FileHash $zip"
            })
            {
                position = workflow.IndexOf(line, position, StringComparison.Ordinal);
                Assert.True(position >= 0, line);
            }
        }

        [Theory]
        [InlineData("good", true)]
        [InlineData("nested only", false)]
        [InlineData("wrong name", false)]
        [InlineData("empty", false)]
        [InlineData("duplicate", false)]
        public async Task Checks_the_root_even_when_a_nested_manifest_exists(string shape, bool valid)
        {
            string dir = Directory.CreateTempSubdirectory().FullName;
            try
            {
                string file = shape == "wrong name" ? "other.vsto" : Name;
                string content = shape == "empty" ? "" : "sample";
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(dir, Nested)));
                File.WriteAllText(Path.Combine(dir, Nested), "copy");
                if (shape != "nested only") File.WriteAllText(Path.Combine(dir, file), content);
                if (shape == "duplicate") File.WriteAllText(Path.Combine(dir, "second.vsto"), content);
                await Verify(valid, "-Directory", dir);
                string package = Path.Combine(dir, "release.zip");
                using (var zip = ZipFile.Open(package, ZipArchiveMode.Create))
                {
                    void Add(string path, string text)
                    {
                        using var writer = new StreamWriter(zip.CreateEntry(Version + "/" + path).Open());
                        writer.Write(text);
                    }
                    Add(Nested, "copy");
                    if (shape != "nested only") Add(file, content);
                    if (shape == "duplicate") Add(file, content);
                }
                await Verify(valid, "-Package", package, "-Version", Version);
            }
            finally { Directory.Delete(dir, true); }
        }

        private static async Task Verify(bool valid, params string[] args)
        {
            var start = new ProcessStartInfo("powershell.exe")
            {
                RedirectStandardOutput = true, RedirectStandardError = true,
                CreateNoWindow = true, UseShellExecute = false
            };
            foreach (string option in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
                "-File", Path.Combine(RepoRoot(), "tools", "verify-release-root.ps1") })
                start.ArgumentList.Add(option);
            foreach (var arg in args) start.ArgumentList.Add(arg);
            using var process = Process.Start(start);
            var errors = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(60));
            string log = await errors + await output;
            Assert.True((process.ExitCode == 0) == valid, log);
            if (!valid) Assert.True(log.Contains("Expected one") || log.Contains("Unexpected deployment"), log);
        }

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx"))) dir = dir.Parent;
            return dir?.FullName ?? throw new DirectoryNotFoundException();
        }
    }
}
