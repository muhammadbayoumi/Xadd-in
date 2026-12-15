using System;
using System.Runtime.InteropServices;
using mbi.platform.hosting;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// The user32 DPI calls behind <see cref="IDpiApi"/> (Windows 10 1607 and later; earlier, every call reports a refusal).
    /// Here in the host, since platform code runs no native code (guard G13, design 2.9). Platform.Tests links this file.
    /// </summary>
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
