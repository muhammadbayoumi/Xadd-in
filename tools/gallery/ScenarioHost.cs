using System;
using System.Diagnostics;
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
        public static readonly TimeSpan SettleBound = TimeSpan.FromSeconds(3);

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
                if (size.ClientSize.HasValue) RunMessages(() => form.ClientSize = size.ClientSize.Value);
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
                form.ClientSize = size.PixelsAt(Native.WindowDpi(form.Handle));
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
            while (true)
            {
                RunMessages(Application.DoEvents);
                if (scenario.IsSettled(form)) return true;
                if (watch.Elapsed >= bound) return false;
                Thread.Sleep(10);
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
