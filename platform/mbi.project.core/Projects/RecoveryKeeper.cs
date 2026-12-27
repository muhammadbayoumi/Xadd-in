using System;
using System.Threading.Tasks;
using mbi.platform.modules;
using mbi.platform.validation;

namespace mbi.platform.projects
{
    /// <summary>
    /// Keeps the copy of one project's unsaved work up to date (#1956, section 4.4): two seconds after the first change since the last one, so
    /// that no more than that is ever lost, also while the user types on. It is let go once nothing is unsaved. Its members may be called on any
    /// thread. One write follows the other, and each takes the project as it is when its turn comes.
    /// </summary>
    internal sealed class RecoveryKeeper
    {
        internal static readonly TimeSpan Wait = TimeSpan.FromSeconds(2);

        private readonly object _gate = new object();
        private readonly string _id;
        private readonly Func<RecoveryCopy> _take;
        private readonly IRecoveryCopies _copies;
        private readonly Func<TimeSpan, Action, IDisposable> _wait;
        private readonly IValidationScheduler _scheduler;
        private readonly IModuleLog _log;
        private IDisposable _timer;
        private bool _isWaiting, _isStopped, _hasEnded;
        private Task _last = Task.CompletedTask;

        // Used by one write after the other alone: whether something of a copy can be there, also a part of one that could not be written.
        private bool _isThere;
        private string _said;

        /// <param name="id">The copy's.</param>
        /// <param name="isKept">Whether there is one already: the project came back from it.</param>
        /// <param name="take">Gives the project's unsaved work, or null where there is none. Asked on any thread.</param>
        /// <param name="copies">What keeps it.</param>
        /// <param name="wait">The two seconds: <see cref="ProjectHost.Wait"/>.</param>
        /// <param name="scheduler">The background thread.</param>
        /// <param name="log">Where a copy that could not be kept is recorded, once for each reason.</param>
        internal RecoveryKeeper(string id, bool isKept, Func<RecoveryCopy> take, IRecoveryCopies copies, Func<TimeSpan, Action, IDisposable> wait, IValidationScheduler scheduler,
                                IModuleLog log)
        {
            _id = id;
            _isThere = isKept;
            _take = take;
            _copies = copies;
            _wait = wait;
            _scheduler = scheduler;
            _log = log;
        }

        /// <summary>Something of the project changed: its copy is brought up to date in a moment.</summary>
        internal void Changed()
        {
            lock (_gate)
            {
                if (_hasEnded || _isStopped || _isWaiting) return;
                _isWaiting = true;
                _timer = _wait(Wait, () => KeepNow());
            }
        }

        /// <summary>Brings the copy up to date at once: after a save, and as the program ends.</summary>
        /// <returns>Ends once it is.</returns>
        internal Task KeepNow()
        {
            lock (_gate)
            {
                if (_hasEnded) return _last;
                StopWaiting();
                return _last = Next(_last, false);
            }
        }

        /// <summary>The user let the unsaved work go: so does this, for good.</summary>
        internal Task Forget()
        {
            lock (_gate)
            {
                if (_hasEnded) return _last;
                _hasEnded = true;
                StopWaiting();
                return _last = Next(_last, true);
            }
        }

        /// <summary>
        /// Waits for no change any more, and leaves the copy where it is for the next time. A save that is still on its way brings it up to date as it
        /// ends: the copy from before it would come back as unsaved work that is in the file.
        /// </summary>
        internal void Stop()
        {
            lock (_gate)
            {
                _isStopped = true;
                StopWaiting();
            }
        }

        // Under the lock.
        private void StopWaiting()
        {
            _isWaiting = false;
            _timer?.Dispose();
            _timer = null;
        }

        private Task Next(Task before, bool isLetGo) => _scheduler.Background(async () =>
        {
            // However that one ended.
            await Task.WhenAny(before).ConfigureAwait(false);
            string reason;
            try
            {
                RecoveryCopy copy = isLetGo ? null : _take();
                if (copy == null && !_isThere) return true;
                _isThere = true;
                reason = await (copy == null ? _copies.ForgetAsync(_id) : _copies.KeepAsync(_id, copy)).ConfigureAwait(false);
                if (reason == null) _isThere = copy != null;
            }
            catch (OutOfMemoryException)
            {
                // It can be there again in a moment, and the user works on.
                reason = "There was not enough memory for it.";
            }
            catch (Exception exception)
            {
                reason = exception.Message;
            }
            if (reason != null && reason != _said) _log.Warning("The copy of a project's unsaved work is not up to date. " + reason);
            _said = reason;

            // It is tried again in a moment, though nothing else changes: the user may have made room on the disk and typed no more.
            if (reason != null) Changed();
            return true;
        });
    }
}
