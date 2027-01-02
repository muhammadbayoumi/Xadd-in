using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace mbi.excelrun
{
    /// <summary>What was expected and what was seen, written after each line, so that a run which is stopped leaves what it had.</summary>
    internal sealed class Report
    {
        private readonly List<string> _lines = new List<string>();
        private readonly string _file;

        internal Report(string folder, string step)
        {
            _file = Path.Combine(folder, "result-" + step + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".md");
            string addin = Path.Combine(Program.Build, "mbiXaddin.dll");
            Add("# The hidden steps of the run in Excel: " + step);
            Add("");
            Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ". The build's mbiXaddin.dll: version " + System.Diagnostics.FileVersionInfo.GetVersionInfo(addin).FileVersion + ", written "
                + File.GetLastWriteTime(addin).ToString("yyyy-MM-dd HH:mm") + ", SHA-256 " + HashOf(addin).Substring(0, 16) + ".");
            Add("");
            Add("| Step | Case | Expected | Seen | |");
            Add("|---|---|---|---|---|");
        }

        internal string File_ => _file;

        internal int Failed { get; private set; }

        internal int Passed { get; private set; }

        /// <summary>One case that is right or wrong.</summary>
        internal bool Case(string step, string name, string expected, string seen, bool isRight)
        {
            if (isRight) Passed++; else Failed++;
            Row(step, name, expected, seen, isRight ? "pass" : "**FAIL**");
            return isRight;
        }

        /// <summary>One that is only to be known, with nothing right or wrong about it.</summary>
        internal void Seen(string step, string name, string question, string seen) => Row(step, name, question, seen, "seen");

        internal void NotTried(string step, string name, string why) => Row(step, name, "", why, "not tried");

        internal void Note(string text)
        {
            Add("");
            Add(text);
        }

        private void Row(string step, string name, string expected, string seen, string mark)
        {
            string Cell(string text) => (text ?? "").Replace("\r", " ").Replace("\n", " ").Replace("|", "\\|");
            Add("| " + step + " | " + Cell(name) + " | " + Cell(expected) + " | " + Cell(seen) + " | " + mark + " |");
            Console.WriteLine(step + " " + name + ": " + mark.Trim('*') + (mark == "pass" ? "" : ". " + seen));
        }

        private void Add(string line)
        {
            _lines.Add(line);
            File.WriteAllLines(_file, _lines, new UTF8Encoding(false));
        }

        // Read while another program has it open, too.
        internal static string HashOf(string file)
        {
            using (var hash = SHA256.Create())
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                return string.Concat(hash.ComputeHash(stream).Select(b => b.ToString("x2")));
        }
    }
}
