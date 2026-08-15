using mbiXaddin.EmailIntegration.Worker;
using Xunit;

namespace EmailIntegration.Tests.Worker
{
    public class WorkerArgumentsTests
    {
        [Fact]
        public void Parse_AllArgs_PopulatesProperties()
        {
            var args = new[]
            {
                "--databasePath", "C:\\data\\email.db",
                "--settings", "{\"StealthMode\":false}",
                "--statusPath", "C:\\temp\\status.json",
                "--route", "chrome:whatsapp",
                "--timeoutSeconds", "120"
            };

            var parsed = WorkerArguments.Parse(args);

            Assert.Equal("C:\\data\\email.db", parsed.DatabasePath);
            Assert.Equal("{\"StealthMode\":false}", parsed.SettingsJson);
            Assert.Equal("C:\\temp\\status.json", parsed.StatusPath);
            Assert.Equal("chrome:whatsapp", parsed.RouteKey);
            Assert.Equal(120, parsed.TimeoutSeconds);
            Assert.True(parsed.IsValid());
        }

        [Fact]
        public void Parse_MissingDatabasePath_IsInvalid()
        {
            var args = new[] { "--statusPath", "C:\\temp\\status.json" };
            var parsed = WorkerArguments.Parse(args);
            Assert.False(parsed.IsValid());
        }

        [Fact]
        public void Parse_MissingStatusPath_IsInvalid()
        {
            var args = new[] { "--databasePath", "C:\\data\\email.db" };
            var parsed = WorkerArguments.Parse(args);
            Assert.False(parsed.IsValid());
        }

        [Fact]
        public void Parse_DefaultTimeout_Is300()
        {
            var parsed = WorkerArguments.Parse(new[] { "--databasePath", "db", "--statusPath", "status" });
            Assert.Equal(300, parsed.TimeoutSeconds);
        }
    }
}
