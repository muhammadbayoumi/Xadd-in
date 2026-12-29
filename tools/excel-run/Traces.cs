using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace mbi.excelrun
{
    /// <summary>
    /// What an Excel that was ended leaves in its settings. For each workbook it held there is a line under Resiliency\DocumentRecovery, and the next Excel in safe
    /// mode shows a dialog for them. This looks at the lines, says which are of this run's own copies, and takes those away where it is asked to by name
    /// (--clear-traces). A line that names anything else is the user's own unsaved work: it stays, and nothing is started. The recovered files themselves, under the
    /// user's profile, are never looked for or touched.
    /// </summary>
    internal static class Traces
    {
        private const string Excel = @"Software\Microsoft\Office\16.0\Excel\Resiliency", Recovery = Excel + @"\DocumentRecovery";

        /// <summary>One line: its name, and all the bytes that stand under it. Null bytes where there is more in it than this knows.</summary>
        internal struct Line { internal string Name; internal List<byte[]> Values; }

        /// <summary>The lines, and how one goes: Excel's own, or made up for the check.</summary>
        internal interface IPlace { List<Line> Lines(); void Remove(string name); }

        /// <summary>
        /// Whether a line is of the copies in <paramref name="home"/>: it names a file or a folder, and every one that it names begins with that folder, to a
        /// backslash. A line with no such name, or with one of elsewhere, is not.
        /// </summary>
        internal static bool IsOurs(Line line, string home)
        {
            home = home.TrimEnd('\\') + "\\";
            if (line.Values == null || line.Values.Count == 0) return false;
            foreach (byte[] value in line.Values)
            {
                // The text is UTF-16, and may begin at an odd place.
                var names = new[] { 0, 1 }.Where(from => value.Length > from).SelectMany(from => Regex.Matches(Encoding.Unicode.GetString(value, from, value.Length - from),
                    @"(?:[A-Za-z]:[\\/]|\\\\|[A-Za-z][A-Za-z0-9+.\-]+://)[^\x00-\x1f""<>|?*]*").Cast<Match>().Select(m => m.Value)).ToList();
                if (names.Count == 0 || names.Any(n => !n.StartsWith(home, StringComparison.OrdinalIgnoreCase) || n.Contains(@"\..\"))) return false;
            }
            return true;
        }

        /// <summary>
        /// Looks at the lines before an Excel is started, or after one was ended. Ours are taken away where <paramref name="mayClear"/>, each kept in a file first;
        /// where not, it stops. A line of anything else always stops it, and then nothing at all is taken away.
        /// </summary>
        internal static void See(IPlace place, string home, bool mayClear, Action<string> say)
        {
            List<Line> all = place.Lines();
            var ours = all.Where(l => IsOurs(l, home)).ToList();
            int others = all.Count - ours.Count;
            if (others > 0)
                throw new StopException("Excel keeps " + others + " line(s) of files to recover that are not of this run. They are the user's own work, so nothing was taken away and nothing is started.");
            if (ours.Count == 0) return;
            if (!mayClear)
                throw new StopException("Excel keeps " + ours.Count + " line(s) of this run's own copies as files to recover (" + string.Join(", ", ours.Select(l => l.Name)) + "), and would show a dialog for them. "
                    + "Nothing was taken away and nothing is started. With --clear-traces those lines go, and no other.");
            string kept = Path.Combine(home, Prepare.Work, "traces-" + DateTime.Now.ToString("yyyyMMdd-HHmmssfff") + ".txt");
            File.WriteAllLines(kept, ours.SelectMany(l => l.Values.Select(v => l.Name + " " + BitConverter.ToString(v).Replace("-", ""))));
            foreach (Line line in ours) place.Remove(line.Name);
            var left = place.Lines();
            if (left.Count > 0) throw new StopException(left.Count + " line(s) are still there after they were taken away.");
            say("Taken away from Excel's files to recover: " + ours.Count + " line(s), each of this run's own copies: " + string.Join(", ", ours.Select(l => l.Name + " (" + NameIn(l, home) + ")")) + ". Kept in " + kept.Substring(home.TrimEnd('\\').Length + 1) + ".");
        }

        private static string NameIn(Line line, string home)
        {
            string text = Encoding.Unicode.GetString(line.Values[0]) + "\0" + Encoding.Unicode.GetString(line.Values[0], 1, line.Values[0].Length - 1);
            int at = text.IndexOf(home.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
            return at < 0 ? "?" : Regex.Match(text.Substring(at + home.TrimEnd('\\').Length + 1), @"^[^\x00-\x1f""<>|?*]*").Value;
        }

        /// <summary>Excel's own lines, in the settings that programs of this place see.</summary>
        internal sealed class OfExcel : IPlace
        {
            public List<Line> Lines()
            {
                using (RegistryKey all = Registry.CurrentUser.OpenSubKey(Recovery))
                {
                    var found = new List<Line>();
                    foreach (string name in all?.GetSubKeyNames() ?? new string[0])
                        using (RegistryKey one = all.OpenSubKey(name))
                        {
                            var values = one.GetValueNames().Select(v => one.GetValue(v) as byte[]).ToList();
                            // Something else under it than bytes: this does not know what it is, so it is not ours.
                            found.Add(new Line { Name = name, Values = one.SubKeyCount > 0 || values.Contains(null) ? null : values });
                        }
                    // A value beside the lines: Excel puts none there.
                    if (all != null) foreach (string name in all.GetValueNames()) found.Add(new Line { Name = name + " (a value)" });
                    return found;
                }
            }

            public void Remove(string name)
            {
                using (RegistryKey all = Registry.CurrentUser.OpenSubKey(Recovery, true)) all.DeleteSubKey(name, true);
            }
        }

        /// <summary>
        /// What Excel has turned off after an end that it took for a fault, and how each add-in is set to load. A run that changes any of it has to stop: the user's
        /// own add-in would stay away. Ends of a start that Excel still remembers are only told.
        /// </summary>
        internal static string AddIns(out string starts)
        {
            var text = new StringBuilder();
            using (RegistryKey off = Registry.CurrentUser.OpenSubKey(Excel + @"\DisabledItems"))
                text.Append("turned off: ").Append(string.Join(", ", (off?.GetValueNames() ?? new string[0]).OrderBy(n => n, StringComparer.Ordinal).Select(n => n + "=" + Bytes(off.GetValue(n)))));
            using (RegistryKey all = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Office\Excel\Addins"))
                foreach (string name in (all?.GetSubKeyNames() ?? new string[0]).OrderBy(n => n, StringComparer.Ordinal))
                    using (RegistryKey one = all.OpenSubKey(name)) text.Append("; ").Append(name).Append(" LoadBehavior ").Append(one.GetValue("LoadBehavior") ?? "none");
            using (RegistryKey begun = Registry.CurrentUser.OpenSubKey(Excel + @"\StartupItems")) starts = (begun?.ValueCount ?? 0) + " start(s) that did not come to their end";
            return text.ToString();
        }

        private static string Bytes(object value) => value is byte[] bytes ? BitConverter.ToString(bytes).Replace("-", "") : Convert.ToString(value);

        /// <summary>The choice of lines, on made-up ones. Null where all of it is right.</summary>
        internal static string Wrong(string home)
        {
            home = home.TrimEnd('\\');
            Line Of(string name, params string[] texts) => new Line { Name = name, Values = new List<byte[]> { new byte[] { 0x40, 0, 0, 0 }.Concat(texts.SelectMany(t => Encoding.Unicode.GetBytes(t + "\0"))).ToArray() } };
            Line Odd(string name, string text) => new Line { Name = name, Values = new List<byte[]> { new byte[] { 0x40, 0, 0 }.Concat(Encoding.Unicode.GetBytes(text + "\0")).ToArray() } };
            var cases = new[]
            {
                (Line: Of("a copy of ours", "a copy", home + @"\work\p-01.xlsx", home + @"\work\"), IsOurs: true), (Line: Odd("one at an odd place", home + @"\A.xlsx"), IsOurs: true),
                (Line: Of("in capitals", home.ToUpperInvariant() + @"\A.XLSX"), IsOurs: true), (Line: Of("of the user", @"D:\Projects\Bridge.xlsx"), IsOurs: false),
                (Line: Of("ours beside one of the user", home + @"\A.xlsx", @"D:\Projects\Bridge.xlsx"), IsOurs: false), (Line: Of("a folder that only begins alike", home + @"0\A.xlsx"), IsOurs: false),
                (Line: Of("in the cloud", "https://example.com/A.xlsx"), IsOurs: false), (Line: Of("on another computer", @"\\server\share\A.xlsx"), IsOurs: false),
                (Line: Of("the folder further in", @"D:\x\" + home.Substring(3) + @"\A.xlsx"), IsOurs: false), (Line: Of("up and out of it", home + @"\..\..\A.xlsx"), IsOurs: false),
                (Line: Of("with no name", "nothing"), IsOurs: false), (Line: new Line { Name = "with no bytes", Values = new List<byte[]>() }, IsOurs: false), (Line: new Line { Name = "of another kind" }, IsOurs: false),
            };
            string wrong = cases.Where(c => IsOurs(c.Line, home) != c.IsOurs).Select(c => c.Line.Name).FirstOrDefault();
            if (wrong != null) return "the wrong answer for a line " + wrong;

            string Run(bool mayClear, out MadeUp place, params int[] which)
            {
                place = new MadeUp(which.Select(i => cases[i].Line));
                try { string said = null; See(place, home, mayClear, s => said = s); return said ?? "nothing to do"; }
                catch (StopException stop) { return "stopped: " + stop.Message; }
            }
            if (Run(true, out MadeUp one, 0, 3) is string a && (!a.StartsWith("stopped", StringComparison.Ordinal) || one.Removed != 0)) return "a line of the user's did not stop it: " + a;
            if (Run(false, out one, 0, 1) is string b && (!b.StartsWith("stopped", StringComparison.Ordinal) || one.Removed != 0)) return "it did not stop where it may not clear: " + b;
            if (Run(true, out one, 0, 1, 2) is string c1 && (!c1.StartsWith("Taken away", StringComparison.Ordinal) || one.Removed != 3)) return "it did not take ours away: " + c1;
            return Run(true, out one) == "nothing to do" ? null : "it did something with no line there";
        }

        private sealed class MadeUp : IPlace
        {
            private readonly List<Line> _lines;
            internal MadeUp(IEnumerable<Line> lines) => _lines = lines.ToList();
            internal int Removed { get; private set; }
            public List<Line> Lines() => _lines.ToList();
            public void Remove(string name) => Removed += _lines.RemoveAll(l => l.Name == name);
        }
    }
}
