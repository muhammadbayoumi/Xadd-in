using System;
using System.Threading;
using mbi.window.webview;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>The host's <see cref="IHoldWatch"/>: a thread for each call that is watched. The pool's can all be busy when Excel stands still.</summary>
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
