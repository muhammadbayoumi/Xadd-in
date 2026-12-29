using System;
using System.Globalization;
using System.IO;

namespace mbi.window.webview
{
    /// <summary>
    /// The folder where one running program keeps its browser's data. Two programs that share one can fail to open with error
    /// 0x8007139F, so each takes a numbered folder of its own and holds a file in it while it runs.
    /// </summary>
    internal sealed class BrowserFolder : IDisposable
    {
        private const int Most = 20;
        private readonly FileStream _held;

        private BrowserFolder(string root, string path, FileStream held)
        {
            Root = root;
            Path = path;
            _held = held;
        }

        /// <summary>What <see cref="Take"/> was given.</summary>
        internal string Root { get; }

        /// <summary>The folder.</summary>
        public string Path { get; }

        /// <summary>Takes the first folder under <paramref name="root"/> that no running program holds, and makes it when it is missing.</summary>
        public static BrowserFolder Take(string root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            for (int number = 1; ; number++)
            {
                string path = System.IO.Path.Combine(root, number.ToString(CultureInfo.InvariantCulture));
                try
                {
                    Directory.CreateDirectory(path);
                    return new BrowserFolder(root, path, new FileStream(System.IO.Path.Combine(path, "in-use"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
                }
                catch (IOException) when (number < Most)
                {
                    // Another program holds this one: the next is tried.
                }
            }
        }

        /// <summary>Lets the folder go. Nothing in it is deleted.</summary>
        public void Dispose() => _held.Dispose();
    }
}
