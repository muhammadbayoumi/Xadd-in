using System;
using System.Threading;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Window.WebView.Tests
{
    public class HoldWatchTests
    {
        [Fact]
        public void A_call_that_takes_too_long_is_told_once_on_another_thread()
        {
            int told = 0, thread = 0;
            using (var said = new ManualResetEvent(false))
            using (HoldWatch.Instance.Start(TimeSpan.FromMilliseconds(50), () =>
            {
                told++;
                thread = Thread.CurrentThread.ManagedThreadId;
                said.Set();
            }))
                Assert.True(said.WaitOne(30000));

            Assert.Equal(1, told);
            Assert.NotEqual(Thread.CurrentThread.ManagedThreadId, thread);
        }

        [Fact]
        public void A_call_that_ended_in_time_is_never_told()
        {
            bool told = false;
            IDisposable watch = HoldWatch.Instance.Start(TimeSpan.FromSeconds(2), () => told = true);
            watch.Dispose();
            watch.Dispose();
            Thread.Sleep(2500);
            Assert.False(told);
        }

        // Whoever ends the watch reads what the late call left, so that call must be over.
        [Fact]
        public void Ending_the_watch_waits_for_a_late_call_under_way()
        {
            bool over = false;
            using (var began = new ManualResetEvent(false))
            {
                IDisposable watch = HoldWatch.Instance.Start(TimeSpan.Zero, () =>
                {
                    began.Set();
                    Thread.Sleep(300);
                    over = true;
                });
                Assert.True(began.WaitOne(30000));
                watch.Dispose();
                Assert.True(over);
            }
        }
    }
}
