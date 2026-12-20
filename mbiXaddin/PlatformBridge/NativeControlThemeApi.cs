using System;
using System.Runtime.InteropServices;
using mbi.platform.window;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// The uxtheme call behind <see cref="IControlThemeApi"/>, the TableEditor's seam (W-S7, #147). Here in the host, since
    /// platform code runs no native code (guard G13, design 2.9). The gallery links this file.
    /// </summary>
    public sealed class NativeControlThemeApi : IControlThemeApi
    {
        /// <summary>The one instance.</summary>
        public static readonly NativeControlThemeApi Instance = new NativeControlThemeApi();

        /// <inheritdoc />
        public void SetDarkParts(IntPtr hwnd, bool dark) => SetWindowTheme(hwnd, dark ? "DarkMode_Explorer" : null, null);

        /// <inheritdoc />
        public void SetDarkField(IntPtr hwnd, bool dark) => SetWindowTheme(hwnd, dark ? "DarkMode_CFD" : null, null);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);
    }
}
