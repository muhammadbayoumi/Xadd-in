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
            // Microsoft shows LoadXML only on a part just added. The order of adding and deleting is ProjectDocument.Replace's, with its own tests.
            Assert.DoesNotContain("LoadXML", code);
            Assert.Contains("ProjectDocument.Replace(", code);
            Assert.Contains("\"Excel could not save the \" + name + \". Save again.\"", code);
        }
    }
}
