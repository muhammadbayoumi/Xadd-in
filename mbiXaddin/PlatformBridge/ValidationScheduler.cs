// ValidationScheduler.cs: the host's IValidationScheduler (#870 part 1): a WinForms timer on Excel's thread for the debounce,
// and the thread pool for a module's checks. The platform holds neither (guard G13), so the host gives both.

using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.validation;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// The host's validation scheduler (#870): <see cref="After"/> runs an action once on the UI thread after a delay, on a
    /// <see cref="Timer"/>, and <see cref="Background{T}"/> runs work on the thread pool. An action that throws is passed to
    /// the fault handler, never out of the timer's tick: a throw from a tick is how Excel disables an add-in (review profile,
    /// Rule 6).
    /// </summary>
    internal sealed class ValidationScheduler : IValidationScheduler
    {
        private readonly Action<Exception> _fault;

        /// <param name="fault">Takes what an action run by <see cref="After"/> throws; never null.</param>
        public ValidationScheduler(Action<Exception> fault)
        {
            _fault = fault ?? throw new ArgumentNullException(nameof(fault));
        }

        /// <summary>
        /// Runs <paramref name="action"/> once, after <paramref name="delay"/>, on the thread that called this, never inline.
        /// Called on a thread with a message loop (the UI thread), since a WinForms timer ticks through it. Disposing the
        /// result before the tick stops the timer, so the action never runs; disposing it again, or after the tick, does
        /// nothing.
        /// </summary>
        public IDisposable After(TimeSpan delay, Action action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (delay < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(delay), delay, "The delay cannot be negative.");
            var scheduled = new ScheduledAction(new Timer { Interval = Math.Max(1, (int)Math.Ceiling(delay.TotalMilliseconds)) }, action, _fault);
            scheduled.Start();
            return scheduled;
        }

        /// <summary>
        /// Starts <paramref name="work"/> on the thread pool and returns its task, never running it inline. A throw from the
        /// work, before its task or in it, is that task's fault, never thrown on the pool.
        /// </summary>
        public Task<T> Background<T>(Func<Task<T>> work)
        {
            if (work == null) throw new ArgumentNullException(nameof(work));
            return Task.Run(work);
        }

        /// <summary>One action waiting on its timer: run at the first tick, or stopped by <see cref="Dispose"/>.</summary>
        private sealed class ScheduledAction : IDisposable
        {
            private readonly Action _action;
            private readonly Action<Exception> _fault;
            private Timer _timer;

            internal ScheduledAction(Timer timer, Action action, Action<Exception> fault)
            {
                _timer = timer;
                _action = action;
                _fault = fault;
                _timer.Tick += OnTick;
            }

            internal void Start() => _timer.Start();

            public void Dispose() => Stop();

            private void OnTick(object sender, EventArgs e)
            {
                if (!Stop()) return;
                try
                {
                    _action();
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException))
                {
                    _fault(ex);
                }
            }

            // Stops and frees the timer the first time; false once it is already stopped, so the action runs at most once.
            private bool Stop()
            {
                Timer timer = _timer;
                if (timer == null) return false;
                _timer = null;
                timer.Tick -= OnTick;
                timer.Stop();
                timer.Dispose();
                return true;
            }
        }
    }
}
