using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace Modules.Tests
{
    /// <summary>The repository as the rules see it: its root and its production projects.</summary>
    internal static class Repo
    {
        /// <summary>The folders whose projects ship inside the add-in's package (design 2.3.1).</summary>
        private static readonly string[] ProductionFolders = { "platform", "modules" };

        public static string Root()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;
            Assert.True(dir != null, "Could not find the repository root from " + AppContext.BaseDirectory);
            return dir.FullName;
        }

        /// <summary>Every project file under platform/ and modules/, outside build output.</summary>
        public static IReadOnlyList<string> ProductionProjects()
        {
            string root = Root();
            return ProductionFolders
                .Select(folder => Path.Combine(root, folder))
                .Where(Directory.Exists)
                .SelectMany(folder => Directory.GetFiles(folder, "*.csproj", SearchOption.AllDirectories))
                .Where(path => !IsBuildOutput(path))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>The assembly a project builds: its AssemblyName, or its file name when it sets none.</summary>
        public static string AssemblyNameOf(string projectPath)
        {
            XElement name = XDocument.Load(projectPath).Descendants()
                                     .FirstOrDefault(e => e.Name.LocalName == "AssemblyName");
            return name != null ? name.Value.Trim() : Path.GetFileNameWithoutExtension(projectPath);
        }

        private static bool IsBuildOutput(string path)
        {
            string separator = Path.DirectorySeparatorChar.ToString();
            return path.Contains(separator + "bin" + separator) || path.Contains(separator + "obj" + separator);
        }
    }
}
