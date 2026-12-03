// BuildToolsGuardTests.cs — holds the invariants of tools/which-build.ps1 and tools/_mbix.ps1, the
// PowerShell that decides whether the owner trusts that Excel is running the build they just made.
//
// Every guard here reads the scripts through the Windows PowerShell 5.1 PARSER — the exact runtime
// they target — run as powershell.exe, and asserts on the syntax tree, not on text. Two earlier
// versions matched regexes against the source and both were defeated by review: the first by `2>$Null`,
// `& git` and `$script:x = git`; the second by eight more — `2>>$null`, `*>&1`, `2>file`, `& 'git'`,
// `& "git"`, a comma list in parentheses, a list built in a variable, a list inside a script block —
// and it FAILED correct code whose trailing comment mentioned git. In the syntax tree a comment is a
// token and a string is a string: there is nothing for any of those to hide behind.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace Sync.Tests
{
    public class BuildToolsGuardTests
    {
        // Runs inside powershell.exe. Prints one line per violation, tab-separated: KIND, line, text.
        // STATS carries the number of commands parsed, so a guard can prove it looked at something.
        private const string Analysis = @"
$ErrorActionPreference = 'Stop'
$path = $env:MBIX_GUARD_PATH
$tokens = $null; $errors = $null
$ast = [System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$tokens, [ref]$errors)
if ($errors -and $errors.Count -gt 0) {
    foreach ($e in $errors) { 'PARSEERROR' + [char]9 + $e.Extent.StartLineNumber + [char]9 + $e.Message }
    exit 0
}
$ig = $ast.Find({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq 'Invoke-Git' }, $true)
$cmds = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true))
'STATS' + [char]9 + $cmds.Count
foreach ($c in $cmds) {
    $inIg = $false
    if ($ig) { $inIg = ($c.Extent.StartOffset -ge $ig.Extent.StartOffset) -and ($c.Extent.EndOffset -le $ig.Extent.EndOffset) }
    $name = $c.GetCommandName()
    if (-not $inIg -and $name -and (($name -ieq 'git') -or ($name -ieq 'git.exe'))) {
        'GIT' + [char]9 + $c.Extent.StartLineNumber + [char]9 + $c.Extent.Text
    }
    if (-not $inIg) {
        foreach ($r in $c.Redirections) {
            $from = [string]$r.FromStream
            if (($from -eq 'Error') -or ($from -eq 'All')) {
                'REDIRECT' + [char]9 + $c.Extent.StartLineNumber + [char]9 + $r.Extent.Text
            }
        }
    }
    foreach ($el in $c.CommandElements) {
        if (($el -is [System.Management.Automation.Language.StringConstantExpressionAst]) -and
            ([string]$el.StringConstantType -eq 'BareWord') -and ($el.Value -eq '+')) {
            'ARGPLUS' + [char]9 + $c.Extent.StartLineNumber + [char]9 + $c.Extent.Text
        }
    }
}
$plus = @($ast.FindAll({ param($n)
    ($n -is [System.Management.Automation.Language.BinaryExpressionAst]) -and
    ([string]$n.Operator -eq 'Plus') -and
    ($n.Left -is [System.Management.Automation.Language.ArrayLiteralAst]) }, $true))
