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

        /// <summary>
        /// Sets the calling thread's DPI awareness through <paramref name="api"/>, the host's Windows calls, until the block is
        /// disposed. Native code stays in the host (guard G13, design 2.9).
        /// </summary>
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

    /// <summary>The DPI awareness a thread or a window can have (design 3.3).</summary>
    public enum DpiAwareness
    {
        /// <summary>DPI unaware: bitmap-stretched by Windows on every monitor above 96 DPI.</summary>
        Unaware,

        /// <summary>System aware: sharp at the system's DPI, bitmap-stretched elsewhere. Calls from Office arrive in it.</summary>
        SystemAware,

        /// <summary>Per Monitor (v1): told of DPI changes, without the non-client area scaled.</summary>
        PerMonitor,

        /// <summary>Per Monitor v2: told of DPI changes for the whole tree, with the non-client area scaled.</summary>
        PerMonitorV2,
    }

    /// <summary>
    /// The Windows calls the DPI block makes, behind a seam so its rules are tested without changing a thread, and the
    /// reading of Windows' text size.
    /// </summary>
    public interface IDpiApi
    {
        /// <summary>The <c>DPI_AWARENESS_CONTEXT</c> pseudo-handle for an awareness.</summary>
        IntPtr ContextOf(DpiAwareness awareness);

        /// <summary>
        /// Sets the calling thread's context, as <c>SetThreadDpiAwarenessContext</c>: returns the old context, or
        /// <see cref="IntPtr.Zero"/> when Windows refuses the context and changes nothing.
        /// </summary>
        IntPtr SetThreadContext(IntPtr context);

        /// <summary>
        /// Windows' text size ("Make text bigger", in Settings under Accessibility), in per cent: 100 to 225. A page in
        /// WebView2 is drawn at the screen's scale times it, so a window that holds one counts its inside by both, and
        /// never by the scale alone (#2336). 100 where the user changed nothing.
        /// </summary>
        int TextSize();
    }
}
