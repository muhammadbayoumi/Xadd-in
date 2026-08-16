using System.Threading;

namespace mbiXaddin.EmailIntegration.Presentation
{
    /// <summary>
    /// Atomic re-entry guard for the harvest command. A second TryEnter while a run is active
    /// is rejected until Exit is called. Pure and UI-free so the guard is unit-testable.
    /// </summary>
    public sealed class ReentryGuard
    {
        private int _isRunning;

        /// <summary>
        /// Returns true for the first caller; false for any overlapping caller until Exit.
        /// </summary>
        public bool TryEnter()
            => Interlocked.CompareExchange(ref _isRunning, 1, 0) == 0;

        public void Exit()
            => Interlocked.Exchange(ref _isRunning, 0);
    }
}
