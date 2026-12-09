using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Tests.Shared;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Guard G13, the module code rules (design 2.9, 2.6.2 and 2.6.3; MS 8.2). Code under platform/ and modules/ runs
    /// inside Excel's process, where an exception on a thread WinForms did not create ends Excel, a wait on the UI thread
    /// can deadlock it, and native code can crash it. So that code:
    /// - starts no thread, pool work or timer of its own: no Task.Run or Task.Factory.StartNew either, since modules leave
    ///   the UI thread only through IBackgroundRunner (design 2.2.3, 2.6.3);
    /// - has no async void except ModuleGuard.Fire, the one that catches what its body throws, and so no async lambda
    ///   subscribed to an event either, since that is an async void too;
    /// - never sleeps or blocks on a wait (shutdown code must not wait, design 2.6.2);
    /// - never ends the process and runs no unsafe or native code.
    ///
    /// The rules are read from the C# source, scrubbed of comments and literals. A text guard cannot see types: it
    /// finds Timer by name in a file that imports System.Threading or System.Timers. Reading .Result on a task, and an
    /// async lambda handed over as an Action rather than subscribed with +=, stay review rules (design 2.6.2).
    /// </summary>
    public class ModuleCodeRuleGuardTests
    {
        /// <summary>The file that holds the one async void the rules allow, and its full signature, without spaces.</summary>
        private const string GuardFile = "platform/mbi.platform/Modules/ModuleGuard.cs";
        private const string FireSignature = "publicstaticasyncvoidFire(IModuleLoglog,stringoperation,Func<Task>body)";

        private static readonly Regex AsyncVoid = new Regex(@"\basync\s+" + CSharpSource.ModifiersAfterAsync + @"void\b");

        private static readonly (string Rule, Regex Pattern)[] Shapes =
        {
            ("a thread of its own", new Regex(@"\bnew\s+(?:global\s*::\s*)?(?:System\s*\.\s*Threading\s*\.\s*)?Thread\s*\(")),
            ("work queued on the thread pool", new Regex(@"\bThreadPool\s*\.\s*(?:Unsafe)?QueueUserWorkItem\b")),
            ("work queued on the thread pool", new Regex(@"\bTask\s*\.\s*Run\b")),
            ("work queued on the thread pool", new Regex(@"\bFactory\s*\.\s*StartNew\b")),
            ("a threading timer", new Regex(@"\b(?:Threading|Timers)\s*\.\s*Timer\b")),
            ("Environment.FailFast", new Regex(@"\bEnvironment\s*\.\s*FailFast\b")),
            ("unsafe code", new Regex(@"\bunsafe\b")),
            ("DllImport", new Regex(@"\bDllImport\b")),
            ("extern", new Regex(@"\bextern\b")),
            ("Thread.Sleep", new Regex(@"\bThread\s*\.\s*Sleep\s*\(")),
            ("a blocking wait", new Regex(@"\.\s*Wait(?:All|Any|One)?\s*\(")),
            ("an async event handler", new Regex(@"\+=\s*async\b")),
        };

        private static readonly Regex ThreadingImport = new Regex(@"\busing\s+System\s*\.\s*(?:Threading|Timers)\s*;");
        private static readonly Regex FormsImport = new Regex(@"\busing\s+System\s*\.\s*Windows\s*\.\s*Forms\s*;");
        private static readonly Regex BareTimer = new Regex(@"(?<![.\w])Timer\b");

        [Fact]
        public void Code_under_platform_and_modules_keeps_the_module_code_rules()
        {
            string root = SourceTextGuard.RepoRoot();
            var files = ModuleCodeFolders.Names
                .Select(folder => Path.Combine(root, folder))
                .Where(Directory.Exists)
                .SelectMany(folder => Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
                .Where(path => !IsBuildOutput(path))
                .Select(path => new { path, relative = Relative(path, root) })
                .ToList();

            // The scan reaches the platform and a module, so it cannot pass by finding nothing.
            Assert.Contains(files, f => f.relative == GuardFile);
            Assert.Contains(files, f => f.relative.StartsWith("modules/", StringComparison.Ordinal));

            var problems = files.SelectMany(f => Problems(f.relative, File.ReadAllText(f.path))).ToList();

            Assert.True(problems.Count == 0,
                "Module code keeps the module code rules (guard G13, design 2.9):\n  " + string.Join("\n  ", problems));
        }

        [Theory]
        [InlineData("var t = new Thread(Work);", "a thread of its own")]
        [InlineData("var t = new System.Threading.Thread(Work);", "a thread of its own")]
        [InlineData("ThreadPool.QueueUserWorkItem(Work);", "work queued on the thread pool")]
        [InlineData("ThreadPool.UnsafeQueueUserWorkItem(Work, null);", "work queued on the thread pool")]
        [InlineData("var t = Task.Run(() => Work());", "work queued on the thread pool")]
        [InlineData("var t = Task.Run<int>(() => Count());", "work queued on the thread pool")]
        [InlineData("var t = Task.Factory.StartNew(Work);", "work queued on the thread pool")]
        [InlineData("var t = new System.Threading.Timer(Tick);", "a threading timer")]
        [InlineData("var t = new System.Timers.Timer(100);", "a threading timer")]
        [InlineData("Environment.FailFast(null);", "Environment.FailFast")]
        [InlineData("unsafe { }", "unsafe code")]
        [InlineData("[DllImport(\"user32.dll\")] static extern int GetFocus();", "DllImport")]
        [InlineData("static extern int GetFocus();", "extern")]
        [InlineData("Thread.Sleep(100);", "Thread.Sleep")]
        [InlineData("task.Wait();", "a blocking wait")]
        [InlineData("Task.WaitAll(a, b);", "a blocking wait")]
        [InlineData("Task.WaitAny(a, b);", "a blocking wait")]
        [InlineData("handle.WaitOne();", "a blocking wait")]
        [InlineData("button.Click += async (s, e) => await Work();", "an async event handler")]
        [InlineData("private async void OnClick(object s, EventArgs e) { await Work(); }", "async void")]
        [InlineData("private async static void OnClick(object s, EventArgs e) { await Work(); }", "async void")]
        [InlineData("protected async override void OnLoad(EventArgs e) { await Work(); }", "async void")]
        public void Each_forbidden_shape_is_found(string code, string rule)
        {
            var problems = Problems("modules/example/View.cs", "class C { void M() { " + code + " } }").ToList();

            Assert.Contains(problems, p => p.EndsWith(" " + rule, StringComparison.Ordinal));
        }

        [Theory]
        [InlineData("// new Thread(Work); Thread.Sleep(1); task.Wait(); async void")]
        [InlineData("/* Environment.FailFast(null); unsafe extern */")]
        [InlineData("var s = \"ThreadPool.QueueUserWorkItem(Work); new System.Threading.Timer(Tick)\";")]
        [InlineData("await Task.Delay(10, token);")]
        [InlineData("var handle = token.WaitHandle;")]
        [InlineData("ModuleGuard.Fire(log, \"refresh\", async () => await Work());")]
        [InlineData("button.Click += (s, e) => ModuleGuard.Fire(log, \"refresh\", RefreshAsync);")]
        [InlineData("var waiting = Waiter.WaitingFor;")]
        [InlineData("private async Task OnClickAsync() { await Work(); }")]
        [InlineData("var clock = Stopwatch.StartNew();")]
        public void Comments_literals_and_permitted_code_are_not_flagged(string code)
        {
            Assert.Empty(Problems("modules/example/View.cs", "class C { void M() { " + code + " } }"));
        }

        [Fact]
        public void A_bare_Timer_is_a_threading_timer_only_where_the_file_imports_one()
        {
            const string Body = "class C { readonly Timer _timer = new Timer(); }";

            Assert.Contains(Problems("modules/x/A.cs", "using System.Threading;\n" + Body), p => p.EndsWith(" a threading timer", StringComparison.Ordinal));
            Assert.Contains(Problems("modules/x/A.cs", "using System.Timers;\n" + Body), p => p.EndsWith(" a threading timer", StringComparison.Ordinal));
            Assert.Empty(Problems("modules/x/A.cs", "using System.Windows.Forms;\n" + Body));
            Assert.Empty(Problems("modules/x/A.cs", "using System.Threading;\nusing System.Windows.Forms;\nclass C { System.Windows.Forms.Timer _t; }"));
        }

        [Fact]
        public void Fires_async_void_is_allowed_in_ModuleGuard_and_nowhere_else()
        {
            const string Fire = "public static async void Fire(IModuleLog log, string operation, Func<Task> body) { await body(); }";

            Assert.Empty(Problems(GuardFile, "static class ModuleGuard { " + Fire + " }"));
            Assert.Single(Problems("platform/mbi.platform/Modules/Other.cs", "static class Other { " + Fire + " }"));

            // Only the platform's own file: a ModuleGuard.cs anywhere else, with the same Fire, is not the one that catches.
            Assert.Single(Problems("modules/example/ModuleGuard.cs", "static class ModuleGuard { " + Fire + " }"));
            Assert.Single(Problems("platform/mbi.other/Modules/ModuleGuard.cs", "static class ModuleGuard { " + Fire + " }"));

            // A second async void beside Fire is found, and so is Fire's own once the signature changes.
            Assert.Equal(2, Problems(GuardFile, "static class ModuleGuard {\n" + Fire + "\nstatic async void Also() { await Work(); } }").Count());
            Assert.Single(Problems(GuardFile, "static class ModuleGuard { public static async void Fire(IModuleLog log, Func<Task> body) { await body(); } }"));
        }

        [Fact]
        public void A_problem_names_its_file_and_line()
        {
            var problem = Assert.Single(Problems("modules/x/A.cs", "class C\n{\n    void M()\n    {\n        Thread.Sleep(5);\n    }\n}"));

            Assert.Equal("modules/x/A.cs:5 Thread.Sleep", problem);
        }

        /// <summary>Each break of the module code rules in one file, as "path:line rule".</summary>
        public static IEnumerable<string> Problems(string relativePath, string source)
        {
            string code = SourceTextGuard.Scrub(source);
            var problems = new List<string>();

            foreach (var shape in Shapes)
                foreach (Match match in shape.Pattern.Matches(code))
                    problems.Add(relativePath + ":" + LineOf(code, match.Index) + " " + shape.Rule);

            if (ThreadingImport.IsMatch(code) && !FormsImport.IsMatch(code))
                foreach (Match match in BareTimer.Matches(code))
                    problems.Add(relativePath + ":" + LineOf(code, match.Index) + " a threading timer");

            var asyncVoids = AsyncVoid.Matches(code).Cast<Match>().ToList();
            bool onlyFire = relativePath == GuardFile
                            && asyncVoids.Count == 1
                            && Occurrences(SourceTextGuard.Dense(code), FireSignature) == 1;
            if (!onlyFire)
                foreach (Match match in asyncVoids)
                    problems.Add(relativePath + ":" + LineOf(code, match.Index) + " async void");

            return problems.Distinct();
        }

        private static int Occurrences(string text, string value)
        {
            int count = 0;
            for (int at = text.IndexOf(value, StringComparison.Ordinal); at >= 0; at = text.IndexOf(value, at + value.Length, StringComparison.Ordinal))
                count++;
            return count;
        }

        private static int LineOf(string text, int index) => text.Take(index).Count(c => c == '\n') + 1;

        private static bool IsBuildOutput(string path)
        {
            string separator = Path.DirectorySeparatorChar.ToString();
            return path.Contains(separator + "bin" + separator) || path.Contains(separator + "obj" + separator);
        }

        private static string Relative(string path, string root)
            => path.Substring(root.TrimEnd(Path.DirectorySeparatorChar).Length).TrimStart(Path.DirectorySeparatorChar).Replace(Path.DirectorySeparatorChar, '/');
    }
}
