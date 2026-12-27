using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;
using mbi.platform.hosting;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// The user32 DPI calls behind <see cref="IDpiApi"/> (Windows 10 1607 and later; earlier, every call reports a refusal),
    /// and Windows' text size, which is read from where Settings keeps it. Here in the host, since platform code runs no
    /// native code (guard G13, design 2.9). Platform.Tests links this file.
    /// </summary>
    public sealed class NativeDpiApi : IDpiApi
    {
        /// <summary>The one instance.</summary>
        public static readonly NativeDpiApi Instance = new NativeDpiApi();

        // Windows' text size, in per cent, and where Settings keeps it.
        private const int TextSizeLeast = 100, TextSizeMost = 225;
        private const string TextSizeKey = @"Software\Microsoft\Accessibility";
        private const string TextSizeName = "TextScaleFactor";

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

        /// <summary>
        /// Windows' text size, in per cent: the number <c>TextScaleFactor</c> under
        /// <c>HKEY_CURRENT_USER\Software\Microsoft\Accessibility</c>. It is 100 where there is none, which is so until the
        /// user changes the size, where it is no whole number, and where it cannot be read; past an end it takes that end,
        /// 100 or 225. The key has no page of its own at Microsoft. The documented way, <c>UISettings.TextScaleFactor</c> of
        /// <c>Windows.UI.ViewManagement</c>, needs a package, which the add-in has none of on net48 (#2336).
        /// </summary>
        public int TextSize()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(TextSizeKey, false))
                    return TextSizeOf(key?.GetValue(TextSizeName));
            }
            catch (Exception problem) when (problem is IOException || problem is SecurityException || problem is UnauthorizedAccessException)
            {
                return TextSizeLeast;
            }
        }

        /// <summary>
        /// What the key holds as the text size, in per cent: 100 where there is none or it is no whole number, and the
        /// nearest end past one.
        /// </summary>
        /// <param name="value">The value as <see cref="RegistryKey.GetValue"/> gives it: an <see cref="int"/> for a DWORD.</param>
        internal static int TextSizeOf(object value)
        {
            long number;
            if (value == null || !long.TryParse(value.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                return TextSizeLeast;
            return (int)Math.Max(TextSizeLeast, Math.Min(TextSizeMost, number));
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
