using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using mbi.window.webview;
using Xunit;

namespace Window.WebView.Tests
{
    /// <summary>Not beside another test: the abandoned folders are the whole program's.</summary>
    [Collection(ActiveWindowTests.Name)]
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
        public void After_the_last_folder_the_oldest_whose_browser_has_ended_is_used_again()
        {
            // Known and over, or not known.
            Process ended = Process.Start(new ProcessStartInfo("cmd.exe", "/c exit") { UseShellExecute = false, CreateNoWindow = true });
            ended.WaitForExit();
            string Next()
            {
                BrowserFolder folder = WebEngine.FreeFolder(_root);
                WebEngine.KeepAway(folder, ended);
                ended = null;
                return Path.GetFileName(folder.Path);
            }

            string other = _root + "-other";
            try
            {
                // Another engine's, and the oldest of all: it frees nothing here.
                WebEngine.KeepAway(BrowserFolder.Take(other), null);
                // Still runs, so nobody goes into its folder.
                WebEngine.KeepAway(WebEngine.FreeFolder(_root), Process.GetCurrentProcess());
                Assert.Equal(Enumerable.Range(2, 19).Concat(Enumerable.Range(2, 19)).Concat(new[] { 2, 3 }).Select(n => n.ToString()), Enumerable.Range(0, 40).Select(_ => Next()));
                Assert.Throws<IOException>(() => new FileStream(Path.Combine(other, "1", "in-use"), FileMode.Open).Dispose());
            }
            finally
            {
                WebEngine.ReleaseAbandoned();
                Directory.Delete(other, true);
            }
        }

        [Fact]
        public void Where_every_browser_still_runs_no_folder_is_free()
        {
            try
            {
                for (int i = 0; i < 20; i++) WebEngine.KeepAway(WebEngine.FreeFolder(_root), Process.GetCurrentProcess());
                Assert.Throws<IOException>(() => WebEngine.FreeFolder(_root).Dispose());
            }
            finally
            {
                WebEngine.ReleaseAbandoned();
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
