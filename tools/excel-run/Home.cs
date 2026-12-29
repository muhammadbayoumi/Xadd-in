using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace mbi.excelrun
{
    /// <summary>The folder of copies: on this computer's own disk, outside OneDrive, and made by this program. Nothing else is ever opened or written.</summary>
    internal static class Home
    {
        private const string Mark = "made-by-excel-run.txt";

        /// <summary>Stops where a folder is on another computer, in OneDrive, or is a way there by a link.</summary>
        internal static void MustBeLocal(string folder)
        {
            string real = RealPath(folder);
            foreach (string path in new[] { Path.GetFullPath(folder), real })
            {
                if (path.StartsWith(@"\\", StringComparison.Ordinal) || new DriveInfo(Path.GetPathRoot(path)).DriveType != DriveType.Fixed)
                    throw new StopException("That is not on this computer's own disk: " + path);
                bool isCloud = path.Split('\\').Any(p => p.StartsWith("OneDrive", StringComparison.OrdinalIgnoreCase))
                    || new[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" }.Select(Environment.GetEnvironmentVariable)
                       .Any(c => !string.IsNullOrEmpty(c) && (path + "\\").StartsWith(c.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
                if (isCloud) throw new StopException("That is in OneDrive's folder: " + path);
            }
        }

        /// <summary>Writes down what each copy is now, so that a run knows them again.</summary>
        internal static void Write(string folder) =>
            File.WriteAllLines(Path.Combine(folder, Mark), Files(folder).Select(f => Report.HashOf(f) + " " + f.Substring(folder.TrimEnd('\\').Length + 1)), new UTF8Encoding(false));

        /// <summary>Writes down one copy anew, which step 0 changed. The others stay as prepare made them.</summary>
        internal static void Write(string folder, string file)
        {
            string mark = Path.Combine(folder, Mark), name = file.Substring(folder.TrimEnd('\\').Length + 1);
            File.WriteAllLines(mark, File.ReadAllLines(mark).Select(l => string.Equals(l.Substring(65), name, StringComparison.OrdinalIgnoreCase) ? Report.HashOf(file) + " " + name : l).ToList(), new UTF8Encoding(false));
        }

        /// <summary>
        /// Stops where this program did not make the folder, or where a copy that is needed is another one by now. The steps on the screen work on some of the
        /// copies, so a later hidden step looks at its own alone. needed: the beginnings of their names; none for all of them.
        /// </summary>
        internal static void MustBeMine(string folder, params string[] needed)
        {
            MustBeLocal(folder);
            // Nor a link further in: what is written there would land elsewhere.
            string link = LinkIn(folder);
            if (link != null) throw new StopException("This is a link to another place: " + link);
            string mark = Path.Combine(folder, Mark);
            if (!File.Exists(mark)) throw new StopException("These are no copies that prepare made: there is no " + Mark + " in " + folder + ".");
            var was = File.ReadAllLines(mark).ToDictionary(l => l.Substring(65), l => l.Substring(0, 64), StringComparer.OrdinalIgnoreCase);
            var now = Files(folder).ToDictionary(f => f.Substring(folder.TrimEnd('\\').Length + 1), Report.HashOf, StringComparer.OrdinalIgnoreCase);
            string wrong = was.Keys.Union(now.Keys, StringComparer.OrdinalIgnoreCase).Where(k => needed.Length == 0 || needed.Any(n => k.StartsWith(n, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(k => !was.ContainsKey(k) || !now.ContainsKey(k) || was[k] != now[k]);
            if (wrong != null) throw new StopException(wrong + " is not the copy that prepare made. Make a new folder.");
        }

        // The first link anywhere in a folder, looked for without following one.
        private static string LinkIn(string folder)
        {
            foreach (string one in Directory.GetFileSystemEntries(folder))
            {
                FileAttributes kind = File.GetAttributes(one);
                string found = (kind & FileAttributes.ReparsePoint) != 0 ? one : (kind & FileAttributes.Directory) != 0 ? LinkIn(one) : null;
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>The copies, and what our own writer made. Never the files under work.</summary>
        internal static IEnumerable<string> Files(string folder)
        {
            folder = folder.TrimEnd('\\');
            return Directory.GetFiles(folder, "*.xlsx").Where(f => !Path.GetFileName(f).StartsWith("~$", StringComparison.Ordinal))
                .Concat(Directory.GetFiles(Path.Combine(folder, Prepare.Made), "*", SearchOption.AllDirectories).Where(f => !Path.GetFileName(f).StartsWith("~$", StringComparison.Ordinal))).OrderBy(f => f).ToList();
        }

        // Where the nearest folder that is there really is, through every link.
        private static string RealPath(string folder)
        {
            string there = Path.GetFullPath(folder);
            while (!Directory.Exists(there)) there = Path.GetDirectoryName(there) ?? throw new StopException("There is no such disk: " + folder);
            using (SafeFileHandle handle = CreateFile(there, 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero))
            {
                var name = new StringBuilder(1024);
                if (handle.IsInvalid || GetFinalPathNameByHandle(handle, name, name.Capacity, 0) == 0) throw new StopException("Where this folder really is could not be read: " + there);
                string real = name.ToString();
                return real.StartsWith(@"\\?\UNC\", StringComparison.Ordinal) ? @"\\" + real.Substring(8) : real.Replace(@"\\?\", "");
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint how, uint flags, IntPtr template);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandle(SafeFileHandle handle, StringBuilder name, int size, uint flags);
    }
}
