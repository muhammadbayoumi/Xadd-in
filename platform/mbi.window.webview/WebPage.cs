using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.modules;
using mbi.window.web;

namespace mbi.window.webview
{
    /// <summary>
    /// The page in a <see cref="WebWindow"/>: it opens the page, passes messages both ways, and brings the page back when it
    /// or its browser ends. Everything runs on the window's thread, and the browser ends with the window.
    /// </summary>
    public sealed class WebPage
    {
        // How often one window starts its page before it gives up. It is our own number. It is never counted from one again, so a
        // page that ends each time it has opened cannot start for ever.
        private const int Most = 5;

        // The wait for the page is this many turns of the timer, not one long one. Excel's thread can be busy for longer than the
        // whole wait, and Windows gives a blocked thread one turn for it, so that time does not count against the page.
        private const int Turns = 30;

        private readonly WebWindow _window;
        private readonly IModuleLog _log;
        private readonly Func<IPageBrowser> _make;
        private readonly Func<Task> _rest;
        private readonly System.Windows.Forms.Timer _patience;

        // The user has closed the window, and the browser is asked once more before it is let go: five seconds at most, in turns
        // for the reason of Turns. Windows gives a turn of 50 ms about every 62.
        private const int LastTurns = 80;
        private readonly System.Windows.Forms.Timer _leaving = new System.Windows.Forms.Timer { Interval = 50 };
        private int _left;

        // The page is asked at the user's close whether it lives: five seconds, in turns for the reason of Turns. It is our own number, the same
        // that the browser has.
        private const int SilentTurns = 50;
        private readonly System.Windows.Forms.Timer _listening = new System.Windows.Forms.Timer { Interval = 100 };
        private int _listened;
        private Action _silent;
        private IPageBrowser _browser;
        private int _starts;
        private int _waited;
        private bool _ready;
        private readonly Queue<Action> _held = new Queue<Action>();
        private bool _alone;

        /// <summary>The page of <paramref name="window"/>, not opened yet.</summary>
        /// <param name="window">The window the page stands in.</param>
        /// <param name="log">Takes what goes wrong.</param>
        /// <param name="make">Makes a browser.</param>
        /// <param name="rest">What is waited for between two starts.</param>
        /// <param name="patience">How many milliseconds the page has to say that it is ready.</param>
        internal WebPage(WebWindow window, IModuleLog log, Func<IPageBrowser> make, Func<Task> rest, int patience)
        {
            _window = window;
            _log = log;
            _make = make;
            _rest = rest;
            // A timer, not a Task: the test runner waits for every async void a test began, and ModuleGuard.Fire is one.
            _patience = new System.Windows.Forms.Timer { Interval = Math.Max(1, patience / Turns) };
            _patience.Tick += (s, e) => ModuleGuard.Run(_log, "Waiting for the page", () =>
            {
                // As long as there is a page, also once it is shown: a browser that hangs later has to be known when the window
                // closes, or closing it holds Excel's thread. Only a page that is not ready yet can be given up.
                if (_browser?.HasGone == true)
                {
                    BringBack(PageRepair.NewBrowser);
                    return;
                }

                _browser?.Ask();
                _window.BrowserAsked();
                // The user waits for it: a new size would wait as long as the browser hangs. It is ended, and the page comes back.
                if (_window.WaitsForBrowser && _browser?.Hangs == true)
                {
                    BringBack(PageRepair.NewBrowser);
                    return;
                }

                if (!_ready && ++_waited >= Turns) StopWaiting();
            });
            _leaving.Tick += (s, e) => ModuleGuard.Run(_log, "Closing the page", Leave);
            _listening.Tick += (s, e) => ModuleGuard.Run(_log, "Waiting for the page's answer", Listen);
            _window.PutOffClosing = PutOffClosing;
            // As the window closes, before its controls are taken apart: a browser that does not answer has to be ended before its
            // control goes, or that holds the thread. Leaving is for a window that is disposed without being closed.
            _window.FormClosed += (s, e) => ModuleGuard.Run(_log, "Closing the page", Drop);
            _window.Leaving += () => ModuleGuard.Run(_log, "Closing the page", Drop);
            _window.Disposed += (s, e) =>
            {
                _patience.Dispose();
                _leaving.Dispose();
                _listening.Dispose();
            };
        }

