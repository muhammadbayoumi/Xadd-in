using mbiXaddin.Core.Diagnostics;
using mbiXaddin.Core.Validation;
using Xunit;

namespace Logging.Tests
{
    /// <summary>
    /// Covers <see cref="ValidationSeverityConvert"/> (roadmap P1.1b): the ValidationSeverity↔canonical
    /// Severity bridge. ToCanonical is exact; FromCanonical is intentionally lossy (Trace/Debug fold to
    /// Info), and round-tripping a ValidationSeverity is lossless.
    /// </summary>
    public class ValidationSeverityConvertTests
    {
        [Theory]
        [InlineData(ValidationSeverity.Info, Severity.Info)]
        [InlineData(ValidationSeverity.Warning, Severity.Warn)]
        [InlineData(ValidationSeverity.Error, Severity.Error)]
        [InlineData(ValidationSeverity.Critical, Severity.Critical)]
        public void ToCanonical_MapsExactly(ValidationSeverity input, Severity expected)
        {
            Assert.Equal(expected, ValidationSeverityConvert.ToCanonical(input));
        }

        [Theory]
        [InlineData(Severity.Trace, ValidationSeverity.Info)]   // validation has no sub-Info level
        [InlineData(Severity.Debug, ValidationSeverity.Info)]
        [InlineData(Severity.Info, ValidationSeverity.Info)]
        [InlineData(Severity.Warn, ValidationSeverity.Warning)]
        [InlineData(Severity.Error, ValidationSeverity.Error)]
        [InlineData(Severity.Critical, ValidationSeverity.Critical)]
        public void FromCanonical_MapsWithTraceDebugFoldingToInfo(Severity input, ValidationSeverity expected)
        {
            Assert.Equal(expected, ValidationSeverityConvert.FromCanonical(input));
        }

        [Theory]
        [InlineData(ValidationSeverity.Info)]
        [InlineData(ValidationSeverity.Warning)]
        [InlineData(ValidationSeverity.Error)]
        [InlineData(ValidationSeverity.Critical)]
        public void RoundTrip_ThroughCanonical_IsLossless(ValidationSeverity input)
        {
            Assert.Equal(input, ValidationSeverityConvert.FromCanonical(
                ValidationSeverityConvert.ToCanonical(input)));
        }
    }
}
