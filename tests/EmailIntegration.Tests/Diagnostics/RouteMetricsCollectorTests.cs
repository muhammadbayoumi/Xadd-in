using System;
using mbiXaddin.EmailIntegration.Providers.Routes;
using Xunit;

namespace EmailIntegration.Tests.Diagnostics
{
    public class RouteMetricsCollectorTests
    {
        [Fact]
        public void RecordStart_RecordEnd_SetsDuration()
        {
            var metrics = new RouteMetricsCollector();
            metrics.RecordStart();
            System.Threading.Thread.Sleep(10);
            metrics.RecordEnd();

            Assert.True(metrics.Duration.TotalMilliseconds >= 0);
            Assert.True(metrics.Success);
        }

        [Fact]
        public void RecordEmailsFound_IncrementsEmailCount()
        {
            var metrics = new RouteMetricsCollector();
            metrics.RecordStart();
            metrics.RecordEmailsFound(3);
            metrics.RecordEnd();

            Assert.Equal(3, metrics.EmailCount);
        }

        [Fact]
        public void RecordException_IncrementsErrorCountAndMarksFailure()
        {
            var metrics = new RouteMetricsCollector();
            metrics.RecordStart();
            metrics.RecordException(new InvalidOperationException("boom"));
            metrics.RecordEnd();

            Assert.Equal(1, metrics.ErrorCount);
            Assert.False(metrics.Success);
        }

        [Fact]
        public void MarkTimedOut_SetsTimedOutFlag()
        {
            var metrics = new RouteMetricsCollector();
            metrics.RecordStart();
            metrics.MarkTimedOut();
            metrics.EnsureEnd();

            Assert.True(metrics.TimedOut);
        }

        [Fact]
        public void RecordException_CapturesLastExceptionMessage()
        {
            var metrics = new RouteMetricsCollector();
            var exception = new InvalidOperationException("boom");
            metrics.RecordException(exception);

            Assert.Equal("boom", metrics.LastExceptionMessage);
        }

        [Fact]
        public void EnsureEnd_WithoutRecordEnd_SetsEndTime()
        {
            var metrics = new RouteMetricsCollector();
            metrics.RecordStart();
            metrics.EnsureEnd();

            Assert.True(metrics.Duration >= TimeSpan.Zero);
        }
    }
}