        /// <summary>
        /// The page of <paramref name="window"/>, in the browser of <paramref name="engine"/>. Ask
        /// <see cref="WebRuntime.Problem()"/> first; listen to <see cref="Received"/>, then call <see cref="Open"/>.
        /// </summary>
        public WebPage(WebWindow window, WebEngine engine, IModuleLog log)
            // A second between two starts gives a browser that is still ending time to let its folder go. Thirty seconds for the
            // page to say that it is ready is our own number.
            : this(window, log, () => new WebViewBrowser(window, engine, log), () => Task.Delay(1000), 30000)
        {
        }

        /// <summary>
        /// A message of the page, on the window's thread and outside the browser's own call. After each <c>ready</c> the page has
        /// lost everything it was sent, so the listener sends all of it again.
        /// </summary>
        public event Action<PageMessage> Received;

        // A detached tab can return to its original window when no further restart is possible.
        internal event Action GaveUp;

        /// <summary>Opens the page, once.</summary>
        /// <exception cref="InvalidOperationException">The page was opened before.</exception>
        public void Open()
        {
            if (_starts > 0) throw new InvalidOperationException("The page is opened once.");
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
            while (true)
            {
                StayOnThisThread();
                _starts++;
                IPageBrowser browser = null;
                try
                {
                    Task opened;
                    // Never an await in the block: it belongs to the thread, and must be left before the method gives control back.
                    using (_window.Block())
                    {
                        browser = _make();
                        _browser = browser;
                        browser.Sent += (source, json) => _window.Post(() =>
                        {
                            InTurn(browser, "Reading the page's message", () =>
                            {
                                // It lived when it sent this, and can have hung since. Or it is another page than the one that was asked.
                                if (_listening.Enabled) AskPage();
                                Read(source, json);
                            });
                        });
                        browser.Ended += repair => _window.Post(() => InTurn(browser, "Bringing the page back", () => BringBack(repair)));
                        _window.SetContent(browser.Control);
                        // From here, as a browser can hang while it starts; and from the beginning once it has opened.
                        Wait();
                        opened = browser.OpenAsync();
                    }

                    await opened;
                    if (ReferenceEquals(browser, _browser) && !_ready) Wait();
                    return;
                }
                catch (Exception problem)
                {
                    // The window was closed, or the browser was replaced, while it opened. WebView2 ends an opening inside the
                    // window's own closing, before Disposed.
                    if (_window.Disposing || !ReferenceEquals(browser, _browser)) return;
                    _log.Error("The page did not open, start " + _starts + " of " + Most + ".", problem);
                    LetGo();
                    if (_starts >= Most)
                    {
                        GiveUp("its browser did not start (" + problem.Message + ").");
                        return;
                    }
                }

                StayOnThisThread();
                await _rest();
                if (_window.IsDisposed) return;
            }
        }

        // Excel's message loop leaves no context on its thread, and what follows an await would then run on another one, where
        // the window must not be touched.
        private static void StayOnThisThread()
        {
            if (!(SynchronizationContext.Current is WindowsFormsSynchronizationContext))
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        }

        // Out of the browser's own call, and only while this browser is the one held. What comes while the clipboard is read waits, and
        // is taken in its order once the paste has ended.
        private void InTurn(IPageBrowser browser, string operation, Action action)
        {
            _held.Enqueue(() =>
            {
                if (ReferenceEquals(browser, _browser)) ModuleGuard.Run(_log, operation, action);
            });
            TakeHeld();
        }

        private void TakeHeld()
        {
            while (!_alone && _held.Count > 0) _held.Dequeue()();
        }

        /// <summary>
        /// Reads the clipboard with nothing of the page taken meanwhile. While the program that copied is slow Windows can run what the
        /// window has posted to itself: a value typed after the paste would be taken before it, and the paste refused.
        /// </summary>
        internal T Alone<T>(Func<T> read)
        {
            _alone = true;
            try
            {
                return read();
            }
            finally
            {
                _alone = false;
            }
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
            else if (!_ready)
            {
                // Said by the page before its end: nothing of it is taken for the page that comes after.
                _log.Info("The page sent \"" + message.Name + "\" before it was ready.");
                return;
            }

            Received?.Invoke(message);
        }

