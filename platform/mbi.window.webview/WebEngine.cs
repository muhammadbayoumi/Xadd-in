using System;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace mbi.window.webview
{
    /// <summary>
    /// WebView2 in this process: one environment and one data folder for all its windows. The program makes one, and disposes it
    /// when it ends.
    /// </summary>
    public sealed class WebEngine : IDisposable
    {
        private readonly string _dataRoot;
        private BrowserFolder _folder;
        private Task<CoreWebView2Environment> _environment;

        /// <summary>
        /// An engine that keeps its data under <paramref name="dataRoot"/>: a folder on this computer for this kind of program
        /// alone, since another program's browser does not share one. The user's work is never kept there.
        /// </summary>
        public WebEngine(string dataRoot)
        {
            _dataRoot = dataRoot ?? throw new ArgumentNullException(nameof(dataRoot));
        }

        /// <summary>The environment, made the first time and again after <see cref="Forget"/>.</summary>
        internal Task<CoreWebView2Environment> EnvironmentAsync()
        {
            if (_folder == null) _folder = BrowserFolder.Take(_dataRoot);
            return _environment ?? (_environment = CoreWebView2Environment.CreateAsync(null, _folder.Path));
        }

        /// <summary>The environment failed or its browser ended, so the next page gets a new one, in the same folder.</summary>
        internal void Forget() => _environment = null;

        /// <summary>Lets the data folder go, for the next program.</summary>
        public void Dispose() => _folder?.Dispose();
    }
}
