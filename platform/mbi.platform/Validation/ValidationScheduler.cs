using System;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.modules;

namespace mbi.platform.validation
{
    /// <summary>
    /// The host's <see cref="IValidationScheduler"/>: a thread-pool timer whose tick is posted to Excel's UI thread, and the
    /// thread pool for stage 2. Holds no window, so it needs no message loop of its own beyond the dispatcher's.
    /// </summary>
    public sealed class ValidationScheduler : IValidationScheduler
    {
        private readonly IUiDispatcher _dispatcher;

        /// <summary>Creates the scheduler.</summary>
        /// <param name="dispatcher">Excel's UI thread, where a debounce's action runs.</param>
        /// <exception cref="ArgumentNullException"><paramref name="dispatcher"/> is null.</exception>
        public ValidationScheduler(IUiDispatcher dispatcher)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        }

        /// <inheritdoc/>
        /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="delay"/> is below zero.</exception>
        public IDisposable After(TimeSpan delay, Action action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (delay < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(delay), delay, "A wait is never below zero.");
            return new Wait(_dispatcher, delay, action);
        }

        /// <inheritdoc/>
        /// <exception cref="ArgumentNullException"><paramref name="work"/> is null.</exception>
        public Task<T> Background<T>(Func<Task<T>> work)
        {
            if (work == null) throw new ArgumentNullException(nameof(work));
            return Task.Run(work);
        }

        /// <summary>
        /// One debounce. The tick may be posted before <see cref="Dispose"/> and run after it, so the posted action checks
        /// on the UI thread, where both happen, whether the wait was disposed.
        /// </summary>
        private sealed class Wait : IDisposable
        {
            private readonly IUiDispatcher _dispatcher;
            private readonly Action _action;
            private readonly Timer _timer;
            private volatile bool _disposed;

            internal Wait(IUiDispatcher dispatcher, TimeSpan delay, Action action)
            {
                _dispatcher = dispatcher;
                _action = action;
                _timer = new Timer(Tick, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                _timer.Change(delay, Timeout.InfiniteTimeSpan);
            }

            public void Dispose()
            {
                _disposed = true;
                _timer.Dispose();
            }

            private void Tick(object state)
            {
                if (_disposed) return;
                _dispatcher.Post(() =>
                {
                    if (_disposed) return;
                    _disposed = true;
                    _timer.Dispose();
                    _action();
                });
            }
        }
    }
}
