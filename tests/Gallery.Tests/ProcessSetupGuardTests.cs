using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// ScenarioHost.PrepareProcess copies what the add-in does to WinForms before its first window, because the
    /// add-in's startup (ThisAddIn.Designer.cs) needs VSTO and compiles into no test project. A process-wide call
    /// added there and not here would make every picture render text unlike the add-in. This holds the copy to
    /// the add-in's code; it catches such a call being added, never one ceasing to run.
    /// </summary>
    public class ProcessSetupGuardTests
    {
        private static readonly Regex ProcessWideCall = new Regex(
            @"\bApplication\s*\.\s*(?<call>EnableVisualStyles|SetCompatibleTextRenderingDefault|VisualStyleState)\b");

        [Fact]
        public void The_add_in_prepares_WinForms_with_visual_styles_and_nothing_else_as_the_gallery_does()
        {
            string addIn = Path.Combine(VisualTestScanner.RepoRoot(), "mbiXaddin");
            List<string> calls = Directory.EnumerateFiles(addIn, "*.cs", SearchOption.AllDirectories)
                .Where(file => !IsBuildOutput(file))
                .SelectMany(file => ProcessWideCall.Matches(VisualTestScanner.CodeOnly(File.ReadAllText(file))).Cast<Match>())
                .Select(match => match.Groups["call"].Value)
                .Distinct()
                .ToList();

            Assert.Equal(new[] { "EnableVisualStyles" }, calls);
        }

        [Fact]
        public void A_call_in_a_comment_or_a_string_is_not_counted()
        {
            const string source = "// Application.SetCompatibleTextRenderingDefault(false);\n"
                                  + "var s = \"Application.VisualStyleState\";\n"
                                  + "Application.EnableVisualStyles();\n";

            IEnumerable<string> calls = ProcessWideCall.Matches(VisualTestScanner.CodeOnly(source)).Cast<Match>()
                .Select(match => match.Groups["call"].Value);

            Assert.Equal(new[] { "EnableVisualStyles" }, calls);
        }

        private static bool IsBuildOutput(string file)
        {
            string separator = Path.DirectorySeparatorChar.ToString();
            return file.IndexOf(separator + "obj" + separator, StringComparison.OrdinalIgnoreCase) >= 0
                   || file.IndexOf(separator + "bin" + separator, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
