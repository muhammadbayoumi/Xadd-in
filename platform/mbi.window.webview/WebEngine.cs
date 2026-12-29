using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace mbi.window.webview
{
    /// <summary>
    /// WebView2 in this process: one environment and one data folder for all its windows. Whoever makes one disposes it after
    /// its last window has closed.
    /// </summary>
    public sealed class WebEngine : IDisposable
    {
        // The folders of browsers that were ended, the oldest first, each with its browser where that is known. Their files stay open, so that
        // nobody takes them, until no other folder is free.
        private static readonly List<KeyValuePair<BrowserFolder, Process>> Abandoned = new List<KeyValuePair<BrowserFolder, Process>>();

        // The folders of closed engines whose browser has not ended yet. Windows ends it some time after its last window, mostly within a
        // second, on a busy computer after ten or more, and a new browser in the same folder waits for that. So the next engine takes the next
        // folder, and this one is let go once its browser has ended.
        private static readonly List<KeyValuePair<BrowserFolder, Process>> Ending = new List<KeyValuePair<BrowserFolder, Process>>();

        // No name is looked up and no connection goes around a proxy. The page's requests are answered by WebViewBrowser, but a
        // preconnect link and WebRTC open connections without a request, and the page's policy stops neither. Every environment
        // of one folder needs the same options.
        private const string NoNetwork = "--host-resolver-rules=\"MAP * ~NOTFOUND\" --webrtc-ip-handling-policy=disable_non_proxied_udp";

        private readonly string _dataRoot;
        private BrowserFolder _folder;
        private Task<CoreWebView2Environment> _environment;
        // The one whose browser a watch has ended, on the watch's thread.
        private volatile Task<CoreWebView2Environment> _ended;
        // The browser that runs in the folder, as far as it was told.
        private Process _browser;

        /// <summary>
        /// An engine that keeps its data under <paramref name="dataRoot"/>: a folder on this computer for this kind of program
        /// alone. Each program takes a folder of its own in it, since two that share one can fail to open. The user's work is
        /// not saved there, but the dump of a crashed page can hold what the page showed.
        /// </summary>
        /// <param name="dataRoot">The folder.</param>
        /// <param name="watch">Ends a browser that holds the window's thread, while the window is open and as it closes.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public WebEngine(string dataRoot, IHoldWatch watch)
        {
            _dataRoot = dataRoot ?? throw new ArgumentNullException(nameof(dataRoot));
            Watch = watch ?? throw new ArgumentNullException(nameof(watch));
        }

        /// <summary>The host's watch over the window's thread.</summary>
        internal IHoldWatch Watch { get; }

        /// <summary>The environment, made the first time and again after <see cref="Forget"/>.</summary>
        internal Task<CoreWebView2Environment> EnvironmentAsync()
        {
            if (_folder == null)
            {
                LetGo(ended: true);
                _folder = FreeFolder(_dataRoot);
            }

            return _environment ?? (_environment = CoreWebView2Environment.CreateAsync(null, _folder.Path, Options()));
        }

        /// <summary>A window's browser is open. All windows of one engine have the same one.</summary>
        /// <param name="process">Its process id.</param>
        internal void Opened(uint process)
        {
            // Another window on the same browser.
            if (_browser != null && !HasEnded(_browser)) return;
            _browser?.Dispose();
            _browser = null;
            try
            {
                Process browser = Process.GetProcessById((int)process);
                // Held, so that its id is nobody else's while it is asked for.
                _ = browser.Handle;
                _browser = browser;
            }
            catch (Exception ended) when (ended is ArgumentException || ended is InvalidOperationException || ended is Win32Exception)
            {
                // It has ended already, and holds nothing.
            }
        }

        // Its own crash reporting means that Windows sends no dump to Microsoft: a crashed page's dump holds words of the drawing.
        private static CoreWebView2EnvironmentOptions Options() =>
            new CoreWebView2EnvironmentOptions(NoNetwork) { IsCustomCrashReportingEnabled = true };

        /// <summary>
        /// The environment failed or its browser ended, so the next page gets a new one, in the same folder. Nothing where the
        /// engine has another one by now: the end of a shared browser is told to every window, and a late one must not drop
        /// what the first has just made.
        /// </summary>
        /// <param name="environment">What <see cref="EnvironmentAsync"/> gave.</param>
        internal void Forget(Task<CoreWebView2Environment> environment)
        {
            if (environment == null || !ReferenceEquals(environment, _environment)) return;
            if (ReferenceEquals(environment, _ended)) Abandon(environment);
            else _environment = null;
        }

        /// <summary>
        /// Said from any thread, before its browser is ended: <see cref="Forget"/> is then <see cref="Abandon"/>, whichever of its windows
        /// hears of the end first.
        /// </summary>
        /// <param name="environment">What <see cref="EnvironmentAsync"/> gave.</param>
        internal void IsEnded(Task<CoreWebView2Environment> environment) => _ended = environment;

        /// <summary>
        /// As <see cref="Forget"/>, and the next page gets another folder too. Windows holds the folder of a browser that was
        /// ended for a while, up to a minute on a busy computer, and refuses every start in it meanwhile. No work of the
        /// user is lost with it.
        /// </summary>
        /// <param name="environment">What <see cref="EnvironmentAsync"/> gave.</param>
        internal void Abandon(Task<CoreWebView2Environment> environment)
        {
            if (environment == null || !ReferenceEquals(environment, _environment)) return;
            _environment = null;
            KeepAway(_folder, _browser);
            _folder = null;
            _browser = null;
        }

        /// <summary>Holds a folder until no other is free.</summary>
        /// <param name="folder">The folder.</param>
        /// <param name="browser">The browser that ran in it; null where it is not known.</param>
        internal static void KeepAway(BrowserFolder folder, Process browser) => Abandoned.Add(new KeyValuePair<BrowserFolder, Process>(folder, browser));

        /// <summary>
        /// The first folder nobody holds, or else the one abandoned longest ago whose browser has ended. Where Windows still holds that one,
        /// the start in it fails, it is abandoned anew, and the next start takes the next.
        /// </summary>
        /// <param name="root">Where the folders are.</param>
        /// <exception cref="IOException">Every folder is held, and none can be let go.</exception>
        internal static BrowserFolder FreeFolder(string root)
        {
            while (true)
            {
                try
                {
                    return BrowserFolder.Take(root);
                }
                catch (IOException)
                {
                    int oldest = Abandoned.FindIndex(one => one.Key.Root == root && (one.Value == null || HasEnded(one.Value)));
                    if (oldest < 0) throw;
                    KeyValuePair<BrowserFolder, Process> free = Abandoned[oldest];
                    Abandoned.RemoveAt(oldest);
                    free.Key.Dispose();
                    free.Value?.Dispose();
                }
            }
        }

        /// <summary>Lets the abandoned folders go, so that a test can delete them.</summary>
        internal static void ReleaseAbandoned()
        {
            foreach (KeyValuePair<BrowserFolder, Process> one in Abandoned)
            {
                one.Key.Dispose();
                one.Value?.Dispose();
            }

            Abandoned.Clear();
            LetGo(ended: false);
        }

        // The folders whose browser has ended, or all of them.
        private static void LetGo(bool ended)
        {
            foreach (KeyValuePair<BrowserFolder, Process> one in Ending.Where(one => !ended || HasEnded(one.Value)).ToList())
            {
                Ending.Remove(one);
                one.Key.Dispose();
                one.Value.Dispose();
            }
        }

        /// <summary>Lets the data folder go, for the next window or program: at once, or when its browser has ended.</summary>
        public void Dispose()
        {
            if (_folder != null && _browser != null && !HasEnded(_browser)) Ending.Add(new KeyValuePair<BrowserFolder, Process>(_folder, _browser));
            else
            {
                _folder?.Dispose();
                _browser?.Dispose();
            }

            _folder = null;
            _browser = null;
            _environment = null;
        }

        // A process that cannot be asked is taken to have ended: a window waits then, as it always did, and none is kept from opening.
        private static bool HasEnded(Process browser)
        {
            try
            {
                return browser.HasExited;
            }
            catch (Exception problem) when (problem is InvalidOperationException || problem is Win32Exception)
            {
                return true;
            }
        }
    }
}
