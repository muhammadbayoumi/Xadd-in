using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using mbi.testing;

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
            // Mock only (1299c stage 4, never merges): MBI_GALLERY_ONLY captures only the states whose id holds it.
            string only = Environment.GetEnvironmentVariable("MBI_GALLERY_ONLY");
            IReadOnlyList<Scenario> scenarios = string.IsNullOrEmpty(only) ? ScenarioCatalog.All
                : System.Linq.Enumerable.ToList(System.Linq.Enumerable.Where(ScenarioCatalog.All, s => System.Text.RegularExpressions.Regex.IsMatch(s.Id, only)));
            return RunCommand(parsed, scenarios, Console.Error);
        }

        /// <summary>
        /// --budget &lt;minutes&gt; &lt;folder&gt;: SP-S7's measurement into budget.json, then 0, or 1 when a budget broke
        /// (the reasons are in the file) or the run could not finish (on <paramref name="error"/>).
        /// --capture &lt;folder&gt;: every picture, then 0, or 1 when one is missing (the reason is in capture.json,
        /// or on <paramref name="error"/> when the run could not start, such as a folder it cannot write). Anything
        /// else: the usage on <paramref name="error"/>, then 2. Either run on the interactive desktop: 3 (below). A script reads the code and the reason, so nothing
        /// here opens a dialog that would hold it waiting.
        /// </summary>
        internal static int RunCommand(GalleryArguments parsed, IReadOnlyList<Scenario> scenarios, TextWriter error)
        {
            return RunCommand(parsed, scenarios, error, HiddenDesktop.Refusal);
        }

        /// <summary>
        /// As above, with the desktop check given: a capture or a budget opens windows, so it asks
        /// <paramref name="refusal"/> first and, when that refuses (the owner's desktop, #1316), writes the reason on
        /// <paramref name="error"/> and exits 3 before anything opens. The picker is the owner's own, and is not asked.
        /// </summary>
        internal static int RunCommand(GalleryArguments parsed, IReadOnlyList<Scenario> scenarios, TextWriter error, Func<string, string> refusal)
        {
            if (parsed.Command == GalleryCommand.Budget || parsed.Command == GalleryCommand.Capture)
            {
                string refused = refusal(parsed.Command == GalleryCommand.Budget ? "The gallery's budget" : "The gallery's capture");
                if (refused != null)
                {
                    error.WriteLine(refused);
                    return 3;
                }
            }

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
