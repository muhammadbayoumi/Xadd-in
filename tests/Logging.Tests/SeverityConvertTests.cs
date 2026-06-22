using mbiXaddin.Core.Diagnostics;
using Xunit;

namespace Logging.Tests
{
    /// <summary>
    /// Covers <see cref="SeverityConvert"/> (roadmap P1.1): the string↔canonical-Severity bridge.
    /// Asserts the alias/variation handling folded in from the old SeverityMapper.Normalize, that
    /// TRACE/DEBUG are preserved (not collapsed to INFO), the fallback policy, and round-tripping.
    /// </summary>
    public class SeverityConvertTests
    {
        [Theory]
        [InlineData("TRACE", Severity.Trace)]
        [InlineData("DEBUG", Severity.Debug)]
        [InlineData("INFO", Severity.Info)]
        [InlineData("INFORMATION", Severity.Info)]
        [InlineData("WARN", Severity.Warn)]
        [InlineData("WARNING", Severity.Warn)]   // legacy DB spelling
        [InlineData("ERROR", Severity.Error)]
        [InlineData("ERR", Severity.Error)]
        [InlineData("CRITICAL", Severity.Critical)]
        [InlineData("FATAL", Severity.Critical)] // logger's legacy word
        public void FromText_MapsEveryKnownWord(string text, Severity expected)
        {
            Assert.Equal(expected, SeverityConvert.FromText(text));
        }

        [Theory]
        [InlineData("  warn ")]
        [InlineData("WaRn")]
        [InlineData("\tWARNING\n")]
        public void FromText_IsCaseAndWhitespaceInsensitive(string text)
        {
            Assert.Equal(Severity.Warn, SeverityConvert.FromText(text));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("nonsense")]
        public void FromText_UnknownOrEmpty_ReturnsFallback(string text)
        {
            Assert.Equal(Severity.Info, SeverityConvert.FromText(text));                 // default
            Assert.Equal(Severity.Warn, SeverityConvert.FromText(text, Severity.Warn));  // custom (display policy)
        }

        [Theory]
        [InlineData(Severity.Trace, "TRACE")]
        [InlineData(Severity.Debug, "DEBUG")]
        [InlineData(Severity.Info, "INFO")]
        [InlineData(Severity.Warn, "WARN")]
        [InlineData(Severity.Error, "ERROR")]
        [InlineData(Severity.Critical, "CRITICAL")]
        public void ToText_MapsEverySeverity(Severity severity, string expected)
        {
            Assert.Equal(expected, SeverityConvert.ToText(severity));
        }

        [Theory]
        [InlineData(Severity.Trace)]
        [InlineData(Severity.Debug)]
        [InlineData(Severity.Info)]
        [InlineData(Severity.Warn)]
        [InlineData(Severity.Error)]
        [InlineData(Severity.Critical)]
        public void ToText_FromText_RoundTrips(Severity severity)
        {
            Assert.Equal(severity, SeverityConvert.FromText(SeverityConvert.ToText(severity)));
        }

        [Theory]
        [InlineData(Severity.Trace, false)]
        [InlineData(Severity.Debug, false)]
        [InlineData(Severity.Info, false)]
        [InlineData(Severity.Warn, false)]
        [InlineData(Severity.Error, true)]
        [InlineData(Severity.Critical, true)]
        public void IsErrorLevel_TrueForErrorAndAbove(Severity severity, bool expected)
        {
            Assert.Equal(expected, SeverityConvert.IsErrorLevel(severity));
        }
    }
}
