// BuildToolsGuardTests.cs — holds three invariants in tools/which-build.ps1 and tools/_mbix.ps1, the
// PowerShell that decides whether the owner trusts that Excel is running the build they just made.
//
// Each guard holds a defect that SHIPPED in these scripts and was found by a merge-gate pass on PR #59.
// A guard is the weaker answer (.claude/review-profile.md) — a .ps1 cannot be linked into a net8 test
// project, so a source-text guard is the strongest one available — and each test names the mutations
// it catches. The first version of these guards was itself re-reviewed: guards 1 and 2 let the defect
// back in with every test green (`2>$Null`, `& git`, `$script:x = git`, `@(git ...)`), and guard 3
// failed on correct code and missed an array held in a variable. Every one of those is now a case below.

using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace Sync.Tests
{
    public class BuildToolsGuardTests
    {
        /// <summary>
        /// The script's CODE: comments removed (both `&lt;# ... #&gt;` blocks and whole-line `#` comments),
        /// and every string literal blanked to an empty one. Without the first, prose that explains a
        /// forbidden pattern trips the guard — both scripts explain `2&gt;$null` at length. Without the
        /// second, a `+` or a `git` inside a quoted message or a refspec like '+refs/heads/main' does.
        /// </summary>
        private static string ReadCode(string script)
        {
            string path = Path.Combine(SourceTextGuard.RepoRoot(), "tools", script);
            Assert.True(File.Exists(path), "missing " + path);
            string text = File.ReadAllText(path);
            text = Regex.Replace(text, @"<#[\s\S]*?#>", " ");
            text = Regex.Replace(text, @"(?m)^\s*#.*$", " ");
            text = Regex.Replace(text, @"'(?:[^']|'')*'", "''");
            text = Regex.Replace(text, "\"(?:[^\"`]|`.)*\"", "\"\"");
            return text;
        }

        /// <summary>The code with Invoke-Git's own body cut out — the one place a git call and a
        /// `2&gt;&amp;1` are allowed, because that is where ErrorActionPreference is set to Continue.</summary>
        private static string CodeOutsideInvokeGit(string code)
        {
            int at = code.IndexOf("function Invoke-Git", System.StringComparison.Ordinal);
            if (at < 0) return code;
            int open = code.IndexOf('{', at);
            Assert.True(open > 0, "Invoke-Git has no body");
            int depth = 0, i = open;
            for (; i < code.Length; i++)
            {
                if (code[i] == '{') depth++;
                else if (code[i] == '}' && --depth == 0) break;
            }
            Assert.True(depth == 0, "Invoke-Git's braces do not balance");
            return code.Substring(0, at) + code.Substring(i + 1);
        }

        /// <summary>
        /// In Windows PowerShell 5.1, redirecting a native command's error stream wraps every stderr line
        /// in a NativeCommandError, and under $ErrorActionPreference = 'Stop' — which both scripts set —
        /// that is TERMINATING, so the failure branch written below it can never run. Demonstrated on
        /// PR #59: `which-build.ps1 -Baseline deadbeef` died at the git line before checks 3, 4 and 5.
        /// Only Invoke-Git may fold stderr in, and it sets Continue first.
        /// Mutations caught: `2&gt;$null`, `2&gt;$Null` (the guard was case-sensitive), `*&gt;$null`, and a
        /// `2&gt;&amp;1` anywhere outside Invoke-Git.
        /// </summary>
        [Theory]
        [InlineData("which-build.ps1")]
        [InlineData("_mbix.ps1")]
        public void No_native_error_stream_is_redirected_outside_Invoke_Git(string script)
        {
            string code = ReadCode(script);
            var toNull = Regex.Matches(code, @"(?:2|\*)\s*>\s*\$null", RegexOptions.IgnoreCase);
            Assert.True(toNull.Count == 0,
                script + " redirects an error stream to $null " + toNull.Count + " time(s). Under " +
                "ErrorActionPreference=Stop that is terminating in PS 5.1. Use Invoke-Git.");

            string outside = CodeOutsideInvokeGit(code);
            var folded = Regex.Matches(outside, @"2\s*>\s*&\s*1");
            Assert.True(folded.Count == 0,
                script + " folds stderr into stdout outside Invoke-Git " + folded.Count + " time(s). " +
                "Only Invoke-Git may, because only it sets ErrorActionPreference to Continue first.");
        }

        /// <summary>
        /// Every git call in which-build.ps1 goes through Invoke-Git or Get-GitValue. A git invoked as a
        /// command anywhere else bypasses both, and its first stderr line is the defect above.
        /// Mutations caught — each one passed the first version of this guard: `$f = &amp; git ...`,
        /// `$script:Head2 = git ...`, `$lines2 = @(git log ...)`, `[string]$h2 = git ...`, `git.exe ...`.
        /// </summary>
        [Fact]
        public void Which_build_never_invokes_git_directly()
        {
            string outside = CodeOutsideInvokeGit(ReadCode("which-build.ps1"));
            // git or git.exe as a COMMAND token: at a line start, or after & = ( @( | ; { or whitespace,
            // optionally behind a call operator. Invoke-Git / Get-GitValue never match: the character
            // before 'Git' there is '-'.
            var bare = Regex.Matches(outside, @"(?im)(?:^|[\s;&|(=@{])(?:&\s*)?git(?:\.exe)?(?=\s)");
            Assert.True(bare.Count == 0,
                "which-build.ps1 invokes git directly " + bare.Count + " time(s). Use Invoke-Git or " +
                "Get-GitValue from _mbix.ps1, which git writing to stderr cannot kill.");
        }

        /// <summary>
        /// In a comma list, `,` binds TIGHTER than `+`, in expression mode as much as anywhere — so
        /// `@('log', '--since=' + $stamp)` is `('log', '--since=') + $stamp`: three elements, and git gets
        /// `--since=` empty and the timestamp as a stray argument. It shipped twice in PR #59: `--since=`
        /// arrived empty, and `--output=` wrote to a file named ''. (The first version of this comment
        /// blamed "argument mode". That is a different mechanism with the same symptom — it is what made
        /// a `Die` call print its remedy as the fragment `git -C "` — and the re-review corrected it.)
        /// The rule: any concatenation that is one element of an array is wrapped in parentheses.
        /// Mutations caught: `'--since=' + $stamp` unwrapped inside an @(...) passed to Invoke-Git, the
        /// same inside an array assigned to a variable first, and inside `-GitArgs @(...)`.
        /// Correct code that the first version FAILED on, and must pass: `('--since=' + $stamp.Trim())`
        /// — a call inside the parentheses — and a refspec literal '+refs/heads/main:...'.
        /// </summary>
        [Fact]
        public void A_concatenation_that_is_an_array_element_is_parenthesised()
        {
            string code = ReadCode("which-build.ps1");
            // Every @( ... ) array, matched with BALANCED parentheses. A plain [^)]* stops at the first
            // ')' — the closing paren of the very ('a' + $b) this guard requires.
            var arrays = Regex.Matches(code, @"@\((?<body>(?>[^()]+|\((?<d>)|\)(?<-d>))*(?(d)(?!)))\)");
            Assert.True(arrays.Count > 0, "which-build.ps1 has no @(...) arrays - the guard would check nothing.");
            foreach (Match m in arrays)
            {
                string body = m.Groups["body"].Value;
                // Strip every balanced (...) and {...} group, repeatedly, until nothing changes: a method
                // call inside the required parentheses leaves an outer group after one pass, and a
                // script block's own '+' is not an array element.
                string flat = body, before;
                do
                {
                    before = flat;
                    flat = Regex.Replace(flat, @"\([^(){}]*\)", "X");
                    flat = Regex.Replace(flat, @"\{[^(){}]*\}", "X");
                } while (flat != before);
                if (!flat.Contains(",")) continue;   // a single element cannot be split by ','
                Assert.False(flat.Contains("+"),
                    "which-build.ps1: an unparenthesised '+' in an array element: @(" + body.Trim() + "). " +
                    "',' binds tighter than '+', so it splits into separate elements - write ('a' + $b).");
            }
        }
    }
}
