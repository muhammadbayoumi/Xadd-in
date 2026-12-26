using System;
using System.Linq;

namespace mbi.platform.projects
{
    /// <summary>What a path says of a project, read as text: the core asks no disk.</summary>
    internal static class FilePaths
    {
        private static readonly char[] Slashes = { '\\', '/' };

        /// <summary>The file, without its folder.</summary>
        internal static string FileOf(string path) => path.Substring(path.LastIndexOfAny(Slashes) + 1);

        /// <summary>The project's name: the file's, without its folder and its ending.</summary>
        internal static string NameOf(string path)
        {
            string file = FileOf(path);
            int dot = file.LastIndexOf('.');
            return dot > 0 ? file.Substring(0, dot) : file;
        }

        /// <summary>The last folders of its path, as many as asked or as there are, with the drive or the network place as the first of them.</summary>
        internal static string FoldersOf(string path, int count)
        {
            string[] folders = path.Split(Slashes, StringSplitOptions.RemoveEmptyEntries);
            return string.Join("\\", folders.Take(folders.Length - 1).Skip(Math.Max(0, folders.Length - 1 - count)));
        }

        /// <summary>Whether two paths, each in its whole form, lead to one file. Windows does not tell letter cases apart.</summary>
        internal static bool AreSame(string path, string other) => string.Equals(path, other, StringComparison.OrdinalIgnoreCase);
    }
}
