using Xunit;
using mbiXaddin.Core.Validation;

namespace Core.Tests
{
    /// <summary>
    /// Targeted guardrail for <see cref="ValidationResult"/> — the lightweight immutable value type
    /// (struct) produced by the thousands for per-field validation. Pins the contract of the four
    /// factory methods, the null-coalescing of the string members and the ToString rendering, so the
    /// struct's observable behavior is locked before/after the "readonly struct" hardening (ND1914).
    /// </summary>
    public class ValidationResultTests
    {
        [Fact]
        public void Ok_is_valid_info_with_all_string_members_empty()
        {
            var r = ValidationResult.Ok();

            Assert.True(r.IsValid);
            Assert.Equal(ValidationSeverity.Info, r.Severity);
            Assert.Equal(string.Empty, r.ErrorCode);
            Assert.Equal(string.Empty, r.Message);
            Assert.Equal(string.Empty, r.FieldName);
        }

        [Fact]
        public void Warn_is_invalid_warning_and_keeps_supplied_members()
        {
            var r = ValidationResult.Warn("Region", "Value looks unusual", "W001");

            Assert.False(r.IsValid);
            Assert.Equal(ValidationSeverity.Warning, r.Severity);
            Assert.Equal("Region", r.FieldName);
            Assert.Equal("Value looks unusual", r.Message);
            Assert.Equal("W001", r.ErrorCode);
        }

        [Fact]
        public void Fail_is_invalid_error()
        {
            var r = ValidationResult.Fail("Tier", "Unknown tier", "E001");

            Assert.False(r.IsValid);
            Assert.Equal(ValidationSeverity.Error, r.Severity);
            Assert.Equal("Tier", r.FieldName);
            Assert.Equal("Unknown tier", r.Message);
            Assert.Equal("E001", r.ErrorCode);
        }

        [Fact]
        public void Critical_is_invalid_critical()
        {
            var r = ValidationResult.Critical("Id", "Missing required key", "C001");

            Assert.False(r.IsValid);
            Assert.Equal(ValidationSeverity.Critical, r.Severity);
            Assert.Equal("Id", r.FieldName);
            Assert.Equal("Missing required key", r.Message);
            Assert.Equal("C001", r.ErrorCode);
        }

        [Fact]
        public void Factories_default_errorCode_to_a_non_empty_code()
        {
            // The default errorCode parameter must flow through as a concrete, non-empty code.
            Assert.False(string.IsNullOrEmpty(ValidationResult.Warn("f", "m").ErrorCode));
            Assert.False(string.IsNullOrEmpty(ValidationResult.Fail("f", "m").ErrorCode));
            Assert.False(string.IsNullOrEmpty(ValidationResult.Critical("f", "m").ErrorCode));
        }

        [Fact]
        public void Null_string_arguments_are_coalesced_to_empty_never_null()
        {
            // The private ctor coalesces every string member to string.Empty so consumers never
            // hit a NullReferenceException when formatting a result.
            var r = ValidationResult.Fail(null, null, null);

            Assert.NotNull(r.FieldName);
            Assert.NotNull(r.Message);
            Assert.NotNull(r.ErrorCode);
            Assert.Equal(string.Empty, r.FieldName);
            Assert.Equal(string.Empty, r.Message);
            Assert.Equal(string.Empty, r.ErrorCode);
        }

        [Fact]
        public void ToString_of_ok_uses_the_OK_shape()
        {
            // Ok() carries no field name, so the OK rendering ends with an empty field slot.
            Assert.Equal("[OK] ", ValidationResult.Ok().ToString());
        }

        [Fact]
        public void ToString_of_failure_includes_severity_field_message_and_code()
        {
            var r = ValidationResult.Fail("Tier", "Unknown tier", "E001");

            Assert.Equal("[Error] Tier: Unknown tier (E001)", r.ToString());
        }
    }
}
