using System;
using System.IO;
using System.Linq;
using Xunit;
using mbiXaddin.Core;

namespace Core.Tests
{
    /// <summary>
    /// Verifies the startup staging sweep behind streamed ingestion (defect #7): every file in the folder is
    /// cleared, a missing/empty path is a safe no-op, and a locked file is skipped while the rest are still
    /// deleted (best-effort — one stuck file can never block startup).
    /// </summary>
    public class PathsSweepTests
    {
        private static string NewTempDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "mbix_sweep_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        [Fact]
        public void SweepStagingDir_DeletesAllFiles()
        {
            string dir = NewTempDir();
            try
            {
                for (int i = 0; i < 5; i++)
                    File.WriteAllText(Path.Combine(dir, $"orphan_{i}.tmp"), "x");

                Paths.SweepStagingDir(dir);

                Assert.Empty(Directory.EnumerateFiles(dir));
            }
            finally { Directory.Delete(dir, recursive: true); }
        }

        [Fact]
        public void SweepStagingDir_MissingDir_NoThrow()
        {
            string dir = Path.Combine(Path.GetTempPath(), "mbix_sweep_absent_" + Guid.NewGuid().ToString("N"));
            var ex = Record.Exception(() => Paths.SweepStagingDir(dir));
            Assert.Null(ex);
        }

        [Fact]
        public void SweepStagingDir_NullOrEmpty_NoThrow()
        {
            Assert.Null(Record.Exception(() => Paths.SweepStagingDir(null)));
            Assert.Null(Record.Exception(() => Paths.SweepStagingDir("")));
        }

        [Fact]
        public void SweepStagingDir_LockedFileSkipped_OthersStillDeleted()
        {
            string dir = NewTempDir();
            string locked = Path.Combine(dir, "locked.tmp");
            string free1 = Path.Combine(dir, "free1.tmp");
            string free2 = Path.Combine(dir, "free2.tmp");
            File.WriteAllText(free1, "x");
            File.WriteAllText(free2, "x");

            try
            {
                using (var _ = new FileStream(locked, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var ex = Record.Exception(() => Paths.SweepStagingDir(dir));
                    Assert.Null(ex); // best-effort: never throws

                    Assert.False(File.Exists(free1)); // the free files were still cleared
                    Assert.False(File.Exists(free2));
                    Assert.True(File.Exists(locked));  // the locked one was skipped
                }
            }
            finally { Directory.Delete(dir, recursive: true); }
        }
    }
}
