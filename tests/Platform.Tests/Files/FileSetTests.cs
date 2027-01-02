using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using mbi.platform.files;
using Xunit;

namespace Platform.Tests.Files
{
    public sealed class FileSetTests : IDisposable
    {
        private readonly string _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;

        public void Dispose() => Directory.Delete(_folder, true);

        private string At(string name) => Path.Combine(_folder, name);

        /// <summary>Stop after choosing the backup still precedes the first move.</summary>
        [Fact]
        public void StopAtFirstMove()
        {
            File.WriteAllText(At("old"), "before");
            using var stop = new CancellationTokenSource();
            Assert.Throws<OperationCanceledException>(() => FileSet.Write("Sample", new[] { Target("old") },
                stop.Token, File.Replace, _ => { stop.Cancel(); return At("backup"); }));
            Assert.Equal("before", File.ReadAllText(At("old")));
            Only("old");
        }

        /// <summary>Once a move starts, finish the set even if the window closes.</summary>
        [Fact]
        public void StopAfterFirstMove()
        {
            File.WriteAllText(At("a"), "before");
            using var stop = new CancellationTokenSource();
            FileSet.Write("Sample", new[] { Target("a"), Target("b") }, stop.Token, (temp, name, backup) =>
            {
                File.Replace(temp, name, backup);
                stop.Cancel();
            });
            Only("a", "b");
            Assert.Equal(File.ReadAllBytes(At("a")), File.ReadAllBytes(At("b")));
        }

        /// <summary>Hold the first writer between moves. Another folder is independent, and rollback releases the lock.</summary>
        [Fact]
        public async System.Threading.Tasks.Task ConcurrentCommits()
        {
            File.WriteAllText(At("old"), "before");
            var other = Directory.CreateDirectory(At("other")).FullName;
            using var entered = new ManualResetEventSlim();
            using var resume = new ManualResetEventSlim();
            var first = System.Threading.Tasks.Task.Run(() => Assert.Throws<IOException>(() =>
                FileSet.Write("Sample", new[] { Target("new"), Target("old") }, CancellationToken.None, (_, _, _) =>
                {
                    entered.Set();
                    if (!resume.Wait(TimeSpan.FromSeconds(15))) throw new TimeoutException();
                    throw new IOException("Interrupted");
                })));
            var second = new[] { Target("new", s => s.WriteByte(2)) };
            try
            {
                Assert.True(entered.Wait(TimeSpan.FromSeconds(15)));
                FileSet.Write("Sample", new[] { Target(Path.Combine(other, "new")) }, CancellationToken.None);
                Assert.True(File.Exists(Path.Combine(other, "new")));
                var error = Assert.Throws<IOException>(() => FileSet.Write("Sample", second, FileSet.Replaced(second), CancellationToken.None));
                Assert.Equal("Another export is writing to " + _folder + ". Wait until it finishes, then export again.", error.Message);
            }
            finally { resume.Set(); await first; }
            Assert.False(File.Exists(At("new")));
            FileSet.Write("Sample", second, CancellationToken.None);
            Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(At("new")));
            Assert.Equal("before", File.ReadAllText(At("old")));
        }
        private KeyValuePair<string, Action<Stream>> Target(string name, Action<Stream> write = null) =>
            new(At(name), write ?? (stream => stream.WriteByte(1)));

        private void Only(params string[] names) =>
            Assert.Equal(names.Select(At).OrderBy(p => p), Directory.GetFileSystemEntries(_folder).OrderBy(p => p));

        /// <summary>A new destination at any point remains the user's file.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void ArrivalAfterQuestionRollsBack(int when)
        {
            var original = new byte[] { 0, 255, 42 };
            var arrival = new byte[] { 5, 8, 13 };
            File.WriteAllBytes(At("old"), original);
            void Arrive() => File.WriteAllBytes(At("late.pdf"), arrival);
            var files = new[] { Target("new"), Target("old"), Target("late.pdf", s =>
            {
                s.WriteByte(1);
                if (when == 1) Arrive();
            }) };
            var approved = FileSet.Replaced(files);
            if (when == 0) Arrive();
            bool replaced = false;
            void Replace(string temp, string path, string backup)
            {
                File.Replace(temp, path, backup);
                replaced = true;
                if (when == 2 && path == At("old")) Arrive();
            }
            var error = Assert.Throws<IOException>(() =>
                FileSet.Write("Sample", files, CancellationToken.None, Replace, approved: approved));
            Assert.Equal(when == 2, replaced);
            Assert.Equal("late.pdf appeared during export. Nothing changed. Export again.", error.Message);
            Only("old", "late.pdf");
            Assert.Equal(original, File.ReadAllBytes(At("old")));
            Assert.Equal(arrival, File.ReadAllBytes(At("late.pdf")));
        }

