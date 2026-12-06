using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace mbi.gallery
{
    /// <summary>
    /// Opens, shows, settles and closes a scenario: the steps the capture and Gallery.Tests share, so a test
    /// opens a surface exactly as the picture of it was taken.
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
            Form form = scenario.Open();
            try
            {
                if (size.ClientSize.HasValue) form.ClientSize = size.ClientSize.Value;
                return form;
            }
            catch
            {
                form.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Shows a built surface at a screen location. A modal surface is shown without blocking, so the harness
        /// can settle and copy it; on a desktop the two look the same.
        /// </summary>
        public static void ShowAt(Form form, Point location, IWin32Window owner)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = location;
            if (owner != null) form.Show(owner);
            else form.Show();
        }

        /// <summary>Pumps messages until the scenario reports it settled; false if the bound passed first.</summary>
        public static bool Settle(Scenario scenario, Form form, TimeSpan bound)
        {
            var watch = Stopwatch.StartNew();
            while (true)
            {
                Application.DoEvents();
                if (scenario.IsSettled(form)) return true;
                if (watch.Elapsed >= bound) return false;
                Thread.Sleep(10);
            }
        }

        public static void Close(Form form)
        {
            if (form == null || form.IsDisposed) return;
            form.Close();
            form.Dispose();
        }
    }
}