foreach ($b in $plus) { 'COMMAPLUS' + [char]9 + $b.Extent.StartLineNumber + [char]9 + $b.Extent.Text }
";

        private static readonly Dictionary<string, string[]> Cache = new Dictionary<string, string[]>();

        /// <summary>The parser's findings for tools/&lt;script&gt;, computed once per script per run.</summary>
        private static string[] Analyze(string script)
        {
            lock (Cache)
            {
                if (Cache.TryGetValue(script, out var hit)) return hit;
            }
            string path = Path.Combine(SourceTextGuard.RepoRoot(), "tools", script);
            Assert.True(File.Exists(path), "missing " + path);

            var psi = new ProcessStartInfo("powershell.exe",
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " +
                Convert.ToBase64String(Encoding.Unicode.GetBytes(Analysis)))
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            // The path travels in the environment, not on the command line, so no quoting can break it.
            psi.Environment["MBIX_GUARD_PATH"] = path;

            using var p = Process.Start(psi);
            Assert.NotNull(p);
            var err = p.StandardError.ReadToEndAsync();
            string stdout = p.StandardOutput.ReadToEnd();
            Assert.True(p.WaitForExit(120000), "powershell.exe did not finish parsing " + script);
            Assert.True(p.ExitCode == 0, "the PowerShell parser did not run on " + script + ": " + err.Result);

            string[] lines = stdout.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray();
            lock (Cache) Cache[script] = lines;
            return lines;
        }

        private static string[] Kind(string script, string kind)
            => Analyze(script).Where(l => l.StartsWith(kind + "\t", StringComparison.Ordinal)).ToArray();

        /// <summary>
        /// A guard that parsed nothing passes everything. Each script must parse without error and yield
        /// commands; a parse error is reported here rather than silently emptying every other guard.
        /// </summary>
        [Theory]
        [InlineData("which-build.ps1")]
        [InlineData("_mbix.ps1")]
        public void The_parser_reads_the_script_and_finds_commands(string script)
        {
            string[] errors = Kind(script, "PARSEERROR");
            Assert.True(errors.Length == 0, script + " does not parse:\n" + string.Join("\n", errors));
            string stats = Kind(script, "STATS").SingleOrDefault();
            Assert.NotNull(stats);
            int commands = int.Parse(stats.Split('\t')[1]);
            Assert.True(commands > 20, script + ": the parser found only " + commands + " commands - it is not reading the file.");
        }

        /// <summary>
        /// Every git call goes through Invoke-Git, which runs git with ErrorActionPreference=Continue and
        /// keeps stderr apart from stdout. git invoked as a command anywhere else — `git`, `git.exe`,
        /// `&amp; git`, `&amp; 'git'`, `&amp; "git"`, `$x = git`, `@(git ...)` — is the defect below waiting to happen.
        /// </summary>
        [Theory]
        [InlineData("which-build.ps1")]
        [InlineData("_mbix.ps1")]
        public void Git_is_invoked_only_inside_Invoke_Git(string script)
        {
            string[] hits = Kind(script, "GIT");
            Assert.True(hits.Length == 0,
                script + " invokes git outside Invoke-Git:\n" + string.Join("\n", hits));
        }

        /// <summary>
        /// In Windows PowerShell 5.1 a native command's error stream, redirected, becomes a
        /// NativeCommandError per line, and under ErrorActionPreference = 'Stop' that is TERMINATING — so
        /// the failure branch written below it never runs. Demonstrated on PR #59:
        /// `which-build.ps1 -Baseline deadbeef` died at the git line before checks 3, 4 and 5. Every form is
        /// caught, because the parser reports the stream rather than the spelling: `2&gt;$null`, `2&gt;$Null`,
        /// `2&gt;&gt;$null`, `2&gt;file`, `*&gt;$null`, `*&gt;&amp;1`, `2&gt;&amp;1`. Only Invoke-Git may fold stderr in,
        /// because only it sets Continue first.
        /// </summary>
        [Theory]
        [InlineData("which-build.ps1")]
        [InlineData("_mbix.ps1")]
        public void No_error_stream_is_redirected_outside_Invoke_Git(string script)
        {
            string[] hits = Kind(script, "REDIRECT");
            Assert.True(hits.Length == 0,
                script + " redirects an error stream outside Invoke-Git:\n" + string.Join("\n", hits));
        }

        /// <summary>
        /// In a comma list, ',' binds TIGHTER than '+' — in expression mode as much as anywhere — so
        /// `'log', '--since=' + $stamp` is `('log', '--since=') + $stamp`: three elements, git gets an empty
        /// `--since=`. It shipped twice in PR #59. In the syntax tree the defect has one exact shape — a
        /// '+' whose LEFT operand is a bare comma list — wherever the list sits: inline in @(...), in
        /// parentheses, in a variable, inside a script block. The correct form, ('--since=' + $stamp), is
        /// a parenthesised element and never has that shape.
        /// </summary>
        [Theory]
        [InlineData("which-build.ps1")]
        [InlineData("_mbix.ps1")]
        public void A_concatenation_is_never_split_by_comma_precedence(string script)
        {
            string[] hits = Kind(script, "COMMAPLUS");
            Assert.True(hits.Length == 0,
                script + " concatenates onto a comma list - ',' binds tighter, so it splits:\n" + string.Join("\n", hits));
        }

        /// <summary>
        /// In a COMMAND's arguments PowerShell parses in argument mode, where '+' is not an operator but a
        /// bare word: `Die 'a' 'b' + $R + 'c'` passes '+' and the rest as extra arguments, and a simple
        /// function swallows them into $args. It shipped in PR #64 and printed a remedy as the fragment
        /// `git -C "`. A bare '+' as a command argument is never intended.
        /// </summary>
        [Theory]
        [InlineData("which-build.ps1")]
        [InlineData("_mbix.ps1")]
        public void No_command_receives_a_bare_plus_as_an_argument(string script)
        {
            string[] hits = Kind(script, "ARGPLUS");
            Assert.True(hits.Length == 0,
                script + " passes a bare '+' as a command argument - argument mode, not concatenation:\n" + string.Join("\n", hits));
        }
    }
}
