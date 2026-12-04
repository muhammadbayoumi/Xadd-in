using System;
using System.Collections.Generic;
using System.IO;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Setup;
using mbiXaddin.Infrastructure.Setup;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// setup.json on disk (Infrastructure/Setup/SetupRecordStore.cs, linked). The owner's ruling of 2026-12-03
    /// on the merge gate's finding (#79, should fix): a record file that exists but cannot be read is not a
    /// legacy install. It reads as Unreadable, which resumes setup, and is never written Complete without the
    /// steps arriving. A lock is retried first, so a file another Excel is replacing at that moment does not
    /// put an existing user through setup.
    /// </summary>
    public sealed class SetupRecordStoreTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "mbiX-setup-store-" + Guid.NewGuid().ToString("N"));
        private readonly RecordingLogger _log = new RecordingLogger();

        private string RecordPath => Path.Combine(_dir, "setup.json");

        public void Dispose()
        {
            try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        private SetupRecordStore Store(Func<string, string> read = null)
            => new SetupRecordStore(RecordPath, _log, readAttempts: 3, retryDelay: TimeSpan.Zero, readAllText: read);

        [Fact]
        public void No_file_is_missing_and_the_legacy_rule_decides()
            => Assert.Equal(SetupRecordState.Missing, Store().Read().State);

        [Fact]
        public void A_written_record_reads_back()
        {
            var record = SetupRecord.Missing.Begin().WithStep(SetupStep.Icons);
            Store().Write(record);

            var back = Store().Read();

            Assert.Equal(SetupRecordState.InProgress, back.State);
            Assert.True(back.HasStep(SetupStep.Icons));
        }

        [Fact]
        public void A_damaged_file_is_unreadable_and_reading_it_changes_nothing()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(RecordPath, "{\"State\":\"InPro");

            Assert.Equal(SetupRecordState.Unreadable, Store().Read().State);
            Assert.Equal("{\"State\":\"InPro", File.ReadAllText(RecordPath));
        }

        [Fact]
        public void A_file_that_stays_locked_is_unreadable_after_every_retry()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(RecordPath, SetupRecord.Missing.Complete().Serialize());
            int calls = 0;

            var record = Store(path => { calls++; throw new IOException("The process cannot access the file."); }).Read();

            Assert.Equal(SetupRecordState.Unreadable, record.State);
            Assert.Equal(3, calls);
            Assert.Contains(_log.Warnings, w => w.Contains("unreadable"));
        }

        [Fact]
        public void A_lock_that_clears_on_a_retry_reads_the_record()
        {
            Directory.CreateDirectory(_dir);
            string text = SetupRecord.Missing.Complete().Serialize();
            File.WriteAllText(RecordPath, text);
            int calls = 0;

            var record = Store(path => ++calls == 1 ? throw new UnauthorizedAccessException("locked") : text).Read();

            Assert.Equal(SetupRecordState.Complete, record.State);
            Assert.Equal(2, calls);
        }

        private sealed class RecordingLogger : ILoggerService
        {
            public readonly List<string> Warnings = new List<string>();
            public void AddSink(ILogSink sink) { }
            public void RemoveSink(ILogSink sink) { }
            public void LogTrace(string message, string source = null) { }
            public void LogDebug(string message, string source = null) { }
            public void LogInfo(string message, string source = null) { }
            public void LogWarning(string message, string source = null) => Warnings.Add(message);
            public void LogError(string message, Exception ex = null, string source = null) { }
            public void LogCritical(string message, Exception ex = null, string source = null) { }
            public string GetBreadcrumbs() => string.Empty;
            public void Dispose() { }
        }
    }
}
