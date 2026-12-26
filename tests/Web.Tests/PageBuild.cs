using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace mbi.Tests.Web
{
    /// <summary>
    /// Runs Node and npm in the folder of the window's page's sources, for the tests of its build. The packages are installed
    /// once for a test run, and only when the lock file is not the one they were installed from.
    /// </summary>
    internal static class PageBuild
    {
        /// <summary>How long Node, npm and the installing of the packages get before they are ended.</summary>
        private static readonly TimeSpan Limit = TimeSpan.FromMinutes(5);

        /// <summary>The folder of the page's sources and of its settings, in the repository.</summary>
        public static readonly string AppFolder = Path.Combine(Repository(), "platform", "mbi.window.web", "app");

        /// <summary>The folder the page is built into for the tests, beside the tests' own program.</summary>
        public static readonly string BuiltPage = Path.Combine(AppContext.BaseDirectory, "page");

        private static readonly Lazy<Task> installed = new Lazy<Task>(InstallAsync);
        private static readonly Lazy<Task> built = new Lazy<Task>(BuildAsync);

        /// <summary>Builds the page from its sources, once for a test run, and gives its folder, <see cref="BuiltPage"/>.</summary>
        public static async Task<string> PageAsync()
        {
            await built.Value;
            return BuiltPage;
        }

        /// <summary>
        /// Runs node.exe in <see cref="AppFolder"/> with <paramref name="arguments"/>, once the packages are installed, and
        /// gives what it printed: its output, then its errors.
        /// </summary>
        public static async Task<string> Node(params string[] arguments)
        {
            await installed.Value;
            return await Run(Limit, OnPath("node.exe", Environment.GetEnvironmentVariable("PATH")), arguments);
        }

        /// <summary>
        /// The full name of <paramref name="program"/> in the first folder of <paramref name="path"/> that holds it.
        /// </summary>
        /// <exception cref="InvalidOperationException">No folder of <paramref name="path"/> holds the program.</exception>
        public static string OnPath(string program, string path)
        {
            string folder = (path ?? "").Split(Path.PathSeparator).Where(one => one != "")
                                                       .FirstOrDefault(one => File.Exists(Path.Combine(one, program)));
            if (folder == null)
                throw new InvalidOperationException("The page's tests need Node.js 22 or later, and no folder of PATH holds " + program + ".");
            return Path.Combine(folder, program);
        }

        /// <summary>
        /// Starts <paramref name="program"/> with <paramref name="arguments"/> in <see cref="AppFolder"/>, and gives what it
        /// printed: its output, then its errors.
        /// </summary>
        /// <exception cref="InvalidOperationException">The program ended with another code than 0.</exception>
        /// <exception cref="TimeoutException">The program did not end in <paramref name="limit"/>. It and its children are ended.</exception>
        public static async Task<string> Run(TimeSpan limit, string program, params string[] arguments)
        {
            string asked = Path.GetFileName(program) + " " + string.Join(" ", arguments);
            var start = new ProcessStartInfo(program)
            {
                WorkingDirectory = AppFolder,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            foreach (string argument in arguments)
                start.ArgumentList.Add(argument);
            using (var process = Process.Start(start))
            {
                // Both are read before the exit is waited for: a program that prints more than a pipe holds never ends otherwise.
                Task<string> output = process.StandardOutput.ReadToEndAsync(), errors = process.StandardError.ReadToEndAsync();
                try
                {
                    using (var cancel = new CancellationTokenSource(limit))
                        await process.WaitForExitAsync(cancel.Token);
                }
                catch (OperationCanceledException)
                {
                    // With its children: npm.cmd starts node.exe, and a script may start more.
                    try
                    {
                        process.Kill(entireProcessTree: true);
                    }
                    catch (Exception e) when (e is AggregateException || e is InvalidOperationException || e is Win32Exception)
                    {
                    }
                    throw new TimeoutException($"'{asked}' did not end in {(int)limit.TotalSeconds} seconds.");
                }
                string printed = (await output + await errors).Trim();
                if (process.ExitCode != 0)
                    throw new InvalidOperationException($"'{asked}' failed.\n{printed}");
                return printed;
            }
        }

        // Into an empty folder, so that no file of the run before is taken for one of this build.
        private static async Task BuildAsync()
        {
            if (Directory.Exists(BuiltPage))
                Directory.Delete(BuiltPage, true);
            Directory.CreateDirectory(BuiltPage);
            await Node("build.mjs", BuiltPage);
        }

        // Installs the packages from the lock file, and writes the lock file's text beside them: while that text is the same,
        // nothing is installed again.
        private static async Task InstallAsync()
        {
            string locked = File.ReadAllText(Path.Combine(AppFolder, "package-lock.json"));
            string mark = Path.Combine(AppFolder, "node_modules", ".installed-lock.json");
            string there;
            try
            {
                there = File.ReadAllText(mark);
            }
            catch (IOException)
            {
                there = null;
            }
            if (there == locked)
                return;
            await Run(Limit, OnPath("npm.cmd", Environment.GetEnvironmentVariable("PATH")), "ci", "--ignore-scripts", "--no-audit", "--no-fund");
            File.WriteAllText(mark, locked);
        }

        private static string Repository()
        {
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (folder != null && !File.Exists(Path.Combine(folder.FullName, "mbiXaddin.slnx")))
                folder = folder.Parent;
            if (folder == null)
                throw new InvalidOperationException("No folder above the test's own holds mbiXaddin.slnx.");
            return folder.FullName;
        }
    }
}
