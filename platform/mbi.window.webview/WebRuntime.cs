using System;
using Microsoft.Web.WebView2.Core;

namespace mbi.window.webview
{
    /// <summary>
    /// Microsoft's WebView2 Runtime, which draws the page. Windows 11 has it. Where it is missing or too old the user is told so
    /// and pointed to Microsoft: the add-in downloads nothing.
    /// </summary>
    public static class WebRuntime
    {
        /// <summary>Microsoft's page for users, where the runtime is downloaded.</summary>
        public const string Address = "https://developer.microsoft.com/microsoft-edge/webview2/consumer";

        private static bool _loaderSet;

        /// <summary>
        /// Says in which folder this process finds <c>WebView2Loader.dll</c>, in its own bitness. Called before anything else of
        /// WebView2, which refuses it afterwards; only the first call in a process counts. A program that has the loader
        /// where the build puts it, under <c>runtimes</c> with one for each bitness, needs no call.
        /// </summary>
        public static void UseLoader(string folder)
        {
            if (folder == null) throw new ArgumentNullException(nameof(folder));
            if (_loaderSet) return;
            CoreWebView2Environment.SetLoaderDllFolderPath(folder);
            _loaderSet = true;
        }

        /// <summary>
        /// Why the window cannot open on this computer, in words for the user; null when it can. Asked before a window is made.
        /// </summary>
        public static string Problem() => Problem(() => CoreWebView2Environment.GetAvailableBrowserVersionString());

        internal static string Problem(Func<string> installed)
        {
            string found;
            try
            {
                found = installed();
            }
            catch (WebView2RuntimeNotFoundException)
            {
                return "This window needs Microsoft Edge WebView2 Runtime, and it is not on this computer. Install it from Microsoft, then open the window again:\n" + Address;
            }

            // The version this package was released with.
            string oldest = new CoreWebView2EnvironmentOptions().TargetCompatibleBrowserVersion;
            if (CoreWebView2Environment.CompareBrowserVersions(found, oldest) >= 0) return null;
            return "This window needs Microsoft Edge WebView2 Runtime " + oldest + " or later, and this computer has " + found + ". Install the new one from Microsoft, then open the window again:\n" + Address;
        }
    }
}
