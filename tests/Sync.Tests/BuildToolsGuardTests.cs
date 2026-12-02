// BuildToolsGuardTests.cs — holds three invariants in tools/which-build.ps1 and tools/_mbix.ps1, the
// PowerShell that decides whether the owner trusts that Excel is running the build they just made.
//
// Each guard holds a defect that SHIPPED in the first version of these scripts and was found by the
// merge gate on PR #59, and two of them are the same Windows PowerShell 5.1 trap that bit three times
// in one day in different shapes. A guard is the weaker answer (.claude/review-profile.md) — but a
// .ps1 cannot be linked into a net8 test project, so this is the strongest one available, and each
// test below names the mutation it catches.

using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace Sync.Tests
{
    public class BuildToolsGuardTests
    {
        private static readonly string[] GuardedScripts = { "which-build.ps1", "_mbix.ps1" };

        /// <summary>
        /// The script's code with PowerShell comments removed — both `&lt;# ... #&gt;` blocks and whole-line
        /// `#` comments — so prose that DESCRIBES a forbidden pattern cannot satisfy or trip a guard.
        /// The headers of both scripts explain `2&gt;$null` at length, so without this every guard
        /// below would fail on the explanation of the very defect it holds.
        /// </summary>
        private static string ReadCode(string script)
        {
            string path = Path.Combine(SourceTextGuard.RepoRoot(), "tools", script);
            Assert.True(File.Exists(path), "missing " + path);
            string text = File.ReadAllText(path);
            text = Regex.Replace(text, @"<#[\s\S]*?#>", " ");
            text = Regex.Replace(text, @"(?m)^\s*#.*$", " ");
            return text;
        }

        /// <summary>
        /// In Windows PowerShell 5.1, `native 2&gt;$null` wraps every stderr line in a NativeCommandError,
        /// and under $ErrorActionPreference = 'Stop' — which both scripts set — that is TERMINATING. So
        /// the `if ($LASTEXITCODE -ne 0)` branch written for a git failure is unreachable, and the script
        /// dies instead. Demonstrated on PR #59: `which-build.ps1 -Baseline deadbeef` died at the git
        /// line and never printed checks 3, 4 or 5. Mutation caught: put back
        /// `git fetch origin --quiet 2&gt;$null` anywhere in either script.
        /// </summary>
        [Theory]
        [InlineData("which-build.ps1")]
        [InlineData("_mbix.ps1")]
        public void No_native_command_redirects_stderr_to_null(string script)
        {
            string code = ReadCode(script);
            var hits = Regex.Matches(code, @"2>\s*\$null");
            Assert.True(hits.Count == 0,
                script + " redirects stderr to $null " + hits.Count + " time(s). Under ErrorActionPreference=Stop " +
                "that is a terminating error in PS 5.1, so the failure branch below it can never run. " +
                "Route the call through Invoke-Git instead.");
        }

        /// <summary>
        /// Every git call in which-build.ps1 goes through Invoke-Git or Get-GitValue, which run git with
        /// ErrorActionPreference=Continue and keep stderr apart from stdout. A bare `git` call bypasses
        /// both, and the first stderr line from it is the defect above. Mutation caught: a bare
        /// `git log ...` or `git fetch ...` at the start of a line.
        /// </summary>
        [Fact]
        public void Which_build_never_calls_git_directly()
        {
            string code = ReadCode("which-build.ps1");
            var bare = Regex.Matches(code, @"(?m)^\s*(?:\$\w+\s*=\s*)?(?:\(\s*)?git\s");
            Assert.True(bare.Count == 0,
                "which-build.ps1 calls git directly " + bare.Count + " time(s). Use Invoke-Git or Get-GitValue " +
                "from _mbix.ps1, which cannot be killed by git writing to stderr.");
        }

        /// <summary>
        /// Inside a command's argument list, PowerShell parses in ARGUMENT mode, where `+` is not an
        /// operator. So `Invoke-Git $repo @('log', '--since=' + $stamp)` passes THREE arguments —
        /// `--since=`, and the value on its own — and git fails or silently misreads. It shipped twice in
        /// PR #59: `--since=` arrived empty and `--output=` wrote to a file named ''. And a third time in
        /// a different shape, as a `Die` call whose remedy printed as `git -C "`. The rule that prevents
        /// all three: any concatenation inside such an array is wrapped in parentheses.
        /// Mutation caught: remove the parentheses from `('--since=' + $stamp)`.
        /// </summary>
        [Fact]
        public void Concatenation_inside_a_git_argument_array_is_parenthesised()
        {
            // which-build.ps1 only: _mbix.ps1 defines the helpers and passes $GitArgs through, so it has
            // no array literal to check - and a guard that matches nothing is the vacuous kind.
            const string script = "which-build.ps1";
            string code = ReadCode(script);
            // An @( ... ) passed to Invoke-Git or Get-GitValue, matched with BALANCED parentheses. A
            // plain [^)]* stops at the first ')', which is the closing paren of the very ('a' + $b) this
            // guard requires - the first version of this test failed on correct code for exactly that
            // reason, which is the failure mode .claude/review-profile.md warns about.
            var bad = Regex.Matches(code,
                @"(?:Invoke-Git|Get-GitValue)\s+\S+\s+@\((?<body>(?>[^()]+|\((?<d>)|\)(?<-d>))*(?(d)(?!)))\)");
            foreach (Match m in bad)
            {
                string body = m.Groups["body"].Value;
                // A '+' whose left operand is a quoted string or a variable, NOT already inside its own
                // parentheses. Strip every balanced (...) first, then any remaining '+' is unparenthesised.
                string flattened = Regex.Replace(body, @"\([^()]*\)", "X");
                Assert.False(flattened.Contains("+"),
                    script + ": an unparenthesised '+' inside a git argument array: @(" + body + "). " +
                    "In argument mode that is not concatenation - wrap it as ('a' + $b).");
            }
            Assert.True(bad.Count > 0, script + " has no Invoke-Git/Get-GitValue array calls to check - the guard is matching nothing.");
        }
    }
}
