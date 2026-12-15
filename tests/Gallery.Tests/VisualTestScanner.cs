using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>One case of RunVisualTest as its source writes it: the dialog method and its arguments.</summary>
    internal sealed class ScannedCase
    {
        public ScannedCase(string name, string method, IReadOnlyList<string> arguments)
        {
            Name = name;
            Method = method;
            Arguments = arguments;
        }

        public string Name { get; }

        public string Method { get; }

        /// <summary>A string argument as the text it makes; any other argument as written.</summary>
        public IReadOnlyList<string> Arguments { get; }
    }

    /// <summary>
    /// Reads DialogHelper.cs as text, because the file needs VSTO and compiles into no test project. A
    /// "// ── Test N: Name ──" comment opens each case of RunVisualTest, and the case's first Show* call is the
    /// dialog it shows. Comments and string literals are skipped wherever braces or commas are counted and wherever
    /// a call is looked for, so a call kept in a comment is never read as the case's dialog.
    /// </summary>
    internal static class VisualTestScanner
    {
        public const string Signature = "public static void RunVisualTest()";

        private static readonly Regex CaseMarker = new Regex(@"//\s*──\s*Test\s+\d+:\s*(?<name>.+?)\s*──");
        private static readonly Regex FirstCall = new Regex(@"\b(?<method>Show[A-Za-z]+)\s*\(");

        public static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;

            Assert.True(dir != null, $"Could not locate the repository root (mbiXaddin.slnx) from {AppContext.BaseDirectory}");
            return dir.FullName;
        }

        public static string ReadDialogHelper()
        {
            string path = Path.Combine(RepoRoot(), "mbiXaddin", "Infrastructure", "UI", "DialogHelper.cs");
            Assert.True(File.Exists(path), $"Expected DialogHelper at {path}");
            return File.ReadAllText(path);
        }

        public static IReadOnlyList<ScannedCase> Cases(string source)
        {
            string body = MethodBody(source, Signature);
            string code = CodeOnly(body); // as long as the body, so an index in one is the same place in the other
            List<Match> markers = CaseMarker.Matches(body).Cast<Match>().ToList();

            var cases = new List<ScannedCase>();
            for (int i = 0; i < markers.Count; i++)
            {
                string name = markers[i].Groups["name"].Value;
                int start = markers[i].Index + markers[i].Length;
                int end = i + 1 < markers.Count ? markers[i + 1].Index : body.Length;
                string segment = body.Substring(start, end - start);

                Match call = FirstCall.Match(code.Substring(start, end - start));
                if (!call.Success) throw new InvalidOperationException($"The case '{name}' shows no dialog.");
                cases.Add(new ScannedCase(name, call.Groups["method"].Value, Arguments(segment, call.Index + call.Length)));
            }
            return cases;
        }

        /// <summary>The text between the braces of the method that <paramref name="signature"/> opens.</summary>
        public static string MethodBody(string source, string signature)
        {
            int at = source.IndexOf(signature, StringComparison.Ordinal);
            if (at < 0) throw new InvalidOperationException($"'{signature}' is not in the source.");

            int open = source.IndexOf('{', at + signature.Length);
            if (open < 0) throw new InvalidOperationException($"'{signature}' has no body.");

            int depth = 0;
            for (int i = open; i < source.Length; i++)
            {
                int skipped = SkipCommentOrLiteral(source, i);
                if (skipped > i) { i = skipped - 1; continue; }

                if (source[i] == '{') depth++;
                else if (source[i] == '}' && --depth == 0) return source.Substring(open + 1, i - open - 1);
            }
            throw new InvalidOperationException($"'{signature}' has no closing brace.");
        }

        /// <summary>The arguments of a call whose opening parenthesis ends just before <paramref name="start"/>.</summary>
        private static IReadOnlyList<string> Arguments(string text, int start)
        {
            var arguments = new List<string>();
            var current = new StringBuilder();
            int depth = 0;
            for (int i = start; i < text.Length; i++)
            {
                int skipped = SkipCommentOrLiteral(text, i);
                if (skipped > i)
                {
                    if (text[i] != '/') current.Append(text, i, skipped - i);
                    i = skipped - 1;
                    continue;
                }

                char c = text[i];
                if (c == '(') depth++;
                if (c == ')' && depth == 0)
                {
                    arguments.Add(Interpret(current.ToString()));
                    return arguments;
                }
                if (c == ')') depth--;
                if (c == ',' && depth == 0)
                {
                    arguments.Add(Interpret(current.ToString()));
                    current.Clear();
                    continue;
                }
                current.Append(c);
            }
            throw new InvalidOperationException("A call has no closing parenthesis.");
        }

        /// <summary>
        /// Regular string literals joined by '+' become the text they make; anything else (an enum member, an
        /// interpolated string) is returned as written.
        /// </summary>
        private static string Interpret(string argument)
        {
            string trimmed = argument.Trim();
            var text = new StringBuilder();
            int i = 0;
            while (i < trimmed.Length)
            {
                char c = trimmed[i];
                if (char.IsWhiteSpace(c) || c == '+') { i++; continue; }
                if (c != '"') return trimmed;

                int end = SkipCommentOrLiteral(trimmed, i);
                text.Append(Unescape(trimmed.Substring(i + 1, end - i - 2)));
                i = end;
            }
            return text.ToString();
        }

        /// <summary>The source with every comment and literal blanked, so a search in it finds code only.</summary>
        public static string CodeOnly(string source) => Blank(source, keepLiterals: false);

        /// <summary>The source with every comment blanked and every literal kept, so a search in it finds a literal in code.</summary>
        public static string WithoutComments(string source) => Blank(source, keepLiterals: true);

        /// <summary>
        /// Each comment, and each literal unless <paramref name="keepLiterals"/>, replaced by as many spaces, so an
        /// index in the result is the same place in the source.
        /// </summary>
        private static string Blank(string source, bool keepLiterals)
        {
            var kept = new StringBuilder(source.Length);
            for (int i = 0; i < source.Length; i++)
            {
                int skipped = SkipCommentOrLiteral(source, i);
                if (skipped == i)
                {
                    kept.Append(source[i]);
                    continue;
                }

                bool comment = source[i] == '/';
                if (keepLiterals && !comment) kept.Append(source, i, skipped - i);
                else kept.Append(' ', skipped - i);
                i = skipped - 1;
            }
            return kept.ToString();
        }

        /// <summary>
        /// When a comment or a string or character literal starts at <paramref name="i"/>, the index just past
        /// it; otherwise <paramref name="i"/>.
        /// </summary>
        private static int SkipCommentOrLiteral(string s, int i)
        {
            char c = s[i];
            char next = i + 1 < s.Length ? s[i + 1] : '\0';

            if (c == '/' && next == '/')
            {
                int eol = s.IndexOf('\n', i);
                return eol < 0 ? s.Length : eol;
            }
            if (c == '/' && next == '*')
            {
                int close = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
                return close < 0 ? s.Length : close + 2;
            }
            if (c == '@' && next == '"')
            {
                for (int j = i + 2; j < s.Length; j++)
                {
                    if (s[j] != '"') continue;
                    if (j + 1 < s.Length && s[j + 1] == '"') { j++; continue; }
                    return j + 1;
                }
                return s.Length;
            }
            if (c == '$' && next == '"') return SkipQuoted(s, i + 1, '"');
            if (c == '"') return SkipQuoted(s, i, '"');
            if (c == '\'') return SkipQuoted(s, i, '\'');
            return i;
        }

        private static int SkipQuoted(string s, int open, char quote)
        {
            for (int j = open + 1; j < s.Length; j++)
            {
                if (s[j] == '\\') { j++; continue; }
                if (s[j] == quote) return j + 1;
            }
            return s.Length;
        }

        private static string Unescape(string body)
        {
            var text = new StringBuilder();
            for (int i = 0; i < body.Length; i++)
            {
                char c = body[i];
                if (c != '\\' || i + 1 >= body.Length) { text.Append(c); continue; }

                char e = body[++i];
                switch (e)
                {
                    case 'n': text.Append('\n'); break;
                    case 'r': text.Append('\r'); break;
                    case 't': text.Append('\t'); break;
                    case '0': text.Append('\0'); break;
                    case 'u':
                        text.Append((char)Convert.ToInt32(body.Substring(i + 1, 4), 16));
                        i += 4;
                        break;
                    default: text.Append(e); break;
                }
            }
            return text.ToString();
        }
    }
}
