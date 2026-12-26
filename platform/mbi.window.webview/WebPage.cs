using System;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.modules;
using mbi.window.web;

namespace mbi.window.webview
{
    /// <summary>
    /// The page in a <see cref="WebWindow"/>: it opens the page and passes messages both ways. Everything runs on the window's
    /// thread, and the browser ends with the window.
    /// </summary>
    public sealed class WebPage
    {
        private readonly WebWindow _window;
        private readonly IModuleLog _log;
        private readonly Func<IPageBrowser> _make;
        private IPageBrowser _browser;
        private bool _opened;
        private bool _ready;

        internal WebPage(WebWindow window, IModuleLog log, Func<IPageBrowser> make)
        {
            _window = window;
            _log = log;
            _make = make;
            _window.Disposed += (s, e) => ModuleGuard.Run(_log, "Closing the page", () =>
            {
                _ready = false;
                _browser?.Dispose();
            });
        }

        /// <summary>
        /// A message of the page, on the window's thread and outside the browser's own call. After each <c>ready</c> the page has
        /// lost everything it was sent, so the listener sends all of it again.
        /// </summary>
        public event Action<PageMessage> Received;

        /// <summary>Opens the page, once.</summary>
        /// <exception cref="InvalidOperationException">The page was opened before.</exception>
        public void Open()
        {
            if (_opened) throw new InvalidOperationException("The page is opened once.");
            _opened = true;
            if (_window.IsDisposed) return; // Closed before its page was opened: nobody would end the browser.
            ModuleGuard.Fire(_log, "Opening the page", StartAsync);
        }

        /// <summary>
        /// Sends the page a message. It is dropped while the page is not ready, and nothing is lost by that: the page's next
        /// <c>ready</c> asks for everything.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="message"/> is null.</exception>
        public void Send(string message)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            _window.Post(() => ModuleGuard.Run(_log, "Sending to the page", () =>
            {
                if (_ready) _browser.Post(message);
            }));
        }

        private async Task StartAsync()
        {
            Task opened;
            // Never an await in the block: it belongs to the thread, and must be left before the method gives control back.
            using (_window.Block())
            {
                _browser = _make();
                _browser.Sent += (source, json) =>
                    _window.Post(() => ModuleGuard.Run(_log, "Reading the page's message", () => Read(source, json)));
                _window.SetContent(_browser.Control);
                opened = _browser.OpenAsync();
            }

            await opened;
        }

        private void Read(string source, string json)
        {
            if (!PageRequest.Allows(source))
            {
                _log.Warning("A message from another address was refused.");
                return;
            }

            PageMessage message;
            try
            {
                message = PageMessage.Read(json);
                if (message.Name == WebMessages.Failed)
                {
                    _log.Warning("The page failed at \"" + message.Text("at") + "\": " + message.Text("text"));
                    return;
                }
            }
            catch (PageMessageException problem)
            {
                _log.Warning(problem.Message);
                return;
            }

            if (!WebMessages.ToWindow.Contains(message.Name))
            {
                _log.Info("The page sent \"" + message.Name + "\", which this window does not know.");
                return;
            }

            if (message.Name == WebMessages.Ready)
            {
                _ready = true;
                // The first key the user types reaches the page. Only when the window has the keyboard: the page would take it
                // from Excel otherwise.
                if (_window.ContainsFocus) _browser.Control.Focus();
            }

            Received?.Invoke(message);
        }
    }
}
