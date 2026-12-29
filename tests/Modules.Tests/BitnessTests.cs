using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// The add-in runs in a 64-bit and in a 32-bit Excel from one package (#2675). CI runs these in a process of each, and nobody has
    /// to have a 32-bit Excel to see that an assembly, a native file or a call to Windows has only one of them.
    /// </summary>
    public class BitnessTests
    {
        [Fact]
        public void No_assembly_is_for_one_bitness()
        {
            var one = new List<string>();
            var read = new List<string>();
            foreach (string file in Directory.GetFiles(AppDomain.CurrentDomain.BaseDirectory, "*.dll"))
            {
                AssemblyName name;
                try { name = AssemblyName.GetAssemblyName(file); }
                catch (BadImageFormatException) { continue; } // A native one, such as WebView2's loader.
                read.Add(name.Name);
                if (name.ProcessorArchitecture != ProcessorArchitecture.MSIL) one.Add(name.Name + " " + name.ProcessorArchitecture);
            }

            Assert.Empty(one);
            Assert.Contains("mbi.window.webview", read);
            Assert.Contains("Microsoft.Web.WebView2.Core", read);
        }

        // GetWindowLongPtr, for one, is in the 64-bit user32.dll alone. Read from the source: only the add-in itself calls Windows, and it
        // cannot be built where there is no Office.
        [Fact]
        public void Every_call_to_Windows_is_found_in_this_bitness()
        {
            string[] files = Directory.GetFiles(Path.Combine(Root(), "mbiXaddin"), "*.cs", SearchOption.AllDirectories)
                .Where(file => !file.Contains(@"\obj\") && !file.Contains(@"\bin\")).ToArray();
            int declared = 0;
            var missing = new List<string>();
            var calls = new List<string>();
            foreach (string file in files)
            {
                string text = File.ReadAllText(file);
                declared += Regex.Matches(text, @"^[^/\r\n]*\bDllImport(Attribute)?\s*\(", RegexOptions.Multiline).Count;
                foreach (Match call in Regex.Matches(text, @"\bDllImport(Attribute)?\s*\(\s*""(?<dll>[^""]+)""(?<how>[^\]]*)\)\][^;]*?\bextern\s+[\w.\[\]]+\s+(?<name>\w+)\s*\("))
                {
                    Match entry = Regex.Match(call.Groups["how"].Value, @"EntryPoint\s*=\s*""(\w+)""");
                    string name = entry.Success ? entry.Groups[1].Value : call.Groups["name"].Value;
                    calls.Add(name);
                    // Only in Common Controls 6: NativeConfirm asks for that itself.
                    if (name == "TaskDialogIndirect") continue;
                    IntPtr library = LoadLibrary(call.Groups["dll"].Value);
                    bool exact = Regex.IsMatch(call.Groups["how"].Value, @"ExactSpelling\s*=\s*true");
                    if (library == IntPtr.Zero || (exact ? new[] { name } : new[] { name, name + "W", name + "A" }).All(each => GetProcAddress(library, each) == IntPtr.Zero))
                        missing.Add(Path.GetFileName(file) + ": " + name + " in " + call.Groups["dll"].Value);
                }
            }

            Assert.Empty(missing);
            // The pattern reads every one of them.
            Assert.Equal(declared, calls.Count);
            Assert.Contains("SendMessageTimeout", calls);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr LoadLibrary(string file);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] private static extern IntPtr GetProcAddress(IntPtr library, string name);

        private static string Root()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            while (!File.Exists(Path.Combine(root, "mbiXaddin.slnx"))) root = Path.GetDirectoryName(root.TrimEnd('\\'));
            return root;
        }

        [Fact]
        public void The_add_in_is_built_for_both_and_ships_each_native_file_for_both()
        {
            XDocument project = XDocument.Load(Path.Combine(Root(), "mbiXaddin", "mbiXaddin.csproj"));
            string[] Values(string name) => project.Descendants().Where(e => e.Name.LocalName == name).Select(e => e.Value).ToArray();
            Assert.Equal(new[] { "AnyCPU" }, Values("Platform"));
            Assert.All(Values("PlatformTarget"), value => Assert.Equal("AnyCPU", value));
            Assert.All(Values("Prefer32Bit"), value => Assert.Equal("false", value));

            // Where each comes from, and where it goes.
            string[] native = project.Descendants().Where(e => e.Name.LocalName == "Content" && ((string)e.Attribute("Include")).EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                .Select(e => (string)e.Attribute("Include") + " to " + e.Elements().Single(link => link.Name.LocalName == "Link").Value).ToArray();
            string[] x64 = native.Where(file => file.Contains("x64")).ToArray();
            Assert.Contains(x64, file => file.EndsWith(@" to runtimes\win-x64\native\WebView2Loader.dll"));
            Assert.Contains(x64, file => file.EndsWith(@" to x64\SQLite.Interop.dll"));
            Assert.Equal(x64.Select(file => file.Replace("x64", "x86")).OrderBy(file => file), native.Except(x64).OrderBy(file => file));
        }
    }
}
