using System;
using System.Runtime.InteropServices;
using System.Threading;
using mbi.window.webview;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>The host's <see cref="IHoldWatch"/>: a thread for each watch. The pool's can all be busy when Excel stands still.</summary>
    internal sealed class HoldWatch : IHoldWatch
    {
        public static readonly HoldWatch Instance = new HoldWatch();

        private HoldWatch()
        {
        }

        public IDisposable Start(TimeSpan most, Action late)
        {
            if (late == null) throw new ArgumentNullException(nameof(late));
            return new Watched(most, late);
        }

        public IThreadTurns Follow(int browser, TimeSpan most, TimeSpan answer, Action hangs)
        {
            if (hangs == null) throw new ArgumentNullException(nameof(hangs));
            return new Followed(browser, most, answer, hangs);
        }

        private sealed class Followed : IThreadTurns
        {
            private readonly object _gate = new object();
            private readonly int _browser;
            private IntPtr _control;
            private int _turns;
            private TimeSpan _silent;
            private bool _ended;

            public Followed(int browser, TimeSpan most, TimeSpan answer, Action hangs)
            {
                _browser = browser;
                new Thread(() => Watch(most, answer, hangs)) { IsBackground = true, Name = "mbi thread watch" }.Start();
            }

            public void Turn(IntPtr control, TimeSpan silent)
            {
                lock (_gate)
                {
                    _control = control;
                    _silent = silent;
                    _turns++;
                    Monitor.Pulse(_gate);
                }
            }

            public void Dispose()
            {
                lock (_gate)
                {
                    _ended = true;
                    Monitor.Pulse(_gate);
                }
            }

            private void Watch(TimeSpan most, TimeSpan answer, Action hangs)
            {
                while (true)
                {
                    int seen;
                    IntPtr control;
                    TimeSpan ask;
                    lock (_gate)
                    {
                        while (!_ended && _turns == 0) Monitor.Wait(_gate);
                        if (_ended) return;
                        seen = _turns;
                        TimeSpan wait = most;
                        ask = answer;
                        if (_silent > TimeSpan.Zero)
                        {
                            // It has what is left of its time. The turns come a second apart, so a shorter wait would take each of them for a hold.
                            TimeSpan left = answer - _silent;
                            ask = Longer(left - most, LeastAsk);
                            wait = Longer(left - ask, LeastWait);
                        }

                        if (Monitor.Wait(_gate, wait)) continue;
                        control = _control;
                    }

                    // Outside the lock: the thread may have its turn, or end the watch, while the browser is asked.
                    if (Answers(control, ask))
                    {
                        // What it had missed is over, and the thread that stands still cannot say so.
                        lock (_gate) if (_turns == seen) _silent = TimeSpan.Zero;
                        continue;
                    }

                    lock (_gate)
                    {
                        if (_ended) return;
                        if (_turns == seen) hangs();
                    }
                }
            }

            // Whether the browser's window takes a message that asks nothing. Only a wait that ran out says no: a window that is gone cannot
            // hold anybody. A browser that waits for the watched thread itself still takes it, as Windows gives a thread the messages of
            // others while it waits for the answer to one of its own.
            private bool Answers(IntPtr control, TimeSpan answer)
            {
                IntPtr browser = BrowserIn(control);
                return browser == IntPtr.Zero
                    || SendMessageTimeout(browser, 0, IntPtr.Zero, IntPtr.Zero, 0, (int)answer.TotalMilliseconds, out _) != IntPtr.Zero
                    || Marshal.GetLastWin32Error() != RanOut;
            }

            // The control's own child is of this program. The browser's window stands in that one, among those of its other processes.
            private IntPtr BrowserIn(IntPtr control)
            {
                IntPtr found = IntPtr.Zero;
                EnumChildWindows(control, (window, _) =>
                {
                    GetWindowThreadProcessId(window, out int process);
                    if (process != _browser) return true;
                    found = window;
                    return false;
                }, IntPtr.Zero);
                return found;
            }

            private static readonly TimeSpan LeastWait = TimeSpan.FromSeconds(1.5), LeastAsk = TimeSpan.FromSeconds(0.5);
            private static TimeSpan Longer(TimeSpan one, TimeSpan other) => one > other ? one : other;
            private const int RanOut = 1460;

            private delegate bool EachWindow(IntPtr window, IntPtr value);

            [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EachWindow each, IntPtr value);
            [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr window, out int process);

            [DllImport("user32.dll", SetLastError = true)]
            private static extern IntPtr SendMessageTimeout(IntPtr window, int message, IntPtr wParam, IntPtr lParam, int how, int most, out IntPtr result);
        }

        private sealed class Watched : IDisposable
        {
            private readonly ManualResetEvent _ended = new ManualResetEvent(false);
            private readonly Thread _thread;
            private bool _disposed;

            public Watched(TimeSpan most, Action late)
            {
                _thread = new Thread(() =>
                {
                    if (!_ended.WaitOne(most)) late();
                }) { IsBackground = true, Name = "mbi hold watch" };
                _thread.Start();
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                _ended.Set();
                _thread.Join();
                _ended.Dispose();
            }
        }
    }
}
