using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Shared machinery for the source-text guards in this project.
    ///
    /// Some invariants live in files that no test project can compile — DataIngestionService and
    /// MetadataOrchestrator carry DB/Office dependencies and are not file-linked into net8 like the pure
    /// classes are. Where breaking such an invariant produces a SILENT wrong result rather than a failing
    /// test, the call site is asserted against the source text instead. Every guard built on this helper
    /// must scrub first: this repo writes long banner comments that name the very types being matched, so
    /// an unscrubbed scan counts prose as code and can pass with zero real call sites.
    /// </summary>
    internal static class SourceTextGuard
    {
        public static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;

            Assert.True(dir != null,
                $"Could not locate the repository root (mbiXaddin.slnx) from {AppContext.BaseDirectory}");

            return dir.FullName;
        }

        /// <summary>Reads a repo-relative file and returns it scrubbed of comments and literals.</summary>
        public static string ReadScrubbed(params string[] relativeParts)
        {
            var parts = new List<string> { RepoRoot() };
            parts.AddRange(relativeParts);
            string path = Path.Combine(parts.ToArray());

            Assert.True(File.Exists(path), $"Expected a source file at {path}");
            return Scrub(File.ReadAllText(path));
        }

        /// <summary>
        /// Replaces every comment, string literal and char literal with spaces, leaving code structure (and
        /// line count) intact.
        /// </summary>
        public static string Scrub(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;

            while (i < source.Length)
            {
                char c = source[i];

                // ── line comment ──
                if (c == '/' && i + 1 < source.Length && source[i + 1] == '/')
                {
                    while (i < source.Length && source[i] != '\n') { sb.Append(' '); i++; }
                    continue;
                }

                // ── block comment ──
                if (c == '/' && i + 1 < source.Length && source[i + 1] == '*')
                {
                    sb.Append("  ");
                    i += 2;
                    while (i < source.Length &&
                           !(source[i] == '*' && i + 1 < source.Length && source[i + 1] == '/'))
                    {
                        sb.Append(source[i] == '\n' ? '\n' : ' ');
                        i++;
                    }
                    if (i < source.Length) { sb.Append("  "); i += 2; }
                    continue;
                }

                // ── verbatim string @"..." (a doubled quote escapes) ──
                if (c == '@' && i + 1 < source.Length && source[i + 1] == '"')
                {
                    sb.Append("  ");
                    i += 2;
                    while (i < source.Length)
                    {
                        if (source[i] == '"')
                        {
                            if (i + 1 < source.Length && source[i + 1] == '"') { sb.Append("  "); i += 2; continue; }
                            sb.Append(' ');
                            i++;
                            break;
                        }
                        sb.Append(source[i] == '\n' ? '\n' : ' ');
                        i++;
                    }
                    continue;
                }

                // ── regular (and interpolated) string "..." ──
                if (c == '"')
                {
                    sb.Append(' ');
                    i++;
                    while (i < source.Length && source[i] != '"')
                    {
                        if (source[i] == '\\' && i + 1 < source.Length) { sb.Append("  "); i += 2; continue; }
                        sb.Append(source[i] == '\n' ? '\n' : ' ');
                        i++;
                    }
                    if (i < source.Length) { sb.Append(' '); i++; }
                    continue;
                }

                // ── char literal '.' ──
                if (c == '\'')
                {
                    sb.Append(' ');
                    i++;
                    while (i < source.Length && source[i] != '\'')
                    {
                        if (source[i] == '\\' && i + 1 < source.Length) { sb.Append("  "); i += 2; continue; }
                        sb.Append(' ');
                        i++;
                    }
                    if (i < source.Length) { sb.Append(' '); i++; }
                    continue;
                }

                sb.Append(c);
                i++;
            }

            return sb.ToString();
        }

        /// <summary>
        /// Returns the argument text of every call matching <paramref name="marker"/>, paren-balanced so a
        /// call split across lines or wrapping another call is captured whole. Pass ALREADY-SCRUBBED source.
        /// </summary>
        public static List<string> CallArguments(string scrubbed, string marker)
        {
            var calls = new List<string>();

            int at = scrubbed.IndexOf(marker, StringComparison.Ordinal);
            while (at >= 0)
            {
                int open = at + marker.Length;
                int depth = 1;
                int i = open;
                while (i < scrubbed.Length && depth > 0)
                {
                    if (scrubbed[i] == '(') depth++;
                    else if (scrubbed[i] == ')') depth--;
                    if (depth > 0) i++;
                }

                calls.Add(scrubbed.Substring(open, i - open));
                at = scrubbed.IndexOf(marker, i, StringComparison.Ordinal);
            }

            return calls;
        }

        /// <summary>Argument text with all whitespace removed, for order-insensitive token matching.</summary>
        public static string Dense(string args)
        {
            var sb = new StringBuilder(args.Length);
            foreach (char ch in args)
                if (!char.IsWhiteSpace(ch)) sb.Append(ch);
            return sb.ToString();
        }

        /// <summary>
        /// The braces-and-all body of the one method whose dense signature is <paramref name="signature"/>. Fails when the
        /// signature is missing or not unique, so a guard re-anchors instead of reading the wrong method.
        /// </summary>
        public static string Body(string dense, string signature)
        {
            int at = dense.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(at >= 0, $"No method '{signature}' - re-anchor this guard.");
            Assert.True(dense.IndexOf(signature, at + 1, StringComparison.Ordinal) < 0, $"'{signature}' is not unique.");

            int open = dense.IndexOf('{', at + signature.Length);
            int depth = 0;
            for (int i = open; i < dense.Length; i++)
            {
                if (dense[i] == '{') depth++;
                else if (dense[i] == '}' && --depth == 0) return dense.Substring(open, i - open + 1);
            }

            throw new InvalidOperationException("Unbalanced braces after " + signature);
        }
    }
}
