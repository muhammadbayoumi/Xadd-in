using System;
using System.IO;
using Xunit;
using mbiXaddin.Infrastructure.Services;

namespace Sync.Tests
{
    /// <summary>
    /// Verifies the temp-file resource contract behind streamed ingestion (defect #7): Dispose deletes the
    /// staged file, is idempotent, never throws (a locked file routes to the error hook and is left for the
    /// startup sweep), and a missing file is a no-op.
    /// </summary>
    public class StagedSourceFileTests
    {
        private static string NewTempPath() =>
            Path.Combine(Path.GetTempPath(), "mbix_staged_test_" + Guid.NewGuid().ToString("N") + ".tmp");

        [Fact]
        public void Dispose_DeletesExistingFile()
        {
            string path = NewTempPath();
            File.WriteAllText(path, "payload");
            Assert.True(File.Exists(path));

            new StagedSourceFile(path).Dispose();

            Assert.False(File.Exists(path));
        }

        [Fact]
        public void Dispose_MissingFile_NoThrow()
        {
            string path = NewTempPath(); // never created
            var ex = Record.Exception(() => new StagedSourceFile(path).Dispose());
            Assert.Null(ex);
        }

        [Fact]
        public void Dispose_IsIdempotent_AndDeletesOnce()
        {
            string path = NewTempPath();
            File.WriteAllText(path, "payload");

            var staged = new StagedSourceFile(path);
            staged.Dispose();
            Assert.False(File.Exists(path));

            // Re-create at the same path; a second Dispose must NOT delete it (already disposed → no-op).
            File.WriteAllText(path, "again");
            staged.Dispose();
            Assert.True(File.Exists(path));

            File.Delete(path); // cleanup
        }

        [Fact]
        public void Dispose_LockedFile_InvokesErrorHook_DoesNotThrow()
        {
            string path = NewTempPath();
            Exception captured = null;

            using (var _ = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                // File is exclusively locked → File.Delete throws; the hook must catch it, not propagate.
                var staged = new StagedSourceFile(path, ex => captured = ex);
                var thrown = Record.Exception(() => staged.Dispose());
                Assert.Null(thrown);
            }

            Assert.NotNull(captured); // delete failed while locked → hook fired
            File.Delete(path);        // now unlocked — cleanup
        }

        [Fact]
        public void FilePath_IsExposed()
        {
            string path = NewTempPath();
            Assert.Equal(path, new StagedSourceFile(path).FilePath);
        }

        [Fact]
        public void NullPath_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new StagedSourceFile(null));
        }
    }
}
