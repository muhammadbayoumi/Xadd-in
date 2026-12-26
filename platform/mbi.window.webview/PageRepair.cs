using Microsoft.Web.WebView2.Core;

namespace mbi.window.webview
{
    /// <summary>What brings the page back after a process of the browser ended.</summary>
    internal enum PageRepair
    {
        /// <summary>Nothing: the browser goes on, or starts that process again by itself.</summary>
        None,

        /// <summary>The page is loaded again in the browser that is there.</summary>
        LoadAgain,

        /// <summary>The browser is gone, and nothing can be loaded into it: a new one is made.</summary>
        NewBrowser,
    }

    /// <summary>Which repair each ended process needs.</summary>
    internal static class PageRepairs
    {
        /// <summary>The repair for a process that failed.</summary>
        public static PageRepair After(CoreWebView2ProcessFailedKind kind)
        {
            switch (kind)
            {
                case CoreWebView2ProcessFailedKind.BrowserProcessExited: return PageRepair.NewBrowser;
                case CoreWebView2ProcessFailedKind.RenderProcessExited: return PageRepair.LoadAgain;
                default: return PageRepair.None;
            }
        }
    }
}
