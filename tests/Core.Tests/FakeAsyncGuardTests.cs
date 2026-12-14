using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Tests.Shared;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// An <c>async</c> method with no <c>await</c> runs its entire body on the CALLER's thread and
    /// returns an already-completed Task. Every timeout, cancellation token and "this is off the UI
    /// thread" comment wrapped around it is then decoration.
    ///
    /// <para>
    /// This shipped: <c>MetadataOrchestrator.LoadFromSqliteAsync</c> was declared
    /// <c>async Task&lt;bool&gt;</c> with zero awaits while opening SQLite and reading five tables. The
    /// Bootstrapper wrapped it in a 15-second bound that could never fire, so a database held by a second
    /// Excel, by OneDrive syncing Roaming AppData, or by an antivirus scanner stalled the boot pipeline
    /// with no lane ever latching — four grey buttons and no recovery but restarting Excel.
    /// </para>
    /// <para>
    /// The compiler did not help. A full clean rebuild produced NO CS1998 warning and the project
    /// suppresses nothing, so nothing but this test stands between the shape and the next release. It
    /// scans SOURCE rather than a linked type on purpose: the class of bug is what matters, not the one
    /// instance of it, and scanning costs no project references.
    /// </para>
    /// </summary>
    public class FakeAsyncGuardTests
    {
        /// <summary>
        /// Matches an async method signature: `async Task`, `async Task&lt;T&gt;`, `async ValueTask`, `async void`, with
        /// any other modifiers between async and the type, and the type written in full or not.
        /// </summary>
        private static readonly Regex AsyncSignature = new Regex(
            @"\basync\s+" + CSharpSource.ModifiersAfterAsync +
            @"(?:(?:global\s*::\s*)?System\s*\.\s*Threading\s*\.\s*Tasks\s*\.\s*)?(Task|ValueTask|void)\b", RegexOptions.Compiled);

        /// <summary>
        /// Walks up from the test binaries to the repository root, then into the add-in project. Returns
        /// null when the layout is not what we expect, so the test SKIPS rather than passing blindly —
        /// a guard that silently finds nothing to check is worse than no guard.
        /// </summary>
        private static string FindAddinSourceRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);

            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "mbiXaddin", "mbiXaddin.csproj");
                if (File.Exists(candidate)) return Path.GetDirectoryName(candidate);
                dir = dir.Parent;
            }

            return null;
        }

        /// <summary>
        /// From the index of an async signature, returns that method's body by matching braces. Returns
        /// null when no body is found (an interface or abstract declaration).
        /// </summary>
        private static string ExtractBody(string source, int signatureIndex)
        {
            int open = source.IndexOf('{', signatureIndex);
            if (open < 0) return null;

            // A `;` before the first `{` means this is a declaration, not an implementation.
            int semicolon = source.IndexOf(';', signatureIndex);
            if (semicolon >= 0 && semicolon < open) return null;

            int depth = 0;
            for (int i = open; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}')
                {
                    depth--;
                    if (depth == 0) return source.Substring(open, i - open + 1);
                }
            }

            return null;   // unbalanced — do not guess
        }

        /// <summary>
        /// Blanks out comments so prose about the shape is not mistaken for the shape. Caught in the
        /// act: the doc comment written on the fixed method — "it was declared async Task with no await"
        /// — was itself reported as an offender.
        ///
        /// <para>
        /// Replaces comment characters with spaces rather than deleting them, so every index and line
        /// number in the original text stays valid and the reported location is still the real one.
        /// </para>
        /// </summary>
        internal static string BlankComments(string source)
        {
            var buffer = source.ToCharArray();
            bool inLine = false, inBlock = false, inString = false, inChar = false, verbatim = false;

            for (int i = 0; i < buffer.Length; i++)
            {
                char c = buffer[i];
                char next = i + 1 < buffer.Length ? buffer[i + 1] : '\0';

                if (inLine)
                {
                    if (c == '\n') { inLine = false; continue; }
                    buffer[i] = ' ';
                }
                else if (inBlock)
                {
                    if (c == '*' && next == '/') { buffer[i] = ' '; buffer[i + 1] = ' '; i++; inBlock = false; }
                    else if (c != '\n') buffer[i] = ' ';
                }
                else if (inString)
                {
                    if (!verbatim && c == '\\') i++;                       // escape pair
                    else if (verbatim && c == '"' && next == '"') i++;      // "" inside @"..."
                    else if (c == '"') inString = false;
                }
                else if (inChar)
                {
                    if (c == '\\') i++;
                    else if (c == '\'') inChar = false;
                }
                else
                {
                    if (c == '/' && next == '/') { buffer[i] = ' '; buffer[i + 1] = ' '; i++; inLine = true; }
                    else if (c == '/' && next == '*') { buffer[i] = ' '; buffer[i + 1] = ' '; i++; inBlock = true; }
                    else if (c == '@' && next == '"') { verbatim = true; inString = true; i++; }
                    else if (c == '"') { verbatim = false; inString = true; }
                    else if (c == '\'') inChar = true;
                }
            }

            return new string(buffer);
        }

        private static IEnumerable<string> AddinSourceFiles(string root)
            => Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                // _Archive is excluded from the build; bin/obj are generated.
                .Where(f => !f.Contains(@"\_Archive\")
                         && !f.Contains(@"\bin\")
                         && !f.Contains(@"\obj\"));

        /// <summary>
        /// The module projects beside the add-in, in the folders ModuleCodeFolders names. They run inside Excel too, so
        /// guard G13 (design 2.9) widens this guard to them.
        /// </summary>
        private static IEnumerable<string> ModuleSourceRoots(string addinRoot)
        {
            string repository = Path.GetDirectoryName(addinRoot);
            return ModuleCodeFolders.Names.Select(folder => Path.Combine(repository, folder));
        }

        /// <summary>Each async method in one file that has no await, as "file:line".</summary>
        private static IEnumerable<string> Offenders(string file)
        {
            string source = BlankComments(File.ReadAllText(file));
            if (!source.Contains("async")) yield break;

            foreach (Match m in AsyncSignature.Matches(source))
            {
                string body = ExtractBody(source, m.Index);
                if (body == null) continue;                 // declaration only
                if (body.Contains("await")) continue;       // genuinely asynchronous

                int line = source.Take(m.Index).Count(c => c == '\n') + 1;
                yield return $"{Path.GetFileName(file)}:{line}";
            }
        }

        [Fact]
        public void No_async_method_in_the_addin_or_its_modules_is_missing_its_await()
        {
            string root = FindAddinSourceRoot();
            Assert.True(root != null,
                "Could not locate the add-in project from the test output directory — the guard would " +
                "have scanned nothing and passed for the wrong reason.");

            var moduleRoots = ModuleSourceRoots(root).ToList();
            foreach (string moduleRoot in moduleRoots)
                Assert.True(Directory.Exists(moduleRoot),
                    $"Expected the module folder {moduleRoot}: without it this guard would scan no module code.");

            var files = moduleRoots.Prepend(root).SelectMany(AddinSourceFiles).ToList();

            // The scan reads the platform and a module, so the widening cannot pass by reading nothing there.
            string repository = Path.GetDirectoryName(root);
            Assert.Contains(Path.Combine(repository, "platform", "mbi.platform", "Modules", "ModuleGuard.cs"), files);
            Assert.Contains(files, f => f.StartsWith(Path.Combine(repository, "modules") + Path.DirectorySeparatorChar, StringComparison.Ordinal));

            var offenders = files.SelectMany(Offenders).ToList();

            Assert.True(offenders.Count == 0,
                "These methods are declared async but contain no await, so their whole body runs on the " +
                "caller's thread and any timeout around them is inert. Either give the work to the pool " +
                "(Task.Run at the call site, with a synchronous signature that says so) or make them " +
                "genuinely asynchronous:\n  " + string.Join("\n  ", offenders));
        }

        [Fact]
        public void The_scanner_actually_finds_the_shape_it_is_looking_for()
        {
            // Guards the guard. A regex that silently matches nothing would make the test above pass
            // forever — the failure mode of every static check ever written.
            const string sample = @"
                class C {
                    private async Task<bool> Fake() { Thread.Sleep(1); return true; }
                    private async Task Real() { await Task.Delay(1); }
                    Task NotAsync() { return Task.CompletedTask; }
                }";

            var found = new List<string>();
            foreach (Match m in AsyncSignature.Matches(sample))
            {
                string body = ExtractBody(sample, m.Index);
                if (body != null && !body.Contains("await")) found.Add(body);
            }

            Assert.Single(found);
            Assert.Contains("Thread.Sleep", found[0]);
        }

        [Fact]
        public void The_scanner_finds_the_shape_whatever_the_order_of_the_modifiers_and_however_the_type_is_spelled()
        {
            // C# takes modifiers in any order, and a return type may be written in full: each fake here is the shape.
            const string sample = @"
                class C {
                    private async static Task<bool> Reordered() { return true; }
                    protected async override Task Overridden() { Thread.Sleep(1); }
                    private async System.Threading.Tasks.Task Qualified() { Thread.Sleep(1); }
                    private async global::System.Threading.Tasks.ValueTask Global() { Thread.Sleep(1); }
                    private async static Task Real() { await Task.Delay(1); }
                }";

            int found = AsyncSignature.Matches(sample).Cast<Match>()
                .Select(m => ExtractBody(sample, m.Index))
                .Count(body => body != null && !body.Contains("await"));

            Assert.Equal(4, found);
        }

        [Fact]
        public void The_scanner_does_not_read_prose_as_code()
        {
            // The false positive that actually happened: a doc comment DESCRIBING the defect was reported
            // as the defect. A guard that cannot tell code from commentary punishes documenting the fix.
            const string sample = @"
                class C {
                    /// <summary>It was declared async Task with no await, which was misleading.</summary>
                    private void Fixed() { }
                    // async Task Old() { return true; }
                }";

            string blanked = BlankComments(sample);

            Assert.Empty(AsyncSignature.Matches(blanked).Cast<Match>());
            Assert.Contains("private void Fixed", blanked);   // the real code survived intact
        }

        [Fact]
        public void The_scanner_keeps_line_numbers_correct_after_blanking()
        {
            // Blanking must preserve positions — a report that names the wrong line is worse than none.
            const string sample = "// comment line\nprivate async Task<bool> F() { return true; }";

            string blanked = BlankComments(sample);
            var m = AsyncSignature.Match(blanked);

            Assert.True(m.Success);
            Assert.Equal(2, blanked.Take(m.Index).Count(c => c == '\n') + 1);
        }

        [Fact]
        public void A_string_literal_that_looks_like_a_comment_is_not_blanked()
        {
            // The classic trap for naive comment stripping.
            const string sample = "var s = \"// not a comment\"; private async Task<bool> F() { return true; }";

            string blanked = BlankComments(sample);

            Assert.Contains("// not a comment", blanked);
            Assert.True(AsyncSignature.IsMatch(blanked));
        }

        [Fact]
        public void The_scanner_ignores_a_bodyless_declaration()
        {
            // Interface members and abstract methods have no body to inspect and must not be reported.
            const string sample = "interface I { Task<bool> DoAsync(); }\nabstract class A { protected abstract Task RunAsync(); }";

            foreach (Match m in AsyncSignature.Matches(sample))
                Assert.Null(ExtractBody(sample, m.Index));
        }
    }
}
