using mbiXaddin.EmailIntegration.Worker;
using Xunit;

namespace EmailIntegration.Tests.Worker
{
    public class WorkerStatusTests
    {
        [Fact]
        public void Succeeded_RoundTrip()
        {
            var status = WorkerStatus.Succeeded(42);
            string json = status.ToJson();
            var parsed = WorkerStatus.FromJson(json);

            Assert.NotNull(parsed);
            Assert.Equal("Succeeded", parsed.Status);
            Assert.Equal(42, parsed.Records);
            Assert.Null(parsed.Error);
        }

        [Fact]
        public void Failed_RoundTrip()
        {
            var status = WorkerStatus.Failed("something went wrong");
            string json = status.ToJson();
            var parsed = WorkerStatus.FromJson(json);

            Assert.NotNull(parsed);
            Assert.Equal("Failed", parsed.Status);
            Assert.Equal(0, parsed.Records);
            Assert.Equal("something went wrong", parsed.Error);
        }

        [Fact]
        public void TimedOut_RoundTrip()
        {
            var status = WorkerStatus.TimedOut();
            string json = status.ToJson();
            var parsed = WorkerStatus.FromJson(json);

            Assert.NotNull(parsed);
            Assert.Equal("TimedOut", parsed.Status);
            Assert.Equal(0, parsed.Records);
        }

        [Fact]
        public void FromJson_InvalidJson_ReturnsNull()
        {
            Assert.Null(WorkerStatus.FromJson("not json"));
        }

        [Fact]
        public void FromJson_NullOrEmpty_ReturnsNull()
        {
            Assert.Null(WorkerStatus.FromJson(null));
            Assert.Null(WorkerStatus.FromJson(""));
        }
    }
}
