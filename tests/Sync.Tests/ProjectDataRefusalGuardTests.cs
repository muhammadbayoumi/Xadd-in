using System.IO;
using Xunit;

namespace Sync.Tests
{
    /// <summary>Excel's refusal of a project's document, which only a running Excel can give, keeps the owner's words (#3196).</summary>
    public class ProjectDataRefusalGuardTests
    {
        [Fact]
        public void ARefusedDocumentSaysWhatWasNotSaved()
        {
            string code = File.ReadAllText(Path.Combine(SourceTextGuard.RepoRoot(), "mbiXaddin", "PlatformBridge", "ExcelOpenBook.cs"));
            Assert.Contains("\"LoadXML\"", code);
            Assert.Contains("\"Excel could not save the \" + name + \". Save again.\"", code);
        }
    }
}
