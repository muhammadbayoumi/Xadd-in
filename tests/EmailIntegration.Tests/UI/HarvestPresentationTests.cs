using mbiXaddin.EmailIntegration.Presentation;
using mbiXaddin.EmailIntegration.Worker;
using Xunit;

namespace EmailIntegration.Tests.UI
{
    public class ReentryGuardTests
    {
        [Fact]
        public void TryEnter_FirstCaller_Enters()
        {
            var guard = new ReentryGuard();
            Assert.True(guard.TryEnter());
        }

        [Fact]
        public void TryEnter_OverlappingCaller_IsRejected()
        {
            var guard = new ReentryGuard();
            Assert.True(guard.TryEnter());
            Assert.False(guard.TryEnter());
        }

        [Fact]
        public void Exit_ThenTryEnter_EntersAgain()
        {
            var guard = new ReentryGuard();
            Assert.True(guard.TryEnter());
            guard.Exit();
            Assert.True(guard.TryEnter());
        }

        [Fact]
        public void TryEnter_ParallelCallers_OnlyOneEnters()
        {
            var guard = new ReentryGuard();
            int entered = 0;

            System.Threading.Tasks.Parallel.For(0, 100, _ =>
            {
                if (guard.TryEnter())
                    System.Threading.Interlocked.Increment(ref entered);
            });

            Assert.Equal(1, entered);
        }
    }

    public class HarvestResultPresenterTests
    {
        [Fact]
        public void Present_NullResult_WarningWithoutDetails()
        {
            var presentation = HarvestResultPresenter.Present(null);

            Assert.Equal(HarvestPresentationLevel.Warning, presentation.Level);
            Assert.Contains("did not return", presentation.Message);
        }

        [Fact]
        public void Present_Succeeded_InfoWithRecordCount()
        {
            var presentation = HarvestResultPresenter.Present(
                new WorkerResult { Status = "Succeeded", Records = 42 });

            Assert.Equal(HarvestPresentationLevel.Info, presentation.Level);
            Assert.Contains("42", presentation.Message);
        }

        [Fact]
        public void Present_TimedOut_Warning()
        {
            var presentation = HarvestResultPresenter.Present(
                new WorkerResult { Status = "TimedOut", TimedOut = true });

            Assert.Equal(HarvestPresentationLevel.Warning, presentation.Level);
            Assert.Contains("timed out", presentation.Message);
        }

        [Fact]
        public void Present_Failed_ErrorWithMessage()
        {
            var presentation = HarvestResultPresenter.Present(
                new WorkerResult { Status = "Failed", Error = "boom" });

            Assert.Equal(HarvestPresentationLevel.Error, presentation.Level);
            Assert.Contains("boom", presentation.Message);
        }

        [Fact]
        public void Present_UnknownStatus_TreatedAsFailure()
        {
            var presentation = HarvestResultPresenter.Present(
                new WorkerResult { Status = "SomethingElse", Error = "unexpected" });

            Assert.Equal(HarvestPresentationLevel.Error, presentation.Level);
            Assert.Contains("unexpected", presentation.Message);
        }
    }
}
