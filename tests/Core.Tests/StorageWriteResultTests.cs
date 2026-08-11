using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Storage;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// A write must say whether it wrote.
    ///
    /// <para>
    /// <c>WriteBytesAsync</c> returned <c>Task</c> and began with a guard that returns early — writing
    /// nothing and reporting nothing — when the storage layer is not operational or the input is empty.
    /// <c>IconService</c> awaited it and then unconditionally counted a download and evicted the RAM
    /// cache. So on a machine where storage is disabled (full disk, denied permissions) the sequence was:
    /// no file written, the download counted as a success, the cache dropped, and the manifest version
    /// advanced — and the NEXT session believed those icons were already on disk.
    /// </para>
    /// <para>
    /// The truth was being computed and discarded twice: the retry policy already returns a bool, and
    /// both AtomicWriteAsync and WriteBytesAsync dropped it by declaring <c>Task</c>. The fix is to
    /// plumb the value that already exists, not to invent new logic.
    /// </para>
    /// </summary>
    public class StorageWriteResultTests : IDisposable
    {
        private sealed class NullLog : ILoggerService
        {
            public void AddSink(ILogSink sink) { }
            public void RemoveSink(ILogSink sink) { }
            public void LogTrace(string m, string s = null) { }
            public void LogDebug(string m, string s = null) { }
            public void LogInfo(string m, string s = null) { }
            public void LogWarning(string m, string s = null) { }
            public void LogError(string m, Exception e = null, string s = null) { }
            public void LogCritical(string m, Exception e = null, string s = null) { }
            public string GetBreadcrumbs() => string.Empty;
            public void Dispose() { }
        }

        private readonly string _dir = Path.Combine(
            Path.GetTempPath(), "mbix-storage-tests", Guid.NewGuid().ToString("N"));

        public StorageWriteResultTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch { /* temp dir */ }
        }

        private string PathIn(string name) => Path.Combine(_dir, name);

        [Fact]
        public async Task A_write_that_never_happened_reports_false()
        {
            // Not initialised, so IsOperational is false — the exact state a machine with a full disk or
            // denied AppData permissions boots into.
            var storage = new StorageService(new NullLog());
            Assert.False(storage.IsOperational, "Fixture assumption: an uninitialised store is inert.");

            bool wrote = await storage.WriteBytesAsync(PathIn("a.bin"), new byte[] { 1, 2, 3 });

            Assert.False(wrote,
                "WriteBytesAsync returned success for a write it never performed. IconService counts " +
                "that as a downloaded file, evicts the cache and advances the manifest version — so the " +
                "next session believes icons are on disk that are not.");

            Assert.False(File.Exists(PathIn("a.bin")));
        }

        [Fact]
        public async Task A_write_that_happened_reports_true_and_leaves_the_bytes()
        {
            var storage = new StorageService(new NullLog());
            storage.Initialize();

            var payload = new byte[] { 9, 8, 7, 6 };
            bool wrote = await storage.WriteBytesAsync(PathIn("b.bin"), payload);

            Assert.True(wrote);
            Assert.Equal(payload, File.ReadAllBytes(PathIn("b.bin")));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task An_unusable_path_reports_false(string path)
        {
            var storage = new StorageService(new NullLog());
            storage.Initialize();

            Assert.False(await storage.WriteBytesAsync(path, new byte[] { 1 }));
        }

        [Fact]
        public async Task Empty_content_reports_false_rather_than_a_silent_no_op()
        {
            // Zero bytes is refused by the existing guard. Refusing is defensible; refusing SILENTLY,
            // while the caller counts a success, is not.
            var storage = new StorageService(new NullLog());
            storage.Initialize();

            Assert.False(await storage.WriteBytesAsync(PathIn("c.bin"), new byte[0]));
            Assert.False(await storage.WriteBytesAsync(PathIn("d.bin"), null));
            Assert.False(File.Exists(PathIn("c.bin")));
        }
    }
}
