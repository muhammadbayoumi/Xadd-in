using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace MbiWebWindowTest
{
    /// <summary>What a product gives the window. The window knows nothing else about it.</summary>
    internal interface IProduct
    {
        string Id { get; }
        string Title { get; }
        void Message(ShellForm window, Dictionary<string, object> message);
        /// <summary>False keeps the window open.</summary>
        bool Closing(ShellForm window);
        void Closed();
        /// <summary>The page stopped. The product puts its host back on screen; the window then loads the page again.</summary>
        void PageStopped(string kind);
    }

    /// <summary>
    /// One independent top-level window: no owner, since Windows hides an owned window when its owner is minimized, and a
    /// taskbar button of its own. It shows local files only.
    /// </summary>
    internal sealed class ShellForm : Form
    {
        private const string Host = "mbi-web-test.invalid";
        private static Task<CoreWebView2Environment> _environment;
        private static FileStream _slot;
        private static bool _loaderSet;
        private readonly IProduct _product;
        private WebView2 _view;
        private bool _closed;

        internal ShellForm(IProduct product)
        {
            _product = product;
            Text = product.Title;
            ShowInTaskbar = true;
            ShowIcon = true;
            Icon = SystemIcons.Application;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1100, 620);
            MinimumSize = new Size(640, 400);
            CreateView();
        }

        /// <summary>What the host does when another window takes the front from this one.</summary>
        internal static Action LeftFront = () => { };

        internal bool PageReady { get; private set; }
        internal bool PageFocused { get; private set; }
        internal Dictionary<string, object> Rects { get; private set; } = new Dictionary<string, object>();

        /// <summary>One environment per process and one data folder per running Excel, against WebView2Feedback #5770.</summary>
        private static Task<CoreWebView2Environment> Environment(Dictionary<string, object> hooks)
        {
            bool fresh = hooks.ContainsKey("newEnvironment");
            if (_environment != null && !_environment.IsFaulted && !fresh) return _environment;
            string root = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "MbiWebWindowTest");
            string folder = null;
            if (hooks.ContainsKey("sharedFolder")) folder = Path.Combine(root, "EXCEL-shared");
            else if (_slot != null) folder = Path.GetDirectoryName(_slot.Name);
            for (int n = 1; folder == null; n++)
            {
                string candidate = Path.Combine(root, "EXCEL-" + n);
                Directory.CreateDirectory(candidate);
                try { _slot = new FileStream(Path.Combine(candidate, "in-use"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); folder = candidate; }
                catch (IOException) when (n < 20) { }
            }
            string loader = Path.Combine(TestLog.Dir, "loader", System.Environment.Is64BitProcess ? "x64" : "x86");
            // Once per process: a second call throws, and there is one after the browser process has died.
            if (!_loaderSet) { CoreWebView2Environment.SetLoaderDllFolderPath(loader); _loaderSet = true; }
            TestLog.Write("environment", new { folder = Path.GetFileName(folder), args = Args(), version = CoreWebView2Environment.GetAvailableBrowserVersionString() });
            Task<CoreWebView2Environment> made = CoreWebView2Environment.CreateAsync(null, folder);
            if (!fresh) _environment = made;
            return made;
        }

        internal static string Args() => System.Environment.GetEnvironmentVariable("WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS");

        private async void CreateView()
        {
            try
            {
                // Excel's own message loop leaves no context behind, so without this the code after an await runs on another thread.
                if (!(SynchronizationContext.Current is WindowsFormsSynchronizationContext))
                    SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                var view = new WebView2 { Dock = DockStyle.Fill };
                _view = view;
                Controls.Add(view);
                await view.EnsureCoreWebView2Async(await Environment(TestLog.Hooks()));
                if (_closed || view != _view) return;
                CoreWebView2 core = view.CoreWebView2;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.SetVirtualHostNameToFolderMapping(Host, Path.Combine(TestLog.Dir, "web"), CoreWebView2HostResourceAccessKind.Deny);
                core.NavigationStarting += (s, e) => { if (new Uri(e.Uri).Host != Host) { e.Cancel = true; TestLog.Write("blocked", e.Uri); } };
                core.NewWindowRequested += (s, e) => { e.Handled = true; TestLog.Write("blocked", e.Uri); };
                core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
                core.WebResourceRequested += (s, e) => { if (new Uri(e.Request.Uri).Host != Host) TestLog.Write("outside-request", e.Request.Uri); };
                core.WebMessageReceived += Received;
                core.ProcessFailed += Failed;
                core.Navigate("https://" + Host + "/index.html?product=" + _product.Id);
            }
            catch (Exception e)
            {
                TestLog.Write("open-failed", new { type = e.GetType().Name, hresult = "0x" + e.HResult.ToString("X8"), e.Message });
                _product.PageStopped("open-failed");
                if (!IsDisposed) Close();
            }
        }

        private void Received(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            var m = TestLog.Json.Deserialize<Dictionary<string, object>>(e.WebMessageAsJson);
            switch ((string)m["t"])
            {
                case "rects": Rects = (Dictionary<string, object>)m["items"]; break;
                case "key": TestLog.Write("key", m); return;
                case "focus": PageFocused = (bool)m["on"]; TestLog.Write("page-focus", m["on"]); break;
                case "ready": PageReady = true; break;
                case "paste": BeginInvoke((Action)(() => { if (!_closed) Send(new { t = "exact", cells = Clip.ExactNumbers() }); })); return;
            }
            // Later, not inside WebView2's own callback: a product may open a dialog or call Excel.
            BeginInvoke((Action)(() => { if (!_closed) _product.Message(this, m); }));
        }

        private void Failed(object sender, CoreWebView2ProcessFailedEventArgs e)
        {
            TestLog.Write("process-failed", new { kind = e.ProcessFailedKind.ToString(), reason = e.Reason.ToString(), e.ExitCode });
            bool browser = e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited;
            if (!browser && e.ProcessFailedKind != CoreWebView2ProcessFailedKind.RenderProcessExited) return;
            PageReady = false;
            BeginInvoke((Action)(() =>
            {
                if (_closed) return;
                _product.PageStopped(e.ProcessFailedKind.ToString());
                if (browser)
                {
                    WebView2 dead = _view;
                    _environment = null;
                    Controls.Remove(dead);
                    dead.Dispose();
                    CreateView();
                }
                else _view.CoreWebView2.Reload();
            }));
        }

        internal void Send(object message)
        {
            if (PageReady) _view.CoreWebView2.PostWebMessageAsJson(TestLog.Json.Serialize(message));
        }

        internal void TakeKeyboard()
        {
            Activate();
            _view?.Focus();
        }

        protected override void OnActivated(EventArgs e) { base.OnActivated(e); TestLog.Write("window-activated"); _view?.Focus(); }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); TestLog.Write("window-deactivated"); if (!_closed && IsHandleCreated) BeginInvoke(LeftFront); }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.CloseReason == CloseReason.UserClosing && !_product.Closing(this)) e.Cancel = true;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _closed = true;
            TestLog.Write("window-closed", e.CloseReason.ToString());
            _product.Closed();
            _view?.Dispose();
            base.OnFormClosed(e);
        }
    }
}
