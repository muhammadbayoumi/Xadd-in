using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbiXaddin.PlatformBridge;

namespace mbi.gallery
{
    /// <summary>
    /// Opens, shows, settles, draws and closes a scenario: the steps the capture and Gallery.Tests share, so a
    /// test opens a surface exactly as the picture of it was taken.
    /// </summary>
    public static class ScenarioHost
    {
        /// <summary>How long a scenario may take to settle before it counts as a failure.</summary>
        /// MOCK ONLY (#1438 round 6): 6 s, as the mock-up's 1,007-row edits run about 3 s on the clock on a shared machine,
        /// most of it other parts' work (#1575, and a call the table posts to itself): 3 s cut one of them short.
        public static readonly TimeSpan SettleBound = TimeSpan.FromSeconds(6);

        /// <summary>
        /// What the add-in does to the process before its first window (ThisAddIn.Designer.cs): visual styles,
        /// and nothing more. SetCompatibleTextRenderingDefault is not called, because the add-in cannot call it
        /// inside Excel's process, so a native control here renders its text as it does there.
        /// </summary>
        public static void PrepareProcess() => Application.EnableVisualStyles();

        /// <summary>Builds the scenario's surface at a size, not yet shown.</summary>
        public static Form Build(Scenario scenario, ScenarioSize size)
        {
            Form form = null;
            RunMessages(() => form = scenario.Open());
            try
            {
                if (size.ClientSize.HasValue) RunMessages(() => SizeClient(form, size.ClientSize.Value));
                else if (size.LogicalSize.HasValue) RunMessages(() => SizeLogically(form, size));
                RunMessages(() => scenario.Arrange(form));
                return form;
            }
            catch
            {
                form.Dispose();
                throw;
            }
        }

