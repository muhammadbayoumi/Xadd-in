using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace EmailIntegration.Tests.Worker
{
    /// <summary>
    /// Compiles a small in-process fake worker EXE used by launcher integration tests.
    /// </summary>
    internal static class FakeWorkerHelper
    {
        public static string CompileFakeWorker(string outputDirectory, int sleepMs = 0, bool crash = false)
        {
            Directory.CreateDirectory(outputDirectory);
            string sourcePath = Path.Combine(outputDirectory, $"FakeWorker_{sleepMs}_{crash}.cs");
            string exePath = Path.Combine(outputDirectory, $"FakeWorker_{sleepMs}_{crash}.exe");

            string source = GenerateSource(sleepMs, crash);
            File.WriteAllText(sourcePath, source);

            string csc = ResolveCsc();
            var psi = new ProcessStartInfo
            {
                FileName = csc,
                Arguments = $"/target:exe /out:\"{exePath}\" \"{sourcePath}\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };

            using (var process = Process.Start(psi))
            {
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    string err = process.StandardError.ReadToEnd();
                    throw new InvalidOperationException($"Failed to compile fake worker: {err}");
                }
            }

            return exePath;
        }

        private static string GenerateSource(int sleepMs, bool crash)
        {
            var lines = new System.Collections.Generic.List<string>
            {
                "using System;",
                "using System.IO;",
                "using System.Threading;",
                "",
                "class Program",
                "{",
                "    static int Main(string[] args)",
                "    {",
                "        string statusPath = null;",
                "        for (int i = 0; i < args.Length - 1; i++)",
                "        {",
                "            if (string.Equals(args[i], \"--statuspath\", StringComparison.OrdinalIgnoreCase))",
                "                statusPath = args[++i];",
                "        }",
                ""
            };
            if (crash)
            {
                lines.Add("        throw new InvalidOperationException(\"Simulated worker crash.\");");
            }
            if (sleepMs > 0)
            {
                lines.Add($"        Thread.Sleep({sleepMs});");
            }
            lines.AddRange(new[]
            {
                "        if (!string.IsNullOrEmpty(statusPath))",
                "        {",
                "            try",
                "            {",
                "                Directory.CreateDirectory(Path.GetDirectoryName(statusPath));",
                "                File.WriteAllText(statusPath, \"{\\\"status\\\":\\\"Succeeded\\\",\\\"records\\\":42,\\\"error\\\":null}\");",
                "            }",
                "            catch { }",
                "        }",
                "        return 0;",
                "    }",
                "}",
                ""
            });
            return string.Join("\r\n", lines);
        }

        private static string ResolveCsc()
        {
            string[] candidates =
            {
                @"C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe",
                @"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
            };
            return candidates.First(File.Exists);
        }
    }
}