        /// <summary>Approval names are absolute and case insensitive, and missing files can be created.</summary>
        [Fact]
        public void ApprovedPathsCanDisappear()
        {
            File.WriteAllText(At("a"), "old");
            File.WriteAllText(At("b"), "gone");
            var files = new[] { Target("a"), Target("b") };
            var approved = FileSet.Replaced(files).Select(path => path.ToUpperInvariant()).ToArray();
            File.Delete(At("b"));
            FileSet.Write("Sample", files, approved, CancellationToken.None);
            Only("a", "b");
            foreach (var file in files) Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(file.Key));
        }

        [Fact]
        public void WriteAll_ALaterMoveFails_TheEarlierNewFileIsGone()
        {
            // With no earlier file, the first file moved is deleted when the second cannot take its name: here a folder holds it.
            string first = Path.Combine(_folder, "a.dwg");
            string second = Path.Combine(_folder, "a.dxf");
            Directory.CreateDirectory(second);
            var targets = new[]
            {
                new KeyValuePair<string, Action<Stream>>(first, stream => stream.WriteByte(1)),
                new KeyValuePair<string, Action<Stream>>(second, stream => stream.WriteByte(2)),
            };

            var error = Assert.ThrowsAny<IOException>(() => FileSet.Write("Sample", targets, CancellationToken.None));
            Assert.StartsWith("a.dxf" + Environment.NewLine, error.Message);

            Assert.Empty(Directory.GetFiles(_folder));
            Assert.Equal(new[] { second }, Directory.GetDirectories(_folder));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void WritesInOrder_AndRemovesBackups(bool replace)
        {
            if (replace) File.WriteAllText(At("a"), "old");
            int next = 0;
            var files = new[] { Target("a", s => s.WriteByte((byte)++next)), Target("b", s =>
            {
                Assert.Matches(@"^~a\.[0-9a-f]{8}\.tmp$", Path.GetFileName(Assert.Single(Directory.GetFiles(_folder, "~a.*"))));
                Assert.False(File.Exists(At("b")));
                if (replace) Assert.Equal("old", File.ReadAllText(At("a")));
                else Assert.False(File.Exists(At("a")));
                s.WriteByte((byte)++next);
            }) };
            FileSet.Write("Sample", files, CancellationToken.None);
            Only("a", "b");
            Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(At("a")));
            Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(At("b")));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void SecondLockedOrReadOnly_RestoresFirstAndNamesSecond(bool readOnly)
        {
            File.WriteAllText(At("a"), "first");
            File.WriteAllText(At("b"), "second");
            if (readOnly) File.SetAttributes(At("b"), FileAttributes.ReadOnly);
            try
            {
                using var held = readOnly ? null : File.Open(At("b"), FileMode.Open, FileAccess.Read, FileShare.None);
                var files = new[] { Target("a"), Target("b"), Target("c") };
                var error = Assert.Throws<IOException>(() => FileSet.Write("Sample", files, CancellationToken.None));
                Assert.Equal("Sample could not replace b. If it is open in another program, close it there, then export again. Nothing was written.", error.Message);
            }
            finally { File.SetAttributes(At("b"), FileAttributes.Normal); }
            Only("a", "b");
            Assert.Equal("first", File.ReadAllText(At("a")));
            Assert.Equal("second", File.ReadAllText(At("b")));
        }

        [Fact]
        public void DiskFullDuringThirdWrite_DiscardsPartialFiles()
        {
            File.WriteAllText(At("a"), "old");
            var full = new IOException("Disk full", unchecked((int)0x80070070));
            var files = new[] { Target("a"), Target("b"), Target("third.pdf", s => { s.WriteByte(3); throw full; }) };
            var error = Assert.Throws<IOException>(() => FileSet.Write("Sample", files, CancellationToken.None));
            Assert.Contains("third.pdf", error.Message);
            Assert.Contains(full.Message, error.Message);
            Assert.Equal("third.pdf" + Environment.NewLine + full.Message, error.Message);
            Only("a");
            Assert.Equal("old", File.ReadAllText(At("a")));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void StopBeforeEachWriteOrFirstMove_LeavesFolderUntouched(int after)
        {
            File.WriteAllText(At("a"), "old");
            using var stop = new CancellationTokenSource();
            int count = 0;
            if (after == 0) stop.Cancel();
            void Write(Stream stream) { stream.WriteByte(1); if (++count == after) stop.Cancel(); }
            var files = new[] { Target("a", Write), Target("b", Write) };
            Assert.Throws<OperationCanceledException>(() => FileSet.Write("Sample", files, stop.Token));
            Assert.Equal(after, count);
            Only("a");
            Assert.Equal("old", File.ReadAllText(At("a")));
        }

        [Fact]
        public void StagingDenied_NamesFileFirst()
        {
            var files = new[] { Target("a"), Target("b", _ => throw new UnauthorizedAccessException("Denied")) };
            var error = Assert.Throws<IOException>(() => FileSet.Write("Sample", files, CancellationToken.None));
            Assert.Equal("b" + Environment.NewLine + "Denied", error.Message);
            Only();
        }

        [Fact]
        public void WriteUsesOriginalPathsEvenIfWriterChangesList()
        {
            File.WriteAllText(At("other"), "unchanged");
            var files = new[] { Target("a"), Target("b") };
            files[0] = Target("a", s => { files[1] = Target("other"); s.WriteByte(2); });
            FileSet.Write("Sample", files, CancellationToken.None);
            Assert.Equal("unchanged", File.ReadAllText(At("other")));
            Only("a", "b", "other");
            Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(At("b")));
        }

        [Fact]
        public void QueriesResolveFullPaths()
        {
            File.WriteAllText(At("a.pdf"), "old");
            var files = new[] { Target(Path.Combine(".", "a.pdf")) };
            Assert.Empty(FileSet.Left(_folder, "", new[] { ".pdf" }, files));
            Assert.Equal(new[] { At("a.pdf") }, FileSet.Replaced(files));
        }

        [Fact]
        public void DuplicateBeforeAnyWriter()
        {
            bool called = false;
            var files = new[] { Target("a", _ => called = true), Target("A") };
            Assert.Throws<ArgumentException>(() => FileSet.Write("Sample", files, CancellationToken.None));
            Assert.False(called);
            Only();
        }

        [Fact]
        public void MissingFolderIsNamedAndNeverCreated()
        {
            var files = new[] { Target("a"), Target(Path.Combine("gone", "b")) };
            var error = Assert.Throws<DirectoryNotFoundException>(() => FileSet.Write("Sample", files, CancellationToken.None));
            Assert.Contains("gone", error.Message);
            Only();
        }

        [Fact]
        public void QueriesIgnoreOtherNamesAndLeaveCrashFilesAlone()
        {
            string[] names = { "Set-z.PDF", "set-A.dwg", "Set-b.pdf", "Set-a.txt", "Other.pdf", "~Set-a.pdf", "~Set-b.pdf.12345678.tmp" };
            foreach (string name in names) File.WriteAllText(At(name), "old");
            var files = new[] { Target("Set-B.pdf"), Target("Set-new.pdf") };
            Assert.Equal(new[] { At("Set-B.pdf") }, FileSet.Replaced(files));
            var endings = new[] { ".pdf", ".dwg" };
            Assert.Equal(new[] { "set-A.dwg", "Set-z.PDF" }, FileSet.Left(_folder, "Set-", endings, files));
            Assert.DoesNotContain("~Set-a.pdf", FileSet.Left(_folder, "", endings, files));
            Only(names);
            FileSet.Write("Sample", new[] { Target("Set-b.pdf") }, CancellationToken.None);
            Only(names);
            Assert.Equal("old", File.ReadAllText(At(names.Last())));
            foreach (string name in names.Where(n => n != "Set-b.pdf"))
                Assert.Equal("old", File.ReadAllText(At(name)));
        }

        [Fact]
        public void PartialReplaceThroughWrite_RestoresBothOriginals()
        {
            File.WriteAllText(At("a"), "first");
            File.WriteAllText(At("b"), "second");
            File.WriteAllText(At("c"), "third");
            var files = new[] { Target("a"), Target("b"), Target("c") };
            var error = Assert.Throws<IOException>(() => FileSet.Write("Sample", files, CancellationToken.None,
                (temp, name, backup) =>
                {
                    if (name == At("a")) File.Replace(temp, name, backup);
                    else
                    {
                        File.Move(name, backup);
                        throw new IOException();
                    }
                }));
            Assert.EndsWith("Nothing was written.", error.Message);
            Only("a", "b", "c");
            Assert.Equal("first", File.ReadAllText(At("a")));
            Assert.Equal("second", File.ReadAllText(At("b")));
            Assert.Equal("third", File.ReadAllText(At("c")));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void UnseenBackupThroughWrite_ReportsRecoveryPath(bool returned)
        {
            File.WriteAllText(At("a"), "first");
            File.WriteAllText(At("b"), "second");
            string expected = null;
            var files = new[] { Target("a"), Target("b") };
            var error = Assert.Throws<IOException>(() => FileSet.Write("Sample", files, CancellationToken.None,
                (temp, name, backup) =>
                {
                    if (name == At("b")) throw new IOException();
                    expected = backup;
                    File.Move(name, At("offline"));
                    if (!returned) throw new IOException();
                    File.Move(temp, name);
                }));
            Assert.Contains("a was not put back. Your earlier copy is here: " + expected, error.Message);
            Assert.DoesNotContain("Nothing was written.", error.Message);
            Assert.DoesNotContain("b was not put back", error.Message);
            Assert.Equal("second", File.ReadAllText(At("b")));
            Assert.Equal("first", File.ReadAllText(At("offline")));
        }

        [Fact]
        public void LockedNewFileThroughWrite_ReportsIncompleteRollback()
        {
            File.WriteAllText(At("b"), "second");
            var files = new[] { Target("a"), Target("b") };
            FileStream held = null;
            try
            {
                var error = Assert.Throws<IOException>(() => FileSet.Write("Sample", files, CancellationToken.None,
                    (temp, name, backup) =>
                    {
                        held = File.OpenRead(At("a"));
                        throw new IOException();
                    }));
                Assert.StartsWith("Sample could not replace b.", error.Message);
                Assert.EndsWith("a was written and could not be removed.", error.Message);
                Assert.DoesNotContain("Nothing was written.", error.Message);
            }
            finally { held?.Dispose(); }
            Only("a", "b");
            Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(At("a")));
            Assert.Equal("second", File.ReadAllText(At("b")));
        }

        [Fact]
        public void OccupiedBackupThroughWrite_NeverRestoresUnrelatedFile()
        {
            File.WriteAllText(At("a"), "original");
            File.WriteAllText(At("occupied"), "unrelated");
            var candidates = new Queue<string>(new[] { At("occupied"), At("free") });
            var error = Assert.Throws<IOException>(() => FileSet.Write("Sample", new[] { Target("a") },
                CancellationToken.None, (temp, name, backup) => throw new IOException(), _ => candidates.Dequeue()));
            Assert.EndsWith("Nothing was written.", error.Message);
            Assert.Equal("original", File.ReadAllText(At("a")));
            Assert.Equal("unrelated", File.ReadAllText(At("occupied")));
            Assert.Empty(candidates);
            Only("a", "occupied");
        }

        [Fact]
        public void RestoreAfterPartialReplace_MovesBackupIntoVacantName()
        {
            File.WriteAllText(At("backup"), "old");
            FileSet.RollBack(new[] { new FileSet.Move(At("a"), At("backup")) }, Array.Empty<string>(), new IOException());
            Only("a");
            Assert.Equal("old", File.ReadAllText(At("a")));
        }

        [Fact]
        public void FailedRestore_ReportsBackupAndStillRestoresOtherFile()
        {
            File.WriteAllText(At("backup"), "old");
            File.WriteAllText(At("a"), "new");
            File.WriteAllText(At("b"), "new b");
            File.WriteAllText(At("backup-b"), "old b");
            File.WriteAllText(At("temp"), "partial");
            var moved = new[]
            {
                new FileSet.Move(At("b"), At("backup-b")),
                new FileSet.Move(At("a"), At("backup"))
            };
            using (File.Open(At("a"), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var error = Assert.Throws<IOException>(() =>
                    FileSet.RollBack(moved, new[] { At("temp") }, new IOException("Original error")));
                Assert.Equal("Original error" + Environment.NewLine +
                    "a was not put back. Your earlier copy is here: " + At("backup"), error.Message);
            }
            Only("a", "backup", "b");
            Assert.Equal("old", File.ReadAllText(At("backup")));
            Assert.Equal("new", File.ReadAllText(At("a")));
            Assert.Equal("old b", File.ReadAllText(At("b")));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void CleanupCannotDeleteTemp_LeavesItAndContinues(bool readOnly)
        {
            File.WriteAllText(At("held"), "partial");
            File.WriteAllText(At("other"), "partial");
            if (readOnly) File.SetAttributes(At("held"), FileAttributes.ReadOnly);
            try
            {
                using var held = readOnly ? null : File.OpenRead(At("held"));
                FileSet.RollBack(Array.Empty<FileSet.Move>(), new[] { At("held"), At("other") }, new IOException());
                Only("held");
            }
            finally { File.SetAttributes(At("held"), FileAttributes.Normal); }
        }
    }
}
