using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace mbi.gallery
{
    internal static class Program
    {
        /// <summary>No argument: the picker. Anything else is a command a script runs: see <see cref="RunCommand"/>.</summary>
        [STAThread]
        private static int Main(string[] args)
        {
            ScenarioHost.PrepareProcess();

            GalleryArguments parsed = GalleryArguments.Parse(args);
            if (parsed.Command == GalleryCommand.Picker)
            {
                using (var picker = new PickerForm(ScenarioCatalog.All)) Application.Run(picker);
                return 0;
            }
            // The mock's capture of one surface only (W-S6 part 4 and part 3's stage 4, a branch that never merges).
            string only = Environment.GetEnvironmentVariable("MBI_GALLERY_ONLY");
            var scenarios = string.IsNullOrEmpty(only) ? ScenarioCatalog.All : ScenarioCatalog.All.Where(x => x.Surface == only).ToList();
            string state = Environment.GetEnvironmentVariable("MBI_GALLERY_STATE");
            if (!string.IsNullOrEmpty(state)) scenarios = scenarios.Where(x => x.State.Contains(state)).ToList();
            return RunCommand(parsed, scenarios, Console.Error);
        }

        /// <summary>
        /// --budget &lt;minutes&gt; &lt;folder&gt;: SP-S7's measurement into budget.json, then 0, or 1 when a budget broke
        /// (the reasons are in the file) or the run could not finish (on <paramref name="error"/>).
        /// --capture &lt;folder&gt;: every picture, then 0, or 1 when one is missing (the reason is in capture.json,
        /// or on <paramref name="error"/> when the run could not start, such as a folder it cannot write). Anything
        /// else: the usage on <paramref name="error"/>, then 2. A script reads the code and the reason, so nothing
        /// here opens a dialog that would hold it waiting.
        /// </summary>
        internal static int RunCommand(GalleryArguments parsed, IReadOnlyList<Scenario> scenarios, TextWriter error)
        {
            if (parsed.Command == GalleryCommand.Budget)
            {
                try
                {
                    return CanvasBudgetRun.Run(parsed.Folder, TimeSpan.FromMinutes(parsed.Minutes));
                }
                catch (Exception ex)
                {
                    error.WriteLine(ex);
                    return 1;
                }
            }

            if (parsed.Command != GalleryCommand.Capture)
            {
                error.WriteLine(GalleryArguments.Help);
                return 2;
            }

            try
            {
                return CaptureRun.Run(scenarios, parsed.Folder);
            }
            catch (Exception ex)
            {
                error.WriteLine(ex);
                return 1;
            }
        }
    }
}
