using System;
using System.IO;
using System.Linq;
using mbi.window.webview;
using Xunit;

namespace Window.WebView.Tests
{
    public class BrowserFolderTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "mbi-webview-" + Guid.NewGuid().ToString("N"));

        public void Dispose() => Directory.Delete(_root, true);

        [Fact]
        public void Each_program_takes_the_first_folder_nobody_holds()
        {
            BrowserFolder[] held = Enumerable.Range(1, 20).Select(_ => BrowserFolder.Take(_root)).ToArray();
            try
            {
                Assert.Equal(Enumerable.Range(1, 20).Select(n => Path.Combine(_root, n.ToString())), held.Select(f => f.Path));
                Assert.Throws<IOException>(() => BrowserFolder.Take(_root).Dispose());

                File.WriteAllText(Path.Combine(held[4].Path, "kept"), "");
                held[4].Dispose();
                held[4].Dispose();
                held[4] = BrowserFolder.Take(_root);
                Assert.Equal(Path.Combine(_root, "5"), held[4].Path);
                Assert.True(File.Exists(Path.Combine(held[4].Path, "kept")));
            }
            finally
            {
                foreach (BrowserFolder folder in held) folder.Dispose();
            }
        }

        [Fact]
        public void A_folder_that_cannot_be_written_is_an_error_at_once()
        {
            Assert.Throws<ArgumentNullException>(() => BrowserFolder.Take(null));
            string file = Path.Combine(_root, "1", "in-use");
            Directory.CreateDirectory(file); // a folder where the file should be: access is denied
            Assert.Throws<UnauthorizedAccessException>(() => BrowserFolder.Take(_root).Dispose());
            Assert.False(Directory.Exists(Path.Combine(_root, "2")));
        }
    }
}
