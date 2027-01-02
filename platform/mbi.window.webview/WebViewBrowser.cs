using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.modules;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace mbi.window.webview
{
    /// <summary>WebView2 as the page's browser: it shows the page's own files and nothing else.</summary>
    internal sealed class WebViewBrowser : IPageBrowser
    {
        private readonly WebWindow _window;
        private readonly WebEngine _engine;
        private readonly IModuleLog _log;
        private readonly WebView2 _view = new WebView2();

        // After so many turns of the wait with no answer the browser hangs.
        private const int MostSilent = 5;

        // How long the control's end may hold the thread before the browser is ended for it. It is our own number, the same five seconds
        // that a question has.
        private static readonly TimeSpan LongestEnd = TimeSpan.FromSeconds(5);

        // How long the window's thread may have no turn before the browser is asked from another one. Its turns come each second (WebPage), and
        // the browser has five more to answer: our own numbers, for a hold that ends within ten. One that has missed turns before the hold has
        // what is left of the five (#2924).
        private static readonly TimeSpan LongestTurn = TimeSpan.FromSeconds(2);

        // "The requested resource is in use": the data folder is still held by a browser that has ended.
        private const int FolderInUse = unchecked((int)0x800700AA);

        // The browser's process, held by its handle from the opening: an id alone can belong to another program later.
        private Process _process;
        private Task<CoreWebView2Environment> _environment;
        private Task<string> _question, _pageQuestion;
        private int _silent;
        private bool _disposed;
        private IThreadTurns _turns;
        // The browser was ended by the watch, on its thread.
        private volatile bool _held;
        private bool _said;

        public WebViewBrowser(WebWindow window, WebEngine engine, IModuleLog log)
        {
            _window = window;
            _engine = engine;
            _log = log;
            // Give a new question a full timer turn. An ordinary question in flight should not cost a press.
            _window.BrowserSilent = () => _silent > 1 && !Answered;
        }

        public Control Control => _view;

        public event Action<string, string> Sent;

        public event Action<PageRepair> Ended;

        public async Task OpenAsync()
        {
            try
            {
                _environment = _engine.EnvironmentAsync();
                CoreWebView2Environment environment = await _environment;
                Task made;
                // The thread left the block at the await above, and this makes the browser's own windows. No test fails without the
                // block on today's WebView2; it is entered because one browser can serve only windows of the same awareness.
                using (_window.Block()) made = _view.EnsureCoreWebView2Async(environment);
                await made;
                Hold(_view.CoreWebView2.BrowserProcessId);
                _engine.Opened(_view.CoreWebView2.BrowserProcessId);
            }
            catch (Exception problem)
            {
                if (problem.HResult == FolderInUse) _engine.Abandon(_environment);
                else _engine.Forget(_environment);
                throw;
            }

            Prepare(_view.CoreWebView2);
            _view.CoreWebView2.Navigate(PageRequest.Start);
        }

        // Not CoreWebView2.Reload: where the page's process ended before it had loaded, the address is still about:blank.
        public void Reload() => _view.CoreWebView2.Navigate(PageRequest.Start);

        public void Ask()
        {
            if (_process == null) return;
            if (_question != null && _question.IsCompleted)
            {
                // An answer that is an error is an answer too; reading it keeps it from being an unobserved one.
                _ = _question.Exception;
                _question = null;
                _silent = 0;
            }

            _silent++;
            TellWatch();
            if (_question == null) Question();
        }

        public void AskAnew()
        {
            if (_process == null) return;
            // It answered, and nobody has looked yet: the turns it had missed are not this question's.
            if (Answered) _silent = 0;
            TellWatch();
            // Nobody waits for the older one any more; its error is read all the same, as in Ask.
            _question?.ContinueWith(old => _ = old.Exception, TaskContinuationOptions.ExecuteSynchronously);
            Question();
        }

        // The turns come a second apart, and the one that asks is owed nothing yet.
        private void TellWatch() => _turns.Turn(_view.Handle, TimeSpan.FromSeconds(Math.Max(0, _silent - 1)));

        private void Question()
        {
            Task asked = _question = _view.CoreWebView2.CallDevToolsProtocolMethodAsync("Browser.getVersion", "{}");
            // Said as it comes, on the window's thread: until the next turn the watch would hold the older silence against the browser.
            asked.ContinueWith(_ =>
            {
                if (_process != null && ReferenceEquals(asked, _question)) _turns.Turn(_view.Handle, TimeSpan.Zero);
            }, TaskContinuationOptions.ExecuteSynchronously);
        }

        public bool Answered => _question?.IsCompleted ?? true;

        // The page's own thread runs it, so a script that never ends keeps it waiting. An error is no answer: the page has not run it.
        public void AskPage()
        {
            try
            {
                _pageQuestion = _view.CoreWebView2.ExecuteScriptAsync("0");
            }
            catch (Exception problem)
            {
                _pageQuestion = Task.FromException<string>(problem);
            }

            _pageQuestion.ContinueWith(asked => _ = asked.Exception, TaskContinuationOptions.ExecuteSynchronously);
        }

        public bool PageAnswered => _pageQuestion == null || _pageQuestion.Status == TaskStatus.RanToCompletion;

        public bool HasGone
        {
            get
            {
                try
                {
                    return _process?.HasExited == true;
                }
                catch (Win32Exception)
                {
                    // Windows does not say: WebView2 will.
                    return false;
                }
            }
        }

        public bool Hangs => _silent >= MostSilent && !Answered;

        public void TakeAsHung() => _silent = MostSilent;

        public void Post(string message) => _view.CoreWebView2.PostWebMessageAsJson(message);

        /// <summary>
        /// Ends the control. It waits for the browser's answer and holds Excel's thread with it, so a browser that does not
        /// answer any more is ended first, and one that is found out only by that wait after <see cref="LongestEnd"/>. One that answers
        /// never is: all windows of one engine share it.
        /// </summary>
        public void Dispose()
        {
            if (_disposed) return;
            // Open, and closed before the opening's own code had its turn.
            if (_process == null && _view.CoreWebView2 != null) Hold(_view.CoreWebView2.BrowserProcessId);
            _disposed = true;
            _window.BrowserSilent = null;
            // Before the process is let go: the watch ends it by its handle.
            _turns?.Dispose();
            if (_held)
            {
                _engine.Abandon(_environment);
                SayHeld();
            }
            // Seen before Windows has let its folder go: the next one in it could fail to start.
            else if (HasGone) _engine.Abandon(_environment);
            else if (Hangs)
            {
                _log.Warning("The page's browser does not answer and is ended.");
                Kill(_process);
                _engine.Abandon(_environment);
            }

            Process process = _process;
            _process = null;
            using (process) EndView(process);
        }

        // Without a process the browser has not opened, and the control's end waits for nothing (tried with one that hung as it started).
        private void EndView(Process process)
        {
            if (process == null)
            {
                _view.Dispose();
                return;
            }

            bool late = false;
            IDisposable watch = _engine.Watch.Start(LongestEnd, () =>
            {
                late = true;
                Kill(process);
            });
            try
            {
                _view.Dispose();
            }
            finally
            {
                watch.Dispose();
                // Also where the control's end has failed: the folder of a browser that was ended is not used again.
                if (late) _engine.Abandon(_environment);
            }

            if (late) _log.Warning("The page's browser held the closing and was ended.");
        }

        private static void Kill(Process process)
        {
            try
            {
                process.Kill();
            }
            catch (Exception ended) when (ended is InvalidOperationException || ended is Win32Exception)
            {
                // It has ended already.
            }
        }

        private void Hold(uint id)
        {
            if (_disposed) return;
            try
            {
                _process = Process.GetProcessById((int)id);
                _ = _process.Handle;
                Process process = _process;
                // Anything that Windows tells the browser's window holds the thread while the browser hangs, below any code of ours: the
                // keyboard that goes to another window, or a new size. The page's own turns stand still with it.
                _turns = _engine.Watch.Follow(process.Id, LongestTurn, LongestEnd, () =>
                {
                    _held = true;
                    _engine.IsEnded(_environment);
                    Kill(process);
                });
                // The first one now: the browser can hang before the page's next turn.
                _turns.Turn(_view.Handle, TimeSpan.Zero);
            }
            catch (Exception ended) when (ended is ArgumentException || ended is InvalidOperationException || ended is Win32Exception)
            {
                // It has ended already, and WebView2 says so by itself.
                _process?.Dispose();
                _process = null;
            }
        }

        // Once: the browser's end is told by WebView2, or the window closes before that.
        private void SayHeld()
        {
            if (!_held || _said) return;
            _said = true;
            _log.Warning("The page's browser held the window's thread and was ended.");
        }

        private void Prepare(CoreWebView2 core)
        {
            CoreWebView2Settings settings = core.Settings;
            settings.AreHostObjectsAllowed = false;
            settings.AreDefaultScriptDialogsEnabled = false;
            settings.AreDevToolsEnabled = false;
            settings.AreDefaultContextMenusEnabled = false;
            settings.AreBrowserAcceleratorKeysEnabled = false;
            settings.IsStatusBarEnabled = false;
            settings.IsBuiltInErrorPageEnabled = false;
            settings.IsZoomControlEnabled = false;
            settings.IsPinchZoomEnabled = false;
            settings.IsSwipeNavigationEnabled = false;
            settings.IsGeneralAutofillEnabled = false;
            settings.IsPasswordAutosaveEnabled = false;
            // The page's top row is the window's title bar: app-region in its styles. It counts from the next address on.
            settings.IsNonClientRegionSupportEnabled = true;

            core.NavigationStarting += (s, e) =>
            {
                // Even another address of our own would leave the window with no page.
                if (e.Uri == PageRequest.Start) return;
                e.Cancel = true;
                _log.Warning("The page was kept from opening another address.");
            };
            core.FrameNavigationStarting += (s, e) => e.Cancel = true;
            core.NewWindowRequested += (s, e) => e.Handled = true;
            core.PermissionRequested += (s, e) => e.State = CoreWebView2PermissionState.Deny;
            core.DownloadStarting += (s, e) => e.Cancel = true;

            core.AddWebResourceRequestedFilter("*://*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
            core.WebResourceRequested += (s, e) => ModuleGuard.Run(_log, "Answering the page", () =>
            {
                PageRequest answer = PageRequest.Answer(e.Request.Uri);
                e.Response = core.Environment.CreateWebResourceResponse(answer.Body, answer.Status, answer.Reason, answer.Headers);
            });
            core.WebMessageReceived += (s, e) => Sent?.Invoke(e.Source, e.WebMessageAsJson);
            core.ProcessFailed += (s, e) => Failed(e.ProcessFailedKind, e.Reason);
        }

        private void Failed(CoreWebView2ProcessFailedKind kind, CoreWebView2ProcessFailedReason reason)
        {
            PageRepair repair = PageRepairs.After(kind);
            if (repair == PageRepair.NewBrowser) _engine.Forget(_environment);
            if (repair != PageRepair.None) Ended?.Invoke(repair);
            // Last: a log that throws must not keep the page from coming back.
            _log.Warning("WebView2 reports " + kind + ", " + reason + ".");
            SayHeld();
        }
    }
}
