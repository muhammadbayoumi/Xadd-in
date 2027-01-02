using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using mbi.window.webview;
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

        // A window that stands in another thread's, as the browser's does, and that takes no message while it is stuck.
        private static void Beside(bool stuck, Action<IntPtr> body, Func<bool> becomesStuck = null)
        {
            bool gone = false;
            using (var ready = new ManualResetEvent(false))
            using (var outer = new Form())
            {
                IntPtr parent = outer.Handle;
                var thread = new Thread(() =>
                {
                    using (var inner = new Control())
                    {
                        SetParent(inner.Handle, parent);
                        ready.Set();
                        // Not a wait: on such a thread any wait, however short, still takes the messages that are sent to it.
                        if (stuck) while (!Volatile.Read(ref gone)) Thread.Sleep(20);
                        else
                        {
                            using (var timer = new System.Windows.Forms.Timer { Interval = 20, Enabled = true })
                            {
                                timer.Tick += (sender, e) =>
                                {
                                    while (becomesStuck?.Invoke() == true && !Volatile.Read(ref gone)) Thread.Sleep(20);
                                    if (Volatile.Read(ref gone)) Application.ExitThread();
                                };
                                Application.Run();
                            }
                        }
                    }
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                Assert.True(ready.WaitOne(30000));
                try { body(parent); }
                finally
                {
                    Volatile.Write(ref gone, true);
                    while (!thread.Join(5)) Application.DoEvents();
                }
            }
        }

        [DllImport("user32.dll")] private static extern IntPtr SetParent(IntPtr child, IntPtr parent);

        // Two seconds with no turn, and five to answer: a browser that was silent before the hold has only what is left of the five.
        [Theory]
        [InlineData(0, 7000)]
        [InlineData(1, 4000)]
        [InlineData(2, 3000)]
        [InlineData(3, 2000)]
        [InlineData(4, 2000)]
        public void A_browser_that_was_silent_already_has_less_time_left(int silent, int held)
        {
            Beside(true, control =>
            {
                using (var said = new ManualResetEvent(false))
                using (IThreadTurns turns = HoldWatch.Instance.Follow(Process.GetCurrentProcess().Id, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), () => said.Set()))
                {
                    // The last turn counts: what an older one said of the browser is over.
                    turns.Turn(control, TimeSpan.FromSeconds(4 - silent));
                    var clock = Stopwatch.StartNew();
                    turns.Turn(control, TimeSpan.FromSeconds(silent));
                    Assert.True(said.WaitOne(15000));
                    // Never sooner. Later on a slow computer, and still before the seven seconds of one that was not silent.
                    Assert.InRange(clock.ElapsedMilliseconds, held - 100, silent == 0 ? 15000 : 6500);
                }
            });
        }

        // Two seconds of three were missed, so it is asked after a second and a half, and answers; a second later it answers again. Stuck
        // after that, it has its whole time: more than five in all, and not three and a half.
        [Fact]
        public void A_browser_whose_window_answered_during_the_hold_has_its_whole_time_again()
        {
            var clock = new Stopwatch();
            Beside(false, control =>
            {
                using (var said = new ManualResetEvent(false))
                using (IThreadTurns turns = HoldWatch.Instance.Follow(Process.GetCurrentProcess().Id, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), () => said.Set()))
                {
                    clock.Start();
                    turns.Turn(control, TimeSpan.FromSeconds(2));
                    Assert.True(said.WaitOne(20000));
                    Assert.InRange(clock.ElapsedMilliseconds, 5000, 20000);
                }
            }, () => clock.ElapsedMilliseconds > 2700);
        }

        [Fact]
        public void A_silent_browser_is_left_alone_while_the_turns_come_or_its_window_answers()
        {
            bool ended = false;
            Beside(true, control =>
            {
                using (IThreadTurns turns = HoldWatch.Instance.Follow(Process.GetCurrentProcess().Id, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), () => ended = true))
                    for (int turn = 0; turn < 7; turn++)
                    {
                        turns.Turn(control, TimeSpan.FromSeconds(4));
                        Thread.Sleep(600);
                    }
            });
            Assert.False(ended);
            Beside(false, control =>
            {
                using (IThreadTurns turns = HoldWatch.Instance.Follow(Process.GetCurrentProcess().Id, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), () => ended = true))
                {
                    turns.Turn(control, TimeSpan.FromSeconds(4));
                    Thread.Sleep(4000);
                }
            });
            Assert.False(ended);
        }
    }
}
