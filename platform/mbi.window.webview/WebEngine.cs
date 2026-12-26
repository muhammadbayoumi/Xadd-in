using System;
using System.Collections.Generic;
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
        // The folders no window of this program uses again. Their files stay open until the program ends, so that nobody takes them.
        private static readonly List<BrowserFolder> Abandoned = new List<BrowserFolder>();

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

        /// <summary>
        /// The environment failed or its browser ended, so the next page gets a new one, in the same folder. Nothing where the
        /// engine has another one by now: the end of a shared browser is told to every window, and a late one must not drop
        /// what the first has just made.
        /// </summary>
        /// <param name="environment">What <see cref="EnvironmentAsync"/> gave.</param>
        internal void Forget(Task<CoreWebView2Environment> environment)
        {
            if (environment != null && ReferenceEquals(environment, _environment)) _environment = null;
        }

        /// <summary>
        /// As <see cref="Forget"/>, and the next page gets another folder too. Windows holds the folder of a browser that was
        /// ended for a while, up to a minute on a busy computer, and refuses every start in it meanwhile. Nothing of the
        /// user's work is in it.
        /// </summary>
        /// <param name="environment">What <see cref="EnvironmentAsync"/> gave.</param>
        internal void Abandon(Task<CoreWebView2Environment> environment)
        {
            if (environment == null || !ReferenceEquals(environment, _environment)) return;
            _environment = null;
            Abandoned.Add(_folder);
            _folder = null;
        }

        /// <summary>Lets the abandoned folders go, so that a test can delete them.</summary>
        internal static void ReleaseAbandoned()
        {
            foreach (BrowserFolder folder in Abandoned) folder.Dispose();
            Abandoned.Clear();
        }

        /// <summary>Lets the data folder go, for the next program.</summary>
        public void Dispose() => _folder?.Dispose();
    }
}
