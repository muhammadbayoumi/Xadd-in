using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

namespace mbi.excelrun
{
    /// <summary>
    /// What a dialog says, read before its Excel is ended. Office draws its own dialogs, so their words stand in no child window: they are asked for as a screen
    /// reader asks. A picture of it goes into the work folder too. Nothing in the dialog is pressed.
    /// </summary>
    internal static class DialogWords
    {
        internal static string Of(IntPtr window, string folder)
        {
            string words = null, picture = null;
            // By a thread of its own, with an end: a program that hangs answers nobody.
            var asks = new Thread(() =>
            {
                try
                {
                    AutomationElement dialog = AutomationElement.FromHandle(window);
                    var found = new List<string>();
                    foreach (AutomationElement one in dialog.FindAll(TreeScope.Subtree, Condition.TrueCondition))
                    {
                        string name = one.Current.Name?.Trim(), kind = one.Current.ControlType.ProgrammaticName.Replace("ControlType.", "");
                        if (!string.IsNullOrEmpty(name) && found.Count < 40) found.Add(kind + " \"" + name + "\"");
                    }
                    words = string.Join(" | ", found.Distinct());
                }
                catch (Exception e) { words = "its words could not be read: " + e.GetType().Name + " " + e.Message; }
            }) { IsBackground = true };
            asks.SetApartmentState(ApartmentState.MTA);
            asks.Start();
            bool isAnswered = asks.Join(6000);
            // The picture is drawn by the program that is asked for it, so it has an end of its own too.
            var draws = new Thread(() =>
            {
                try { if (folder != null) picture = Picture(window, folder); }
                catch (Exception e) when (e is ExternalException || e is ArgumentException || e is IOException) { }
            }) { IsBackground = true };
            draws.Start();
            draws.Join(4000);
            return " It says: " + (isAnswered ? (string.IsNullOrEmpty(words) ? "nothing that can be read" : words) : "no answer within 6 seconds") + (picture == null ? "" : ". Its picture: " + picture);
        }

        private static string Picture(IntPtr window, string folder)
        {
            if (!GetWindowRect(window, out Sides sides) || sides.Right <= sides.Left || sides.Bottom <= sides.Top) return null;
            string file = Path.Combine(folder, Prepare.Work, "dialog-" + DateTime.Now.ToString("yyyyMMdd-HHmmssfff") + ".png");
            using (var bitmap = new Bitmap(sides.Right - sides.Left, sides.Bottom - sides.Top))
            {
                using (Graphics drawing = Graphics.FromImage(bitmap))
                {
                    IntPtr surface = drawing.GetHdc();
                    try { PrintWindow(window, surface, 2); }
                    finally { drawing.ReleaseHdc(surface); }
                }
                bitmap.Save(file, System.Drawing.Imaging.ImageFormat.Png);
            }
            return file;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Sides { internal int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Sides sides);
        [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr window, IntPtr surface, uint how);
    }
}
