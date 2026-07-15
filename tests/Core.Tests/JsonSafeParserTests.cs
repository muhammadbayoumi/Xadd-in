using System;
using System.Collections.Generic;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Utils;
using mbiXaddin.Infrastructure.Logging;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Characterizes JsonSafeParser (assessment finding #20): the single funnel every entity _RAW config
    /// bag flows through. Pins the deliberate error-handling policy so a future change to it is intentional:
    /// null/whitespace and the JSON literal "null" yield new T() silently; a malformed string logs exactly
    /// one warning with an 80-char truncated preview; and TryDeserialize falls back to a WHOLE default T on
    /// a single member-type mismatch (the documented "one bad token empties the entire bag" behavior).
    /// </summary>
    public class JsonSafeParserTests
    {
        private sealed class Bag
        {
            public int Width { get; set; }
            public string Name { get; set; }
        }

        // ---- TryParse (string -> T) ----

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void TryParse_NullOrWhitespace_ReturnsNewT_WithoutLogging(string raw)
        {
            var logger = new RecordingLogger();
            Bag result = JsonSafeParser.TryParse<Bag>(raw, "ENT", "FIELD", logger);

            Assert.NotNull(result);
            Assert.Equal(0, result.Width);
            Assert.Null(result.Name);
            Assert.Empty(logger.Warnings);
        }

        [Fact]
        public void TryParse_ValidJson_Deserializes_WithoutLogging()
        {
            var logger = new RecordingLogger();
            Bag result = JsonSafeParser.TryParse<Bag>("{\"Width\":5,\"Name\":\"x\"}", "ENT", "FIELD", logger);

            Assert.Equal(5, result.Width);
            Assert.Equal("x", result.Name);
            Assert.Empty(logger.Warnings);
        }

        [Fact]
        public void TryParse_JsonNullLiteral_ReturnsNewT_NotNull()
        {
            Bag result = JsonSafeParser.TryParse<Bag>("null", "ENT", "FIELD");
            Assert.NotNull(result);
            Assert.Equal(0, result.Width);
        }

        [Fact]
        public void TryParse_Malformed_ReturnsNewT_AndLogsExactlyOneWarningWithContext()
        {
            var logger = new RecordingLogger();
            Bag result = JsonSafeParser.TryParse<Bag>("{\"Width\":", "ENT-1", "EXPORT_CONFIG", logger);

            Assert.NotNull(result);
            Assert.Equal(0, result.Width);
            Assert.Single(logger.Warnings);
            Assert.Contains("ENT-1", logger.Warnings[0].Message);
            Assert.Contains("EXPORT_CONFIG", logger.Warnings[0].Message);
            Assert.Equal("JsonSafeParser", logger.Warnings[0].Source);
        }

        [Fact]
        public void TryParse_MalformedLongJson_TruncatesPreviewWithEllipsis()
        {
            var logger = new RecordingLogger();
            string longRaw = "{" + new string('x', 120);   // invalid JSON, well over the 80-char preview
            JsonSafeParser.TryParse<Bag>(longRaw, "ENT", "FIELD", logger);

            Assert.Single(logger.Warnings);
            Assert.Contains("...", logger.Warnings[0].Message);
        }

        [Fact]
        public void TryParse_NullContext_UsesUnknownPlaceholders()
        {
            var logger = new RecordingLogger();
            JsonSafeParser.TryParse<Bag>("{bad", null, null, logger);

            Assert.Single(logger.Warnings);
            Assert.Contains("<unknown>", logger.Warnings[0].Message);
        }

        // ---- TryDeserialize (JObject -> T) ----

        [Fact]
        public void TryDeserialize_Null_ReturnsNewT_WithoutLogging()
        {
            var logger = new RecordingLogger();
            Bag result = JsonSafeParser.TryDeserialize<Bag>(null, logger: logger);

            Assert.NotNull(result);
            Assert.Empty(logger.Warnings);
        }

        [Fact]
        public void TryDeserialize_EmptyObject_ReturnsNewT_WithoutLogging()
        {
            var logger = new RecordingLogger();
            Bag result = JsonSafeParser.TryDeserialize<Bag>(new JObject(), logger: logger);

            Assert.NotNull(result);
            Assert.Equal(0, result.Width);
            Assert.Empty(logger.Warnings);
        }

        [Fact]
        public void TryDeserialize_ValidObject_MapsValues()
        {
            Bag result = JsonSafeParser.TryDeserialize<Bag>(
                JObject.Parse("{\"Width\":7,\"Name\":\"n\"}"));

            Assert.Equal(7, result.Width);
            Assert.Equal("n", result.Name);
        }

        [Fact]
        public void TryDeserialize_OneTypeMismatchedMember_FallsBackToWholeDefault_AndWarns()
        {
            var logger = new RecordingLogger();
            // Width is not an int here; Name IS valid — the whole bag must still default (Name dropped).
            Bag result = JsonSafeParser.TryDeserialize<Bag>(
                JObject.Parse("{\"Width\":\"not-an-int\",\"Name\":\"keep\"}"),
                context: "PRESET-A", targetBag: "Export", logger: logger);

            Assert.Equal(0, result.Width);
            Assert.Null(result.Name);          // the valid Name is discarded — whole-and-silent fallback
            Assert.Single(logger.Warnings);
            Assert.Contains("ERR_FORMAT", logger.Warnings[0].Message);
            Assert.Contains(nameof(Bag), logger.Warnings[0].Message);
            Assert.Contains("PRESET-A", logger.Warnings[0].Message);
            Assert.Contains("Export", logger.Warnings[0].Message);
        }

        private sealed class RecordingLogger : ILoggerService
        {
            public readonly List<(string Message, string Source)> Warnings = new List<(string, string)>();

            public void LogWarning(string message, string source = null) => Warnings.Add((message, source));

            public void AddSink(ILogSink sink) { }
            public void RemoveSink(ILogSink sink) { }
            public void LogTrace(string message, string source = null) { }
            public void LogDebug(string message, string source = null) { }
            public void LogInfo(string message, string source = null) { }
            public void LogError(string message, Exception ex = null, string source = null) { }
            public void LogCritical(string message, Exception ex = null, string source = null) { }
            public string GetBreadcrumbs() => string.Empty;
            public void Dispose() { }
        }
    }
}
