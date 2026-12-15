using System;
using System.Runtime.InteropServices;

namespace mbi.platform.hosting
{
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

    /// <summary>The Windows calls the DPI block makes, behind a seam so its rules are tested without changing a thread.</summary>
    public interface IDpiApi
    {
        /// <summary>The <c>DPI_AWARENESS_CONTEXT</c> pseudo-handle for an awareness.</summary>
        IntPtr ContextOf(DpiAwareness awareness);

        /// <summary>
        /// Sets the calling thread's context, as <c>SetThreadDpiAwarenessContext</c>: returns the old context, or
        /// <see cref="IntPtr.Zero"/> when Windows refuses the context and changes nothing.
        /// </summary>
        IntPtr SetThreadContext(IntPtr context);
    }

    /// <summary>The user32 DPI calls (Windows 10 1607 and later; earlier, every call reports a refusal).</summary>
    public sealed class NativeDpiApi : IDpiApi
    {
        /// <summary>The one instance.</summary>
        public static readonly NativeDpiApi Instance = new NativeDpiApi();

        private NativeDpiApi()
        {
        }

        /// <summary>
        /// −1, −2, −3 and −4: <c>DPI_AWARENESS_CONTEXT_UNAWARE</c>, <c>_SYSTEM_AWARE</c>, <c>_PER_MONITOR_AWARE</c> and
        /// <c>_PER_MONITOR_AWARE_V2</c>.
        /// </summary>
        public IntPtr ContextOf(DpiAwareness awareness)
        {
            switch (awareness)
            {
                case DpiAwareness.Unaware: return new IntPtr(-1);
                case DpiAwareness.SystemAware: return new IntPtr(-2);
                case DpiAwareness.PerMonitor: return new IntPtr(-3);
                case DpiAwareness.PerMonitorV2: return new IntPtr(-4);
                default: throw new ArgumentOutOfRangeException(nameof(awareness), awareness, "Not a DPI awareness.");
            }
        }

        /// <inheritdoc/>
        public IntPtr SetThreadContext(IntPtr context)
        {
            try
            {
                return SetThreadDpiAwarenessContext(context);
            }
            catch (EntryPointNotFoundException)
            {
                return IntPtr.Zero;
            }
        }

        /// <summary>Whether the calling thread's context is <paramref name="awareness"/>'s; false where Windows has no such call.</summary>
        public bool ThreadIs(DpiAwareness awareness)
        {
            try
            {
                return AreDpiAwarenessContextsEqual(GetThreadDpiAwarenessContext(), ContextOf(awareness));
            }
            catch (EntryPointNotFoundException)
            {
                return false;
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("user32.dll")]
        private static extern IntPtr GetThreadDpiAwarenessContext();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AreDpiAwarenessContextsEqual(IntPtr dpiContextA, IntPtr dpiContextB);
    }
}
