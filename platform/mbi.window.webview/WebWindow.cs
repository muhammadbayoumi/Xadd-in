using System;
using System.Threading;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.modules;

namespace mbi.window.webview
{
    /// <summary>
    /// The window that holds a product's web page. It stands alone: it has no owner, so it stays when Excel is minimized, and
    /// it has a taskbar button of its own. It is made and shown Per Monitor v2 (<see cref="Block"/>), so Windows does not
    /// stretch and blur it on a second screen.
    /// <para>
    /// Closing it always disposes it, as no owner can destroy it from outside. Whoever cleans up after the window does so in
    /// its <c>Disposed</c> event.
    /// </para>
    /// </summary>
    public sealed class WebWindow : Form, IShellDispatcher
    {
        private readonly IDpiApi _dpiApi;
        private readonly int _threadId;
        private Control _content;
        private bool _opened;

        private WebWindow(IDpiApi dpiApi, string title)
        {
            _dpiApi = dpiApi;
            _threadId = Thread.CurrentThread.ManagedThreadId;

            Text = title;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = true;
        }

        /// <summary>Whether the caller is on the thread that made the window.</summary>
        public bool IsUiThread => Thread.CurrentThread.ManagedThreadId == _threadId;

        /// <summary>Makes a window and its handle, and returns it hidden.</summary>
        /// <param name="dpiApi">The host's DPI calls.</param>
        /// <param name="log">Takes a warning when Windows refuses the Per Monitor v2 block.</param>
        /// <param name="title">The window's title.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static WebWindow Create(IDpiApi dpiApi, IModuleLog log, string title)
        {
            if (dpiApi == null) throw new ArgumentNullException(nameof(dpiApi));
            if (log == null) throw new ArgumentNullException(nameof(log));
            if (title == null) throw new ArgumentNullException(nameof(title));

            using (DpiContext block = DpiContext.Enter(DpiAwareness.PerMonitorV2, dpiApi))
            {
                if (!block.Entered) log.Warning("Windows refused the Per Monitor v2 block, so the window can look blurred.");
                var window = new WebWindow(dpiApi, title);
                window.CreateHandle();
                return window;
            }
        }

        /// <summary>Shows the window, once.</summary>
        /// <exception cref="InvalidOperationException">The window was opened before.</exception>
        public void Open()
        {
            if (_opened) throw new InvalidOperationException("A web window is opened once.");
            _opened = true;
            using (Block()) Show();
        }

        /// <summary>
        /// Puts <paramref name="root"/> in the window, filling it, in place of the one before, which is taken out and left to
        /// its owner to dispose.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="root"/> is null.</exception>
        public void SetContent(Control root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            using (Block())
            {
                if (_content != null && !ReferenceEquals(_content, root)) Controls.Remove(_content);
                root.Dock = DockStyle.Fill;
                if (!Controls.Contains(root)) Controls.Add(root);
                _content = root;
            }
        }

        /// <summary>
        /// Queues <paramref name="action"/> on the window's own thread; once the window has no handle any more it is dropped.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
        public void Post(Action action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            try
            {
                BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // The window is closed: dropped.
            }
        }

        /// <summary>
        /// The Per Monitor v2 block. Everything in the window is made inside it, and after an await the thread is out of it
        /// again, so whoever makes a control or a browser enters it again. Excel calls the add-in with a thread that is only
        /// System aware, and one browser can serve only windows of the same awareness (error 0x8007139F otherwise).
        /// </summary>
        internal DpiContext Block() => DpiContext.Enter(DpiAwareness.PerMonitorV2, _dpiApi);
    }
}