        // A Per Monitor v2 window takes its size in its own context, in its own device pixels: set from the harness's
        // System aware or unaware thread, the size would be scaled by Windows on its way (#754).
        private static void SizeLogically(Form form, ScenarioSize size)
        {
            using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance))
                SizeClient(form, size.PixelsAt(Native.WindowDpi(form.Handle)));
        }

        // The size a scenario names is the client Windows gives its window (#1526). WinForms sizes the window for Windows'
        // caption and keeps, as its client, the size it asked for. A window that draws its own frame, as the module window's
        // DrawnFrame does, gives that caption's height to its client in WM_NCCALCSIZE: 30 logical pixels more. So the client
        // is read back from Windows and, where it differs, the window is corrected by the difference. A frame change comes
        // first (the shipped call, as WindowView takes its frame), so WinForms reads its bounds from Windows: ShellWindow's
        // minimum is read from them, and with the client WinForms asked for it would hold the window at the taller size. A
        // window with Windows' frame reads back equal and is left as it is. A window wider than the desktop stays as wide as
        // Windows lets it be, as on a CI runner's 1,024-pixel screen, and WinForms then holds the client it really has.
        private static void SizeClient(Form form, Size client)
        {
            form.ClientSize = client;
            Size given = Native.ClientSize(form.Handle);
            if (given == client) return;
            NativeWindowFrameApi.Instance.FrameChanged(form.Handle);
            form.Size = new Size(form.Width + client.Width - given.Width, form.Height + client.Height - given.Height);
        }

        /// <summary>
        /// Shows a built surface at a screen location. A modal surface is shown without blocking, so the harness
        /// can settle and copy it; on a desktop the two look the same.
        /// </summary>
        public static void ShowAt(Form form, Point location, IWin32Window owner)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = location;
            RunMessages(() =>
            {
                if (owner != null) form.Show(owner);
                else form.Show();
            });
        }

        /// <summary>Pumps messages until the scenario reports it settled; false if the bound passed first.</summary>
        public static bool Settle(Scenario scenario, Form form, TimeSpan bound)
        {
            var watch = Stopwatch.StartNew();
            // MOCK ONLY (#1438 round 6): what held the thread longest while the scenario settled, so the waits between the
            // issue list's ticks can be named.
            var gaps = new MockGaps();
            Application.AddMessageFilter(gaps);
            try
            {
                while (true)
                {
                    gaps.Step("the gallery's message pump");
                    RunMessages(Application.DoEvents);
                    gaps.Step("the scenario's settle check");
                    if (scenario.IsSettled(form)) return true;
                    if (watch.Elapsed >= bound) return false;
                    gaps.Step("the gallery's 10 ms sleep");
                    Thread.Sleep(10);
                }
            }
            finally
            {
                Application.RemoveMessageFilter(gaps);
                mbi.platform.window.MockLook.Log((form.Text ?? "?") + ": while it settled, the thread was held longest by " + gaps.Words());
            }
        }

        // MOCK ONLY (#1438 round 6): the longest time between two marks, each a message dispatched or a step of the pump,
        // and what the earlier mark was. Only gaps of 100 ms or more are listed, the longest three.
        private sealed class MockGaps : IMessageFilter
        {
            private readonly Stopwatch _clock = Stopwatch.StartNew();
            private readonly List<KeyValuePair<double, string>> _long = new List<KeyValuePair<double, string>>();
            private double _last;
            private string _what = "the start";

            public bool PreFilterMessage(ref Message m)
            {
                Control control = Control.FromHandle(m.HWnd);
                Mark("message 0x" + m.Msg.ToString("X4") + " to " + (control == null ? "a window not the gallery's" : control.GetType().Name
                     + (string.IsNullOrEmpty(control.Name) ? string.Empty : " '" + control.Name + "'")));
                return false;
            }

            public void Step(string what) => Mark(what);

            private void Mark(string what)
            {
                double now = _clock.Elapsed.TotalMilliseconds;
                if (now - _last >= 100) _long.Add(new KeyValuePair<double, string>(now - _last, _what));
                _last = now;
                _what = what;
            }

            public string Words()
            {
                if (_long.Count == 0) return "nothing for 100 ms or more";
                return string.Join("; ", _long.OrderByDescending(g => g.Key).Take(3).Select(g =>
                    g.Key.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms after " + g.Value));
            }
        }

        /// <summary>Pumps messages for a while: lets the desktop compose what was just painted.</summary>
        public static void Pump(TimeSpan duration)
        {
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed < duration)
            {
                RunMessages(Application.DoEvents);
                Thread.Sleep(10);
            }
        }

        /// <summary>
        /// Draws the whole window into a new bitmap without the screen (DrawToBitmap): what a check that the surface
        /// rendered reads. Drawing sends the window a paint message, so it runs as a step: a Paint that throws is
        /// thrown from here. The caller disposes the bitmap.
        /// </summary>
        public static Bitmap Draw(Form form)
        {
            var window = new Bitmap(form.Width, form.Height, PixelFormat.Format32bppArgb);
            try
            {
                RunMessages(() => form.DrawToBitmap(window, new Rectangle(Point.Empty, form.Size)));
                return window;
            }
            catch
            {
                window.Dispose();
                throw;
            }
        }

        /// <summary>Closes and disposes a surface; disposed even when its own closing code throws.</summary>
        public static void Close(Form form)
        {
            if (form == null || form.IsDisposed) return;
            try
            {
                RunMessages(form.Close);
            }
            finally
            {
                RunMessages(form.Dispose);
            }
        }

        /// <summary>
        /// Runs one step of the harness so that an exception the surface throws inside a window message (Load
        /// inside Show, Shown on the next pump, Paint, a timer's Tick, FormClosing inside Close) is thrown from
        /// the step, with its own type and stack. WinForms catches such an exception itself and, with no handler
        /// on the thread, shows its own error dialog, which holds a test or a capture until a person answers it,
        /// and in a session without a desktop drops the exception. The first exception is kept; the handler is
        /// on the thread for this step only. Application.SetUnhandledExceptionMode(ThrowException) is not used:
        /// it lets the exception unwind through the operating system's window callback, which can end the
        /// process on x64.
        /// </summary>
        private static void RunMessages(Action step)
        {
            Exception thrown = null;
            ThreadExceptionEventHandler keep = (sender, e) =>
            {
                if (thrown == null) thrown = e.Exception;
            };

            Application.ThreadException += keep;
            try
            {
                step();
            }
            finally
            {
                Application.ThreadException -= keep;
            }

            if (thrown != null) ExceptionDispatchInfo.Capture(thrown).Throw();
        }
    }
}
