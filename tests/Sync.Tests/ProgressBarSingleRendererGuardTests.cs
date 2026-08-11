using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// The text progress bar must be built in exactly ONE place.
    ///
    /// <para>
    /// It was built in two: StatusBarService and IconCommand each carried their own ten segments and
    /// their own pair of glyphs. The copies had drifted — one clamped the printed number, the other did
    /// not — and neither could be unit-tested, because both files carry COM. This asserts the drift
    /// cannot come back, and it matches on the CONSTRUCTION rather than on the glyphs, so a comment or a
    /// piece of sample output that happens to show a bar is not mistaken for a third implementation.
    /// </para>
    /// </summary>
    public class ProgressBarSingleRendererGuardTests
    {
        private const string Home = "RibbonButtonView.cs";

        [Fact]
        public void OnlyOneFileBuildsTheBar()
        {
            string src = Path.Combine(SourceTextGuard.RepoRoot(), "mbiXaddin");

            var offenders = Directory
                .EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
                .Where(f => !string.Equals(Path.GetFileName(f), Home, StringComparison.OrdinalIgnoreCase))
                .Where(f =>
                {
                    string text = File.ReadAllText(f);
                    return text.Contains("new string('" + ProgressGlyphFilled)
                        || text.Contains("new string('" + ProgressGlyphEmpty);
                })
                .Select(f => f.Substring(src.Length).TrimStart(Path.DirectorySeparatorChar))
                .OrderBy(f => f, StringComparer.Ordinal)
                .ToList();

            Assert.True(offenders.Count == 0,
                "These files build the progress bar themselves instead of calling ProgressBarText:\n  " +
                string.Join("\n  ", offenders) +
                "\nTwo hand-written copies had already drifted apart once, and neither was testable.");
        }

        // Spelled out here rather than referenced from Core.UI: this project does not link
        // RibbonButtonView.cs, and a guard that imported its constants would be checking the file
        // against itself.
        private const char ProgressGlyphFilled = '■';
        private const char ProgressGlyphEmpty = '□';

        [Fact]
        public void TheTwoSurfacesThatShowAProgressBarCallTheSharedRenderer()
        {
            // The other half: deleting the copies is only a fix if the call sites were replaced rather
            // than dropped. A status bar with no bar at all still passes the test above.
            foreach (var file in new[]
                     {
                         Path.Combine("Infrastructure", "UI", "StatusBarService.cs"),
                         Path.Combine("UI", "Commands", "IconCommand.cs"),
                     })
            {
                string code = SourceTextGuard.Dense(
                    SourceTextGuard.ReadScrubbed("mbiXaddin", file));

                Assert.True(code.IndexOf("ProgressBarText.", StringComparison.Ordinal) >= 0,
                    $"{file} no longer renders a progress bar through ProgressBarText.");
            }
        }
    }
}
