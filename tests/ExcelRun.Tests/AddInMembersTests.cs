using System.Text.RegularExpressions;
using Sync.Tests;
using Xunit;

namespace ExcelRun.Tests
{
    /// <summary>
    /// What the program reaches by name in the add-in (<c>tools/excel-run/AddIn.cs</c>; #3052). The add-in cannot be built here, so its source is read, scrubbed of
    /// comments and literals: this sees a member go, or ask for something else, and not a change of what it does. One that is red: change AddIn.cs with it.
    /// </summary>
    public class AddInMembersTests
    {
        [Theory]
        [InlineData("ShellHostServices", @"public ShellHostServices\(ILoggerService \w+, Func<Excel\.Application> \w+, Func<AddinSnapshot> \w+\)")]
        [InlineData("ShellHostServices", @"public IValidationScheduler Scheduler ")]
        [InlineData("ShellHostServices", @"public IContentHasher Hasher ")]
        [InlineData("ShellHostServices", @"public ExcelAnchorSource ExcelAnchors ")]
        [InlineData("ShellHostServices", @"internal ExcelBooks BooksOf\(ProjectFormat \w+, IWorkbookTableStore \w+, IResultSheets \w+\)")]
        [InlineData("ShellHostServices", @"internal void EndSignals\(\)")]
        [InlineData("ExcelTableStore", @"public ExcelTableStore\(Func<ShellHostServices> \w+, ILoggerService \w+, int \w+\)")]
        [InlineData("ExcelResultSheets", @"public ExcelResultSheets\(Func<ShellHostServices> \w+, ILoggerService \w+, int \w+\)")]
        [InlineData("ExcelAnchorSource", @"public WorkbookRef ForActiveWorkbook\(\)")]
        [InlineData("ExcelAnchorSource", @"public void ReleaseAll\(\)")]
        [InlineData("ExcelBooks", @"internal OpenBooks<Excel\.Workbook> Books ")]
        public void The_add_in_has_what_the_program_reaches_by_name(string type, string member)
        {
            string source = Regex.Replace(SourceTextGuard.ReadScrubbed("mbiXaddin", "PlatformBridge", type + ".cs"), @"\s+", " ");
            Assert.True(Regex.IsMatch(source, member), type + " has no member as tools/excel-run/AddIn.cs asks for: " + member);
        }
    }
}
