using System;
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

        public WebViewBrowser(WebWindow window, WebEngine engine, IModuleLog log)
        {
            _window = window;
            _engine = engine;
            _log = log;
        }

        public Control Control => _view;

        public event Action<string, string> Sent;

        public event Action<PageRepair> Ended;

        public async Task OpenAsync()
        {
            try
            {
                CoreWebView2Environment environment = await _engine.EnvironmentAsync();
                Task made;
                // The thread left the block at the await above, and this makes the browser's own windows. No test fails without the
                // block on today's WebView2; it is entered because one browser can serve only windows of the same awareness.
                using (_window.Block()) made = _view.EnsureCoreWebView2Async(environment);
                await made;
            }
            catch
            {
                _engine.Forget();
                throw;
            }

            Prepare(_view.CoreWebView2);
            _view.CoreWebView2.Navigate(PageRequest.Start);
        }

        public void Reload() => _view.CoreWebView2.Reload();

        public void Post(string message) => _view.CoreWebView2.PostWebMessageAsJson(message);

        public void Dispose() => _view.Dispose();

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
            _log.Warning("WebView2 reports " + kind + ", " + reason + ".");
            PageRepair repair = PageRepairs.After(kind);
            if (repair == PageRepair.NewBrowser) _engine.Forget();
            if (repair != PageRepair.None) Ended?.Invoke(repair);
        }
    }
}
