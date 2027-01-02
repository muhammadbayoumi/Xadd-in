using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Win32;

namespace mbi.excelrun
{
    /// <summary>
    /// Whether an add-in runs in an Excel, by what is loaded in its process. An Excel in safe mode answers no question about its add-ins: COMAddIns is refused
    /// there with 0x800A03EC (the run of 2026-12-29). An add-in of .NET, as ours is, cannot run without .NET in the process, nor one of Windows without its library.
    /// </summary>
    internal static class SafeMode
    {
        // .NET itself, and what loads an Office add-in of it. mscoree.dll is not among them: it is only the door to .NET, and stands in programs that never use it.
        private static readonly string[] Runtime = { "clr.dll", "coreclr.dll", "mscorwks.dll", "vstoee.dll", "vstoloader.dll" };

        // The libraries of the add-ins of Windows that this computer has registered (2026-12-29): looked for by name too, whatever the registry shows this program.
        private static readonly string[] Native = { "PowerPivotExcelClientAddIn.dll", "VSTOExcelAdaptor.dll", "EXCELPLUGINSHELL.DLL" };

        /// <summary>Why an add-in runs in it, or null for none. <paramref name="seen"/>: what was looked at, for the result.</summary>
        internal static string Wrong(int process, out string seen)
        {
            List<string> loaded = Loaded(process);
            var names = new HashSet<string>(loaded.Select(Path.GetFileName), StringComparer.OrdinalIgnoreCase);
            var wrong = Runtime.Concat(Native).Where(names.Contains).Concat(names.Where(n => n.StartsWith("mbi", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".xll", StringComparison.OrdinalIgnoreCase))).ToList();
            var registered = new List<string>();
            foreach (var addin in Registered())
            {
                bool isIn = addin.Library != null && names.Contains(Path.GetFileName(addin.Library));
                if (isIn && !wrong.Contains(Path.GetFileName(addin.Library), StringComparer.OrdinalIgnoreCase)) wrong.Add(Path.GetFileName(addin.Library));
                // One that nobody can look for proves nothing.
                if (addin.Library == null && !addin.IsManaged) wrong.Add(addin.Name + ", whose library is not known");
                registered.Add(addin.Name + ": " + (addin.IsManaged ? "of .NET" : addin.Library == null ? "its library is not known" : Path.GetFileName(addin.Library) + (isIn ? " IS LOADED" : " is not loaded")));
            }
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var elsewhere = loaded.Where(f => !f.StartsWith(windows, StringComparison.OrdinalIgnoreCase) && f.IndexOf(@"\Microsoft Office\", StringComparison.OrdinalIgnoreCase) < 0
                                              && f.IndexOf(@"\Common Files\Microsoft Shared\", StringComparison.OrdinalIgnoreCase) < 0).Select(Path.GetFileName).ToList();
            seen = loaded.Count + " libraries are loaded in it. .NET and what loads its add-ins: " + (wrong.Count == 0 ? "none" : string.Join(", ", wrong)) + ". The registered add-ins: " + string.Join("; ", registered)
                + ". From neither Windows nor Office: " + (elsewhere.Count == 0 ? "none" : string.Join(", ", elsewhere)) + ".";
            return wrong.Count == 0 ? null : "This Excel is not in safe mode: an add-in, or what loads one, is in it (" + string.Join(", ", wrong) + ").";
        }

        // The list of a process that loads something just then comes back as an error: it is asked again.
        private static List<string> Loaded(int id)
        {
            for (int again = 0; ; again++)
            {
                try
                {
                    using (Process process = Process.GetProcessById(id))
                    {
                        List<string> found = process.Modules.Cast<ProcessModule>().Select(m => m.FileName).ToList();
                        if (found.Count > 5) return found;
                    }
                }
                catch (Win32Exception) when (again < 20) { }
                if (again >= 20) throw new StopException("What is loaded in this Excel could not be read, so nothing proves that no add-in runs in it.");
                Thread.Sleep(250);
            }
        }

        private struct Addin { internal string Name, Library; internal bool IsManaged; }

        // Those that Excel would load, for this user and for all, and those that came with this Office.
        private static IEnumerable<Addin> Registered()
        {
            const string office = @"SOFTWARE\Microsoft\Office\ClickToRun\REGISTRY\MACHINE\Software\";
            var found = new Dictionary<string, Addin>(StringComparer.OrdinalIgnoreCase);
            foreach (var place in new[] { (Hive: Registry.CurrentUser, Path: @"Software\"), (Hive: Registry.LocalMachine, Path: @"Software\"), (Hive: Registry.LocalMachine, Path: office) })
                using (RegistryKey all = place.Hive.OpenSubKey(place.Path + @"Microsoft\Office\Excel\Addins"))
                    foreach (string name in all?.GetSubKeyNames() ?? new string[0])
                        using (RegistryKey one = all.OpenSubKey(name))
                        {
                            string library = Library(Registry.ClassesRoot, "", name) ?? Library(Registry.LocalMachine, office + @"Classes\", name);
                            bool isManaged = one?.GetValue("Manifest") != null || string.Equals(Path.GetFileName(library ?? ""), "mscoree.dll", StringComparison.OrdinalIgnoreCase);
                            if (!found.ContainsKey(name)) found.Add(name, new Addin { Name = name, Library = isManaged ? null : library, IsManaged = isManaged });
                        }
            return found.Values;
        }

        private static string Library(RegistryKey hive, string classes, string name)
        {
            string id;
            using (RegistryKey key = hive.OpenSubKey(classes + name + @"\CLSID")) id = key?.GetValue(null) as string;
            if (id == null) return null;
            using (RegistryKey key = hive.OpenSubKey(classes + @"CLSID\" + id + @"\InprocServer32")) return (key?.GetValue(null) as string)?.Trim('"');
        }
    }
}
