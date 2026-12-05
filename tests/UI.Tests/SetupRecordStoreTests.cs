using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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

        [Fact]
        public void The_retry_waits_long_enough_for_a_replace_to_finish()
        {
            // The wait between tries is what gives another Excel's replace time to finish. A lock that clears 5 ms
            // after the first try is read on the second at the store's own defaults; tries that did not wait would
            // all land inside it and put an existing user through setup (merge gate on #108, T4).
            Directory.CreateDirectory(_dir);
            string text = SetupRecord.Missing.Complete().Serialize();
            File.WriteAllText(RecordPath, text);
            Stopwatch sinceFirstTry = null;

            var store = new SetupRecordStore(RecordPath, _log, readAllText: path =>
            {
                if (sinceFirstTry == null) sinceFirstTry = Stopwatch.StartNew();
                if (sinceFirstTry.Elapsed < TimeSpan.FromMilliseconds(5)) throw new IOException("The process cannot access the file.");
                return text;
            });

            Assert.Equal(SetupRecordState.Complete, store.Read().State);
        }

        // ── Writing (merge gate on #108: the one write test was a first write into an empty folder) ──

        [Fact]
        public void Each_write_replaces_the_record_before_it()
        {
            // Every write after a setup's first goes through File.Replace. Lose that branch and nothing after
            // Begin is saved, Complete included, so setup runs again on every start.
            var begun = SetupRecord.Missing.Begin();

            Store().Write(begun);
            Assert.Equal(SetupRecordState.InProgress, Store().Read().State);

            Store().Write(begun.WithStep(SetupStep.Icons));
            Assert.True(Store().Read().HasStep(SetupStep.Icons));

            Store().Write(begun.WithStep(SetupStep.Icons).Complete());
            Assert.Equal(SetupRecordState.Complete, Store().Read().State);

            Assert.Equal(new[] { "setup.json" }, FilesInFolder());
            Assert.Empty(_log.Warnings);
        }

        [Fact]
        public void A_write_lands_while_another_excel_holds_its_own_temp_file()
        {
            // Every Excel on the machine shares this folder. On one fixed "setup.json.tmp", a second Excel
            // mid-write made this write fail, and a lost Complete put the user through setup again. Each write
            // has its own temp name now, as IconService's render cache does (merge gate on #108, K1).
            var icons = SetupRecord.Missing.Begin().WithStep(SetupStep.Icons);
            Store().Write(icons);

            using (new FileStream(RecordPath + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
                Store().Write(icons.Complete());

            Assert.Equal(SetupRecordState.Complete, Store().Read().State);
            Assert.Empty(_log.Warnings);
        }

        [Fact]
        public void A_write_another_excel_blocks_is_absorbed_logged_once_and_keeps_the_record_it_had()
        {
            // Another Excel reading setup.json at that instant (File.ReadAllText shares it for reading only) makes
            // the replace fail. That costs a resume next start, never a throw into the watchdog's tick or the
            // ribbon load, and it leaves no temp file behind.
            var icons = SetupRecord.Missing.Begin().WithStep(SetupStep.Icons);
            Store().Write(icons);

            using (new FileStream(RecordPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                Store().Write(icons.Complete());

            var back = Store().Read();
            Assert.Equal(SetupRecordState.InProgress, back.State);
            Assert.True(back.HasStep(SetupStep.Icons));
            Assert.Single(_log.Warnings);
            Assert.Equal(new[] { "setup.json" }, FilesInFolder());
        }

        [Fact]
        public void A_write_the_file_system_denies_is_absorbed_the_same_way()
        {
            // Access denied is File.Replace's other failure: a read-only setup.json here.
            var icons = SetupRecord.Missing.Begin().WithStep(SetupStep.Icons);
            Store().Write(icons);

            File.SetAttributes(RecordPath, FileAttributes.ReadOnly);
            try
            {
                Store().Write(icons.Complete());
            }
            finally
            {
                File.SetAttributes(RecordPath, FileAttributes.Normal);
            }

            Assert.Equal(SetupRecordState.InProgress, Store().Read().State);
            Assert.Single(_log.Warnings);
            Assert.Equal(new[] { "setup.json" }, FilesInFolder());
        }

        private string[] FilesInFolder() => Directory.GetFiles(_dir).Select(Path.GetFileName).ToArray();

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
