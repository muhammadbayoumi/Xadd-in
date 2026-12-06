using System;
using System.Windows.Forms;

namespace mbi.gallery
{
    internal static class Program
    {
        /// <summary>The picker: every scenario by surface and state.</summary>
        [STAThread]
        private static void Main()
        {
            ScenarioHost.PrepareProcess();
            using (var picker = new PickerForm(ScenarioCatalog.All)) Application.Run(picker);
        }
    }
}
