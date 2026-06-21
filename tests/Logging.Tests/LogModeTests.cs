using mbiXaddin.Core.Diagnostics;
using mbiXaddin.Infrastructure.Logging;
using Xunit;

namespace Logging.Tests
{
    /// <summary>
    /// Covers the pure <see cref="LogMode.Resolve"/> decision (roadmap B.1). The build-dependent
    /// <see cref="LogMode.Current"/> / IsDebugBuild path is intentionally NOT asserted here (it
    /// depends on the compilation symbol); the pure resolver takes its inputs explicitly so every
    /// combination is deterministic.
    /// </summary>
    public class LogModeTests
    {
        [Theory]
        [InlineData(false, false, RuntimeMode.User)]       // public/people build, Release
        [InlineData(true,  false, RuntimeMode.Developer)]  // diagnostic build for testers, Release
        [InlineData(false, true,  RuntimeMode.Developer)]  // any build under DEBUG (dev machine)
        [InlineData(true,  true,  RuntimeMode.Developer)]
        public void Resolve_IsDeveloper_WhenSwitchOrDebug(bool diagnosticSwitch, bool isDebugBuild, RuntimeMode expected)
        {
            Assert.Equal(expected, LogMode.Resolve(diagnosticSwitch, isDebugBuild));
        }

        [Fact]
        public void ShippedDefault_IsUserMode()
        {
            // The shipped default MUST be User: the const switch is off, so a Release build that goes
            // to everyone records errors only locally (telemetry still reports them).
            Assert.False(LogMode.EnableDiagnosticLogging);
            Assert.Equal(RuntimeMode.User, LogMode.Resolve(LogMode.EnableDiagnosticLogging, isDebugBuild: false));
        }

        [Theory]
        [InlineData(RuntimeMode.Developer, Severity.Debug)]  // diagnostic build: verbose file
        [InlineData(RuntimeMode.User,      Severity.Error)]  // people build: errors only in the file
        public void FileMinSeverity_VerboseForDeveloper_ErrorsOnlyForUser(RuntimeMode mode, Severity expected)
        {
            Assert.Equal(expected, LogMode.FileMinSeverity(mode));
        }
    }
}
