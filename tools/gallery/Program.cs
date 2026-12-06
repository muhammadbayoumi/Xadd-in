using System;
using System.Windows.Forms;

namespace mbi.gallery
{
    internal static class Program
    {
        /// <summary>
        /// No argument: the picker. --capture &lt;folder&gt;: every picture, then exit 0, or 1 when one is missing (the
        /// reason is in capture.json, or on standard error when the run could not start). Anything else: usage, 2.
        /// </summary>
        [STAThread]
        private static int Main(string[] args)
        {
            ScenarioHost.PrepareProcess();

            GalleryArguments parsed = GalleryArguments.Parse(args);
            switch (parsed.Command)
            {
                case GalleryCommand.Picker:
                    using (var picker = new PickerForm(ScenarioCatalog.All)) Application.Run(picker);
                    return 0;

                case GalleryCommand.Capture:
                    try
                    {
                        return CaptureRun.Run(ScenarioCatalog.All, parsed.Folder);
                    }
                    catch (Exception ex)
                    {
                        // A folder it cannot write, say: the reason goes to standard error, never to a dialog that
                        // would hold a script waiting.
                        Console.Error.WriteLine(ex);
                        return 1;
                    }

                default:
                    MessageBox.Show(GalleryArguments.Help, "mbi.gallery", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 2;
            }
        }

        /// <summary>Stub, so the gate's tests compile and fail first.</summary>
        internal static int RunCommand(GalleryArguments parsed, System.Collections.Generic.IReadOnlyList<Scenario> scenarios, System.IO.TextWriter error) => 0;
    }
}
