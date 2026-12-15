using System;
using System.Threading;

namespace mbi.platform.hosting
{
    /// <summary>
    /// Design 3.3 rule 1, the block the shell window is created and shown in:
    /// <c>using (DpiContext.Enter(DpiAwareness.PerMonitorV2)) { create; show; }</c>. The block always restores the old
    /// context. When Windows refuses the context it changes nothing, and the window is created System aware: option C
    /// falls back to option A by itself.
    /// </summary>
    public sealed class DpiContext : IDisposable
    {
        private readonly IDpiApi _api;
        private readonly IntPtr _old;
        private readonly int _threadId;
        private bool _disposed;

        private DpiContext(IDpiApi api, IntPtr old)
        {
            _api = api;
            _old = old;
            _threadId = Thread.CurrentThread.ManagedThreadId;
        }

        /// <summary>Whether Windows took the context; when false, the thread's context is unchanged.</summary>
        public bool Entered => _old != IntPtr.Zero;

        /// <summary>Sets the calling thread's DPI awareness until the block is disposed.</summary>
        public static DpiContext Enter(DpiAwareness awareness) => Enter(awareness, NativeDpiApi.Instance);

        /// <summary>Sets the calling thread's DPI awareness through <paramref name="api"/> until the block is disposed.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="api"/> is null.</exception>
        public static DpiContext Enter(DpiAwareness awareness, IDpiApi api)
        {
            if (api == null) throw new ArgumentNullException(nameof(api));
            return new DpiContext(api, api.SetThreadContext(api.ContextOf(awareness)));
        }

        /// <summary>
        /// Restores the context the thread had before, once; a second call does nothing.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// Called on another thread than the one that entered: restoring there would change that thread instead.
        /// </exception>
        public void Dispose()
        {
            if (_disposed) return;
            if (Thread.CurrentThread.ManagedThreadId != _threadId)
                throw new InvalidOperationException("A DPI block is left on the thread that entered it.");
            _disposed = true;
            if (Entered) _api.SetThreadContext(_old);
        }
    }
}
