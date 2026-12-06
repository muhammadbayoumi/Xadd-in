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
    /// on one side and not the other would make every picture render text unlike the add-in. This holds the two
    /// sides' code to the same calls; it catches a call added or removed on either side, never one ceasing to run.
    /// </summary>
    public class ProcessSetupGuardTests
    {
        private static readonly Regex ProcessWideCall = new Regex(
            @"\bApplication\s*\.\s*(?<call>EnableVisualStyles|SetCompatibleTextRenderingDefault|VisualStyleState)\b");

        [Fact]
        public void The_gallery_makes_the_process_wide_WinForms_calls_the_add_in_makes_and_no_other()
        {
            List<string> addIn = ProcessWideCalls("mbiXaddin");
            List<string> gallery = ProcessWideCalls(Path.Combine("tools", "gallery"));

            // The add-in turns visual styles on (ThisAddIn.Designer.cs): finding nothing there means the scan broke.
            Assert.NotEmpty(addIn);
            Assert.Equal(addIn, gallery);
        }

        private static List<string> ProcessWideCalls(string folder)
        {
            string root = Path.Combine(VisualTestScanner.RepoRoot(), folder);
            return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(file => !IsBuildOutput(file))
                .SelectMany(file => ProcessWideCall.Matches(VisualTestScanner.CodeOnly(File.ReadAllText(file))).Cast<Match>())
                .Select(match => match.Groups["call"].Value)
                .Distinct()
                .OrderBy(call => call, StringComparer.Ordinal)
                .ToList();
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