        private void BringBack(PageRepair repair)
        {
            _ready = false;
            if (_leaving.Enabled)
            {
                CloseNow();
                if (_window.IsDisposed) return;
            }

            try
            {
                Repair(repair);
            }
            finally
            {
                // Last: a log that throws must not keep the page from coming back.
                _log.Warning("A process of the page's browser ended: " + repair + ".");
            }
        }

        private void Repair(PageRepair repair)
        {
            if (_starts >= Most)
            {
                LetGo();
                GiveUp("it was started " + Most + " times and did not stay open.");
                return;
            }

            if (repair == PageRepair.NewBrowser)
            {
                LetGo();
                ModuleGuard.Fire(_log, "Opening the page", StartAsync);
                return;
            }

            _starts++;
            // The page is gone until it is ready again, and with it its title bar.
            _window.GiveTitleBarBack();
            // The wait first: where the reload throws, it still gives the page up with words.
            Wait();
            _browser.Reload();
        }

        // Closing a browser that hangs holds the thread. So the user's close waits for its answer, with the window invisible and the
        // thread free. It waits too for a paste that reads a slow clipboard, and for what was typed after it. Nothing is asked before the
        // browser has opened, or where there is none, and the window closes at once.
        private bool PutOffClosing()
        {
            // Closed again while it waits: the wait does not begin anew.
            if (_leaving.Enabled) return true;
            bool putOff = false;
            ModuleGuard.Run(_log, "Closing the page", () =>
            {
                _browser?.AskAnew();
                if (_browser == null || (_browser.Answered && !_alone)) return;
                _left = 0;
                _leaving.Start();
                putOff = true;
            });
            return putOff;
        }

        /// <summary>
        /// Asks the page whether it lives, and calls <paramref name="silent"/> once where it does not answer within five seconds. A page
        /// that is not ready is not asked. Called again while the page owes an answer, the wait goes on as it began. Any message of the
        /// page begins it anew.
        /// </summary>
        internal void WhenSilent(Action silent)
        {
            if (!_ready || (_listening.Enabled && !_browser.PageAnswered)) return;
            _silent = silent;
            // Anew: an answer to an earlier question can be of a page that has hung since.
            AskPage();
            _listening.Start();
        }

        /// <summary>The user has decided, so nobody waits for the page's answer any more.</summary>
        internal void WaitNoMore() => _listening.Stop();

        private void AskPage()
        {
            _listened = 0;
            _browser.AskPage();
        }

        private void Listen()
        {
            // Another page, or none, is not the one that was asked.
            bool lives = !_ready || _browser.PageAnswered;
            if (!lives && ++_listened < SilentTurns) return;
            _listening.Stop();
            if (!lives) _silent();
        }

        private void Leave()
        {
            TakeHeld();
            bool hangs = _browser != null && !_browser.Answered;
            if ((hangs || _alone) && ++_left < LastTurns) return;
            if (hangs) _browser.TakeAsHung();

            CloseNow();
        }

        private void CloseNow()
        {
            _leaving.Stop();
            _window.Close();
            // A listener to the closing can refuse it, and the window has to be seen again then.
            if (!_window.IsDisposed) _window.Opacity = 1;
        }

        // The wait for ready, from its beginning.
        private void Wait()
        {
            _waited = 0;
            _patience.Stop();
            _patience.Start();
        }

        // A page that fails while it loads never says that it is ready, and its window would stay white with no word.
        private void StopWaiting()
        {
            _log.Warning("The page did not say that it is ready.");
            LetGo();
            GiveUp("it did not start within 30 seconds.");
        }

        // While the window stays: a new size that waited for this browser waits for nobody now.
        private void LetGo()
        {
            Drop();
            _window.BrowserAsked();
        }

        private void Drop()
        {
            IPageBrowser old = _browser;
            _browser = null;
            _ready = false;
            _patience.Stop();
            // Closed by the program, as at Excel's end, while the user's own close still waits: a browser that has not answered is not
            // waited for any more, or it would hold the thread.
            if (_leaving.Enabled) old?.TakeAsHung();
            old?.Dispose();
        }

        private void GiveUp(string reason)
        {
            _window.SetContent(new Label
            {
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "The page cannot be shown: " + reason + "\nClose this window and open it again.",
            });
            GaveUp?.Invoke();
        }
    }
}
