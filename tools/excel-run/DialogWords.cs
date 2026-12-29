using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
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
        /// <summary>
        /// Whether a window is Microsoft's own notice about the subscription, which Office shows some seconds after a start. It is about the user's account and not about
        /// a workbook, and Excel answers under it. It is left as it is: nobody presses anything in it.
        /// </summary>
        /// <returns>Null where its words cannot be read yet, as on a computer that is busy.</returns>
        internal static bool? IsAboutTheSubscription(IntPtr window)
        {
            List<string> words = Words(window);
            if (words == null || words.Count == 0) return null;
            return words.Any(w => w.IndexOf("Microsoft 365 subscription", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        internal static string Of(IntPtr window, string folder)
        {
            string picture = null;
            List<string> words = Words(window);
            // The picture is drawn by the program that is asked for it, so it has an end of its own too.
            var draws = new Thread(() =>
            {
                try { if (folder != null) picture = Picture(window, folder); }
                catch (Exception e) when (e is ExternalException || e is ArgumentException || e is IOException) { }
            }) { IsBackground = true };
            draws.Start();
            draws.Join(4000);
            return " It says: " + (words == null ? "no answer within 6 seconds" : words.Count == 0 ? "nothing that can be read" : Told(words)) + (picture == null ? "" : ". Its picture: " + picture);
        }

        // What may stand in a result: the names of buttons, and Excel's own sentences about a workbook. A dialog can show the user's name, account or files, so any
        // other text is only counted. Its picture holds it, and stays on this computer.
        private static readonly string[] Buttons = { "OK", "Cancel", "Yes", "No", "Save", "Don't Save", "Close", "Retry", "Help", "Open", "Read Only", "Notify", "Continue", "End", "Debug", "Delete", "Overwrite" };
        private static readonly string[] Sentences =
        {
            "Excel has detected that you have recovered files", "We found a problem with some content", "Do you want us to try to recover", "already exists in this location", "Do you want to replace it",
            "is read-only", "Want to save your changes", "is locked for editing", "cannot access the file", "can't access the file", "can't be opened", "Delete entire sheet row", "permanently delete this sheet",
            "is protected", "can't do that to a merged cell", "This operation is not allowed", "No printers are available", "can't find your printer", "printer", "Microsoft 365 subscription", "not enough memory",
            "There isn't enough memory", "sharing violation", "document not saved", "failed to start correctly", "start in safe mode", "PivotTable", "circular reference", "external sources", "macros",
        };

        /// <summary>A window's title for the result: Excel's own, with the name of a copy of this run. Any other can hold a name of the user's, and is left out.</summary>
        internal static string Title(string title) => title.Trim().Length == 0 ? "" : title == "Publishing..." || title == "excel-run"
            || Regex.IsMatch(title, @"^((starter|p-[\w-]+|\d+-[\w-]+|Book\d+)(\.xlsx)?\s+-\s+)?(Microsoft )?Excel(\s+-\s+Safe Mode)?$") ? " \"" + title + "\"" : " (with a title, left out here)";

        /// <summary>What goes wrong with the words of a made-up dialog; null where all is right.</summary>
        internal static string Wrong()
        {
            string told = Told(new List<string> { "Button \"OK\"", "Text \"Signed in as somebody@example.com\"", "Text \"'Bridge of Somebody.xlsx' is read-only. To save a copy, click OK\"", "Hyperlink \"Somebody\"" });
            if (told.Contains("omebody") || told.Contains("Bridge") || told.Contains("@")) return "a name came through: " + told;
            if (!told.Contains("[OK]") || !told.Contains("is read-only") || !told.Contains("2 other text(s)")) return "what is known is not told: " + told;
            string titles = Title("p-01 - Microsoft Excel  -  Safe Mode") + Title("Bridge of Somebody.xlsx - Excel");
            return titles == " \"p-01 - Microsoft Excel  -  Safe Mode\" (with a title, left out here)" ? null : "the titles are told as:" + titles;
        }

        private static string Told(List<string> words)
        {
            var known = new List<string>();
            int others = 0;
            foreach (string word in words)
            {
                string text = Regex.Match(word, "^\\w+ \"(.*)\"$", RegexOptions.Singleline).Groups[1].Value;
                string sentence = Sentences.FirstOrDefault(s => text.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0);
                if (Buttons.Contains(text)) known.Add("[" + text + "]");
                // Its known words alone: beside them can stand a file's name.
                else if (sentence != null) known.Add("\"… " + sentence + " …\"");
                else others++;
            }
            return string.Join(" ", known.Distinct()) + (others == 0 ? "" : (known.Count == 0 ? "" : " and ") + others + " other text(s), left out here: they are in its picture, which stays on this computer");
        }

        // What a screen reader would say of it, text by text; null where it does not answer.
        private static List<string> Words(IntPtr window)
        {
            List<string> words = null;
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
                    words = found.Distinct().ToList();
                }
                catch (Exception e) when (e is ElementNotAvailableException || e is COMException || e is InvalidOperationException) { words = new List<string>(); }
            }) { IsBackground = true };
            asks.SetApartmentState(ApartmentState.MTA);
            asks.Start();
            return asks.Join(6000) ? words ?? new List<string>() : null;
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
