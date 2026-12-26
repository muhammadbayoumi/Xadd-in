using Microsoft.Web.WebView2.Core;

namespace mbi.window.webview
{
    /// <summary>What brings the page back after a process of its browser ended.</summary>
    internal enum PageRepair
    {
        /// <summary>Nothing: the browser goes on, or starts that process again by itself.</summary>
        None,

        /// <summary>The page is loaded again into the browser that is there.</summary>
        LoadAgain,

        /// <summary>The browser is gone, and a new one is made.</summary>
        NewBrowser,
    }

    /// <summary>Which repair each kind of ended process needs.</summary>
    internal static class PageRepairs
    {
        /// <summary>The repair after a process of that kind ended.</summary>
        public static PageRepair After(CoreWebView2ProcessFailedKind kind)
        {
            switch (kind)
            {
                case CoreWebView2ProcessFailedKind.RenderProcessExited: return PageRepair.LoadAgain;
                case CoreWebView2ProcessFailedKind.BrowserProcessExited: return PageRepair.NewBrowser;
                default: return PageRepair.None;
            }
        }
    }
}
