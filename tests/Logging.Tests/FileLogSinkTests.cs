using System;
using System.IO;
using mbiXaddin.Core.Diagnostics;
using mbiXaddin.Infrastructure.Logging;
using Xunit;

namespace Logging.Tests
{
    /// <summary>
    /// Covers <see cref="FileLogSink"/> (roadmap C.3) against a throwaway temp directory: it writes
    /// records at/above its min level, drops those below, formats exactly as before (padded level,
    /// exception type + stack, FATAL wording), and applies the injected scrubber. Disposing the sink
    /// flushes the queue, so the file can be read afterwards.
    /// </summary>
    public sealed class FileLogSinkTests : IDisposable
    {
        private readonly string _dir;

        public FileLogSinkTests()
            => _dir = Path.Combine(Path.GetTempPath(), "mbiX_logtests_" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            try { if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true); }
            catch { /* best effort temp cleanup */ }
        }

        private string ReadLogFile()
        {
            if (!Directory.Exists(_dir)) return string.Empty;
            var files = Directory.GetFiles(_dir, "TEST_*.log");
            return files.Length == 0 ? string.Empty : File.ReadAllText(files[0]);
        }

        [Fact]
        public void Emit_WritesRecordsAtOrAboveMinLevel()
        {
            using (var sink = new FileLogSink(Severity.Info, _dir, "TEST"))
            {
                sink.Emit(new LogRecord(DateTime.Now, Severity.Info, "Src", "hello info"));
                sink.Emit(new LogRecord(DateTime.Now, Severity.Error, "Src", "boom error"));
            }

            string content = ReadLogFile();
            Assert.Contains("hello info", content);
            Assert.Contains("boom error", content);
            Assert.Contains("[INFO ]", content);   // padded to 5
            Assert.Contains("[ERROR]", content);
            Assert.Contains("[Src]", content);
        }

        [Fact]
        public void Emit_DropsRecordsBelowMinLevel()
        {
            using (var sink = new FileLogSink(Severity.Error, _dir, "TEST"))
            {
                sink.Emit(new LogRecord(DateTime.Now, Severity.Info, "Src", "should be dropped"));
                sink.Emit(new LogRecord(DateTime.Now, Severity.Debug, "Src", "also dropped"));
                sink.Emit(new LogRecord(DateTime.Now, Severity.Error, "Src", "kept error"));
            }

            string content = ReadLogFile();
            Assert.DoesNotContain("should be dropped", content);
            Assert.DoesNotContain("also dropped", content);
            Assert.Contains("kept error", content);
        }

        [Fact]
        public void Exception_IsFormattedWithTypeAndStack()
        {
            using (var sink = new FileLogSink(Severity.Debug, _dir, "TEST"))
            {
                Exception ex;
                try { throw new InvalidOperationException("bad op"); }
                catch (Exception e) { ex = e; }
                sink.Emit(new LogRecord(DateTime.Now, Severity.Error, "Src", "failed", ex));
            }

            string content = ReadLogFile();
            Assert.Contains("EX: InvalidOperationException: bad op", content);
            Assert.Contains("[Stack]:", content);
        }

        [Fact]
        public void Critical_IsWrittenAsFatal_PreservingFileWording()
        {
            using (var sink = new FileLogSink(Severity.Debug, _dir, "TEST"))
                sink.Emit(new LogRecord(DateTime.Now, Severity.Critical, "Src", "fatal thing"));

            Assert.Contains("[FATAL]", ReadLogFile());
        }

        [Fact]
        public void InjectedScrubber_IsAppliedToMessage()
        {
            using (var sink = new FileLogSink(Severity.Info, _dir, "TEST", scrub: s => s?.Replace("secret", "***")))
                sink.Emit(new LogRecord(DateTime.Now, Severity.Info, "Src", "the secret value"));

            string content = ReadLogFile();
            Assert.Contains("the *** value", content);
            Assert.DoesNotContain("secret", content);
        }
    }
}
